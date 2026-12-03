using System;
using System.Threading.Tasks;
using MeltySynth;
using Orchestrion.Music;

namespace Orchestrion.Audio
{
    /// <summary>
    /// Endless generative music: composes pieces in the background, performs them on the sampled orchestra,
    /// adds the concert-hall reverb and a transparent peak limiter.
    /// </summary>
    public sealed class MusicEngine
    {
        public const int SampleRate = 48000;
        private const int Sub = 64;

        private readonly Synthesizer synth;
        private readonly ConvolutionReverb reverb = new ConvolutionReverb();
        private readonly object gate = new object();
        private readonly Random seeds = new Random();

        private Performance? current;
        private int evIndex;
        private double time;
        private Task<Performance>? pending;
        private int pendingStyle = -2;
        private bool pendingFull;

        // control
        private int selectedStyle = -1;      // -1 = shuffle
        private bool fullOrchestra = true;
        private PieceOptions options = new PieceOptions();
        public float ReverbAmount = 1f;   // 0 .. 2, applied live
        private float volume = 0.8f;
        private bool switchRequested;
        private int playingStyle = -1;

        // output processing
        private float fade = 1f;
        private bool fadingOut;
        private float wetGain = 0.66f;
        private readonly float[] dryL = new float[ConvolutionReverb.Block], dryR = new float[ConvolutionReverb.Block];
        private int dryPos;
        private float limGain = 1f;
        private readonly float[] laL = new float[96], laR = new float[96], laNeed = new float[96];
        private int laPos;
        private float[] bufL = new float[0], bufR = new float[0], sendL = new float[0], sendR = new float[0], wetL = new float[0], wetR = new float[0];
        private bool waitingForPiece;
        public float MasterGain = 3.4f;
        private float pieceGain = 1f;

        public event Action<string>? NowPlayingChanged;
        public string NowPlaying { get; private set; } = "";
        public int PieceNumber { get; private set; }
        public Exception? LastError { get; private set; }

        public MusicEngine(SoundFont soundFont)
        {
            var settings = new SynthesizerSettings(SampleRate)
            {
                BlockSize = Sub,
                MaximumPolyphony = 400,
                EnableReverbAndChorus = false,
            };
            synth = new Synthesizer(soundFont, settings);
            reverb.Load("hall", SampleRate);
        }

        public static int StyleCount => StyleDef.All.Count;
        public static string StyleName(int i) => StyleDef.All[i].Name;
        public static string StyleBlurb(int i) => StyleDef.All[i].Blurb;

        /// <summary>Selects a style (-1 for shuffle). The current piece fades out and a new one begins.</summary>
        public void SelectStyle(int style)
        {
            lock (gate)
            {
                if (style == selectedStyle && current != null) return;
                selectedStyle = style;
                switchRequested = true;
                StartPreparing(ChooseStyle(), fullOrchestra);
            }
        }

        public void SetFullOrchestra(bool on)
        {
            lock (gate)
            {
                if (on == fullOrchestra) return;
                fullOrchestra = on;
                switchRequested = true;
                StartPreparing(ChooseStyle(), on);
            }
        }

        public void NextPiece()
        {
            lock (gate)
            {
                switchRequested = true;
                StartPreparing(ChooseStyle(), fullOrchestra);
            }
        }

        public float Volume { get { return volume; } set { volume = Math.Max(0f, Math.Min(1f, value)); } }
        public int SelectedStyle { get { lock (gate) return selectedStyle; } }
        public bool FullOrchestra { get { lock (gate) return fullOrchestra; } }

        private int ChooseStyle()
        {
            if (selectedStyle >= 0) return selectedStyle;
            int s;
            do { s = seeds.Next(StyleCount); } while (StyleCount > 1 && s == playingStyle);
            return s;
        }

        private void StartPreparing(int style, bool full)
        {
            pendingStyle = style;
            pendingFull = full;
            var seed = seeds.Next();
            var opt = options.Clone();
            pending = Task.Run(() => Build(style, full, seed, opt));
        }

        /// <summary>New options apply from the next piece (which is re-composed right away).</summary>
        public void SetOptions(PieceOptions opt)
        {
            lock (gate)
            {
                options = opt.Clone();
                if (current != null) StartPreparing(ChooseStyle(), fullOrchestra);
            }
        }

        public static Performance Build(int style, bool full, int seed, PieceOptions? opt = null)
        {
            Exception? last = null;
            for (var attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    var st = StyleDef.All[style];
                    var sc = Composer.Compose(st, seed + attempt * 7919, full, opt);
                    var perf = Performer.Render(sc, seed + attempt * 7919);
                    perf.GainDb = full || st.Chamber == st.Orchestral ? st.TrimFull : st.TrimChamber;
                    if (perf.NoteCount > 0) return perf;
                }
                catch (Exception ex) { last = ex; }
            }
            throw new InvalidOperationException("Could not compose a piece.", last);
        }

        public void Render(float[] outL, float[] outR, int count)
        {
            if (bufL.Length < count)
            {
                bufL = new float[count]; bufR = new float[count]; sendL = new float[count]; sendR = new float[count];
                wetL = new float[count]; wetR = new float[count];
            }
            var pos = 0;
            while (pos < count)
            {
                var n = Math.Min(Sub, count - pos);
                lock (gate)
                {
                    if (switchRequested && !fadingOut && current != null) fadingOut = true;
                    if (switchRequested && current == null) switchRequested = false;
                    if (current == null) TryStartPiece();
                }
                if (current != null)
                {
                    var tEnd = time + (double)n / SampleRate;
                    var evs = current.Events;
                    while (evIndex < evs.Count && evs[evIndex].Time < tEnd)
                    {
                        var e = evs[evIndex++];
                        synth.ProcessMidiMessage(e.Channel, e.Command, e.Data1, e.Data2);
                    }
                    time = tEnd;
                    if (time >= current.Length) { lock (gate) EndPiece(false); }
                }
                synth.Render(bufL, bufR, sendL, sendR, pos, n);
                pos += n;
            }
            // never let a non-finite sample poison the reverb or the limiter
            for (var i = 0; i < count; i++)
            {
                if (float.IsNaN(bufL[i]) || float.IsInfinity(bufL[i])) bufL[i] = 0f;
                if (float.IsNaN(bufR[i]) || float.IsInfinity(bufR[i])) bufR[i] = 0f;
                if (float.IsNaN(sendL[i]) || float.IsInfinity(sendL[i])) sendL[i] = 0f;
                if (float.IsNaN(sendR[i]) || float.IsInfinity(sendR[i])) sendR[i] = 0f;
            }
            reverb.Process(sendL, sendR, wetL, wetR, 0, count);
            var vol = volume * volume * MasterGain * pieceGain;
            const float thr = 0.89f;
            var rel = 1f - (float)Math.Exp(-1.0 / (0.18 * SampleRate));
            var att = 1f - (float)Math.Exp(-1.0 / (0.0006 * SampleRate));
            var fadeStep = 1f / (1.4f * SampleRate);
            for (var i = 0; i < count; i++)
            {
                // align the dry signal with the reverb latency
                var dl = dryL[dryPos]; var dr = dryR[dryPos];
                dryL[dryPos] = bufL[i]; dryR[dryPos] = bufR[i];
                dryPos = (dryPos + 1) % dryL.Length;
                var wg = wetGain * ReverbAmount;
                var l = (dl + wetL[i] * wg) * vol * fade;
                var r = (dr + wetR[i] * wg) * vol * fade;
                if (fadingOut)
                {
                    fade -= fadeStep;
                    if (fade <= 0f)
                    {
                        fade = 0f;
                        lock (gate) { EndPiece(true); }
                    }
                }
                else if (fade < 1f) fade = Math.Min(1f, fade + fadeStep * 4);
                // remove sub-sonic rumble below the double basses' range
                l = Hp(l, ref hpL1, ref hpL2, ref hpLy1, ref hpLy2);
                r = Hp(r, ref hpR1, ref hpR2, ref hpRy1, ref hpRy2);
                // look-ahead peak limiter
                var peak = Math.Max(Math.Abs(l), Math.Abs(r));
                var need = peak > thr ? thr / peak : 1f;
                var oL = laL[laPos]; var oR = laR[laPos];
                laL[laPos] = l; laR[laPos] = r; laNeed[laPos] = need;
                laPos = (laPos + 1) % laL.Length;
                var minNeed = 1f;
                for (var k = 0; k < laNeed.Length; k++) if (laNeed[k] < minNeed) minNeed = laNeed[k];
                limGain += (minNeed - limGain) * (minNeed < limGain ? att : rel);
                var yl = oL * limGain; var yr = oR * limGain;
                if (yl > 0.99f) yl = 0.99f; else if (yl < -0.99f) yl = -0.99f;
                if (yr > 0.99f) yr = 0.99f; else if (yr < -0.99f) yr = -0.99f;
                outL[i] = yl; outR[i] = yr;
            }
        }

        // 2nd-order Butterworth high-pass at 28 Hz (RBJ biquad)
        private static readonly double hpW = 2 * Math.PI * 28.0 / SampleRate;
        private static readonly double hpAlpha = Math.Sin(hpW) / (2 * 0.7071);
        private static readonly double hpA0 = 1 + hpAlpha;
        private static readonly float hpB0 = (float)((1 + Math.Cos(hpW)) / 2 / hpA0), hpB1 = (float)(-(1 + Math.Cos(hpW)) / hpA0), hpB2 = hpB0;
        private static readonly float hpA1 = (float)(-2 * Math.Cos(hpW) / hpA0), hpA2 = (float)((1 - hpAlpha) / hpA0);
        private float hpL1, hpL2, hpLy1, hpLy2, hpR1, hpR2, hpRy1, hpRy2;

        private static float Hp(float x, ref float x1, ref float x2, ref float y1, ref float y2)
        {
            var y = hpB0 * x + hpB1 * x1 + hpB2 * x2 - hpA1 * y1 - hpA2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            if (Math.Abs(y) < 1e-20f) y = 0f;
            return y;
        }

        private void EndPiece(bool forced)
        {
            current = null;
            fadingOut = false;
            if (forced)
            {
                synth.NoteOffAll(true);
                synth.Reset();
                reverb.Clear();
                Array.Clear(dryL, 0, dryL.Length); Array.Clear(dryR, 0, dryR.Length);
                switchRequested = false;
                fade = 1f;
            }
            if (pending == null) StartPreparing(ChooseStyle(), fullOrchestra);
        }

        private void TryStartPiece()
        {
            if (pending == null) StartPreparing(ChooseStyle(), fullOrchestra);
            if (pending == null || !pending.IsCompleted)
            {
                if (!waitingForPiece) { waitingForPiece = true; SetNowPlaying("Composing..."); }
                return;
            }
            waitingForPiece = false;
            Performance perf;
            if (pending.IsFaulted || pending.IsCanceled)
            {
                LastError = pending.Exception?.GetBaseException();
                pending = null;
                // try a different style next time
                playingStyle = pendingStyle;
                StartPreparing(ChooseStyle(), fullOrchestra);
                return;
            }
            perf = pending.Result;
            playingStyle = pendingStyle;
            pending = null;
            synth.Reset();
            if (reverb.Preset != perf.Reverb) { reverb.Load(perf.Reverb, SampleRate); }
            wetGain = (float)(perf.ReverbWet * 2.2);
            pieceGain = (float)Math.Pow(10, perf.GainDb / 20.0);
            synth.NoteVariation = (float)perf.Humanize;
            current = perf;
            evIndex = 0;
            time = 0;
            PieceNumber++;
            SetNowPlaying(perf.Title);
            // compose the following piece while this one plays
            StartPreparing(ChooseStyle(), fullOrchestra);
        }

        private void SetNowPlaying(string s)
        {
            NowPlaying = s;
            try { NowPlayingChanged?.Invoke(s); } catch { }
        }
    }
}
