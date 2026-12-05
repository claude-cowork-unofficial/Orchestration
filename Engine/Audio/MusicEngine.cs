using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MeltySynth;
using Orchestrion.Music;

namespace Orchestrion.Audio
{
    /// <summary>
    /// Endless generative music: composes pieces in the background, performs them on the sampled instruments,
    /// adds the room reverb and a transparent peak limiter. Two "decks" (synthesizer + reverb each) let one
    /// piece ring out while the next one begins, for crossfades and for continuous play.
    /// </summary>
    public sealed class MusicEngine
    {
        public const int SampleRate = 48000;
        private const int Sub = 64;

        /// <summary>Style choice: a style index, or one of these shuffle modes.</summary>
        public const int ShuffleClassical = -1, ShuffleJazz = -2, ShuffleAll = -3;

        private sealed class Deck
        {
            public Synthesizer Synth = null!;
            public readonly ConvolutionReverb Reverb = new ConvolutionReverb();
            public Performance? Perf;
            public int EvIndex;
            public double Time;
            public float Gain = 1f, WetGain = 0.66f, Fade = 1f;
            public bool FadingOut;
            public bool Released;               // the next piece has already been started after this one
            public int Idle;                    // samples since the deck went quiet
            public readonly float[] DryL = new float[ConvolutionReverb.Block], DryR = new float[ConvolutionReverb.Block];
            public int DryPos;
            public float[] L = new float[0], R = new float[0], SL = new float[0], SR = new float[0], WL = new float[0], WR = new float[0];
            public bool Busy => Perf != null || Idle < SampleRate * 6;
        }

        private readonly Deck[] decks = new Deck[2];
        private readonly object gate = new object();
        private readonly Random seeds = new Random();

        private Task<Performance>? pending;
        private int pendingStyle = -9;
        private bool pendingFull;
        private Deck? current;               // the deck playing the newest piece

        // control
        private int selectedStyle = ShuffleClassical;
        private bool fullOrchestra = true;
        private bool continuous;
        private PieceOptions options = new PieceOptions();
        public float ReverbAmount = 1f;   // 0 .. 2, applied live
        private float volume = 0.8f;
        private bool switchRequested;
        private int playingStyle = -1;
        private int lastTonic = -1; private bool lastMinor;

        // output processing
        private float limGain = 1f;
        private readonly float[] laL = new float[96], laR = new float[96], laNeed = new float[96];
        private int laPos;
        private bool waitingForPiece;
        public float MasterGain = 3.4f;

        public event Action<string>? NowPlayingChanged;
        public string NowPlaying { get; private set; } = "";
        public int PieceNumber { get; private set; }
        public Exception? LastError { get; private set; }

        public MusicEngine(SoundFont soundFont)
        {
            for (var i = 0; i < decks.Length; i++)
            {
                var settings = new SynthesizerSettings(SampleRate) { BlockSize = Sub, MaximumPolyphony = 400, EnableReverbAndChorus = false };
                decks[i] = new Deck { Synth = new Synthesizer(soundFont, settings), Idle = int.MaxValue / 2 };
                decks[i].Reverb.Load("hall", SampleRate);
            }
        }

        public static int StyleCount => StyleDef.All.Count;
        public static string StyleName(int i) => StyleDef.All[i].Name;
        public static string StyleBlurb(int i) => StyleDef.All[i].Blurb;
        public static bool StyleIsJazz(int i) => StyleDef.All[i].IsJazz;

        /// <summary>Selects a style, or a shuffle mode. The current piece fades out and a new one begins.</summary>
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

        /// <summary>Continuous play: each new piece begins while the last chord of the previous one is still sounding, in a related key.</summary>
        public bool Continuous { get { lock (gate) return continuous; } set { lock (gate) continuous = value; } }

        public float Volume { get { return volume; } set { volume = Math.Max(0f, Math.Min(1f, value)); } }
        public int SelectedStyle { get { lock (gate) return selectedStyle; } }
        public bool FullOrchestra { get { lock (gate) return fullOrchestra; } }

        private int ChooseStyle()
        {
            if (selectedStyle >= 0 && selectedStyle < StyleCount) return selectedStyle;
            var pool = Enumerable.Range(0, StyleCount).Where(i =>
                selectedStyle == ShuffleAll || (selectedStyle == ShuffleJazz ? StyleDef.All[i].IsJazz : !StyleDef.All[i].IsJazz)).ToList();
            if (pool.Count == 0) pool = Enumerable.Range(0, StyleCount).ToList();
            int s;
            var guard = 0;
            do { s = pool[seeds.Next(pool.Count)]; } while (pool.Count > 1 && s == playingStyle && guard++ < 20);
            return s;
        }

        private void StartPreparing(int style, bool full)
        {
            pendingStyle = style;
            pendingFull = full;
            var seed = seeds.Next();
            var opt = options.Clone();
            if (continuous && lastTonic >= 0) { opt.KeyHint = lastTonic; opt.KeyHintMinor = lastMinor; }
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
                    perf.Style = style;
                    if (perf.NoteCount > 0) return perf;
                }
                catch (Exception ex) { last = ex; }
            }
            throw new InvalidOperationException("Could not compose a piece.", last);
        }

        public void Render(float[] outL, float[] outR, int count)
        {
            foreach (var d in decks)
            {
                if (d.L.Length < count)
                {
                    d.L = new float[count]; d.R = new float[count]; d.SL = new float[count]; d.SR = new float[count]; d.WL = new float[count]; d.WR = new float[count];
                }
            }
            var pos = 0;
            while (pos < count)
            {
                var n = Math.Min(Sub, count - pos);
                lock (gate) Control();
                foreach (var d in decks)
                {
                    if (d.Perf != null)
                    {
                        var tEnd = d.Time + (double)n / SampleRate;
                        var evs = d.Perf.Events;
                        while (d.EvIndex < evs.Count && evs[d.EvIndex].Time < tEnd)
                        {
                            var e = evs[d.EvIndex++];
                            d.Synth.ProcessMidiMessage(e.Channel, e.Command, e.Data1, e.Data2);
                        }
                        d.Time = tEnd;
                        if (d.Time >= d.Perf.Length) lock (gate) { if (d == current) current = null; d.Perf = null; d.Idle = 0; }
                    }
                    if (d.Perf != null || d.Idle < SampleRate * 6)
                    {
                        d.Synth.Render(d.L, d.R, d.SL, d.SR, pos, n);
                        if (d.Perf == null) d.Idle += n;
                    }
                    else
                    {
                        Array.Clear(d.L, pos, n); Array.Clear(d.R, pos, n); Array.Clear(d.SL, pos, n); Array.Clear(d.SR, pos, n);
                    }
                }
                pos += n;
            }
            // reverb per deck (a quiet deck skips it)
            foreach (var d in decks)
            {
                for (var i = 0; i < count; i++)
                {
                    if (float.IsNaN(d.L[i]) || float.IsInfinity(d.L[i])) d.L[i] = 0f;
                    if (float.IsNaN(d.R[i]) || float.IsInfinity(d.R[i])) d.R[i] = 0f;
                    if (float.IsNaN(d.SL[i]) || float.IsInfinity(d.SL[i])) d.SL[i] = 0f;
                    if (float.IsNaN(d.SR[i]) || float.IsInfinity(d.SR[i])) d.SR[i] = 0f;
                }
                if (d.Busy) d.Reverb.Process(d.SL, d.SR, d.WL, d.WR, 0, count);
                else { Array.Clear(d.WL, 0, count); Array.Clear(d.WR, 0, count); }
            }
            var vol = volume * volume * MasterGain;
            const float thr = 0.89f;
            var rel = 1f - (float)Math.Exp(-1.0 / (0.18 * SampleRate));
            var att = 1f - (float)Math.Exp(-1.0 / (0.0006 * SampleRate));
            var fadeStep = 1f / (1.4f * SampleRate);
            for (var i = 0; i < count; i++)
            {
                float l = 0f, r = 0f;
                foreach (var d in decks)
                {
                    // align the dry signal with the reverb latency
                    var dl = d.DryL[d.DryPos]; var dr = d.DryR[d.DryPos];
                    d.DryL[d.DryPos] = d.L[i]; d.DryR[d.DryPos] = d.R[i];
                    d.DryPos = (d.DryPos + 1) % d.DryL.Length;
                    var wg = d.WetGain * ReverbAmount;
                    var g = d.Gain * d.Fade;
                    l += (dl + d.WL[i] * wg) * g;
                    r += (dr + d.WR[i] * wg) * g;
                    if (d.FadingOut)
                    {
                        d.Fade -= fadeStep;
                        if (d.Fade <= 0f)
                        {
                            d.Fade = 0f;
                            lock (gate) { StopDeck(d); }
                        }
                    }
                }
                l *= vol; r *= vol;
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

        /// <summary>Decides, once per block, when the next piece starts.</summary>
        private void Control()
        {
            if (pending == null) StartPreparing(ChooseStyle(), fullOrchestra);
            var ready = pending != null && pending.IsCompleted;
            if (pending != null && ready && (pending.IsFaulted || pending.IsCanceled))
            {
                LastError = pending.Exception?.GetBaseException();
                pending = null;
                playingStyle = pendingStyle;   // try a different style next time
                StartPreparing(ChooseStyle(), fullOrchestra);
                return;
            }
            if (current == null)
            {
                if (ready) { StartNext(); switchRequested = false; }
                else if (!waitingForPiece) { waitingForPiece = true; SetNowPlaying("Composing..."); }
                return;
            }
            if (switchRequested)
            {
                // crossfade into the new piece as soon as it is ready
                if (ready) { current.FadingOut = true; current.Released = true; StartNext(); switchRequested = false; }
                return;
            }
            if (continuous && !current.Released && current.Perf != null && ready)
            {
                // begin the next piece while this one's last chord is still ringing
                var p = current.Perf;
                var hold = Math.Max(0.6, Math.Min(2.5, (p.Length - 5.0 - p.MusicEnd) * 0.55));
                if (current.Time >= p.MusicEnd + hold) { current.Released = true; StartNext(); }
            }
        }

        private void StopDeck(Deck d)
        {
            d.Perf = null;
            d.FadingOut = false;
            d.Synth.NoteOffAll(true);
            d.Synth.Reset();
            d.Reverb.Clear();
            Array.Clear(d.DryL, 0, d.DryL.Length); Array.Clear(d.DryR, 0, d.DryR.Length);
            d.Idle = int.MaxValue / 2;
            d.Fade = 1f;
            if (d == current) current = null;
        }

        private void StartNext()
        {
            if (pending == null || !pending.IsCompleted) return;
            var perf = pending.Result;
            pending = null;
            waitingForPiece = false;
            playingStyle = pendingStyle;
            // use the quiet deck; if both are sounding, cut the older one
            var deck = decks.FirstOrDefault(d => d != current && !d.Busy) ?? decks.FirstOrDefault(d => d != current) ?? decks[0];
            if (deck.Perf != null || deck.Busy) StopDeck(deck);
            deck.Synth.Reset();
            deck.Reverb.Clear();
            if (deck.Reverb.Preset != perf.Reverb) deck.Reverb.Load(perf.Reverb, SampleRate);
            deck.WetGain = (float)(perf.ReverbWet * 2.2);
            deck.Gain = (float)Math.Pow(10, perf.GainDb / 20.0);
            deck.Synth.NoteVariation = (float)perf.Humanize;
            deck.Fade = 1f; deck.FadingOut = false; deck.Released = false; deck.Idle = 0;
            deck.EvIndex = 0; deck.Time = 0;
            deck.Perf = perf;
            current = deck;
            lastTonic = perf.KeyTonic; lastMinor = perf.KeyMinor;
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
