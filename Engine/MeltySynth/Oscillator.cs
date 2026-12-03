using System;

namespace MeltySynth
{
    internal sealed class Oscillator
    {
        // In this class, fixed-point numbers are used for speed-up.
        // A fixed-point number is expressed by Int64, whose lower 24 bits represent the fraction part,
        // and the rest represent the integer part.
        // For clarity, fixed-point number variables have a suffix "_fp".

        private const int fracBits = 24;
        private const long fracUnit = 1L << fracBits;
        private const float fracToFloat = 1F / fracUnit;
        private const float CubicScale = 1F / 32768F;

        private static float Cubic(float x0, float x1, float x2, float x3, float a)
        {
            var c1 = 0.5F * (x2 - x0);
            var c2 = x0 - 2.5F * x1 + 2F * x2 - 0.5F * x3;
            var c3 = 0.5F * (x3 - x0) + 1.5F * (x1 - x2);
            return ((c3 * a + c2) * a + c1) * a + x1;
        }

        private readonly Synthesizer synthesizer;

        private short[]? data;
        private LoopMode loopMode;
        private int sampleRate;
        private int start;
        private int end;
        private int startLoop;
        private int endLoop;
        private int rootKey;

        private float tune;
        private float pitchChangeScale;
        private float sampleRateRatio;

        private bool looping;

        private long position_fp;

        internal Oscillator(Synthesizer synthesizer)
        {
            this.synthesizer = synthesizer;
        }

        public void Start(short[] data, LoopMode loopMode, int sampleRate, int start, int end, int startLoop, int endLoop, int rootKey, int coarseTune, int fineTune, int scaleTuning)
        {
            this.data = data;
            this.loopMode = loopMode;
            this.sampleRate = sampleRate;
            this.start = start;
            this.end = end;
            this.startLoop = startLoop;
            this.endLoop = endLoop;
            this.rootKey = rootKey;

            tune = coarseTune + 0.01F * fineTune;
            pitchChangeScale = 0.01F * scaleTuning;
            sampleRateRatio = (float)sampleRate / synthesizer.SampleRate;

            if (loopMode == LoopMode.NoLoop)
            {
                looping = false;
            }
            else
            {
                looping = true;
            }

            position_fp = (long)start << fracBits;
        }

        public void Release()
        {
            if (loopMode == LoopMode.LoopUntilNoteOff)
            {
                looping = false;
            }
        }

        public bool Process(float[] block, float pitch)
        {
            var pitchChange = pitchChangeScale * (pitch - rootKey) + tune;
            var pitchRatio = sampleRateRatio * MathF.Pow(2, pitchChange / 12);
            return FillBlock(block, pitchRatio);
        }

        internal bool FillBlock(float[] block, double pitchRatio)
        {
            var pitchRatio_fp = (long)(fracUnit * pitchRatio);

            if (looping)
            {
                return FillBlock_Continuous(block, pitchRatio_fp);
            }
            else
            {
                return FillBlock_NoLoop(block, pitchRatio_fp);
            }
        }

        private bool FillBlock_NoLoop(float[] block, long pitchRatio_fp)
        {
            for (var t = 0; t < block.Length; t++)
            {
                var index = position_fp >> fracBits;

                if (index >= end)
                {
                    if (t > 0)
                    {
                        Array.Clear(block, t, block.Length - t);
                        return true;
                    }
                    else
                    {
                        return false;
                    }
                }

                // 4-point cubic (Catmull-Rom) interpolation: cleaner highs and less aliasing than linear.
                var d = data!;
                float x1 = d[index];
                float x0 = index > 0 ? d[index - 1] : x1;
                float x2 = d[index + 1];
                float x3 = d[index + 2];
                var a = (position_fp & (fracUnit - 1)) * fracToFloat;
                block[t] = CubicScale * Cubic(x0, x1, x2, x3, a);

                position_fp += pitchRatio_fp;
            }

            return true;
        }

        private bool FillBlock_Continuous(float[] block, long pitchRatio_fp)
        {
            var endLoop_fp = (long)endLoop << fracBits;

            var loopLength = (long)(endLoop - startLoop);
            var loopLength_fp = loopLength << fracBits;

            for (var t = 0; t < block.Length; t++)
            {
                if (position_fp >= endLoop_fp)
                {
                    position_fp -= loopLength_fp;
                }

                var index1 = position_fp >> fracBits;
                var index0 = index1 - 1;
                var index2 = index1 + 1;
                if (index2 >= endLoop)
                {
                    index2 -= loopLength;
                }
                var index3 = index2 + 1;
                if (index3 >= endLoop)
                {
                    index3 -= loopLength;
                }
                if (index0 < 0) index0 = 0;

                var d = data!;
                var a = (position_fp & (fracUnit - 1)) * fracToFloat;
                block[t] = CubicScale * Cubic(d[index0], d[index1], d[index2], d[index3], a);

                position_fp += pitchRatio_fp;
            }

            return true;
        }
    }
}
