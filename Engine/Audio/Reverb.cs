using System;

namespace Orchestrion.Audio
{
    internal static class Fft
    {
        // In-place iterative radix-2 complex FFT. sign = -1 forward, +1 inverse (unscaled).
        public static void Transform(double[] re, double[] im, int sign)
        {
            var n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                var bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j)
                {
                    var t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            for (var len = 2; len <= n; len <<= 1)
            {
                var ang = sign * 2 * Math.PI / len;
                var wr = Math.Cos(ang); var wi = Math.Sin(ang);
                var half = len >> 1;
                for (var i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (var k = 0; k < half; k++)
                    {
                        var a = i + k; var b = a + half;
                        var xr = re[b] * cr - im[b] * ci;
                        var xi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi;
                        re[a] += xr; im[a] += xi;
                        var ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }
    }

    // Fast fixed-size FFT with precomputed tables (float), used in the real-time convolution.
    internal sealed class FastFft
    {
        private readonly int n;
        private readonly int[] rev;
        private readonly float[] cosT, sinT;

        public FastFft(int n)
        {
            this.n = n;
            rev = new int[n];
            var bits = 0; while ((1 << bits) < n) bits++;
            for (var i = 0; i < n; i++)
            {
                var r = 0;
                for (var b = 0; b < bits; b++) if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b);
                rev[i] = r;
            }
            cosT = new float[n / 2]; sinT = new float[n / 2];
            for (var i = 0; i < n / 2; i++) { cosT[i] = (float)Math.Cos(2 * Math.PI * i / n); sinT[i] = (float)Math.Sin(2 * Math.PI * i / n); }
        }

        public void Transform(float[] re, float[] im, bool inverse)
        {
            for (var i = 0; i < n; i++)
            {
                var j = rev[i];
                if (i < j)
                {
                    var t = re[i]; re[i] = re[j]; re[j] = t;
                    t = im[i]; im[i] = im[j]; im[j] = t;
                }
            }
            var sgn = inverse ? 1f : -1f;
            for (var len = 2; len <= n; len <<= 1)
            {
                var half = len >> 1;
                var stepT = n / len;
                for (var i = 0; i < n; i += len)
                {
                    for (var k = 0; k < half; k++)
                    {
                        var wr = cosT[k * stepT]; var wi = sgn * sinT[k * stepT];
                        var a = i + k; var b = a + half;
                        var xr = re[b] * wr - im[b] * wi;
                        var xi = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi;
                        re[a] += xr; im[a] += xi;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Stereo convolution reverb (uniform partitioned overlap-save) with a synthetic concert-hall impulse response.
    /// Latency is exactly one block; the engine delays the dry signal by the same amount.
    /// </summary>
    public sealed class ConvolutionReverb
    {
        public const int Block = 2048;
        private const int N = Block * 2;
        private const int Bins = Block + 1;
        private readonly FastFft fft = new FastFft(N);
        private float[][] hLre = new float[0][], hLim = new float[0][], hRre = new float[0][], hRim = new float[0][];
        private float[][] xLre = new float[0][], xLim = new float[0][], xRre = new float[0][], xRim = new float[0][];
        private int parts;
        private int fdlPos;
        private readonly float[] prevL = new float[Block], prevR = new float[Block];
        private readonly float[] inL = new float[Block], inR = new float[Block];
        private readonly float[] outL = new float[Block], outR = new float[Block];
        private int fill;     // samples collected in the current input block
        private readonly float[] zr = new float[N], zi = new float[N];
        private readonly float[] ylr = new float[Bins], yli = new float[Bins], yrr = new float[Bins], yri = new float[Bins];
        public string Preset { get; private set; } = "";

        public void Load(string preset, int sampleRate)
        {
            if (preset == Preset) return;
            double rt, pre, length, bright;
            switch (preset)
            {
                case "chamber": rt = 1.55; pre = 0.012; length = 2.2; bright = 0.85; break;
                case "cathedral": rt = 3.9; pre = 0.032; length = 4.8; bright = 0.6; break;
                default: rt = 2.25; pre = 0.022; length = 3.1; bright = 0.72; break;
            }
            var irL = MakeIr(sampleRate, rt, pre, length, bright, 1234);
            var irR = MakeIr(sampleRate, rt, pre, length, bright, 98765);
            SetIr(irL, irR);
            Preset = preset;
        }

        private static float[] MakeIr(int sr, double rt60, double predelay, double length, double bright, int seed)
        {
            var len = (int)(length * sr);
            var size = 1; while (size < len) size <<= 1;
            var rnd = new Random(seed);
            double Gauss()
            {
                var u1 = 1.0 - rnd.NextDouble(); var u2 = rnd.NextDouble();
                return Math.Sqrt(-2 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
            }
            // three bands with their own decay times
            var bandsRt = new[] { rt60 * 1.25, rt60, rt60 * (0.35 + 0.35 * bright) };
            var sumRe = new double[size]; var sumIm = new double[size];
            var onset = (int)(predelay * sr);
            var ramp = (int)(0.07 * sr);
            for (var bnd = 0; bnd < 3; bnd++)
            {
                var re = new double[size]; var im = new double[size];
                var k = 6.907755 / (bandsRt[bnd] * sr);
                for (var i = onset; i < len; i++)
                {
                    var env = Math.Exp(-k * (i - onset));
                    var on = i - onset < ramp ? Math.Sin(0.5 * Math.PI * (i - onset) / (double)ramp) : 1.0;
                    re[i] = Gauss() * env * on;
                }
                Fft.Transform(re, im, -1);
                for (var i = 0; i < size; i++)
                {
                    var fi = i <= size / 2 ? i : size - i;
                    var f = fi * (double)sr / size;
                    double g;
                    // smooth crossovers at 450 Hz and 3.2 kHz
                    var lo = 1.0 / (1.0 + Math.Pow(f / 450.0, 4));
                    var hi = 1.0 - 1.0 / (1.0 + Math.Pow(f / 3200.0, 4));
                    if (bnd == 0) g = lo; else if (bnd == 2) g = hi; else g = Math.Max(0, 1 - lo - hi);
                    // gentle overall high cut and a small low cut (no rumble)
                    g *= 1.0 / Math.Sqrt(1 + Math.Pow(f / (7000 + 5000 * bright), 4));
                    g *= f < 40 ? f / 40.0 : 1.0;
                    sumRe[i] += re[i] * g; sumIm[i] += im[i] * g;
                }
            }
            Fft.Transform(sumRe, sumIm, 1);
            var ir = new float[len];
            for (var i = 0; i < len; i++) ir[i] = (float)(sumRe[i] / size);
            // early reflections: sparse taps, quieter than the onset of the tail would suggest
            var taps = 16;
            for (var t = 0; t < taps; t++)
            {
                var time = predelay * 0.4 + Math.Pow(rnd.NextDouble(), 1.6) * 0.085;
                var idx = (int)(time * sr);
                if (idx >= len - 4) continue;
                var gain = (0.55 - 0.4 * time / 0.09) * (rnd.Next(2) == 0 ? 1 : -1) * 5.0;
                ir[idx] += (float)(gain * 0.5); ir[idx + 1] += (float)gain; ir[idx + 2] += (float)(gain * 0.5);
            }
            // fade out the end smoothly
            var fade = (int)(0.25 * sr);
            for (var i = 0; i < fade; i++) ir[len - 1 - i] *= (float)(i / (double)fade);
            // normalise energy
            double e = 0; foreach (var v in ir) e += v * v;
            var norm = 1.0 / Math.Sqrt(Math.Max(1e-12, e));
            for (var i = 0; i < len; i++) ir[i] = (float)(ir[i] * norm);
            return ir;
        }

        private void SetIr(float[] irL, float[] irR)
        {
            var len = Math.Max(irL.Length, irR.Length);
            parts = (len + Block - 1) / Block;
            hLre = new float[parts][]; hLim = new float[parts][]; hRre = new float[parts][]; hRim = new float[parts][];
            xLre = new float[parts][]; xLim = new float[parts][]; xRre = new float[parts][]; xRim = new float[parts][];
            var re = new float[N]; var im = new float[N];
            for (var p = 0; p < parts; p++)
            {
                for (var ch = 0; ch < 2; ch++)
                {
                    var ir = ch == 0 ? irL : irR;
                    Array.Clear(re, 0, N); Array.Clear(im, 0, N);
                    for (var i = 0; i < Block; i++)
                    {
                        var idx = p * Block + i;
                        if (idx < ir.Length) re[i] = ir[idx];
                    }
                    fft.Transform(re, im, false);
                    var r = new float[Bins]; var m = new float[Bins];
                    Array.Copy(re, r, Bins); Array.Copy(im, m, Bins);
                    if (ch == 0) { hLre[p] = r; hLim[p] = m; } else { hRre[p] = r; hRim[p] = m; }
                }
                xLre[p] = new float[Bins]; xLim[p] = new float[Bins]; xRre[p] = new float[Bins]; xRim[p] = new float[Bins];
            }
            fdlPos = 0;
            Array.Clear(prevL, 0, Block); Array.Clear(prevR, 0, Block);
            Array.Clear(outL, 0, Block); Array.Clear(outR, 0, Block);
        }

        public void Clear()
        {
            for (var p = 0; p < parts; p++)
            {
                Array.Clear(xLre[p], 0, Bins); Array.Clear(xLim[p], 0, Bins); Array.Clear(xRre[p], 0, Bins); Array.Clear(xRim[p], 0, Bins);
            }
            Array.Clear(prevL, 0, Block); Array.Clear(prevR, 0, Block);
            Array.Clear(outL, 0, Block); Array.Clear(outR, 0, Block);
            Array.Clear(inL, 0, Block); Array.Clear(inR, 0, Block);
            fill = 0;
        }

        /// <summary>Streams input through the reverb; output is delayed by <see cref="Block"/> samples.</summary>
        public void Process(float[] srcL, float[] srcR, float[] dstL, float[] dstR, int offset, int count)
        {
            var i = 0;
            while (i < count)
            {
                var n = Math.Min(count - i, Block - fill);
                for (var k = 0; k < n; k++)
                {
                    var l = srcL[offset + i + k]; var r = srcR[offset + i + k];
                    // partial cross-feed so the late field is diffuse but keeps some image
                    inL[fill + k] = 0.72f * l + 0.28f * r;
                    inR[fill + k] = 0.72f * r + 0.28f * l;
                    dstL[offset + i + k] = outL[fill + k];
                    dstR[offset + i + k] = outR[fill + k];
                }
                fill += n; i += n;
                if (fill == Block) { ProcessBlock(); fill = 0; }
            }
        }

        private void ProcessBlock()
        {
            if (parts == 0) { Array.Clear(outL, 0, Block); Array.Clear(outR, 0, Block); return; }
            // z = [prev | cur] for L (real) and R (imag)
            for (var k = 0; k < Block; k++)
            {
                zr[k] = prevL[k]; zi[k] = prevR[k];
                zr[Block + k] = inL[k]; zi[Block + k] = inR[k];
            }
            Array.Copy(inL, prevL, Block); Array.Copy(inR, prevR, Block);
            fft.Transform(zr, zi, false);
            // split the two real spectra into the FDL
            var xl = xLre[fdlPos]; var xli = xLim[fdlPos]; var xr = xRre[fdlPos]; var xri = xRim[fdlPos];
            for (var k = 0; k < Bins; k++)
            {
                var nk = (N - k) & (N - 1);
                var ar = zr[k]; var ai = zi[k]; var br = zr[nk]; var bi = -zi[nk];
                xl[k] = 0.5f * (ar + br); xli[k] = 0.5f * (ai + bi);
                // (a - b) / (2i) = -i (a - b) / 2
                var dr = ar - br; var di = ai - bi;
                xr[k] = 0.5f * di; xri[k] = -0.5f * dr;
            }
            Array.Clear(ylr, 0, Bins); Array.Clear(yli, 0, Bins); Array.Clear(yrr, 0, Bins); Array.Clear(yri, 0, Bins);
            for (var p = 0; p < parts; p++)
            {
                var idx = fdlPos - p; if (idx < 0) idx += parts;
                var aLr = xLre[idx]; var aLi = xLim[idx]; var aRr = xRre[idx]; var aRi = xRim[idx];
                var hlr = hLre[p]; var hli = hLim[p]; var hrr = hRre[p]; var hri = hRim[p];
                for (var k = 0; k < Bins; k++)
                {
                    ylr[k] += aLr[k] * hlr[k] - aLi[k] * hli[k];
                    yli[k] += aLr[k] * hli[k] + aLi[k] * hlr[k];
                    yrr[k] += aRr[k] * hrr[k] - aRi[k] * hri[k];
                    yri[k] += aRr[k] * hri[k] + aRi[k] * hrr[k];
                }
            }
            fdlPos = (fdlPos + 1) % parts;
            // W = YL + i*YR over the full spectrum (Hermitian extension)
            for (var k = 0; k < N; k++)
            {
                float lr, li, rr, ri;
                if (k < Bins) { lr = ylr[k]; li = yli[k]; rr = yrr[k]; ri = yri[k]; }
                else { var m = N - k; lr = ylr[m]; li = -yli[m]; rr = yrr[m]; ri = -yri[m]; }
                zr[k] = lr - ri;
                zi[k] = li + rr;
            }
            fft.Transform(zr, zi, true);
            var scale = 1f / N;
            for (var k = 0; k < Block; k++)
            {
                outL[k] = zr[Block + k] * scale;
                outR[k] = zi[Block + k] * scale;
            }
        }
    }
}
