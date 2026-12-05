using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public enum JazzKind { None, Swing, Bebop, Ballad, Bossa, Cool, Blues, BigBand, Waltz, Gypsy }

    /// <summary>A jazz chord symbol placed in time (beats).</summary>
    public sealed class JChord
    {
        public double Start, Dur;
        public int Root;          // pitch class
        public string Q = "maj7"; // maj7 6 m7 m6 mmaj7 7 7b9 7alt 7sus m7b5 dim7
        public double End => Start + Dur;
        public JChord Clone() => (JChord)MemberwiseClone();
    }

    public static class JazzTheory
    {
        public static bool IsDom(string q) => q == "7" || q == "7b9" || q == "7alt" || q == "7sus";
        public static bool IsMinor(string q) => q == "m7" || q == "m6" || q == "mmaj7" || q == "m7b5";

        /// <summary>Basic chord tones (intervals above the root).</summary>
        public static int[] Tones(string q)
        {
            switch (q)
            {
                case "6": return new[] { 0, 4, 7, 9 };
                case "m7": return new[] { 0, 3, 7, 10 };
                case "m6": return new[] { 0, 3, 7, 9 };
                case "mmaj7": return new[] { 0, 3, 7, 11 };
                case "7": case "7b9": return new[] { 0, 4, 7, 10 };
                case "7alt": return new[] { 0, 4, 8, 10 };
                case "7sus": return new[] { 0, 5, 7, 10 };
                case "m7b5": return new[] { 0, 3, 6, 10 };
                case "dim7": return new[] { 0, 3, 6, 9 };
                default: return new[] { 0, 4, 7, 11 };
            }
        }

        /// <summary>Notes that sound good held on a strong beat: guide tones and tensions.</summary>
        public static int[] Colors(string q)
        {
            switch (q)
            {
                case "6": return new[] { 4, 7, 9, 2, 0 };
                case "m7": return new[] { 3, 10, 2, 7, 5 };
                case "m6": return new[] { 3, 9, 2, 7 };
                case "mmaj7": return new[] { 3, 11, 2, 7 };
                case "7": return new[] { 4, 10, 2, 9, 7 };
                case "7b9": return new[] { 4, 10, 1, 9 };
                case "7alt": return new[] { 4, 10, 1, 3, 8 };
                case "7sus": return new[] { 5, 10, 2, 7 };
                case "m7b5": return new[] { 3, 6, 10, 5 };
                case "dim7": return new[] { 0, 3, 6, 9 };
                default: return new[] { 4, 11, 2, 7, 9 };
            }
        }

        /// <summary>The chord scale used for passing notes and runs.</summary>
        public static int[] Scale(string q)
        {
            switch (q)
            {
                case "m7": return new[] { 0, 2, 3, 5, 7, 9, 10 };
                case "m6": case "mmaj7": return new[] { 0, 2, 3, 5, 7, 9, 11 };
                case "7": return new[] { 0, 2, 4, 5, 7, 9, 10 };
                case "7b9": return new[] { 0, 1, 3, 4, 6, 7, 9, 10 };
                case "7alt": return new[] { 0, 1, 3, 4, 6, 8, 10 };
                case "7sus": return new[] { 0, 2, 5, 7, 9, 10 };
                case "m7b5": return new[] { 0, 2, 3, 5, 6, 8, 10 };
                case "dim7": return new[] { 0, 2, 3, 5, 6, 8, 9, 11 };
                default: return new[] { 0, 2, 4, 5, 7, 9, 11 };
            }
        }

        /// <summary>Rootless piano voicing, bottom to top (A form starts on the 3rd, B form on the 7th).</summary>
        public static int[] Rootless(string q, bool a)
        {
            switch (q)
            {
                case "6": return a ? new[] { 4, 7, 9, 14 } : new[] { 9, 14, 16, 19 };
                case "m7": return a ? new[] { 3, 7, 10, 14 } : new[] { 10, 14, 15, 19 };
                case "m6": return a ? new[] { 3, 7, 9, 14 } : new[] { 9, 14, 15, 19 };
                case "mmaj7": return a ? new[] { 3, 7, 11, 14 } : new[] { 11, 14, 15, 19 };
                case "7": return a ? new[] { 4, 9, 10, 14 } : new[] { 10, 14, 16, 21 };
                case "7b9": return a ? new[] { 4, 9, 10, 13 } : new[] { 10, 13, 16, 21 };
                case "7alt": return a ? new[] { 4, 8, 10, 15 } : new[] { 10, 15, 16, 20 };
                case "7sus": return a ? new[] { 5, 7, 10, 14 } : new[] { 10, 14, 17, 19 };
                case "m7b5": return a ? new[] { 3, 6, 10, 12 } : new[] { 10, 12, 15, 18 };
                case "dim7": return new[] { 0, 3, 6, 9 };
                default: return a ? new[] { 4, 7, 11, 14 } : new[] { 11, 14, 16, 19 };
            }
        }

        public static bool InScale(JChord c, int pitch) => Array.IndexOf(Scale(c.Q), Pc.Mod12(pitch - c.Root)) >= 0;
        public static bool IsChordTone(JChord c, int pitch) => Array.IndexOf(Tones(c.Q), Pc.Mod12(pitch - c.Root)) >= 0;
        public static bool IsColor(JChord c, int pitch) => Array.IndexOf(Colors(c.Q), Pc.Mod12(pitch - c.Root)) >= 0;
    }

    /// <summary>Composes jazz performances: song forms, changes, a swinging rhythm section, heads and improvised solos.</summary>
    public static class JazzComposer
    {
        // ------------------------------------------------------------------ drum kit (General MIDI keys)
        private const int Kick = 36, Stick = 37, Snare = 38, BrushSlap = 39, Swirl = 40, FloorTom = 43, PedalHat = 44, LowTom = 45,
            ClosedHat = 42, MidTom = 47, Crash = 49, HighTom = 50, Ride = 51, RideBell = 53;

        // ------------------------------------------------------------------ song forms (roman numerals over the major scale of the key)
        private sealed class ATpl { public string Main = "", Turn = "", Home = ""; }
        private static ATpl A(string main, string turn, string home) => new ATpl { Main = main, Turn = turn, Home = home };

        private static readonly ATpl[] MajorA =
        {
            A("I6 VI7 | IIm7 V7 | I6 VI7 | IIm7 V7 | I6 I7 | IVmaj7 #IVo7", "I6 VI7 | IIm7 V7", "IIm7 V7 | I6"),
            A("Imaj7 | Imaj7 | Vm7 | I7 | IVmaj7 | IVm7 bVII7", "IIIm7 VI7 | IIm7 V7", "IIm7 V7 | Imaj7"),
            A("Imaj7 | VI7b9 | IIm7 | V7 | IIIm7 | bIIIo7", "IIm7 | V7", "IIm7 V7 | I6"),
            A("IIm7 | V7 | Imaj7 | Imaj7 | IIm7 | V7", "IIIm7 VI7b9 | IIm7 V7", "IIm7 V7 | Imaj7"),
            A("Imaj7 | bVII7 | Imaj7 | IVm7 bVII7 | IIIm7 | VI7b9", "IIm7 | V7", "IIm7 V7 | I6"),
            A("Imaj7 | IVmaj7 | IIIm7 | VI7 | IIm7 | V7", "IIIm7 VI7 | IIm7 V7", "IIm7 V7 | Imaj7"),
            A("IIIm7 | VI7 | IIm7 | V7 | Imaj7 | IVmaj7", "IIIm7 VI7 | IIm7 V7", "IIm7 V7 | I6"),
        };
        private static readonly ATpl[] MinorA =
        {
            A("Im6 | Im6 | IIh | V7alt | Im6 | Im6 ", "IVm7 | IIh V7alt", "IIh V7alt | Im6"),
            A("Im7 | IVm7 | bVII7 | bIIImaj7 | bVImaj7 | IIh V7alt", "Im6 | IIh V7alt", "IIh V7alt | Im6"),
            A("Im6 | Im6 | IVm6 | IVm6 | V7 | V7", "Im6 | IIh V7alt", "IIh V7alt | Im6"),
            A("Im7 | Im7 | IVm7 | IVm7 | bVI7 | V7alt", "Im6 | IIh V7alt", "IIh V7alt | Im6"),
        };
        private static readonly string[] MajorB =
        {
            "III7 | III7 | VI7 | VI7 | II7 | II7 | IIm7 | V7",
            "Vm7 | I7 | IVmaj7 | IVmaj7 | IVm7 | bVII7 | IIIm7 VI7 | IIm7 V7",
            "VIIh | III7b9 | VIm7 | VIm7 | II7 | II7 | IIm7 | V7",
            "IVmaj7 | IVmaj7 | IVm7 | bVII7 | IIIm7 | VI7b9 | IIm7 | V7",
            "#IVh | VII7b9 | IIIm7 | VI7 | IIm7 | V7 | IIIm7 VI7 | IIm7 V7",
        };
        private static readonly string[] MinorB =
        {
            "IVm7 | bVII7 | bIIImaj7 | bVImaj7 | IIh | V7alt | Im6 | IIh V7alt",
            "bVImaj7 | bVImaj7 | IIh | V7alt | Im7 | IVm7 | IIh | V7alt",
            "bIIImaj7 | bIIImaj7 | IVm7 | IVm7 | bVI7 | bVI7 | IIh | V7alt",
        };
        private static readonly string[] MajorBlues =
        {
            "I7 | IV7 | I7 | Vm7 I7 | IV7 | #IVo7 | I7 | VI7b9 | IIm7 | V7 | I7 VI7 | IIm7 V7",
            "I7 | IV7 | I7 | I7 | IV7 | IV7 | I7 | IIIm7 VI7 | IIm7 | V7 | I7 | IIm7 V7",
            "Imaj7 | VIIh III7b9 | VIm7 II7 | Vm7 I7 | IV7 | IVm7 bVII7 | IIIm7 | bIIIm7 bVI7 | IIm7 | V7 | Imaj7 VI7 | IIm7 V7",
            "I7 | IV7 | I7 | Vm7 I7 | IV7 | IV7 | IIIm7 | VI7 | IIm7 | V7 | IIIm7 VI7 | IIm7 V7",
        };
        private static readonly string MinorBlues = "Im7 | IVm7 | Im7 | Im7 | IVm7 | IVm7 | Im7 | Im7 | bVI7 | V7alt | Im6 | IIh V7alt";

        // ------------------------------------------------------------------ parsing
        private static readonly string[] Numerals = { "VII", "III", "VI", "IV", "II", "V", "I" };
        private static readonly int[] NumeralSemis = { 11, 4, 9, 5, 2, 7, 0 };

        private static List<JChord> Parse(string tpl, int tonic, double barBeats, double barScale)
        {
            var res = new List<JChord>();
            double t = 0;
            foreach (var bar in tpl.Split('|'))
            {
                var toks = bar.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (toks.Length == 0) continue;
                var len = barBeats * barScale;
                var each = len / toks.Length;
                // in triple metre a two-chord bar becomes one bar per chord
                foreach (var tok in toks)
                {
                    var s = tok; var acc = 0;
                    if (s.StartsWith("b")) { acc = -1; s = s.Substring(1); }
                    else if (s.StartsWith("#")) { acc = 1; s = s.Substring(1); }
                    var deg = 0; var rest = s;
                    for (var i = 0; i < Numerals.Length; i++)
                        if (s.StartsWith(Numerals[i])) { deg = NumeralSemis[i]; rest = s.Substring(Numerals[i].Length); break; }
                    string q;
                    switch (rest)
                    {
                        case "h": q = "m7b5"; break;
                        case "o7": q = "dim7"; break;
                        case "sus": q = "7sus"; break;
                        case "": q = "maj7"; break;
                        default: q = rest; break;
                    }
                    res.Add(new JChord { Start = t, Dur = each, Root = Pc.Mod12(tonic + deg + acc), Q = q });
                    t += each;
                }
            }
            return res;
        }

        private static List<JChord> Shift(List<JChord> l, double by) => l.Select(c => { var x = c.Clone(); x.Start += by; return x; }).ToList();
        private static double Len(List<JChord> l) => l.Count == 0 ? 0 : l[l.Count - 1].End - l[0].Start;

        /// <summary>Jazz reharmonisation: tritone substitutions and altered dominants.</summary>
        private static void Spice(Rng rng, List<JChord> l, double amount)
        {
            for (var i = 0; i < l.Count; i++)
            {
                var c = l[i];
                var next = i + 1 < l.Count ? l[i + 1] : null;
                var prev = i > 0 ? l[i - 1] : null;
                if (c.Q == "7" && next != null && Pc.Mod12(next.Root - c.Root) == 5)
                {
                    if (JazzTheory.IsMinor(next.Q)) c.Q = rng.Chance(0.5) ? "7b9" : "7alt";
                    else if (prev != null && prev.Q == "m7" && Pc.Mod12(c.Root - prev.Root) == 5 && rng.Chance(0.16 * amount)) c.Root = Pc.Mod12(c.Root + 6);
                    else if (rng.Chance(0.25 * amount)) c.Q = rng.Chance(0.5) ? "7b9" : "7alt";
                }
                if (c.Q == "maj7" && rng.Chance(0.3)) c.Q = "6";
            }
        }

        // ------------------------------------------------------------------ the piece
        private sealed class Seg
        {
            public string Kind = "";        // intro head solo trade shout out tag final drums
            public double Start, Beats;
            public List<JChord> Chords = new List<JChord>();
            public Part? Soloist;
            public double Int0 = 0.5, Int1 = 0.6;
            public bool TwoFeel;
            public bool FirstOfChorus;
            public List<double> SectionStarts = new List<double>(); // A, A, B, A boundaries
        }

        private sealed class Band
        {
            public Part? Lead, Lead2, Piano, Guitar, Rhythm, Vibes, Bass, Drums, Alto, Tenor, Bari, Trumpet, Trombone;
            public List<Part> Soloists = new List<Part>();
            public string Name = "";
            public bool Brushes;
        }

        private sealed class JCtx
        {
            public Rng Rng = null!;
            public Score Sc = null!;
            public StyleDef St = null!;
            public JazzKind K;
            public Key Key = null!;
            public double Tempo;
            public int Bpb = 4;
            public double BarScale = 1;
            public Band B = null!;
            public List<JChord> All = new List<JChord>();
            public bool Straight;           // bossa: straight eighths
            public double Energy;           // -1 .. 1
            public double HeadStart;        // where the first head began
            public JChord At(double beat)
            {
                int lo = 0, hi = All.Count - 1;
                while (lo <= hi)
                {
                    var mid = (lo + hi) / 2;
                    if (beat < All[mid].Start - 1e-9) hi = mid - 1;
                    else if (beat >= All[mid].End - 1e-9) lo = mid + 1;
                    else return All[mid];
                }
                return All[Math.Max(0, Math.Min(All.Count - 1, lo))];
            }
            public JChord? Next(JChord c)
            {
                var i = All.IndexOf(c);
                return i >= 0 && i + 1 < All.Count ? All[i + 1] : null;
            }
        }

        private static readonly int[] MajorKeys = { 5, 10, 3, 0, 7, 8, 1, 2 };
        private static readonly int[] MinorKeys = { 0, 2, 7, 5, 9, 10, 4 };
        private static readonly int[] GypsyMinor = { 9, 2, 7, 4 };
        private static readonly int[] GypsyMajor = { 7, 2, 0, 10 };

        public static Score Compose(StyleDef st, int seed, bool full, PieceOptions? opt = null)
        {
            opt ??= new PieceOptions();
            var rng = new Rng(seed);
            var k = st.Jazz;
            var tempo = Math.Round(rng.Range(st.TempoLo, st.TempoHi) * Math.Max(0.5, Math.Min(1.6, opt.TempoScale)));
            var minor = rng.Chance(st.MinorProb);
            if (opt.Mode == 1) minor = false;
            if (opt.Mode == 2) minor = true;
            int[] keys = k == JazzKind.Gypsy ? (minor ? GypsyMinor : GypsyMajor) : (minor ? MinorKeys : MajorKeys);
            var tonic = Composer.PickTonic(rng, keys, minor, opt);
            var key = new Key(tonic, minor);
            var bpb = k == JazzKind.Waltz ? 3 : 4;
            var straight = k == JazzKind.Bossa;
            var swing = straight ? 0.0 : Math.Max(0.56, Math.Min(0.68, 0.68 - (tempo - 110) * 0.0009));
            if (k == JazzKind.Ballad) swing = 0.62;
            if (k == JazzKind.Gypsy) swing = Math.Max(0.56, swing - 0.03);

            var sc = new Score
            {
                StyleName = st.Name, Key = key, Tempo = tempo, BeatsPerBar = bpb, Subdiv = 2, Rubato = 0,
                Reverb = st.Reverb, ReverbWet = st.Wet, Humanize = Math.Max(0, Math.Min(2, opt.Humanize)),
                SwingRatio = swing, Jazz = true, FinalFermata = k == JazzKind.Ballad ? 3.5 : 2.5,
            };
            var c = new JCtx { Rng = rng, Sc = sc, St = st, K = k, Key = key, Tempo = tempo, Bpb = bpb, Straight = straight, Energy = opt.Energy };
            c.BarScale = (k == JazzKind.Bossa || k == JazzKind.Waltz) ? 2 : 1;
            c.B = MakeBand(c, full);

            // ---- the tune: one chorus of changes, plus the final-chorus version that ends at home
            List<JChord> chorus, finalChorus; List<double> secStarts = new List<double>();
            var bar = bpb;
            var blues = k == JazzKind.Blues || (k == JazzKind.Bebop && rng.Chance(0.3));
            if (blues)
            {
                var tpl = minor ? MinorBlues : rng.Pick(MajorBlues);
                chorus = Parse(tpl, tonic, bar, c.BarScale);
                var bars = tpl.Split('|').ToList();
                var home = minor ? "Im6" : (bars[0].Trim().StartsWith("Imaj7") ? "I6" : "I7");
                bars[bars.Count - 1] = " " + home + " ";
                finalChorus = Parse(string.Join("|", bars), tonic, bar, c.BarScale);
                secStarts.Add(0);
                Spice(rng, chorus, 0.6); Spice(rng, finalChorus, 0.6);
            }
            else
            {
                ATpl a; string b;
                if (minor) { a = rng.Pick(MinorA); b = rng.Pick(MinorB); }
                else if (k == JazzKind.Bebop && rng.Chance(0.6)) { a = MajorA[0]; b = MajorB[0]; }
                else { a = rng.Pick(MajorA); b = rng.Pick(MajorB); }
                var aTurn = Parse(a.Main + "|" + a.Turn, tonic, bar, c.BarScale);
                var aHome = Parse(a.Main + "|" + a.Home, tonic, bar, c.BarScale);
                var bb = Parse(b, tonic, bar, c.BarScale);
                Spice(rng, aTurn, 1); Spice(rng, bb, 1);
                // the home ending keeps the same reharmonisation for the shared bars
                for (var i = 0; i < aHome.Count && i < aTurn.Count; i++)
                    if (aHome[i].Start < 6 * bar * c.BarScale - 1e-6) aHome[i] = aTurn[i].Clone();
                var aLen = Len(aTurn); var bLen = Len(bb);
                // AABA
                chorus = new List<JChord>();
                chorus.AddRange(aTurn); chorus.AddRange(Shift(aHome, aLen)); chorus.AddRange(Shift(bb, 2 * aLen)); chorus.AddRange(Shift(aTurn, 2 * aLen + bLen));
                finalChorus = new List<JChord>();
                finalChorus.AddRange(aTurn); finalChorus.AddRange(Shift(aHome, aLen)); finalChorus.AddRange(Shift(bb, 2 * aLen)); finalChorus.AddRange(Shift(aHome, 2 * aLen + bLen));
                secStarts.AddRange(new[] { 0, aLen, 2 * aLen, 2 * aLen + bLen });
            }
            var chorusBeats = Len(chorus);
            var chorusSec = chorusBeats * 60 / tempo;

            // ---- plan: intro, head, solos, (trading or shout), head out, tag ending
            var target = Math.Max(60, (k == JazzKind.Ballad ? 200 : 190) * Math.Max(0.4, Math.Min(2.5, opt.LengthScale)));
            var plan = new List<Seg>();
            double t = 0;
            Seg Add(string kind, List<JChord> chords, double i0, double i1, Part? soloist = null)
            {
                var s = new Seg { Kind = kind, Start = t, Chords = Shift(chords, t - (chords.Count > 0 ? chords[0].Start : 0)), Int0 = i0, Int1 = i1, Soloist = soloist };
                s.Beats = Len(chords);
                s.SectionStarts = kind == "intro" || kind == "tag" || kind == "final" ? new List<double> { t } : secStarts.Select(x => x + t).ToList();
                plan.Add(s); t += s.Beats;
                return s;
            }
            // intro
            var introBars = 4 * c.BarScale;
            if (k == JazzKind.Gypsy) introBars = 2;
            List<JChord> introCh;
            if (k == JazzKind.Gypsy) introCh = Parse(minor ? "V7 | V7" : "IIm7 | V7", tonic, bar, 1);
            else if (k == JazzKind.Bossa) introCh = Parse(minor ? "IIh | V7alt | IIh | V7alt" : "IIm7 | V7 | IIm7 | V7", tonic, bar, c.BarScale);
            else if (blues || rng.Chance(0.5)) introCh = Parse(minor ? "Im6 | IIh V7alt | Im6 | IIh V7alt" : "IIIm7 VI7b9 | IIm7 V7 | IIIm7 VI7b9 | IIm7 V7", tonic, bar, c.BarScale);
            else introCh = Shift(chorus.Where(x => x.Start >= chorusBeats - introBars * bar - 1e-6).Select(x => x.Clone()).ToList(), 0);
            var drumIntro = k == JazzKind.Bebop && rng.Chance(0.5);
            Add(drumIntro ? "drums" : "intro", introCh, 0.45, 0.5);
            // head
            var head = Add("head", chorus, 0.5, 0.58);
            head.TwoFeel = k == JazzKind.Swing || k == JazzKind.Cool || k == JazzKind.Ballad || k == JazzKind.Waltz;
            head.FirstOfChorus = true;
            // solos
            var soloSec = target - 2 * chorusSec - introBars * bar * 60 / tempo;
            var nSolo = (int)Math.Round(soloSec / chorusSec);
            var maxSolo = k == JazzKind.BigBand ? 3 : 5;
            var longTune = chorusSec * 3 > target * 1.35;
            nSolo = Math.Max(k == JazzKind.Ballad || longTune ? 0 : 1, Math.Min(maxSolo, nSolo));
            var soloists = c.B.Soloists.ToList();
            var bigShout = k == JazzKind.BigBand;
            var trade = !bigShout && c.B.Drums != null && (k == JazzKind.Swing || k == JazzKind.Bebop || k == JazzKind.Blues) && nSolo >= 2 && rng.Chance(0.55);
            if (trade) nSolo--;
            if (bigShout && nSolo >= 2) nSolo--;
            for (var i = 0; i < nSolo; i++)
            {
                var who = soloists[i % soloists.Count];
                var s = Add("solo", chorus, 0.5 + 0.04 * i, 0.68 + 0.05 * i, who);
                s.FirstOfChorus = true;
            }
            if (nSolo == 0 && (k != JazzKind.Ballad || chorusSec < target * 0.45))
            {
                // a short solo over the bridge and last A
                var half = chorus.Where(x => x.Start >= secStarts[Math.Min(2, secStarts.Count - 1)] - 1e-6).Select(x => x.Clone()).ToList();
                if (half.Count > 0) Add("solo", half, 0.5, 0.6, soloists[0]);
            }
            if (trade) { var s = Add("trade", chorus, 0.66, 0.74, soloists[0]); s.FirstOfChorus = true; }
            if (bigShout) { var s = Add("shout", chorus, 0.78, 0.9); s.FirstOfChorus = true; }
            // head out: a ballad comes back for just the last A
            Seg outSeg;
            if ((k == JazzKind.Ballad || longTune) && secStarts.Count == 4)
            {
                var lastA = finalChorus.Where(x => x.Start >= secStarts[3] - 1e-6).Select(x => x.Clone()).ToList();
                outSeg = Add("out", lastA, 0.55, 0.5);
                outSeg.SectionStarts = new List<double> { outSeg.Start };
            }
            else { outSeg = Add("out", finalChorus, 0.58, 0.62); outSeg.FirstOfChorus = true; }
            // tag ending: the turnaround twice, then the final chord
            var tagTpl = minor ? "Im6 | IIh V7alt | Im6 | IIh V7alt" : (rng.Chance(0.5) ? "IIIm7 VI7b9 | IIm7 V7 | IIIm7 VI7b9 | IIm7 V7" : "IIIm7 bIIIo7 | IIm7 bII7 | IIIm7 bIIIo7 | IIm7 bII7");
            if (k != JazzKind.Ballad) Add("tag", Parse(tagTpl, tonic, bar, c.BarScale), 0.62, 0.68);
            var fin = Parse(minor ? "Im6" : "I6", tonic, bar, k == JazzKind.Ballad ? 1 : 1);
            Add("final", fin, 0.6, 0.55);
            sc.TotalBeats = t;
            foreach (var s in plan) c.All.AddRange(s.Chords);
            c.All = c.All.OrderBy(x => x.Start).ToList();

            // ---- harmony slots for the performer (pedal changes)
            foreach (var ch in c.All) sc.Harmony.Add(new HarmonySlot { Start = ch.Start, Dur = ch.Dur, Key = key });

            // ---- write the music
            var headMelody = new Dictionary<int, List<NoteEv>>(); // melody per chorus position, reused in the head out
            foreach (var s in plan) Write(c, s, plan, headMelody);

            // ---- dynamics
            foreach (var s in plan)
            {
                var e = c.Energy * 0.06;
                sc.Dynamics.Add((s.Start, s.Int0 + e));
                sc.Dynamics.Add((s.Start + s.Beats - 0.01, s.Int1 + e));
            }
            // a ballad and a waltz broaden at the very end
            if (k == JazzKind.Ballad || k == JazzKind.Waltz || k == JazzKind.Bossa)
            {
                sc.TempoCurve.Add((0, 1.0));
                sc.TempoCurve.Add((t - 2 * bar, 1.0));
                sc.TempoCurve.Add((t, 0.72));
            }
            else
            {
                sc.TempoCurve.Add((0, 1.0));
                sc.TempoCurve.Add((t - bar, 1.0));
                sc.TempoCurve.Add((t, 0.85));
            }
            // jazz players name these major keys with flats
            var keyName = minor ? key.Name : key.Name.Replace("C# ", "Db ").Replace("F# ", "Gb ");
            sc.Title = $"{st.Name} in {keyName}  -  {c.B.Name}, {tempo:0} bpm";
            return sc;
        }

        // ------------------------------------------------------------------ the band
        private static Part NewPart(Score sc, Inst i, string tag = "")
        {
            var p = new Part { Inst = i, Tag = tag };
            sc.Parts.Add(p);
            return p;
        }

        private static Band MakeBand(JCtx c, bool full)
        {
            var sc = c.Sc; var rng = c.Rng; var b = new Band();
            Part P(Inst i, string tag = "") => NewPart(sc, i, tag);
            switch (c.K)
            {
                case JazzKind.Swing:
                    b.Lead = P(rng.Chance(0.75) ? Inst.TenorSax : Inst.AltoSax);
                    if (full) b.Lead2 = P(Inst.Trumpet);
                    b.Piano = P(Inst.Piano); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    b.Name = full ? "Jazz Quintet" : (b.Lead.Inst == Inst.TenorSax ? "Tenor Sax Quartet" : "Alto Sax Quartet");
                    break;
                case JazzKind.Bebop:
                    b.Lead = P(Inst.AltoSax);
                    if (full) b.Lead2 = P(Inst.Trumpet);
                    b.Piano = P(Inst.Piano); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    b.Name = full ? "Bebop Quintet" : "Bebop Quartet";
                    break;
                case JazzKind.Ballad:
                    if (full) b.Lead = P(rng.Pick(new[] { Inst.TenorSax, Inst.TenorSax, Inst.MutedTrumpet, Inst.AltoSax }));
                    b.Piano = P(Inst.Piano); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Brushes); b.Brushes = true;
                    b.Piano.Pedal = true;
                    b.Name = full ? InstInfo.All[b.Lead!.Inst].Name + " with Piano Trio" : "Piano Trio";
                    if (!full) b.Lead = b.Piano;
                    break;
                case JazzKind.Bossa:
                    b.Lead = P(full ? Inst.TenorSax : Inst.Flute);
                    b.Guitar = P(Inst.JazzGuitar, "bossa");
                    if (full) b.Piano = P(Inst.Piano);
                    b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    b.Name = full ? "Tenor Sax and Bossa Band" : "Flute and Bossa Trio";
                    break;
                case JazzKind.Cool:
                    b.Lead = P(Inst.MutedTrumpet);
                    b.Vibes = P(Inst.Vibes);
                    if (full) b.Guitar = P(Inst.JazzGuitar);
                    b.Bass = P(Inst.UpBass); b.Drums = P(rng.Chance(0.5) ? Inst.Brushes : Inst.Drums); b.Brushes = b.Drums.Inst == Inst.Brushes;
                    b.Name = full ? "Cool Jazz Quintet" : "Muted Trumpet and Vibes";
                    break;
                case JazzKind.Blues:
                    if (full) { b.Lead = P(Inst.TenorSax); b.Lead2 = P(Inst.Trumpet); }
                    b.Piano = P(Inst.Piano); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    if (!full && rng.Chance(0.4)) { b.Guitar = P(Inst.JazzGuitar); b.Lead = b.Guitar; b.Piano.Notes.Clear(); sc.Parts.Remove(b.Piano); b.Piano = null; b.Name = "Jazz Guitar Trio"; }
                    else if (!full) { b.Lead = b.Piano; b.Name = "Piano Trio"; }
                    else b.Name = "Jazz Quintet";
                    break;
                case JazzKind.BigBand:
                    b.Alto = P(Inst.AltoSax); b.Tenor = P(Inst.TenorSax); b.Bari = P(Inst.BariSax);
                    b.Trumpet = P(Inst.Trumpet); b.Trombone = P(Inst.Trombone);
                    b.Piano = P(Inst.Piano); b.Guitar = P(Inst.JazzGuitar, "rhythm"); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    b.Lead = b.Alto;
                    b.Name = "Big Band";
                    break;
                case JazzKind.Waltz:
                    if (full) b.Lead = P(rng.Chance(0.5) ? Inst.TenorSax : Inst.Flute);
                    b.Piano = P(Inst.Piano); b.Bass = P(Inst.UpBass); b.Drums = P(Inst.Drums);
                    if (!full) b.Lead = b.Piano;
                    b.Name = full ? InstInfo.All[b.Lead!.Inst].Name + " and Piano Trio" : "Piano Trio";
                    break;
                case JazzKind.Gypsy:
                    b.Lead = full ? P(Inst.SoloViolin) : P(Inst.JazzGuitar, "lead");
                    if (full) b.Lead2 = P(Inst.JazzGuitar, "lead");
                    b.Rhythm = P(Inst.JazzGuitar, "pompe");
                    b.Bass = P(Inst.UpBass);
                    b.Name = full ? "Gypsy Swing Quartet" : "Gypsy Guitar Trio";
                    break;
            }
            // balance: the tune and the solos in front, the rhythm section behind
            if (b.Lead != null) b.Lead.Level = b.Lead.Info.Kind == InstKind.Sustained ? 1.45 : b.Lead == b.Piano ? 1.15 : 1.2;
            if (b.Lead2 != null) b.Lead2.Level = b.Lead2.Info.Kind == InstKind.Sustained ? 1.3 : 0.85;
            if (b.Vibes != null) b.Vibes.Level = 1.1;
            if (c.K == JazzKind.BigBand) { b.Alto!.Level = 1.2; b.Tenor!.Level = 1.1; b.Bari!.Level = 1.0; b.Trumpet!.Level = 0.95; b.Trombone!.Level = 1.1; }
                        // solo order: the horns first, then piano or guitar or vibes
            foreach (var p in new[] { b.Lead, b.Lead2 }) if (p != null && !b.Soloists.Contains(p)) b.Soloists.Add(p);
            if (c.K == JazzKind.BigBand) { b.Soloists.Clear(); b.Soloists.Add(rng.Chance(0.5) ? b.Tenor! : b.Alto!); b.Soloists.Add(b.Trumpet!); b.Soloists.Add(b.Piano!); }
            foreach (var p in new[] { b.Vibes, b.Piano, b.Guitar }) if (p != null && !b.Soloists.Contains(p) && b.Soloists.Count < 4) b.Soloists.Add(p);
            if (b.Soloists.Count == 0 && b.Piano != null) b.Soloists.Add(b.Piano);
            return b;
        }

        // ------------------------------------------------------------------ writing each segment
        private static void Write(JCtx c, Seg s, List<Seg> plan, Dictionary<int, List<NoteEv>> headMelody)
        {
            var b = c.B; var k = c.K;
            var end = s.Start + s.Beats;
            var isFinal = s.Kind == "final";
            var drumsOnly = s.Kind == "drums";
            var walking = !s.TwoFeel && k != JazzKind.Bossa && k != JazzKind.Gypsy;
            var intensity = (s.Int0 + s.Int1) / 2;

            // rhythm section
            if (b.Bass != null && !drumsOnly && !isFinal)
            {
                if (k == JazzKind.Bossa) BassBossa(c, b.Bass, s.Start, end);
                else if (k == JazzKind.Gypsy) BassTwo(c, b.Bass, s.Start, end, false, s.Kind == "solo" || s.Kind == "out");
                else if (s.Kind == "intro" && k == JazzKind.Ballad) { }
                else if (s.Kind == "trade") BassTrade(c, b.Bass, s);
                else if (walking) BassWalk(c, b.Bass, s.Start, end);
                else BassTwo(c, b.Bass, s.Start, end, true, false);
            }
            if (b.Drums != null && !isFinal)
            {
                if (s.Kind == "intro" && k == JazzKind.Ballad) { }
                else Drums(c, b.Drums, s);
            }
            // comping
            var soloist = s.Soloist;
            if (!drumsOnly && !isFinal)
            {
                if (b.Rhythm != null) Pompe(c, b.Rhythm, s.Start, end);
                if (b.Guitar != null && b.Guitar.Tag == "bossa" && soloist != b.Guitar) GuitarBossa(c, b.Guitar, s.Start, end);
                if (b.Guitar != null && b.Guitar.Tag == "rhythm") FreddieGreen(c, b.Guitar, s.Start, end);
                var pianoComps = b.Piano != null && soloist != b.Piano && !(b.Lead == b.Piano && (s.Kind == "head" || s.Kind == "out"));
                if (b.Piano != null && pianoComps && s.Kind != "trade")
                {
                    var sparse = b.Guitar != null && b.Guitar.Tag != "rhythm" ? 0.55 : 1.0;
                    if (k == JazzKind.Ballad) CompBallad(c, b.Piano, s.Start, end, 0.9);
                    else if (k == JazzKind.Bossa) CompBossa(c, b.Piano, s.Start, end, 0.6);
                    else Comp(c, b.Piano, s.Start, end, sparse * (0.8 + 0.5 * intensity), s.Kind == "intro" ? 0.9 : 1.0);
                }
                if (b.Guitar != null && b.Guitar.Tag == "" && soloist != b.Guitar && s.Kind != "trade") Comp(c, b.Guitar, s.Start, end, 0.55, 0.85, 50, 66);
                // the piano trio: the left hand comps low while the right hand plays the tune
                if (b.Piano != null && b.Lead == b.Piano && (s.Kind == "head" || s.Kind == "out") && k != JazzKind.Ballad) Comp(c, b.Piano, s.Start, end, 0.75, 0.8, 45, 60);
                if (b.Vibes != null && soloist != b.Vibes && s.Kind != "trade") Comp(c, b.Vibes, s.Start, end, 0.45, 0.8, 55, 76);
                if (s.Kind == "trade" && soloist != null) TradeComp(c, s);
            }
            // the tune, the solos
            switch (s.Kind)
            {
                case "intro":
                    if (k == JazzKind.Ballad && b.Piano != null) BalladIntro(c, b.Piano, s.Start, end);
                    else if (k == JazzKind.BigBand) Punches(c, s.Start, end, 0.6);
                    break;
                case "head":
                case "out":
                    Head(c, s, headMelody);
                    break;
                case "solo":
                    if (soloist != null) Solo(c, soloist, s.Start, end, s.Int0, s.Int1);
                    if (k == JazzKind.BigBand) Backgrounds(c, s.Start + s.Beats / 2, end);
                    break;
                case "trade":
                    break;
                case "shout":
                    Shout(c, s);
                    break;
                case "tag":
                    TagLicks(c, s);
                    break;
                case "final":
                    Final(c, s);
                    break;
            }
        }

        // ------------------------------------------------------------------ bass
        private static int BassNear(int pc, int reference) => Pc.InRange(pc, 28, 50, reference);

        private static void BassWalk(JCtx c, Part bass, double start, double end)
        {
            var rng = c.Rng;
            var prev = bass.Notes.Count > 0 ? bass.Notes[bass.Notes.Count - 1].Pitch : 38;
            for (var beat = start; beat < end - 1e-6; beat += 1)
            {
                var ch = c.At(beat);
                var nextBeat = beat + 1;
                var nextCh = nextBeat < end - 1e-6 ? c.At(nextBeat) : c.Next(ch) ?? ch;
                var changeNext = nextCh != ch;
                int p;
                if (Math.Abs(beat - ch.Start) < 1e-6)
                {
                    // land on the root (or the third/fifth when the chord continues)
                    var pc = ch.Root;
                    var held = bass.Notes.Count > 0 && Math.Abs(ch.Start - start) > 1e-6 ? false : false;
                    if (!held && ch.Dur > c.Bpb + 1e-6 && rng.Chance(0.1)) pc = Pc.Mod12(ch.Root + 7);
                    p = BassNear(pc, prev);
                    if (Math.Abs(p - prev) > 7) { var alt = p + (p > prev ? -12 : 12); if (alt >= 28 && alt <= 50) p = alt; }
                }
                else if (changeNext)
                {
                    // approach the next root
                    var target = BassNear(nextCh.Root, prev);
                    var r = rng.Next();
                    if (r < 0.45) p = target + (prev > target ? 1 : -1);
                    else if (r < 0.6) p = target + (prev > target ? 2 : -2);
                    else if (r < 0.78) p = BassNear(Pc.Mod12(nextCh.Root + 7), prev);
                    else p = target + (rng.Chance(0.5) ? 1 : -1);
                    if (p == prev) p += rng.Chance(0.5) ? 1 : -1;
                }
                else
                {
                    // chord tones and scale steps, heading toward the next target
                    var target = BassNear(nextCh.Root, prev);
                    var dir = target > prev ? 1 : target < prev ? -1 : (rng.Chance(0.5) ? 1 : -1);
                    if (prev > 46) dir = -1; if (prev < 31) dir = 1;
                    var scale = JazzTheory.Scale(ch.Q);
                    var tones = JazzTheory.Tones(ch.Q);
                    var cands = new List<(int p, double w)>();
                    for (var d = -7; d <= 7; d++)
                    {
                        if (d == 0) continue;
                        var q = prev + d;
                        if (q < 28 || q > 50) continue;
                        var rel = Pc.Mod12(q - ch.Root);
                        var w = 0.0;
                        if (Array.IndexOf(tones, rel) >= 0) w += 2.2;
                        else if (Array.IndexOf(scale, rel) >= 0) w += 1.2;
                        else continue;
                        if (Math.Sign(d) == dir) w *= 1.8;
                        var ad = Math.Abs(d);
                        w *= ad <= 2 ? 1.6 : ad <= 4 ? 1.1 : 0.45;
                        cands.Add((q, w));
                    }
                    p = cands.Count > 0 ? rng.Weighted(cands) : BassNear(ch.Root, prev);
                }
                p = Math.Max(28, Math.Min(52, p));
                var vel = 78 + rng.Int(-6, 7) + (Math.Abs(beat - ch.Start) < 1e-6 ? 4 : 0);
                // an occasional swung skip note: two eighths in one beat
                if (rng.Chance(0.06) && !changeNext)
                {
                    var n1 = bass.Add(beat, 0.5, p); n1.Vel = vel;
                    var n2 = bass.Add(beat + 0.5, 0.5, rng.Chance(0.5) ? p : p + (rng.Chance(0.5) ? 1 : -1)); n2.Vel = vel - 22;
                }
                else { var n = bass.Add(beat, 0.98, p); n.Vel = vel; }
                prev = p;
            }
        }

        private static void BassTwo(JCtx c, Part bass, double start, double end, bool pickups, bool walkSome)
        {
            var rng = c.Rng;
            var prev = bass.Notes.Count > 0 ? bass.Notes[bass.Notes.Count - 1].Pitch : 40;
            var half = c.Bpb == 3 ? 3.0 : 2.0;
            for (var beat = start; beat < end - 1e-6; beat += half)
            {
                if (walkSome && rng.Chance(0.5) && c.Bpb == 4) { BassWalk(c, bass, beat, beat + half); prev = bass.Notes[bass.Notes.Count - 1].Pitch; continue; }
                var ch = c.At(beat);
                int p;
                if (Math.Abs(beat - ch.Start) < 1e-6) p = BassNear(ch.Root, prev);
                else
                {
                    var nextCh = c.At(Math.Min(end - 0.01, beat + half));
                    p = nextCh != ch && rng.Chance(0.4) ? BassNear(nextCh.Root, prev) + (rng.Chance(0.5) ? 1 : -1) : BassNear(Pc.Mod12(ch.Root + 7), prev);
                }
                var dur = half;
                if (c.K == JazzKind.Gypsy)
                {
                    // gypsy bass: short notes on 1 and 3
                    var n0 = bass.Add(beat, 0.9, p); n0.Vel = 82 + rng.Int(-5, 6);
                    prev = p;
                    continue;
                }
                if (pickups && rng.Chance(0.18) && c.Bpb == 4)
                {
                    var n1 = bass.Add(beat, half - 0.5, p); n1.Vel = 80 + rng.Int(-5, 6);
                    var nextRoot = c.At(Math.Min(end - 0.01, beat + half)).Root;
                    var app = BassNear(nextRoot, p) + (rng.Chance(0.5) ? 1 : -1);
                    var n2 = bass.Add(beat + half - 0.5, 0.5, app); n2.Vel = 64;
                }
                else { var n = bass.Add(beat, dur * 0.97, p); n.Vel = 80 + rng.Int(-5, 6); }
                prev = p;
            }
        }

        private static void BassBossa(JCtx c, Part bass, double start, double end)
        {
            var rng = c.Rng;
            var prev = bass.Notes.Count > 0 ? bass.Notes[bass.Notes.Count - 1].Pitch : 40;
            for (var bar = start; bar < end - 1e-6; bar += 4)
            {
                for (var h = 0; h < 2; h++)
                {
                    var t = bar + 2 * h;
                    var ch = c.At(t);
                    var root = BassNear(ch.Root, prev);
                    var fifth = root + 7 <= 50 ? root + 7 : root - 5;
                    var n1 = bass.Add(t, 1.45, root); n1.Vel = 84 + rng.Int(-4, 5);
                    var n2 = bass.Add(t + 1.5, 0.48, fifth); n2.Vel = 66 + rng.Int(-4, 5);
                    prev = root;
                }
            }
        }

        private static void BassTrade(JCtx c, Part bass, Seg s)
        {
            // walk under the soloist's four bars, rest under the drums
            var four = 4 * c.Bpb;
            for (var t = s.Start; t < s.Start + s.Beats - 1e-6; t += 2 * four)
                BassWalk(c, bass, t, Math.Min(s.Start + s.Beats, t + four));
        }

        // ------------------------------------------------------------------ comping
        private static int[] Voicing(JChord ch, int[]? prev, int lo, int hi, bool rootless = true)
        {
            int[] Place(int[] iv, int bottomPc)
            {
                var res = new int[iv.Length];
                for (var i = 0; i < iv.Length; i++) res[i] = ch.Root + iv[i];
                // move the whole voicing so its lowest note sits in range
                var low = res[0];
                var want = lo + 4;
                var shift = (int)Math.Round((want - low) / 12.0) * 12;
                for (var i = 0; i < res.Length; i++) res[i] += shift;
                while (res[0] < lo) for (var i = 0; i < res.Length; i++) res[i] += 12;
                while (res[res.Length - 1] > hi && res[0] - 12 >= lo - 2) for (var i = 0; i < res.Length; i++) res[i] -= 12;
                return res;
            }
            var a = Place(JazzTheory.Rootless(ch.Q, true), 0);
            var b = Place(JazzTheory.Rootless(ch.Q, false), 0);
            var cands = new List<int[]> { a, b };
            foreach (var v in new[] { a, b })
            {
                var up = v.Select(x => x + 12).ToArray(); if (up[up.Length - 1] <= hi) cands.Add(up);
                var dn = v.Select(x => x - 12).ToArray(); if (dn[0] >= lo) cands.Add(dn);
            }
            if (prev == null) { var center = (lo + hi) / 2.0; return cands.OrderBy(v => Math.Abs(v.Average() - center)).First(); }
            var pa = prev.Average();
            return cands.OrderBy(v => Math.Abs(v.Average() - pa) + (v[v.Length - 1] > hi ? 6 : 0) + (v[0] < lo ? 6 : 0)).First();
        }

        private static void Hit(Part p, double t, double dur, int[] v, int vel, Rng rng, bool roll = false)
        {
            foreach (var x in v)
            {
                var n = p.Add(t, dur, x);
                n.Vel = Math.Max(20, Math.Min(110, vel + rng.Int(-4, 5)));
                n.Arpeggiate = roll;
            }
        }

        // Swing comping: Charleston figures, anticipations and off-beat stabs with rootless voicings.
        private static void Comp(JCtx c, Part p, double start, double end, double density, double level, int lo = 50, int hi = 72)
        {
            var rng = c.Rng;
            int[]? prev = null;
            var bpb = c.Bpb;
            for (var bar = start; bar < end - 1e-6; bar += bpb)
            {
                var hits = new List<(double t, double d, bool acc)>();
                if (bpb == 3)
                {
                    var pick = rng.Int(0, 5);
                    if (pick == 0) { hits.Add((0, 0.8, false)); hits.Add((1.5, 0.4, false)); }
                    else if (pick == 1) { hits.Add((1, 0.5, false)); hits.Add((2, 0.6, false)); }
                    else if (pick == 2) hits.Add((0, 2.6, false));
                    else if (pick == 3) hits.Add((0.5, 0.4, true));
                    else { hits.Add((0, 0.9, false)); hits.Add((2.5, 0.4, true)); }
                }
                else
                {
                    var r = rng.Next();
                    if (r < 0.22) { hits.Add((0, 1.2, false)); hits.Add((1.5, 0.4, true)); }          // Charleston
                    else if (r < 0.34) { hits.Add((1.5, 0.4, true)); hits.Add((3, 0.6, false)); }
                    else if (r < 0.46) { hits.Add((0.5, 0.3, true)); hits.Add((2, 0.9, false)); }
                    else if (r < 0.56) hits.Add((0, 1.8, false));
                    else if (r < 0.66) { hits.Add((1, 0.4, false)); hits.Add((2.5, 0.4, true)); }
                    else if (r < 0.76) hits.Add((2.5, 0.4, true));
                    else if (r < 0.86) { hits.Add((0, 0.6, false)); hits.Add((3.5, 0.4, true)); } // anticipates the next bar
                    else if (r < 0.93) hits.Add((1.5, 0.9, true));
                }
                // thin out or fill in with density
                foreach (var h in hits)
                {
                    if (rng.Next() > Math.Min(1, density) && h.t > 0) continue;
                    var t = bar + h.t;
                    if (t >= end - 0.2) continue;
                    // a hit on the last off-beat of a chord anticipates the next chord
                    var ch = c.At(t + (h.t % 1 > 0.4 && t + 0.5 < end ? 0.5 : 0));
                    var v = Voicing(ch, prev, lo, hi);
                    prev = v;
                    var dur = Math.Min(h.d, Math.Max(0.2, Math.Min(end, ch.End) - t));
                    Hit(p, t, dur, v, (int)Math.Round((h.acc ? 64 : 56) * level), rng);
                }
                // a chord change in the middle of the bar gets its own hit
                var mid = c.At(bar + bpb / 2.0);
                if (bpb == 4 && Math.Abs(mid.Start - (bar + 2)) < 1e-6 && !hits.Any(h => Math.Abs(h.t - 2) < 0.6 || Math.Abs(h.t - 1.5) < 0.1) && rng.Chance(0.7 * density))
                {
                    var v = Voicing(mid, prev, lo, hi); prev = v;
                    Hit(p, bar + 2, 0.7, v, (int)(55 * level), rng);
                }
            }
        }

        private static void CompBallad(JCtx c, Part p, double start, double end, double level)
        {
            var rng = c.Rng;
            int[]? prev = null;
            foreach (var ch in c.All.Where(x => x.Start >= start - 1e-6 && x.Start < end - 1e-6))
            {
                var v = Voicing(ch, prev, 50, 74); prev = v;
                var low = Pc.InRange(ch.Root, 36, 48, 42);
                var all = new[] { low }.Concat(v).ToArray();
                Hit(p, ch.Start, ch.Dur * 0.96, all, (int)(52 * level), rng, true);
                if (ch.Dur >= 4 && rng.Chance(0.5)) Hit(p, ch.Start + 2.5, 1.4, v, (int)(44 * level), rng);
            }
        }

        private static void CompBossa(JCtx c, Part p, double start, double end, double level)
        {
            var rng = c.Rng;
            int[]? prev = null;
            double[] pat = { 0, 1.5, 3, 5, 6.5 };
            for (var t0 = start; t0 < end - 1e-6; t0 += 8)
                foreach (var o in pat)
                {
                    var t = t0 + o; if (t >= end - 0.2) continue;
                    if (rng.Chance(0.35)) continue;
                    var ch = c.At(t);
                    var v = Voicing(ch, prev, 52, 72); prev = v;
                    Hit(p, t, 0.9, v, (int)(48 * level), rng);
                }
        }

        private static void GuitarBossa(JCtx c, Part g, double start, double end)
        {
            var rng = c.Rng;
            int[]? prev = null;
            double[] chordHits = { 0, 1.5, 3, 5, 6.5 };
            for (var t0 = start; t0 < end - 1e-6; t0 += 8)
            {
                for (var beat = 0; beat < 8; beat += 2)
                {
                    // thumb: root on 1, fifth on 3
                    var t = t0 + beat; if (t >= end - 1e-6) break;
                    var ch = c.At(t);
                    var bassNote = Pc.InRange(beat % 4 == 0 ? ch.Root : ch.Root + 7, 40, 52, 45);
                    var n = g.Add(t, 1.6, bassNote); n.Vel = 70 + rng.Int(-4, 5);
                }
                foreach (var o in chordHits)
                {
                    var t = t0 + o; if (t >= end - 0.2) continue;
                    var ch = c.At(t);
                    var v = Voicing(ch, prev, 53, 70); prev = v;
                    Hit(g, t, 0.85, v.Take(3).ToArray(), 60, rng);
                }
            }
        }

        // Four-to-the-bar rhythm guitar in the Basie style.
        private static void FreddieGreen(JCtx c, Part g, double start, double end)
        {
            var rng = c.Rng;
            for (var t = start; t < end - 1e-6; t += 1)
            {
                var ch = c.At(t);
                var tones = JazzTheory.Tones(ch.Q);
                var v = new[] { Pc.InRange(ch.Root, 43, 54, 48), Pc.InRange(ch.Root + tones[3], 50, 60, 55), Pc.InRange(ch.Root + tones[1], 54, 64, 59) };
                var beat = (int)Math.Round(t - start) % c.Bpb;
                Hit(g, t, 0.55, v, beat % 2 == 1 ? 50 : 42, rng);
            }
        }

        // Gypsy "la pompe": short chords on every beat, accented on 2 and 4, with a ghosted upstroke before them.
        private static void Pompe(JCtx c, Part g, double start, double end)
        {
            var rng = c.Rng;
            for (var t = start; t < end - 1e-6; t += 1)
            {
                var ch = c.At(t);
                var q = ch.Q == "maj7" ? "6" : ch.Q == "m7" ? "m6" : ch.Q;
                var tones = JazzTheory.Tones(q);
                var v = tones.Select(x => Pc.InRange(ch.Root + x, 52, 67, 59)).Distinct().OrderBy(x => x).ToArray();
                var beat = (int)Math.Round(t - start) % c.Bpb;
                var strong = beat % 2 == 1;
                Hit(g, t, strong ? 0.28 : 0.2, v, strong ? 70 : 56, rng);
                if (strong && rng.Chance(0.75)) Hit(g, t - 0.5, 0.1, v.Skip(1).ToArray(), 34, rng);
            }
        }

        // During trading: the piano lays out under the drums.
        private static void TradeComp(JCtx c, Seg s)
        {
            var four = 4 * c.Bpb;
            var b = c.B;
            for (var t = s.Start; t < s.Start + s.Beats - 1e-6; t += 2 * four)
            {
                var e = Math.Min(s.Start + s.Beats, t + four);
                if (b.Piano != null && s.Soloist != b.Piano) Comp(c, b.Piano, t, e, 0.9, 1.0);
                if (s.Soloist != null) Solo(c, s.Soloist, t, e, 0.65, 0.75);
            }
        }

        // ------------------------------------------------------------------ drums
        private static void D(Part d, double t, int key, int vel, Rng rng, double dur = 0.5)
        {
            var n = d.Add(t, dur, key);
            n.Vel = Math.Max(10, Math.Min(124, vel + rng.Int(-5, 6)));
        }

        private static void Drums(JCtx c, Part d, Seg s)
        {
            var rng = c.Rng; var k = c.K;
            var bpb = c.Bpb;
            var end = s.Start + s.Beats;
            var brushes = d.Inst == Inst.Brushes;
            var fast = c.Tempo > 220;
            var sectionEnds = new HashSet<double>(s.SectionStarts.Skip(1).Select(x => Math.Round(x - bpb, 3)));
            sectionEnds.Add(Math.Round(end - bpb, 3));
            var intensity = (s.Int0 + s.Int1) / 2;
            var drumsSolo = s.Kind == "drums";
            var four = 4 * bpb;
            for (var bar = s.Start; bar < end - 1e-6; bar += bpb)
            {
                var barIdx = (int)Math.Round((bar - s.Start) / bpb);
                var trading = s.Kind == "trade" && ((barIdx / 4) % 2 == 1);
                if (drumsSolo || trading) { DrumSolo(c, d, bar, bpb, barIdx % 4 == 3); continue; }
                var first = s.SectionStarts.Any(x => Math.Abs(x - bar) < 1e-6);
                if (first && (s.FirstOfChorus || rng.Chance(0.35)) && Math.Abs(bar - s.Start) < 1e-6 ? s.Kind != "intro" : first && rng.Chance(0.3))
                {
                    if (!brushes) { D(d, bar, Crash, 84, rng, 2); D(d, bar, Kick, 70, rng); }
                }
                var fill = sectionEnds.Contains(Math.Round(bar, 3)) && rng.Chance(0.65) && k != JazzKind.Ballad;
                if (k == JazzKind.Bossa)
                {
                    BossaBar(c, d, bar, barIdx);
                    if (fill) { D(d, bar + 3, Snare, 60, rng); D(d, bar + 3.5, MidTom, 64, rng); }
                    continue;
                }
                if (brushes)
                {
                    // swirl on 1 and 3, taps on 2 and 4, hi-hat foot on 2 and 4
                    for (var bt = 0; bt < bpb; bt++)
                    {
                        var t = bar + bt;
                        if (bt % 2 == 0) D(d, t, Swirl, 40 + (int)(20 * intensity), rng, 2);
                        else D(d, t, Snare, 44 + (int)(26 * intensity), rng);
                        if (bpb == 4 && bt % 2 == 1) D(d, t, PedalHat, 50, rng);
                        if (bpb == 3 && bt == 1) D(d, t, PedalHat, 48, rng);
                        if (k != JazzKind.Ballad && rng.Chance(0.55)) D(d, t + 0.5, Snare, 30, rng);
                    }
                    if (k == JazzKind.Ballad && rng.Chance(0.2)) D(d, bar + rng.Int(0, bpb) + 0.5, Snare, 34, rng);
                    continue;
                }
                // ride cymbal: ding, ding-a, ding, ding-a
                for (var bt = 0; bt < bpb; bt++)
                {
                    var t = bar + bt;
                    var strong = bpb == 4 ? bt % 2 == 1 : bt == 0;
                    D(d, t, Ride, (strong ? 84 : 72) + (int)(14 * intensity), rng, 1.5);
                    var skipBeat = bpb == 4 ? bt % 2 == 1 : bt == 1;
                    if (skipBeat && rng.Chance(fast ? 0.35 : 0.88)) D(d, t + 0.5, Ride, 56 + (int)(10 * intensity), rng);
                    else if (!skipBeat && rng.Chance(0.06)) D(d, t + 0.5, Ride, 50, rng);
                    // hi-hat foot on 2 and 4 (on 2 in waltz time)
                    if ((bpb == 4 && bt % 2 == 1) || (bpb == 3 && bt == 1)) D(d, t, PedalHat, 66, rng);
                    // feathered bass drum
                    if (k != JazzKind.Bebop || rng.Chance(0.3)) D(d, t, Kick, 24, rng);
                }
                if (fill && s.Kind != "intro")
                {
                    // a short fill into the next section
                    var ft = bar + bpb - 2;
                    var pat = rng.Int(0, 3);
                    if (pat == 0) { D(d, ft, Snare, 66, rng); D(d, ft + 0.5, Snare, 58, rng); D(d, ft + 1, HighTom, 72, rng); D(d, ft + 1.5, LowTom, 76, rng); }
                    else if (pat == 1) { D(d, ft + 0.5, Snare, 72, rng); D(d, ft + 1, Snare, 60, rng); D(d, ft + 1.5, Snare, 80, rng); D(d, ft + 1.5, Kick, 66, rng); }
                    else { D(d, ft + 1, MidTom, 70, rng); D(d, ft + 1.5, FloorTom, 78, rng); D(d, ft + 1.5, Kick, 60, rng); }
                    continue;
                }
                // snare comping: ghosted off-beats and the odd accent, busier as the solos build
                var comps = (int)Math.Round(rng.Range(0, 1.4 + 2.2 * intensity + (s.Kind == "solo" ? 0.8 : 0)));
                for (var i = 0; i < comps; i++)
                {
                    var pos = rng.Int(0, bpb * 2) * 0.5;
                    var accent = rng.Chance(0.22 + 0.2 * intensity);
                    D(d, bar + pos, Snare, accent ? 66 + (int)(18 * intensity) : 28 + rng.Int(0, 12), rng);
                }
                // a bass drum "bomb"
                if (rng.Chance(0.06 + 0.1 * intensity)) D(d, bar + (rng.Chance(0.5) ? 3.5 : 1.5) % bpb, Kick, 74, rng);
            }
        }

        private static void BossaBar(JCtx c, Part d, double bar, int barIdx)
        {
            var rng = c.Rng;
            // cross-stick clave over two bars, straight eighths on the hi-hat, the bossa bass drum
            double[] clave = barIdx % 2 == 0 ? new[] { 0.0, 1.5, 3.0 } : new[] { 1.0, 2.5 };
            foreach (var x in clave) D(d, bar + x, Stick, 64, rng);
            for (var e = 0; e < 8; e++) D(d, bar + e * 0.5, ClosedHat, e % 2 == 0 ? 48 : 36, rng);
            D(d, bar, Kick, 58, rng); D(d, bar + 1.5, Kick, 44, rng); D(d, bar + 2, Kick, 54, rng); D(d, bar + 3.5, Kick, 44, rng);
        }

        private static void DrumSolo(JCtx c, Part d, double bar, int bpb, bool lastBar)
        {
            var rng = c.Rng;
            var toms = new[] { HighTom, MidTom, LowTom, FloorTom };
            for (var bt = 0; bt < bpb; bt++)
            {
                var t = bar + bt;
                var r = rng.Next();
                if (lastBar && bt >= bpb - 2) { D(d, t, Snare, 78, rng); D(d, t + 0.5, toms[rng.Int(0, 4)], 84, rng); continue; }
                if (r < 0.3) { D(d, t, Snare, 70, rng); D(d, t + 0.5, Snare, 52, rng); }
                else if (r < 0.5) { var tm = rng.Int(0, 3); D(d, t, toms[tm], 76, rng); D(d, t + 0.5, toms[tm + 1], 72, rng); }
                else if (r < 0.62) { D(d, t, Crash, 78, rng, 1.5); D(d, t, Kick, 80, rng); }
                else if (r < 0.8) { D(d, t + 0.5, Snare, 84, rng); D(d, t, Kick, 46, rng); }
                else { D(d, t, Ride, 70, rng); D(d, t + 0.5, Snare, 40, rng); }
                if (bt % 2 == 1) D(d, t, PedalHat, 60, rng);
            }
        }

        // ------------------------------------------------------------------ melody: the head
        private static readonly double[][] SwingCells =
        {
            new double[] { 0, 1.5, 1.5, 0.5, 2, 2 },
            new double[] { 0.5, 0.5, 1, 0.5, 1.5, 1, 2.5, 1.5 },
            new double[] { 0, 0.5, 0.5, 0.5, 1, 0.5, 1.5, 0.5, 2, 1, 3, 1 },
            new double[] { 0, 1, 1, 1, 2, 1.5, 3.5, 0.5 },
            new double[] { 1, 0.5, 1.5, 0.5, 2, 0.5, 2.5, 1.5 },
            new double[] { 0.5, 1, 1.5, 0.5, 2, 0.5, 2.5, 0.5, 3, 0.5, 3.5, 0.5 },
            new double[] { 0, 0.5, 0.5, 1, 1.5, 0.5, 2, 2 },
            new double[] { 0, 1, 1, 0.5, 1.5, 0.5, 2, 1, 3, 1 },
        };
        private static readonly double[][] BebopCells =
        {
            new double[] { 0, 0.5, 0.5, 0.5, 1, 0.5, 1.5, 0.5, 2, 0.5, 2.5, 0.5, 3, 0.5, 3.5, 0.5 },
            new double[] { 0.5, 0.5, 1, 0.5, 1.5, 0.5, 2, 0.5, 2.5, 0.5, 3, 0.5, 3.5, 0.5 },
            new double[] { 0, 0.5, 0.5, 0.5, 1, 0.5, 1.5, 1, 2.5, 0.5, 3, 1 },
            new double[] { 0.5, 0.5, 1, 0.5, 1.5, 0.5, 2, 0.5, 2.5, 1.5 },
        };
        private static readonly double[][] BalladCells =
        {
            new double[] { 0, 2, 2, 1, 3, 1 },
            new double[] { 0, 1, 1, 0.5, 1.5, 0.5, 2, 2 },
            new double[] { 0, 3, 3, 0.5, 3.5, 0.5 },
            new double[] { 0.5, 1.5, 2, 2 },
            new double[] { 0, 1.5, 1.5, 0.5, 2, 1, 3, 1 },
        };
        private static readonly double[][] BossaCells =
        {
            new double[] { 0, 1.5, 1.5, 1, 2.5, 1.5 },
            new double[] { 0, 1, 1, 1, 2, 2 },
            new double[] { 0.5, 1, 1.5, 1, 2.5, 1.5 },
            new double[] { 0, 0.5, 0.5, 0.5, 1, 0.5, 1.5, 0.5, 2, 2 },
        };
        private static readonly double[][] WaltzCells =
        {
            new double[] { 0, 1.5, 1.5, 1.5 },
            new double[] { 0, 1, 1, 1, 2, 1 },
            new double[] { 0, 2, 2, 1 },
            new double[] { 0.5, 0.5, 1, 1, 2, 1 },
            new double[] { 0, 0.5, 0.5, 0.5, 1, 2 },
        };
        private static readonly double[][] EndCells =
        {
            new double[] { 0, 2.5 },
            new double[] { 0, 3.5 },
            new double[] { 0, 1.5 },
            new double[] { 0, 1, 1, 2 },
            new double[0],
        };

        private static double[][] CellsFor(JazzKind k) => k == JazzKind.Bebop ? BebopCells : k == JazzKind.Ballad ? BalladCells : k == JazzKind.Bossa ? BossaCells : k == JazzKind.Waltz ? WaltzCells : SwingCells;

        private static int Center(Part p, double lift = 0)
        {
            var i = p.Info;
            return (int)Math.Round((i.SweetLo + i.SweetHi) / 2.0 + lift);
        }

        /// <summary>Picks a pitch for a melody note by scoring candidates: chord colours on strong beats, smooth motion, contour.</summary>
        private static int ChoosePitch(JCtx c, JChord ch, int prev, int target, int lo, int hi, bool strong, double leapTaste)
        {
            var rng = c.Rng;
            var best = prev; var bestScore = double.NegativeInfinity;
            for (var p = lo; p <= hi; p++)
            {
                var rel = Pc.Mod12(p - ch.Root);
                double s;
                if (strong)
                {
                    var colors = JazzTheory.Colors(ch.Q);
                    var idx = Array.IndexOf(colors, rel);
                    if (idx < 0) continue;
                    s = 1.4 - 0.18 * idx;
                }
                else
                {
                    if (Array.IndexOf(JazzTheory.Scale(ch.Q), rel) < 0) continue;
                    s = 0.6;
                }
                var iv = Math.Abs(p - prev);
                s -= iv == 0 ? 0.6 : iv <= 2 ? 0 : iv <= 4 ? 0.25 : iv <= 7 ? 0.7 - 0.3 * leapTaste : 1.6;
                s -= Math.Abs(p - target) * 0.09;
                s += 0.45 * rng.Gumbel();
                if (s > bestScore) { bestScore = s; best = p; }
            }
            return best;
        }

        /// <summary>Writes a composed melody over [start, end) for one instrument.</summary>
        private static List<NoteEv> Tune(JCtx c, Part lead, double start, double end, int center)
        {
            var rng = c.Rng; var k = c.K;
            var bpb = c.Bpb;
            var info = lead.Info;
            int lo = Math.Max(info.Lo, center - 10), hi = Math.Min(info.Hi, center + 10);
            var cells = CellsFor(k);
            var notes = new List<NoteEv>();
            var phraseBars = (int)Math.Round(2 * c.BarScale);
            var prev = center;
            double[]? motif = null; double[]? motifEnd = null;
            var phrase = 0;
            for (var ps = start; ps < end - 1e-6; ps += phraseBars * bpb, phrase++)
            {
                // a call and answer: every second phrase repeats the rhythm of the one before
                double[] cell; double[] endCell;
                if (motif != null && phrase % 2 == 1 && rng.Chance(0.6)) { cell = motif; endCell = motifEnd!; }
                else { cell = rng.Pick(cells); endCell = rng.Pick(EndCells); motif = cell; motifEnd = endCell; }
                var arch = Math.Sin(Math.PI * (ps - start + phraseBars * bpb * 0.5) / Math.Max(1, end - start)) * 4;
                var events = new List<(double t, double d)>();
                var activeBars = phraseBars - 1;
                for (var ab = 0; ab < activeBars; ab++)
                {
                    var cl = ab == 0 ? cell : rng.Pick(cells);
                    for (var i = 0; i + 1 < cl.Length; i += 2) if (cl[i] < bpb) events.Add((ps + ab * bpb + cl[i], Math.Min(cl[i + 1], bpb - cl[i] + 2)));
                }
                for (var i = 0; i + 1 < endCell.Length; i += 2) if (endCell[i] < bpb) events.Add((ps + activeBars * bpb + endCell[i], Math.Min(endCell[i + 1], bpb - endCell[i])));
                // anticipate the next phrase's downbeat now and then
                if (events.Count > 0 && rng.Chance(0.25) && events[0].t > start + 0.4 && notes.Count > 0 && notes[notes.Count - 1].Start + notes[notes.Count - 1].Dur <= events[0].t - 0.5 && Math.Abs(events[0].t - Math.Round(events[0].t)) < 1e-6)
                    events[0] = (events[0].t - 0.5, events[0].d + 0.5);
                for (var i = 0; i < events.Count; i++)
                {
                    var (t, d) = events[i];
                    if (t >= end - 1e-6) break;
                    d = Math.Min(d, end - t);
                    if (i + 1 < events.Count) d = Math.Min(d, events[i + 1].t - t);
                    var ch = c.At(t + (t % 1 > 0.4 && d >= 1 ? 0.5 : 0));
                    var strong = d >= 1 || Math.Abs(t - Math.Round(t)) < 1e-6 && ((int)Math.Round(t - start) % 2 == 0);
                    var p = ChoosePitch(c, ch, prev, (int)Math.Round(center + arch), lo, hi, strong, k == JazzKind.Bebop ? 0.6 : 0.3);
                    var n = new NoteEv { Start = t, Dur = Math.Max(0.25, d), Pitch = p, Melody = true, Legato = d <= 0.6 };
                    if (d >= 1.5) n.Accent = 0.04;
                    if (!(Math.Abs(t - Math.Round(t)) < 1e-6) && d <= 0.5) n.Accent = 0.03;
                    notes.Add(n);
                    prev = p;
                }
            }
            // chromatic approach notes into strong chord tones
            for (var i = 0; i + 1 < notes.Count; i++)
            {
                var a = notes[i]; var b = notes[i + 1];
                if (a.Dur <= 0.5 && b.Dur >= 1 && Math.Abs(a.Start + a.Dur - b.Start) < 1e-6 && rng.Chance(0.35))
                    a.Pitch = b.Pitch + (a.Pitch > b.Pitch ? 1 : -1);
            }
            return notes;
        }

        private static void Head(JCtx c, Seg s, Dictionary<int, List<NoteEv>> headMelody)
        {
            var b = c.B; var rng = c.Rng; var k = c.K;
            var lead = b.Lead;
            if (k == JazzKind.BigBand) { BigBandHead(c, s, headMelody); return; }
            if (lead == null) return;
            var second = b.Lead2;
            // with trumpet and sax, the trumpet sings the top line and the sax plays under it
            if (second != null && second.Inst == Inst.Trumpet && lead.Info.Kind == InstKind.Sustained && k != JazzKind.Bebop) { var tmp = lead; lead = second; second = tmp; }
            var end = s.Start + s.Beats;
            List<NoteEv> mel;
            var key = 0;
            if (s.Kind == "out" && headMelody.TryGetValue(key, out var saved))
            {
                // the head out plays the same tune; its last bars are fitted to the home ending
                mel = new List<NoteEv>();
                var srcStart = c.HeadStart;
                var shift = s.Start - srcStart;
                var srcLen = saved.Max(x => x.Start + x.Dur) - srcStart;
                foreach (var x in saved)
                {
                    var nx = x.Clone(); nx.Start += shift;
                    if (nx.Start >= end - 1e-6) continue;
                    if (s.Beats < srcLen - 1 && nx.Start - s.Start > s.Beats) continue;
                    mel.Add(nx);
                }
                // a ballad's head out is only the last A: take it from the end of the tune
                if (s.Beats < srcLen - 1)
                {
                    mel.Clear();
                    var from = srcStart + srcLen - s.Beats;
                    foreach (var x in saved.Where(x => x.Start >= from - 1e-6)) { var nx = x.Clone(); nx.Start += s.Start - from; mel.Add(nx); }
                }
                // rewrite the last two bars so the melody comes home
                var homeFrom = end - 2 * c.Bpb * c.BarScale;
                mel.RemoveAll(x => x.Start >= homeFrom - 1e-6);
                var tail = Tune(c, lead, homeFrom, end, Center(lead));
                if (tail.Count > 0)
                {
                    var last = tail[tail.Count - 1];
                    var ch = c.At(last.Start);
                    last.Pitch = Pc.InRange(ch.Root + (rng.Chance(0.5) ? 0 : 4), lead.Info.SweetLo, lead.Info.SweetHi, last.Pitch);
                }
                mel.AddRange(tail);
            }
            else
            {
                var center = Center(lead);
                // AABA: write the A once and repeat it, with its own endings
                mel = new List<NoteEv>();
                if (s.SectionStarts.Count == 4)
                {
                    var aLen = s.SectionStarts[1] - s.SectionStarts[0];
                    var bLen = s.SectionStarts[3] - s.SectionStarts[2];
                    var endLen = 2 * c.Bpb * c.BarScale;
                    var aMain = Tune(c, lead, s.SectionStarts[0], s.SectionStarts[0] + aLen - endLen, center);
                    for (var ai = 0; ai < 4; ai++)
                    {
                        var st0 = s.SectionStarts[ai];
                        if (ai == 2) { mel.AddRange(Tune(c, lead, st0, st0 + bLen, center + 2)); continue; }
                        foreach (var x in aMain) { var nx = x.Clone(); nx.Start += st0 - s.SectionStarts[0]; mel.Add(nx); }
                        mel.AddRange(Tune(c, lead, st0 + aLen - endLen, st0 + aLen, center));
                    }
                }
                else
                {
                    // blues: the first four bars are played twice, then an answer
                    var four = 4 * c.Bpb * c.BarScale;
                    var riff = Tune(c, lead, s.Start, s.Start + four, center);
                    mel.AddRange(riff);
                    foreach (var x in riff) { var nx = x.Clone(); nx.Start += four; mel.Add(nx); }
                    mel.AddRange(Tune(c, lead, s.Start + 2 * four, end, center));
                }
                headMelody[key] = mel.Select(x => x.Clone()).ToList();
                c.HeadStart = s.Start;
            }
            // horn articulation
            var horn = lead.Info.Kind == InstKind.Sustained;
            foreach (var n in mel)
            {
                if (horn && n.Dur >= 1 && rng.Chance(0.22)) n.Scoop = true;
                lead.Notes.Add(n);
            }
            // a long note at the end of a phrase sometimes falls off
            if (horn)
                for (var i = 0; i < mel.Count; i++)
                {
                    var n = mel[i];
                    var gap = i + 1 < mel.Count ? mel[i + 1].Start - (n.Start + n.Dur) : 99;
                    if (n.Dur >= 1 && gap >= 1 && rng.Chance(0.1)) n.Fall = true;
                }
            // the second horn: unison in bebop, a harmony line below otherwise
            if (second != null)
            {
                var octaveUnison = rng.Chance(0.35);
                foreach (var n in mel)
                {
                    var ch = c.At(n.Start);
                    int p;
                    if (k == JazzKind.Bebop || k == JazzKind.Gypsy) p = n.Pitch;
                    else if (octaveUnison) p = n.Pitch - 12;
                    else
                    {
                        // a third or sixth below, snapped to the chord scale
                        var down = rng.Chance(0.6) ? 3 : 4;
                        p = n.Pitch - down;
                        if (!JazzTheory.InScale(ch, p)) p--;
                        if (!JazzTheory.InScale(ch, p)) p += 2;
                    }
                    var i2 = second.Info;
                    while (p > i2.Hi) p -= 12; while (p < i2.Lo) p += 12;
                    var m = n.Clone(); m.Pitch = p; m.Scoop = false; m.Fall = false;
                    second.Notes.Add(m);
                }
            }
            // the piano trio plays the tune with chords under it
            if (lead == b.Piano)
                foreach (var n in mel.Where(x => x.Dur >= 1 && rng.Chance(0.5)))
                {
                    var ch = c.At(n.Start);
                    var v = Voicing(ch, null, 50, Math.Min(70, n.Pitch - 3));
                    Hit(lead, n.Start, n.Dur, v.Where(x => x < n.Pitch - 2).ToArray(), 50, rng);
                }
        }


        // ------------------------------------------------------------------ improvisation
        private static void Solo(JCtx c, Part p, double start, double end, double i0, double i1)
        {
            var rng = c.Rng; var k = c.K;
            var info = p.Info;
            var piano = p.Inst == Inst.Piano;
            var center = Center(p, piano ? 2 : 0);
            var lo = Math.Max(info.Lo, center - 14); var hi = Math.Min(info.Hi, center + 12);
            var horn = info.Kind == InstKind.Sustained;
            var pos = start + (rng.Chance(0.6) ? 0.5 : 0);
            var prev = center - 2;
            var fastTempo = c.Tempo > 200;
            var calm = k == JazzKind.Ballad || k == JazzKind.Bossa || k == JazzKind.Cool;
            while (pos < end - 1)
            {
                var prog = (pos - start) / Math.Max(1, end - start);
                var inten = i0 + (i1 - i0) * prog;
                var lift = (int)Math.Round(5 * prog);
                // phrase length in eighths
                var maxLen = (int)(6 + 18 * inten * (calm ? 0.6 : 1.0) + (k == JazzKind.Bebop ? 6 : 0));
                var len = rng.Int(4, Math.Max(5, maxLen));
                var dir = rng.Chance(0.5) ? 1 : -1;
                var run = rng.Int(2, 6);
                var phraseNotes = new List<NoteEv>();
                var t = pos;
                for (var e = 0; e < len && t < end - 0.5; e++)
                {
                    var ch = c.At(t);
                    var nextT = t + 0.5;
                    var nextCh = nextT < end ? c.At(nextT) : ch;
                    var onBeat = Math.Abs(t - Math.Round(t)) < 1e-6;
                    int pitch;
                    if (nextCh != ch && Math.Abs(nextCh.Start - nextT) < 1e-6 && rng.Chance(0.55))
                    {
                        // chromatic approach into a guide tone of the next chord
                        var guide = new[] { JazzTheory.Colors(nextCh.Q)[0], JazzTheory.Colors(nextCh.Q)[1] };
                        var tgt = Pc.InRange(nextCh.Root + guide[rng.Int(0, 2)], lo, hi, prev + dir);
                        pitch = tgt + (dir > 0 ? -1 : 1);
                    }
                    else if (Math.Abs(t - ch.Start) < 1e-6 || (onBeat && rng.Chance(0.5)))
                    {
                        pitch = ChoosePitch(c, ch, prev + dir * 2, center + lift + dir, lo, hi, true, 0.5);
                    }
                    else
                    {
                        // step through the chord scale in the current direction
                        var sc = JazzTheory.Scale(ch.Q);
                        var q = prev + dir;
                        var guard = 0;
                        while (Array.IndexOf(sc, Pc.Mod12(q - ch.Root)) < 0 && guard++ < 3) q += dir;
                        // bebop passing tone between scale tones
                        if (rng.Chance(0.1)) q = prev + dir;
                        // arpeggio leaps now and then
                        if (rng.Chance(0.12))
                        {
                            var tones = JazzTheory.Colors(ch.Q);
                            q = Pc.InRange(ch.Root + tones[rng.Int(0, tones.Length)], prev + dir, prev + dir * 6 + (dir > 0 ? 0 : 0), prev + dir * 3);
                            if (dir < 0) q = Pc.InRange(ch.Root + tones[rng.Int(0, tones.Length)], prev - 6, prev - 1, prev - 3);
                        }
                        pitch = q;
                    }
                    if (pitch > hi) { pitch -= 12; dir = -1; }
                    if (pitch < lo) { pitch += 12; dir = 1; }
                    if (--run <= 0) { dir = -dir; run = rng.Int(2, 7); }
                    var dur = 0.5;
                    // a quarter note now and then, more of them in calm styles
                    if (rng.Chance(calm ? 0.28 : 0.1) && onBeat) dur = 1;
                    // a ballad soloist breaks into double time
                    if (k == JazzKind.Ballad && rng.Chance(0.25 * inten) && onBeat)
                    {
                        for (var q = 0; q < 4; q++)
                        {
                            var pp = Math.Max(lo, Math.Min(hi, pitch + dir * q * 2 - (q == 3 ? dir : 0)));
                            var nn = new NoteEv { Start = t + q * 0.25, Dur = 0.25, Pitch = pp, Melody = true, Legato = true, Accent = q == 0 ? 0.02 : -0.04 };
                            phraseNotes.Add(nn);
                        }
                        prev = phraseNotes[phraseNotes.Count - 1].Pitch;
                        t += 1; e++;
                        continue;
                    }
                    var n = new NoteEv { Start = t, Dur = dur, Pitch = pitch, Melody = true, Legato = true };
                    // bebop phrasing: accent the off-beats and the peaks, ghost some on-beats
                    n.Accent = onBeat ? (rng.Chance(0.2) ? -0.09 : -0.02) : 0.03;
                    phraseNotes.Add(n);
                    prev = pitch;
                    t += dur;
                    if (dur > 0.5) e++;
                }
                if (phraseNotes.Count == 0) { pos += 1; continue; }
                // end the phrase on a longer chord tone
                var last = phraseNotes[phraseNotes.Count - 1];
                var lc = c.At(last.Start);
                var ln = Math.Min(rng.Pick(new[] { 1.0, 1.5, 2.0, 0.5 }), Math.Max(0.5, end - last.Start));
                last.Dur = ln;
                last.Legato = false;
                if (!JazzTheory.IsColor(lc, last.Pitch)) last.Pitch = ChoosePitch(c, lc, last.Pitch, last.Pitch, Math.Max(lo, last.Pitch - 3), Math.Min(hi, last.Pitch + 3), true, 0);
                if (horn && ln >= 1 && rng.Chance(0.1)) last.Fall = true;
                if (horn && phraseNotes[0].Dur >= 1 && rng.Chance(0.3)) phraseNotes[0].Scoop = true;
                // peaks of the line get a little accent
                for (var i = 1; i + 1 < phraseNotes.Count; i++)
                    if (phraseNotes[i].Pitch > phraseNotes[i - 1].Pitch && phraseNotes[i].Pitch >= phraseNotes[i + 1].Pitch) phraseNotes[i].Accent += 0.04;
                foreach (var n in phraseNotes) if (n.Start < end - 1e-6) { n.Dur = Math.Min(n.Dur, end - n.Start); p.Notes.Add(n); }
                // breathe
                var rest = rng.Int(2, calm ? 9 : 6) * 0.5 * (1.4 - inten);
                pos = last.Start + last.Dur + Math.Max(0.5, rest);
                pos = Math.Round(pos * 2) / 2;
            }
            // piano: the left hand comps with shells under the right-hand line
            if (piano)
            {
                int[]? prevV = null;
                for (var bar = start; bar < end - 1e-6; bar += c.Bpb)
                {
                    var hits = rng.Chance(0.5) ? new[] { 0.0, 1.5 } : rng.Chance(0.5) ? new[] { 0.5, 2.5 } : new[] { 1.0, 3.5 };
                    foreach (var h in hits)
                    {
                        if (h >= c.Bpb) continue;
                        var t = bar + h; if (t >= end - 0.3) continue;
                        var ch = c.At(t + (h % 1 > 0.4 ? 0.5 : 0));
                        var tones = JazzTheory.Tones(ch.Q);
                        var shell = new[] { Pc.InRange(ch.Root + tones[1], 46, 58, 52), Pc.InRange(ch.Root + tones[3], 48, 62, 55) };
                        prevV = shell;
                        Hit(p, t, 0.5, shell.Distinct().ToArray(), 48, rng);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ big band
        private static void Harmonize(JCtx c, List<NoteEv> mel, Part top, Part? second, Part? third, Part? octave, int voices)
        {
            var rng = c.Rng;
            foreach (var n in mel)
            {
                var ch = c.At(n.Start);
                top.Notes.Add(n.Clone());
                // close voicing below the melody using chord colours
                var below = new List<int>();
                var cur = n.Pitch;
                var colors = JazzTheory.Colors(ch.Q).Concat(JazzTheory.Tones(ch.Q)).Distinct().ToArray();
                for (var v = 0; v < voices; v++)
                {
                    var q = cur - 1;
                    while (q > cur - 7 && Array.IndexOf(colors, Pc.Mod12(q - ch.Root)) < 0) q--;
                    if (q <= cur - 7) q = cur - 3;
                    below.Add(q); cur = q;
                }
                void Put(Part? p, int pitch)
                {
                    if (p == null) return;
                    while (pitch > p.Info.Hi) pitch -= 12; while (pitch < p.Info.Lo) pitch += 12;
                    var m = n.Clone(); m.Pitch = pitch; m.Scoop = false; p.Notes.Add(m);
                }
                if (below.Count > 0) Put(second, below[0]);
                if (below.Count > 1) Put(third, below[1]);
                if (below.Count > 2) Put(second, below[2]);
                if (octave != null) Put(octave, n.Pitch - 12);
            }
        }

        private static void BigBandHead(JCtx c, Seg s, Dictionary<int, List<NoteEv>> headMelody)
        {
            var b = c.B; var rng = c.Rng;
            var end = s.Start + s.Beats;
            List<NoteEv> mel;
            if (s.Kind == "out" && headMelody.TryGetValue(1, out var saved))
            {
                mel = saved.Select(x => { var n = x.Clone(); n.Start += s.Start - c.HeadStart; return n; }).Where(x => x.Start < end - 2 * c.Bpb - 1e-6).ToList();
                var tail = Tune(c, b.Alto!, end - 2 * c.Bpb, end, Center(b.Alto!));
                mel.AddRange(tail);
            }
            else
            {
                mel = new List<NoteEv>();
                if (s.SectionStarts.Count == 4)
                {
                    var aLen = s.SectionStarts[1] - s.SectionStarts[0];
                    var endLen = 2 * c.Bpb;
                    var aMain = Tune(c, b.Alto!, s.SectionStarts[0], s.SectionStarts[0] + aLen - endLen, Center(b.Alto!));
                    for (var ai = 0; ai < 4; ai++)
                    {
                        var st0 = s.SectionStarts[ai];
                        if (ai == 2) { mel.AddRange(Tune(c, b.Alto!, st0, s.SectionStarts[3], Center(b.Alto!) + 2).Select(x => { x.Tech = Tech.Legato; return x; })); continue; }
                        foreach (var x in aMain) { var nx = x.Clone(); nx.Start += st0 - s.SectionStarts[0]; mel.Add(nx); }
                        mel.AddRange(Tune(c, b.Alto!, st0 + aLen - endLen, st0 + aLen, Center(b.Alto!)));
                    }
                }
                else mel = Tune(c, b.Alto!, s.Start, end, Center(b.Alto!));
                headMelody[1] = mel.Select(x => x.Clone()).ToList();
                c.HeadStart = s.Start;
            }
            // A sections: sax soli; the bridge (marked legato): the brass take the tune with sax pads
            var sax = mel.Where(x => x.Tech != Tech.Legato).ToList();
            var brass = mel.Where(x => x.Tech == Tech.Legato).Select(x => { var n = x.Clone(); n.Tech = Tech.Normal; return n; }).ToList();
            Harmonize(c, sax, b.Alto!, b.Tenor, b.Tenor, b.Bari, 3);
            var tp = brass.Select(x => { var n = x.Clone(); n.Pitch = x.Pitch + 12 <= b.Trumpet!.Info.Hi - 3 ? x.Pitch + 12 : x.Pitch; return n; }).ToList();
            Harmonize(c, tp, b.Trumpet!, b.Trumpet, b.Trombone, null, 2);
            foreach (var n in brass) Pads(c, n.Start, n.Start + n.Dur, b.Trombone!, true);
            if (brass.Count > 0)
            {
                var bs = brass.Min(x => x.Start); var be = brass.Max(x => x.Start + x.Dur);
                Pads(c, bs, be, b.Tenor!, false);
            }
            // brass punches behind the sax soli
            var aRanges = sax.Count > 0 ? sax.GroupBy(x => (int)((x.Start - s.Start) / (8 * c.Bpb))).Select(g => (g.Min(x => x.Start), g.Max(x => x.Start + x.Dur))).ToList() : new List<(double, double)>();
            foreach (var r in aRanges) Punches(c, r.Item1, r.Item2, 0.5);
        }

        private static void Pads(JCtx c, double start, double end, Part p, bool once)
        {
            var rng = c.Rng;
            foreach (var ch in c.All.Where(x => x.End > start + 1e-6 && x.Start < end - 1e-6))
            {
                var t0 = Math.Max(start, ch.Start); var t1 = Math.Min(end, ch.End);
                if (t1 - t0 < 0.5) continue;
                var tones = JazzTheory.Tones(ch.Q);
                var v = new[] { Pc.InRange(ch.Root + tones[1], p.Info.SweetLo, p.Info.SweetHi, (p.Info.SweetLo + p.Info.SweetHi) / 2),
                                Pc.InRange(ch.Root + tones[3], p.Info.SweetLo, p.Info.SweetHi + 3, (p.Info.SweetLo + p.Info.SweetHi) / 2 + 3) }.Distinct();
                foreach (var x in v) { var n = p.Add(t0, (t1 - t0) * 0.96, x, -0.16); n.Legato = true; }
                if (once) break;
            }
        }

        // Short brass chords on the off-beats.
        private static void Punches(JCtx c, double start, double end, double density)
        {
            var b = c.B; var rng = c.Rng;
            if (b.Trumpet == null || b.Trombone == null) return;
            for (var bar = Math.Floor(start / c.Bpb) * c.Bpb; bar < end - 1e-6; bar += c.Bpb)
            {
                if (!rng.Chance(density)) continue;
                var pos = rng.Pick(new[] { 1.5, 3.5, 2.5, 0.5 });
                var t = bar + pos; if (t < start || t >= end - 0.5) continue;
                var ch = c.At(t + 0.5);
                var v = Voicing(ch, null, 55, 76);
                foreach (var x in v.Skip(2)) { var n = b.Trumpet.Add(t, 0.4, x, 0.06); n.Staccato = true; }
                foreach (var x in v.Take(2)) { var n = b.Trombone.Add(t, 0.4, x - 12 >= b.Trombone.Info.Lo ? x - 12 : x, 0.04); n.Staccato = true; }
                if (b.Drums != null) { D(b.Drums, t, Snare, 70, rng); D(b.Drums, t - 0.5, Kick, 58, rng); }
            }
        }

        private static void Backgrounds(JCtx c, double start, double end)
        {
            var b = c.B;
            if (b.Alto != null && c.B.Soloists.Count > 0) { Pads(c, start, end, b.Alto, false); Pads(c, start, end, b.Bari!, false); }
            Punches(c, start, end, 0.35);
        }

        private static void Shout(JCtx c, Seg s)
        {
            var b = c.B; var rng = c.Rng;
            var end = s.Start + s.Beats;
            // a punchy new melody for the whole band
            var mel = Tune(c, b.Trumpet!, s.Start, end, Center(b.Trumpet!) + 3);
            foreach (var n in mel)
            {
                if (n.Dur <= 0.5) n.Staccato = rng.Chance(0.5);
                n.Accent += 0.08;
                if (n.Dur >= 1.5 && rng.Chance(0.25)) n.Fall = true;
            }
            Harmonize(c, mel, b.Trumpet!, b.Trumpet, b.Trombone, b.Alto, 3);
            var sx = mel.Select(x => { var n = x.Clone(); n.Pitch -= 12; n.Fall = false; return n; }).ToList();
            Harmonize(c, sx, b.Tenor!, b.Tenor, b.Bari, null, 2);
            // drums kick the long accents
            if (b.Drums != null)
                foreach (var n in mel.Where(x => x.Dur >= 1 || x.Accent > 0.1))
                    if (rng.Chance(0.6)) { D(b.Drums, n.Start, Kick, 74, rng); if (n.Dur >= 1.5) D(b.Drums, n.Start, Crash, 80, rng, 2); }
        }

        // ------------------------------------------------------------------ ending
        private static void TagLicks(JCtx c, Seg s)
        {
            var lead = c.B.Lead;
            if (lead == null || c.K == JazzKind.BigBand) { if (c.K == JazzKind.BigBand) Punches(c, s.Start, s.Start + s.Beats, 0.8); return; }
            Solo(c, lead, s.Start, s.Start + s.Beats, 0.55, 0.6);
        }

        private static void Final(JCtx c, Seg s)
        {
            var b = c.B; var rng = c.Rng; var k = c.K;
            var ch = s.Chords[0];
            var t = s.Start; var d = s.Beats;
            var minor = JazzTheory.IsMinor(ch.Q);
            // the whole band on one rich chord
            if (b.Bass != null) { var n = b.Bass.Add(t, d, Pc.InRange(ch.Root, 28, 40, 33)); n.Vel = 92; }
            var v = Voicing(new JChord { Root = ch.Root, Q = minor ? "m6" : "6", Start = t, Dur = d }, null, 52, 74);
            if (b.Piano != null)
            {
                Hit(b.Piano, t, d, new[] { Pc.InRange(ch.Root, 36, 47, 40), Pc.InRange(ch.Root + 7, 43, 54, 47) }.Concat(v).Concat(new[] { Pc.InRange(ch.Root + 2, 74, 86, 79) }).ToArray(), 74, rng, true);
                b.Piano.Pedal = true;
            }
            foreach (var g in new[] { b.Guitar, b.Rhythm, b.Vibes }) if (g != null) Hit(g, t, d, v.Take(4).ToArray(), 66, rng, true);
            if (b.Drums != null)
            {
                if (b.Brushes) D(b.Drums, t, Swirl, 60, rng, d);
                else { D(b.Drums, t, Crash, 92, rng, d); D(b.Drums, t, Kick, 84, rng); }
                if (!b.Brushes && t > 1) { D(b.Drums, t - 1, Snare, 70, rng); D(b.Drums, t - 0.5, Snare, 82, rng); }
            }
            // horns hold colour tones: the lead on the ninth or the sixth, the others below
            var leadTone = minor ? 2 : rng.Pick(new[] { 2, 9, 4 });
            var horns = new[] { b.Lead, b.Lead2, b.Alto, b.Tenor, b.Bari, b.Trumpet, b.Trombone }.Where(x => x != null && x.Info.Kind == InstKind.Sustained).Distinct().ToList();
            var tonesFinal = new[] { leadTone, 7, 4 + (minor ? -1 : 0), 9, 0 };
            for (var i = 0; i < horns.Count; i++)
            {
                var h = horns[i]!;
                var p = Pc.InRange(ch.Root + tonesFinal[i % tonesFinal.Length], h.Info.SweetLo, h.Info.SweetHi, (h.Info.SweetLo + h.Info.SweetHi) / 2);
                var n = h.Add(t, d, p, 0.05); n.Scoop = i == 0 && rng.Chance(0.4);
                if (h == b.Trumpet || h == b.Trombone) { var n2 = h.Add(t, d, p - (h == b.Trumpet ? 4 : 5), 0.0); }
            }
            if (b.Lead != null && b.Lead.Info.Kind != InstKind.Sustained && b.Lead != b.Piano)
            {
                var p = Pc.InRange(ch.Root + leadTone, b.Lead.Info.SweetLo, b.Lead.Info.SweetHi, b.Lead.Info.SweetHi - 4);
                b.Lead.Add(t, d, p, 0.04);
            }
        }

        private static void BalladIntro(JCtx c, Part piano, double start, double end)
        {
            // rubato-feel piano: rolled chords and a little melody on top
            var rng = c.Rng;
            int[]? prev = null;
            foreach (var ch in c.All.Where(x => x.Start >= start - 1e-6 && x.Start < end - 1e-6))
            {
                var v = Voicing(ch, prev, 48, 70); prev = v;
                Hit(piano, ch.Start, ch.Dur * 0.97, new[] { Pc.InRange(ch.Root, 36, 47, 40) }.Concat(v).ToArray(), 50, rng, true);
            }
            var line = Tune(c, piano, start, end, 76);
            foreach (var n in line) piano.Notes.Add(n);
        }
    }
}
