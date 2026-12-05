using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public enum SecKind { Intro, ThemeA, ThemeB, Transition, Development, Retransition, Coda, Episode, Canon, ChoraleVerse }

    public sealed class Theme
    {
        public Key Key = new Key(0, false);
        public int Bars;
        public List<(ChordSpec spec, double dur)> Harm = new List<(ChordSpec, double)>();
        public List<MelNote> Mel = new List<MelNote>();
        public List<RhythmEv> Motif = new List<RhythmEv>();   // first bar rhythm (relative)
        public int?[] MotifIntervals = new int?[0];
    }

    public sealed class Section
    {
        public SecKind Kind;
        public int Bars;
        public Key Key = new Key(0, false);
        public int Int0, Int1;           // intensity at start / end (0..3)
        public int Variation;
        public Theme? Theme;
        public bool Solo;                // concerto: soloist leads
        public Inst? Color;              // woodwind colour for gentle melody statements
        public Tex Tex;
        public BassMode Bass;
        public double Start;             // beats
        public List<HarmonySlot> Slots = new List<HarmonySlot>();
        public Layers L = new Layers();
        public bool Light;               // reduced scoring (episodes / trio)
        public int Reps = 1;             // theme statements in this section
    }

    public sealed class PieceOptions
    {
        public double TempoScale = 1.0;   // 0.7 .. 1.4
        public int Energy;                // -1 calmer, 0 normal, +1 more intense
        public int Mode;                  // 0 any, 1 major only, 2 minor only
        public double LengthScale = 1.0;  // 0.6 short, 1 normal, 1.6 long
        public double Humanize = 1.0;     // 0 machine-exact .. 2 very loose
        public int KeyHint = -1;          // continuous play: the previous piece's tonic, so the next one starts in a related key
        public bool KeyHintMinor;
        public PieceOptions Clone() => (PieceOptions)MemberwiseClone();
    }

    public static class Composer
    {
        private static readonly int[] MajorKeysOrch = { 2, 7, 9, 0, 5, 10, 3, 4 };
        private static readonly int[] MinorKeysOrch = { 2, 7, 9, 4, 0, 11, 5 };
        private static readonly int[] MajorKeysPiano = { 1, 8, 3, 6, 0, 5, 10, 2, 7, 4 };
        private static readonly int[] MinorKeysPiano = { 1, 6, 8, 3, 0, 5, 7, 9, 4, 11 };
        private static readonly int[] KeysGuitar = { 4, 9, 2, 7, 11 };

        /// <summary>Chooses a key; in continuous play, one closely related to the previous piece's key so the join sounds like a modulation.</summary>
        public static int PickTonic(Rng rng, int[] keys, bool minor, PieceOptions opt)
        {
            if (opt.KeyHint < 0) return rng.Pick(keys);
            var h = opt.KeyHint;
            // tonics that are close to the previous key: same, dominant, subdominant, relative, a step either way
            var near = new List<(int t, double w)>();
            foreach (var t in keys)
            {
                var d = Pc.Mod12(t - h);
                double w = 0.05;
                if (d == 0) w = 0.6;
                else if (d == 7 || d == 5) w = 1.0;
                else if (minor != opt.KeyHintMinor && ((minor && d == 9) || (!minor && d == 3))) w = 1.2;
                else if (d == 2 || d == 10) w = 0.45;
                else if (d == 3 || d == 4 || d == 8 || d == 9) w = 0.3;
                near.Add((t, w));
            }
            return rng.Weighted(near);
        }

        public static Meter MakeMeter(string s)
        {
            switch (s)
            {
                case "3/4": return new Meter { BeatsPerBar = 3, UnitsPerBeat = 4 };
                case "2/4": return new Meter { BeatsPerBar = 2, UnitsPerBeat = 4 };
                case "6/8": return new Meter { BeatsPerBar = 2, UnitsPerBeat = 6 };
                default: return new Meter { BeatsPerBar = 4, UnitsPerBeat = 4 };
            }
        }

        public static Score Compose(StyleDef st, int seed, bool fullOrchestra, PieceOptions? opt = null)
        {
            opt ??= new PieceOptions();
            if (st.IsJazz) return JazzComposer.Compose(st, seed, fullOrchestra, opt);
            var rng = new Rng(seed);
            var meterName = rng.Pick(st.Meters);
            var m = MakeMeter(meterName);
            var tempo = Math.Round(rng.Range(st.TempoLo, st.TempoHi) * Math.Max(0.5, Math.Min(1.6, opt.TempoScale)));
            var minor = rng.Chance(st.MinorProb);
            if (opt.Mode == 1 && st.Harm.Flavor != HarmFlavor.Satie) minor = false;
            if (opt.Mode == 2 && st.Harm.Flavor != HarmFlavor.Satie) minor = true;
            var ens = fullOrchestra ? st.Orchestral : st.Chamber;
            var concerto = fullOrchestra && st.Feature.HasValue && st.Chamber != st.Orchestral;
            var featureActive = st.Feature.HasValue && (fullOrchestra || st.Chamber == st.Orchestral);
            int tonic;
            if (ens == Ens.SoloGuitar || st.Feature == Inst.Guitar) tonic = PickTonic(rng, KeysGuitar, minor, opt);
            else if (ens == Ens.SoloPiano) tonic = PickTonic(rng, minor ? MinorKeysPiano : MajorKeysPiano, minor, opt);
            else tonic = PickTonic(rng, minor ? MinorKeysOrch : MajorKeysOrch, minor, opt);
            var home = new Key(tonic, minor);

            var sc = new Score
            {
                StyleName = st.Name,
                Key = home,
                Tempo = tempo,
                BeatsPerBar = m.BeatsPerBar,
                Subdiv = m.Compound ? 3 : 2,
                Rubato = st.Rubato,
                Reverb = st.Reverb,
                ReverbWet = st.Wet,
                Lilt = st.Lilt,
                Humanize = Math.Max(0, Math.Min(2, opt.Humanize)),
                Grace = st.Grace,
            };
            var meterKey = meterName;
            var ctx = new Ctx { Opt = opt, St = st, M = m, Rng = rng, Sc = sc, MeterKey = meterKey, Tempo = tempo, Ens = ens, Concerto = concerto, FeatureActive = featureActive, Home = home };

            List<Section> plan;
            switch (st.Form)
            {
                case Form.Canon: plan = PlanCanon(ctx); break;
                case Form.Chorale: plan = PlanChorale(ctx); break;
                case Form.Binary: plan = PlanRitornello(ctx); break;
                case Form.MinuetTrio: plan = PlanMinuet(ctx); break;
                default: plan = PlanTernary(ctx); break;
            }

            // energy control: shift every section's intensity
            if (opt.Energy != 0)
                foreach (var sec in plan)
                {
                    sec.Int0 = Math.Max(0, Math.Min(3, sec.Int0 + opt.Energy)); sec.Int1 = Math.Max(0, Math.Min(3, sec.Int1 + opt.Energy));
                }
            // study: one even level throughout, no climaxes or sudden changes
            if (st.Steady)
                foreach (var sec in plan) { sec.Int0 = 1; sec.Int1 = 1; }
            // high-energy styles: everything one notch louder, never a quiet ending
            if (st.HighEnergy)
                foreach (var sec in plan)
                {
                    sec.Int0 = Math.Min(3, sec.Int0 + 1); sec.Int1 = Math.Min(3, sec.Int1 + 1);
                    if (sec.Kind == SecKind.Coda) sec.Int1 = 3;
                }
            // Build every section
            double t = 0;
            foreach (var sec in plan)
            {
                sec.Start = t;
                BuildSection(ctx, sec);
                t += sec.Bars * m.BarLen;
            }
            sc.TotalBeats = t;

            // Arrange for the chosen ensemble
            foreach (var sec in plan) Arranger.Arrange(ctx, sec);
            Arranger.FinalChord(ctx, plan[plan.Count - 1]);

            BuildDynamics(ctx, plan);
            BuildTempo(ctx, plan);

            var colourName = ens.ToString();
            var form = concerto ? (st.Feature == Inst.Piano ? "Piano and Orchestra" : InstInfo.All[st.Feature!.Value].Name + " and Orchestra") : EnsName(ens);
            sc.Title = $"{st.Name} in {home.Name}  -  {form}, {tempo:0} bpm";
            return sc;
        }

        private static string EnsName(Ens e)
        {
            switch (e)
            {
                case Ens.SoloPiano: return "Solo Piano";
                case Ens.SoloHarpsichord: return "Harpsichord";
                case Ens.SoloOrgan: return "Pipe Organ";
                case Ens.SoloGuitar: return "Classical Guitar";
                case Ens.StringQuartet: return "String Quartet";
                case Ens.ViolinPiano: return "Violin and Piano";
                case Ens.CelloPiano: return "Cello and Piano";
                case Ens.StringOrchestra: return "String Orchestra";
                case Ens.ChamberOrchestra: return "Chamber Orchestra";
                case Ens.BaroqueOrchestra: return "Baroque Orchestra";
                case Ens.ChoirOrchestra: return "Choir and Orchestra";
                case Ens.HarpEnsemble: return "Harp, Winds and Strings";
                default: return "Full Orchestra";
            }
        }

        internal sealed class Ctx
        {
            public StyleDef St = null!;
            public PieceOptions Opt = new PieceOptions();
            public Meter M = null!;
            public Rng Rng = null!;
            public Score Sc = null!;
            public string MeterKey = "4/4";
            public double Tempo;
            public Ens Ens;
            public bool Concerto, FeatureActive;
            public Key Home = null!;
            public Theme? A, B;
            public int MelCenter => St.MelodyCenter;
        }

        // ---------------------------------------------------------------- themes

        private static Theme MakeTheme(Ctx c, Key k, string feel, Cadence end, int bars = 8)
        {
            var st = c.St; var m = c.M; var rng = c.Rng;
            var bpb = m.BeatsPerBar;
            var cpb = st.ChordsPerBar;
            var half = bars / 2;
            var ante = HarmonyGen.Phrase(k, half, bpb, cpb, Cadence.Half, st.Harm, rng);
            var cons = new List<(ChordSpec spec, double dur)>();
            double acc = 0;
            foreach (var x in ante)
            {
                if (acc >= (half / 2) * bpb - 1e-6) break;
                cons.Add(x); acc += x.dur;
            }
            var restBars = half - (int)Math.Round(acc / bpb);
            if (restBars < 1) restBars = 1;
            cons.AddRange(HarmonyGen.Phrase(k, restBars, bpb, cpb, end, st.Harm, rng, ChordSpec.D(k.Minor ? 3 : 1)));
            var specs = ante.Concat(cons).ToList();
            var slots = HarmonyGen.Realize(specs, k, 0, st.Harm, rng, true);
            // keep the chosen inversions
            var fixedSpecs = slots.Select(s => (s.Spec, s.Dur)).ToList();
            var scratch = new Score { BeatsPerBar = bpb, Harmony = slots };

            var mk = c.MeterKey;
            var motif = RhythmLib.Pick(mk, feel, rng);
            var denser = feel == "calm" ? "moderate" : (feel == "moderate" ? "lively" : feel);
            var motifB = RhythmLib.Pick(mk, rng.Chance(0.5) ? feel : denser, rng);
            var cad1 = RhythmLib.Pick(mk, "cad", rng);
            var cad2 = RhythmLib.Pick(mk, "end", rng);
            var barLen = m.BarLen;
            var u = m.UnitsPerBeat;
            var center = c.MelCenter;
            var p = new MelodyParams
            {
                Lo = center - 10, Hi = center + 9, StepPref = st.StepPref, LeapPref = st.LeapPref,
                Temperature = 0.65, AllowAppoggiatura = st.Harm.Flavor == HarmFlavor.Romantic,
            };
            // bar 1 alone
            var bar1 = RhythmLib.Parse(motif, 0, u);
            p.StartTarget = center - 3; p.PeakTarget = center + 1; p.EndTarget = center; p.PeakPos = 0.7; p.Cadence = Cadence.None;
            var mel1 = MelodyGen.Generate(bar1, scratch, m, p, rng, null);
            var ints = MelodyGen.IntervalsOf(mel1);
            // bars 2..half (phrase 1)
            var r2 = new List<RhythmEv>();
            r2.AddRange(RhythmLib.Parse(motif, barLen, u));
            for (var b = 2; b < half - 1; b++) r2.AddRange(RhythmLib.Parse(b == 2 ? motifB : RhythmLib.Pick(mk, feel, rng), b * barLen, u));
            r2.AddRange(RhythmLib.Parse(cad1, (half - 1) * barLen, u));
            var mot = new int?[r2.Count];
            for (var i = 0; i < ints.Length && i < mot.Length; i++) mot[i] = i == 0 ? (int?)null : ints[i];
            p.MotifIntervals = mot;
            p.StartTarget = center - 1; p.PeakTarget = center + 4; p.EndTarget = center - 1; p.PeakPos = 0.5; p.Cadence = Cadence.Half;
            var lastPitch = mel1.Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(center).Last();
            var mel2 = MelodyGen.Generate(r2, scratch, m, p, rng, lastPitch);
            var phrase1 = mel1.Concat(mel2).ToList();
            // phrase 2: first half of phrase 1 repeated, then a new continuation to the cadence
            var copyLen = (half / 2) * barLen;
            var phrase2 = new List<MelNote>();
            foreach (var n in phrase1.Where(n => n.Start < copyLen - 1e-6))
            {
                var cn = n.Clone(); cn.Start += half * barLen; phrase2.Add(cn);
            }
            var r3 = new List<RhythmEv>();
            for (var b = half + half / 2; b < bars - 1; b++) r3.AddRange(RhythmLib.Parse(b == half + half / 2 ? motifB : RhythmLib.Pick(mk, denser, rng), b * barLen, u));
            r3.AddRange(RhythmLib.Parse(cad2, (bars - 1) * barLen, u));
            p.MotifIntervals = null;
            p.StartTarget = center + 1; p.PeakTarget = center + 7; p.EndTarget = center - 3; p.PeakPos = 0.35; p.Cadence = end;
            var lp = phrase2.Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(center).Last();
            var mel3 = MelodyGen.Generate(r3, scratch, m, p, rng, lp);
            phrase2.AddRange(mel3);
            var mel = phrase1.Concat(phrase2).ToList();
            if (st.Ornaments) AddTrills(mel, barLen);
            return new Theme { Key = k, Bars = bars, Harm = fixedSpecs, Mel = mel, Motif = bar1, MotifIntervals = ints };
        }

        private static void AddTrills(List<MelNote> mel, double barLen)
        {
            // trill on the long penultimate note of each cadence
            var sounding = mel.Where(n => !n.Rest).ToList();
            for (var i = 1; i < sounding.Count; i++)
            {
                var n = sounding[i];
                var next = i + 1 < sounding.Count ? sounding[i + 1] : null;
                var isCadNote = next != null && Math.Abs((next.Start % barLen)) < 1e-6 && n.Dur >= 1 - 1e-6 && (next.Start % (barLen * 4)) < 1e-6;
                if (isCadNote && next != null && Math.Abs(next.Pitch - n.Pitch) <= 2) n.Trill = true;
            }
        }

        // Transposes a theme into another key (same mode) and returns its melody shifted by `start`.
        private static List<MelNote> PlaceMelody(Theme th, Key k, double start, int center)
        {
            var delta = Pc.Mod12(k.Tonic - th.Key.Tonic);
            if (delta > 6) delta -= 12;
            var res = new List<MelNote>();
            foreach (var n in th.Mel)
            {
                var cn = n.Clone();
                cn.Start += start;
                cn.Pitch += delta;
                res.Add(cn);
            }
            // keep the line near the expected centre
            var avg = res.Where(n => !n.Rest).Select(n => (double)n.Pitch).DefaultIfEmpty(center).Average();
            var shift = (int)Math.Round((center - avg) / 12.0) * 12;
            if (shift != 0) foreach (var n in res) n.Pitch += shift;
            return res;
        }

        private static List<MelNote> Ornament(List<MelNote> mel, Key k, Rng rng, double amount)
        {
            // diminution: fill some thirds with passing notes, split some long notes
            var res = new List<MelNote>();
            var s = mel;
            for (var i = 0; i < s.Count; i++)
            {
                var n = s[i];
                var next = i + 1 < s.Count ? s[i + 1] : null;
                if (!n.Rest && next != null && !next.Rest && n.Dur >= 1 - 1e-6 && n.Dur <= 2 + 1e-6 && rng.Chance(amount))
                {
                    var iv = next.Pitch - n.Pitch;
                    if (Math.Abs(iv) == 3 || Math.Abs(iv) == 4)
                    {
                        var dir = Math.Sign(iv);
                        var mid = n.Pitch + dir * 2;
                        if (!k.IsScaleTone(mid)) mid = n.Pitch + dir * 1;
                        if (k.IsScaleTone(mid))
                        {
                            res.Add(new MelNote { Start = n.Start, Dur = n.Dur / 2, Pitch = n.Pitch });
                            res.Add(new MelNote { Start = n.Start + n.Dur / 2, Dur = n.Dur / 2, Pitch = mid });
                            continue;
                        }
                    }
                }
                res.Add(n.Clone());
            }
            return res;
        }

        // ---------------------------------------------------------------- planning

        private static Section S(SecKind kind, int bars, Key k, int i0, int i1, Theme? th = null) =>
            new Section { Kind = kind, Bars = bars, Key = k, Int0 = i0, Int1 = i1, Theme = th };

        private static List<Section> PlanTernary(Ctx c)
        {
            var st = c.St; var rng = c.Rng; var home = c.Home;
            Key kB;
            if (st.Harm.Flavor == HarmFlavor.Impressionist || st.Harm.Flavor == HarmFlavor.Satie) kB = new Key(home.Tonic + (rng.Chance(0.5) ? 5 : 7), home.Minor);
            else if (home.Minor) kB = rng.Chance(0.75) ? home.Relative() : new Key(home.Tonic + 5, true);
            else kB = rng.Chance(0.6) ? home.Dominant() : (rng.Chance(0.5) ? home.Subdominant() : home.Relative());
            c.A = MakeTheme(c, home, st.FeelA, Cadence.Authentic);
            c.B = MakeTheme(c, kB, st.FeelB, Cadence.Authentic);
            var g = st.Gentle;
            int top = g ? 2 : 3;
            var secs = new List<Section>();
            secs.Add(S(SecKind.Intro, st.TuttiIntro ? 4 : 2, home, st.TuttiIntro ? 3 : 0, st.TuttiIntro ? 2 : 1));
            secs.Add(S(SecKind.ThemeA, 8, home, 1, 1, c.A));
            var a2 = S(SecKind.ThemeA, 8, home, g ? 1 : 2, g ? 2 : 2, c.A); a2.Variation = 1;
            secs.Add(a2);
            if (!kB.SameAs(home)) secs.Add(S(SecKind.Transition, 4, kB, g ? 1 : 2, 1));
            secs.Add(S(SecKind.ThemeB, 8, kB, 1, g ? 1 : 2, c.B));
            var b2 = S(SecKind.ThemeB, 8, kB, g ? 1 : 2, 2, c.B); b2.Variation = 1;
            secs.Add(b2);
            var dev = S(SecKind.Development, 8, rng.Chance(0.5) ? home.Relative() : home, 2, top);
            secs.Add(dev);
            secs.Add(S(SecKind.Retransition, 2, home, top, top));
            var a3 = S(SecKind.ThemeA, 8, home, top, top, c.A); a3.Variation = 2;
            secs.Add(a3);
            secs.Add(S(SecKind.Coda, 6, home, top, g ? 0 : top));
            Fit(c, secs, new[] { b2, dev, a2 });
            AssignColours(c, secs);
            return secs;
        }

        // Removes optional sections (in order) until the piece fits its target length, or repeats a theme if too short.
        private static void Fit(Ctx c, List<Section> secs, Section[] optional)
        {
            double BarSec() => c.M.BeatsPerBar * 60.0 / c.Tempo * (c.M.Compound ? 1 : 1);
            double Total() => secs.Sum(s => s.Bars) * BarSec();
            var target = c.St.TargetSeconds * c.Opt.LengthScale * c.Rng.Range(0.85, 1.15);
            foreach (var o in optional)
            {
                if (Total() <= target * 1.1) break;
                if (o.Kind == SecKind.Development)
                {
                    // the retransition stays but the development may shrink first
                    if (o.Bars > 4) { o.Bars = 4; continue; }
                }
                secs.Remove(o);
            }
            if (Total() > target * 1.25)
            {
                foreach (var s in secs.Where(s => s.Kind == SecKind.Coda)) s.Bars = 4;
            }
            // too short (fast tempos): state themes twice, then lengthen development and coda
            var themed = secs.Where(s => (s.Kind == SecKind.ThemeA || s.Kind == SecKind.ThemeB) && s.Theme != null).ToList();
            foreach (var s in themed)
            {
                if (Total() >= target * 0.85) break;
                s.Reps = 2; s.Bars = s.Theme!.Bars * 2;
            }
            foreach (var s in secs.Where(x => x.Kind == SecKind.Development || x.Kind == SecKind.Episode))
            {
                if (Total() >= target * 0.85) break;
                s.Bars *= 2;
            }
        }

        private static void AssignColours(Ctx c, List<Section> secs)
        {
            var colours = c.St.Colors;
            var k = c.Rng.Int(0, colours.Length);
            foreach (var s in secs)
            {
                s.Color = colours[k++ % colours.Length];
                var useB = s.Kind == SecKind.ThemeB;
                s.Tex = useB ? c.St.TexB : c.St.TexA;
                s.Bass = useB ? c.St.BassB : c.St.BassA;
                if (s.Kind == SecKind.Coda || s.Kind == SecKind.Retransition) { s.Tex = c.St.TexA == Tex.Arpeggio || c.St.TexA == Tex.HarpSweep ? c.St.TexA : Tex.Block; s.Bass = BassMode.Sustain; }
                if (s.Kind == SecKind.Retransition && !c.St.Gentle) { s.Tex = Tex.Pulse8; s.Bass = BassMode.Pulse8; }
                if (c.Concerto) s.Solo = s.Kind == SecKind.ThemeA && s.Variation < 2 || s.Kind == SecKind.ThemeB || s.Kind == SecKind.Development;
            }
        }

        private static List<Section> PlanRitornello(Ctx c)
        {
            var st = c.St; var home = c.Home; var rng = c.Rng;
            c.A = MakeTheme(c, home, st.FeelA, Cadence.Authentic);
            var kDom = home.Minor ? home.Relative() : home.Dominant();
            var kRel = home.Minor ? new Key(home.Tonic + 7, true) : home.Relative();
            c.B = MakeTheme(c, kDom, st.FeelA, Cadence.Authentic);
            var secs = new List<Section>
            {
                S(SecKind.ThemeA, 8, home, 2, 2, c.A),
                S(SecKind.Episode, 4, home, 1, 1),
                S(SecKind.ThemeA, 8, kDom, 2, 2, c.A),
                S(SecKind.Episode, 4, kDom, 1, 1),
                S(SecKind.ThemeA, 8, kRel, 1, 2, c.A),
                S(SecKind.Development, 4, kRel, 1, 2),
                S(SecKind.Retransition, 2, home, 2, 2),
                S(SecKind.ThemeA, 8, home, 3, 3, c.A),
                S(SecKind.Coda, 3, home, 3, 3),
            };
            secs[secs.Count - 2].Variation = 1;
            foreach (var s in secs.Where(s => s.Kind == SecKind.Episode)) s.Light = true;
            // trim for length
            Fit(c, secs, new[] { secs[3], secs[4], secs[5] });
            foreach (var s in secs)
            {
                s.Tex = st.TexA; s.Bass = st.BassA; s.Color = rng.Pick(st.Colors);
                if (c.Concerto) s.Solo = s.Kind == SecKind.Episode || s.Kind == SecKind.Development || (s.Kind == SecKind.ThemeA && s.Int0 <= 1);
            }
            return secs;
        }

        private static List<Section> PlanMinuet(Ctx c)
        {
            var st = c.St; var home = c.Home; var rng = c.Rng;
            c.A = MakeTheme(c, home, st.FeelA, Cadence.Authentic);
            var kTrio = home.Minor ? home.Parallel() : (rng.Chance(0.6) ? home.Subdominant() : home.Dominant());
            c.B = MakeTheme(c, kTrio, st.FeelB, Cadence.Authentic);
            var a1 = S(SecKind.ThemeA, 8, home, 2, 2, c.A);
            var a2 = S(SecKind.ThemeA, 8, home, 1, 2, c.A); a2.Variation = 1;
            var dev = S(SecKind.Development, 4, home, 1, 2);
            var ret = S(SecKind.Retransition, 2, home, 2, 2);
            var a3 = S(SecKind.ThemeA, 8, home, 2, 2, c.A);
            var t1 = S(SecKind.ThemeB, 8, kTrio, 1, 1, c.B); t1.Light = true;
            var t2 = S(SecKind.ThemeB, 8, kTrio, 1, 1, c.B); t2.Light = true; t2.Variation = 1;
            var tr = S(SecKind.Transition, 2, home, 1, 2);
            var a4 = S(SecKind.ThemeA, 8, home, 2, 3, c.A);
            var coda = S(SecKind.Coda, 4, home, 3, 2);
            var secs = new List<Section> { a1, a2, dev, ret, a3, t1, t2, tr, a4, coda };
            Fit(c, secs, new[] { a2, t2, dev, ret });
            foreach (var s in secs)
            {
                var trio = s.Kind == SecKind.ThemeB;
                s.Tex = trio ? st.TexB : st.TexA; s.Bass = trio ? st.BassB : st.BassA; s.Color = rng.Pick(st.Colors);
            }
            return secs;
        }

        private static List<Section> PlanChorale(Ctx c)
        {
            var st = c.St; var home = c.Home; var rng = c.Rng;
            // a 16-bar chorale tune made of four 4-bar phrases
            var th = MakeChoraleTheme(c, home);
            c.A = th;
            var secs = new List<Section>
            {
                S(SecKind.Intro, 2, home, 0, 1),
                S(SecKind.ChoraleVerse, th.Bars, home, 1, 1, th),
                S(SecKind.Episode, 4, home, 1, 2),
                S(SecKind.ChoraleVerse, th.Bars, home, 2, 3, th),
                S(SecKind.Coda, 4, home, 2, 1),
            };
            secs[3].Variation = 1;
            secs[2].Light = true;
            Fit(c, secs, new[] { secs[2] });
            foreach (var s in secs) { s.Tex = st.TexA; s.Bass = st.BassA; s.Color = rng.Pick(st.Colors); if (c.Concerto) s.Solo = s.Variation == 0; }
            return secs;
        }

        private static Theme MakeChoraleTheme(Ctx c, Key k)
        {
            var st = c.St; var m = c.M; var rng = c.Rng;
            var bpb = m.BeatsPerBar;
            var cads = new[] { Cadence.Half, Cadence.Authentic, Cadence.Half, Cadence.Authentic };
            if (rng.Chance(0.4)) cads[2] = Cadence.Deceptive;
            var specs = new List<(ChordSpec, double)>();
            foreach (var cd in cads) specs.AddRange(HarmonyGen.Phrase(k, 4, bpb, st.ChordsPerBar, cd, st.Harm, rng));
            var slots = HarmonyGen.Realize(specs, k, 0, st.Harm, rng, true);
            var scratch = new Score { BeatsPerBar = bpb, Harmony = slots };
            var center = c.MelCenter;
            var mel = new List<MelNote>();
            int? prev = null;
            for (var ph = 0; ph < 4; ph++)
            {
                var r = new List<RhythmEv>();
                for (var b = 0; b < 4; b++)
                {
                    var bar = ph * 4 + b;
                    var pat = b == 3 ? (bpb == 4 ? "8 8" : "12") : rng.Pick(bpb == 4 ? new[] { "4 4 4 4", "8 4 4", "4 4 8", "8 8", "4 4 4 4" } : new[] { "4 4 4", "8 4" });
                    r.AddRange(RhythmLib.Parse(pat, bar * m.BarLen, m.UnitsPerBeat));
                }
                var p = new MelodyParams
                {
                    Lo = center - 8, Hi = center + 7, StepPref = 1.8, Temperature = 0.5,
                    StartTarget = center - 2 + ph, PeakTarget = center + 3, EndTarget = cads[ph] == Cadence.Authentic ? center - 3 : center, PeakPos = 0.5, Cadence = cads[ph],
                };
                var part = MelodyGen.Generate(r, scratch, m, p, rng, prev);
                prev = part.Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(center).Last();
                mel.AddRange(part);
            }
            return new Theme { Key = k, Bars = 16, Harm = slots.Select(s => (s.Spec, s.Dur)).ToList(), Mel = mel };
        }

        private static List<Section> PlanCanon(Ctx c)
        {
            var st = c.St; var home = c.Home; var rng = c.Rng;
            var barSec = c.M.BeatsPerBar * 60.0 / c.Tempo;
            var cycles = (int)Math.Round(st.TargetSeconds * c.Opt.LengthScale * rng.Range(0.85, 1.1) / (4 * barSec));
            cycles = Math.Max(5, Math.Min(24, cycles));
            var secs = new List<Section>();
            for (var i = 0; i < cycles; i++)
            {
                var intensity = i < 2 ? 0 : (i < 5 ? 1 : (i < cycles - 3 ? 2 : (i == cycles - 1 ? 1 : 2)));
                var s = S(SecKind.Canon, 4, home, intensity, intensity);
                s.Variation = i;
                s.Tex = Tex.Block; s.Bass = BassMode.Sustain;
                secs.Add(s);
            }
            secs.Add(new Section { Kind = SecKind.Coda, Bars = 2, Key = home, Int0 = 1, Int1 = 0, Tex = Tex.Block, Bass = BassMode.Sustain });
            return secs;
        }

        // ---------------------------------------------------------------- building sections

        private static void BuildSection(Ctx c, Section s)
        {
            var st = c.St; var m = c.M; var rng = c.Rng; var sc = c.Sc;
            var bpb = m.BeatsPerBar;
            var k = s.Key;
            List<(ChordSpec spec, double dur)> specs;
            var chooseInv = true;
            switch (s.Kind)
            {
                case SecKind.ThemeA:
                case SecKind.ThemeB:
                case SecKind.ChoraleVerse:
                    {
                        var th = s.Theme!;
                        specs = new List<(ChordSpec, double)>();
                        for (var r = 0; r < s.Reps; r++) specs.AddRange(th.Harm);
                        chooseInv = false;
                        if (!th.Key.SameAs(k) && th.Key.Minor != k.Minor)
                        {
                            // regenerate harmony in the new mode with the same phrase plan
                            specs = HarmonyGen.Phrase(k, s.Bars / 2, bpb, st.ChordsPerBar, Cadence.Half, st.Harm, rng)
                                .Concat(HarmonyGen.Phrase(k, s.Bars / 2, bpb, st.ChordsPerBar, Cadence.Authentic, st.Harm, rng)).ToList();
                            chooseInv = true;
                        }
                        break;
                    }
                case SecKind.Intro:
                    if (s.Bars >= 4) specs = new List<(ChordSpec, double)> { (ChordSpec.D(0), bpb), (ChordSpec.V(false), bpb), (ChordSpec.D(0), bpb), (ChordSpec.V(true), bpb) };
                    else specs = new List<(ChordSpec, double)> { (ChordSpec.D(0), bpb), (rng.Chance(0.5) ? ChordSpec.V(true) : ChordSpec.D(0), bpb) };
                    if (st.Harm.Flavor == HarmFlavor.Impressionist || st.Harm.Flavor == HarmFlavor.Satie)
                        specs = HarmonyGen.Phrase(k, s.Bars, bpb, 1, Cadence.None, st.Harm, rng);
                    break;
                case SecKind.Transition:
                    specs = HarmonyGen.Phrase(k, s.Bars, bpb, st.ChordsPerBar, Cadence.Half, st.Harm, rng, ChordSpec.D(k.Minor ? 5 : 1));
                    break;
                case SecKind.Episode:
                case SecKind.Development:
                    if (st.Harm.Flavor == HarmFlavor.Impressionist || st.Harm.Flavor == HarmFlavor.Satie)
                        specs = HarmonyGen.Phrase(k, s.Bars, bpb, 1, Cadence.Half, st.Harm, rng);
                    else
                        specs = HarmonyGen.FifthsSequence(k, s.Bars, bpb, Math.Max(1, Math.Min(2, st.ChordsPerBar)), st.Harm.Sevenths > 0.3, rng);
                    break;
                case SecKind.Retransition:
                    {
                        var hk = c.Home;
                        k = hk; s.Key = hk;
                        specs = new List<(ChordSpec, double)>();
                        for (var b = 0; b < s.Bars; b++) specs.Add((b == s.Bars - 1 ? ChordSpec.V(true) : (st.Harm.Flavor == HarmFlavor.Satie || st.Harm.Flavor == HarmFlavor.Impressionist ? ChordSpec.V(false) : ChordSpec.K(ChordKind.Cad64)), bpb));
                        if (st.Harm.Flavor == HarmFlavor.Impressionist || st.Harm.Flavor == HarmFlavor.Satie)
                            specs = HarmonyGen.Phrase(k, s.Bars, bpb, 1, Cadence.Half, st.Harm, rng);
                        break;
                    }
                case SecKind.Canon:
                    specs = HarmonyGen.Ground(k, bpb, c.Sc.Harmony.Count == 0 ? rng.Int(0, 3) : 0);
                    if (c.Sc.Harmony.Count > 0)
                    {
                        // keep the very same ground every cycle
                        var first = c.Sc.Harmony.Take(8).ToList();
                        specs = first.Select(h => (h.Spec, h.Dur)).ToList();
                    }
                    chooseInv = false;
                    break;
                case SecKind.Coda:
                default:
                    {
                        specs = new List<(ChordSpec, double)>();
                        if (st.Form == Form.Canon)
                        {
                            specs.Add((ChordSpec.V(true), bpb)); specs.Add((ChordSpec.D(0), bpb));
                        }
                        else if (st.Harm.Flavor == HarmFlavor.Impressionist || st.Harm.Flavor == HarmFlavor.Satie)
                        {
                            specs = HarmonyGen.Phrase(k, s.Bars, bpb, 1, Cadence.Authentic, st.Harm, rng);
                        }
                        else
                        {
                            var tail = HarmonyGen.Phrase(k, Math.Max(2, s.Bars - 2), bpb, 1, Cadence.Authentic, st.Harm, rng, ChordSpec.D(k.Minor ? 3 : 3));
                            specs.AddRange(tail);
                            if (s.Bars - 2 >= 1) { specs.Add((ChordSpec.D(3), bpb)); }
                            specs.Add((ChordSpec.D(0), bpb * Math.Max(1, s.Bars - specs.Sum(x => x.dur) / bpb)));
                        }
                        break;
                    }
            }
            // normalise the total duration to the section length
            var total = specs.Sum(x => x.dur);
            var want = s.Bars * m.BarLen;
            if (Math.Abs(total - want) > 1e-6)
            {
                if (total > want)
                {
                    while (specs.Count > 1 && specs.Sum(x => x.dur) - specs[0].dur >= want - 1e-6) specs.RemoveAt(0);
                    var diff = specs.Sum(x => x.dur) - want;
                    if (diff > 1e-6) specs[0] = (specs[0].spec, specs[0].dur - diff);
                }
                else
                {
                    var last = specs[specs.Count - 1];
                    specs[specs.Count - 1] = (last.spec, last.dur + (want - total));
                }
            }
            s.Slots = HarmonyGen.Realize(specs, k, s.Start, st.Harm, rng, s.Kind != SecKind.Intro);
            if (!chooseInv)
            {
                // Realize may revoice: rebuild exactly from the fixed specs
                s.Slots.Clear();
                var t = s.Start;
                foreach (var (spec, dur) in specs)
                {
                    s.Slots.Add(new HarmonySlot { Start = t, Dur = dur, Chord = Chord.Realize(spec, k), Spec = spec, Key = k });
                    t += dur;
                }
                if (s.Slots.Count > 0) s.Slots[s.Slots.Count - 1].CadenceEnd = true;
            }
            sc.Harmony.AddRange(s.Slots);
            BuildLayers(c, s);
        }

        private static void BuildLayers(Ctx c, Section s)
        {
            var st = c.St; var m = c.M; var rng = c.Rng; var sc = c.Sc;
            var L = s.L;
            var center = c.MelCenter;
            var u = m.UnitsPerBeat;
            // ---- melody
            switch (s.Kind)
            {
                case SecKind.ThemeA:
                case SecKind.ThemeB:
                case SecKind.ChoraleVerse:
                    {
                        var th = s.Theme!;
                        List<MelNote> mel;
                        if (th.Key.Minor == s.Key.Minor)
                        {
                            mel = new List<MelNote>();
                            for (var r = 0; r < s.Reps; r++)
                            {
                                var one = PlaceMelody(th, s.Key, s.Start + r * th.Bars * m.BarLen, center);
                                if (r == 1 && s.Variation == 0) one = Ornament(one, s.Key, rng, 0.35);
                                mel.AddRange(one);
                            }
                        }
                        else
                        {
                            // re-fit the melody's rhythm and contour to the new mode
                            var r = new List<RhythmEv>();
                            for (var rp = 0; rp < s.Reps; rp++) r.AddRange(th.Mel.Select(n => new RhythmEv(n.Start + s.Start + rp * th.Bars * m.BarLen, n.Dur, n.Rest)));
                            var p = new MelodyParams { Lo = center - 10, Hi = center + 9, MotifIntervals = MelodyGen.IntervalsOf(th.Mel), MotifWeight = 2.2, Cadence = Cadence.Authentic, StartTarget = center - 2, PeakTarget = center + 5, EndTarget = center - 3 };
                            mel = MelodyGen.Generate(r, sc, m, p, rng, null);
                        }
                        if (s.Variation >= 1 && s.Kind != SecKind.ChoraleVerse) mel = Ornament(mel, s.Key, rng, st.Harm.Flavor == HarmFlavor.Baroque ? 0.5 : 0.3);
                        L.Mel = mel;
                        break;
                    }
                case SecKind.Development:
                case SecKind.Episode:
                    {
                        var th = c.A ?? c.B;
                        if (th == null) break;
                        var r = new List<RhythmEv>();
                        var mot = new List<int?>();
                        for (var b = 0; b < s.Bars; b++)
                        {
                            var bar = th.Motif.Select(x => new RhythmEv(x.Start + s.Start + b * m.BarLen, x.Dur, x.Rest)).ToList();
                            if (b == s.Bars - 1) bar = RhythmLib.Parse(RhythmLib.Pick(c.MeterKey, "cad", rng), s.Start + b * m.BarLen, u);
                            r.AddRange(bar);
                            for (var i = 0; i < bar.Count; i++) mot.Add(i == 0 ? (int?)null : (i < th.MotifIntervals.Length ? th.MotifIntervals[i] : null));
                        }
                        var p = new MelodyParams
                        {
                            Lo = center - 10, Hi = center + 9, MotifIntervals = mot.ToArray(), MotifWeight = 2.0, StepPref = st.StepPref,
                            StartTarget = center - 2, PeakTarget = center + (s.Kind == SecKind.Development ? 6 : 2), EndTarget = center, PeakPos = 0.8, Cadence = Cadence.Half,
                        };
                        L.Mel = MelodyGen.Generate(r, sc, m, p, rng, null);
                        break;
                    }
                case SecKind.Transition:
                    {
                        var r = new List<RhythmEv>();
                        for (var b = 0; b < s.Bars; b++)
                            r.AddRange(RhythmLib.Parse(b == s.Bars - 1 ? RhythmLib.Pick(c.MeterKey, "cad", rng) : RhythmLib.Pick(c.MeterKey, st.FeelA == "calm" ? "moderate" : st.FeelA, rng), s.Start + b * m.BarLen, u));
                        var p = new MelodyParams { Lo = center - 10, Hi = center + 8, StartTarget = center, PeakTarget = center + 4, EndTarget = center - 2, Cadence = Cadence.Half, StepPref = st.StepPref };
                        L.Mel = MelodyGen.Generate(r, sc, m, p, rng, null);
                        break;
                    }
                case SecKind.Coda:
                    {
                        if (st.Form == Form.Canon) break;
                        var r = new List<RhythmEv>();
                        var melBars = Math.Max(1, s.Bars - 1);
                        for (var b = 0; b < melBars; b++)
                            r.AddRange(RhythmLib.Parse(b == melBars - 1 ? RhythmLib.Pick(c.MeterKey, "end", rng) : RhythmLib.Pick(c.MeterKey, "calm", rng), s.Start + b * m.BarLen, u));
                        var p = new MelodyParams { Lo = center - 10, Hi = center + 7, StartTarget = center + 2, PeakTarget = center + 4, EndTarget = center - 3, PeakPos = 0.3, Cadence = Cadence.Authentic, StepPref = 1.4 };
                        var mel = MelodyGen.Generate(r, sc, m, p, rng, null);
                        // the melody lands on the tonic and holds through the final bar
                        var lastN = mel.LastOrDefault(n => !n.Rest);
                        if (lastN != null) { lastN.Dur = s.Start + s.Bars * m.BarLen - lastN.Start; mel.RemoveAll(n => n.Start > lastN.Start); }
                        L.Mel = mel;
                        break;
                    }
                case SecKind.Canon:
                    BuildCanon(c, s);
                    break;
            }

            // ---- countermelody (tenor register) in fuller statements
            var wantCtr = (s.Kind == SecKind.ThemeA || s.Kind == SecKind.ThemeB || s.Kind == SecKind.Development) && s.Int0 >= 2 && L.Mel.Count > 0
                          && st.Form != Form.Chorale && c.Ens != Ens.SoloHarpsichord && c.Ens != Ens.SoloGuitar;
            if (wantCtr || (c.Ens == Ens.SoloHarpsichord && false))
            {
                var r = new List<RhythmEv>();
                for (var b = 0; b < s.Bars; b++)
                {
                    var pat = m.Compound ? rng.Pick(new[] { "6 6", "12", "4 2 6" }) : (m.BeatsPerBar == 3 ? rng.Pick(new[] { "8 4", "12", "4 4 4" }) : m.BeatsPerBar == 2 ? rng.Pick(new[] { "4 4", "8" }) : rng.Pick(new[] { "8 8", "4 4 8", "12 4", "8 4 4" }));
                    r.AddRange(RhythmLib.Parse(pat, s.Start + b * m.BarLen, u));
                }
                var p = new MelodyParams { Lo = 50, Hi = 67, StartTarget = 58, PeakTarget = 63, EndTarget = 57, Against = L.Mel, StepPref = 1.3, Temperature = 0.5 };
                L.Ctr = MelodyGen.Generate(r, sc, m, p, rng, null);
            }

            // ---- bass, pads, figuration
            {
                TextureGen.BassLine(s.Slots, m, s.Bass, rng, L);
                var padVoices = st.Form == Form.Chorale || s.Tex == Tex.Chorale ? 2 : 3;
                if (s.Tex == Tex.Chorale || st.Form == Form.Chorale)
                {
                    // inner voices sit under the soprano
                    int[]? prev = null;
                    foreach (var slot in s.Slots)
                    {
                        var top = L.Mel.Where(n => !n.Rest && n.Start < slot.End - 1e-6 && n.Start + n.Dur > slot.Start + 1e-6).Select(n => n.Pitch).DefaultIfEmpty(center).Min();
                        var v = Voicing.Lead(slot.Chord, prev, padVoices, 50, Math.Min(72, top - 2), rng);
                        L.Pad.Add((slot, v)); prev = v;
                    }
                }
                else TextureGen.PadVoices(s.Slots, rng, L, padVoices, 55, 74);
                if (s.Tex != Tex.Block && s.Tex != Tex.Chorale)
                    TextureGen.Figuration(s.Tex, s.Slots, m, c.Tempo, rng, L, s.Tex == Tex.Arpeggio ? 48 : 53, s.Tex == Tex.Arpeggio ? 76 : 74);
                if (st.Form == Form.Chorale && s.Tex == Tex.Broken && s.Kind != SecKind.Intro)
                {
                    // flowing inner voice for the chorale prelude
                    L.Fig.Clear();
                    TextureGen.Figuration(Tex.Broken, s.Slots, m, 140, rng, L, 52, 67);
                }
            }
        }

        private static void BuildCanon(Ctx c, Section s)
        {
            var m = c.M; var rng = c.Rng; var sc = c.Sc;
            var cycle = s.Variation;
            if (cycle == 0) return; // bass alone
            // each voice plays segment (cycle - entry); generate segments lazily and store them on the context
            if (CanonSegs == null || CanonOwner != sc) { CanonSegs = new List<List<MelNote>>(); CanonOwner = sc; }
            var feels = new[] { "4/4 calm", "4/4 moderate", "4/4 moderate", "4/4 lively", "4/4 baroque", "4/4 dotted", "4/4 moderate", "4/4 lively", "4/4 calm", "4/4 baroque", "4/4 moderate", "4/4 lively", "4/4 calm", "4/4 moderate", "4/4 dotted", "4/4 calm" };
            var center = 79;
            while (CanonSegs.Count < cycle)
            {
                var idx = CanonSegs.Count;
                var r = new List<RhythmEv>();
                var setName = feels[idx % feels.Length];
                for (var b = 0; b < 4; b++)
                    r.AddRange(RhythmLib.Parse(rng.Pick(RhythmLib.Sets[setName]), s.Start + b * m.BarLen, m.UnitsPerBeat));
                var prevPitch = idx > 0 ? CanonSegs[idx - 1].Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(center).Last() : (int?)null;
                var p = new MelodyParams { Lo = 69, Hi = 91, StartTarget = center + (idx % 3) * 2 - 2, PeakTarget = center + 4, EndTarget = center - 2, PeakPos = 0.5, StepPref = 1.2, Temperature = 0.55 };
                var seg = MelodyGen.Generate(r, sc, m, p, rng, prevPitch);
                // store relative to the cycle start
                foreach (var n in seg) n.Start -= s.Start;
                CanonSegs.Add(seg);
            }
            var segs = CanonSegs;
            List<MelNote> Seg(int i) => segs[i].Select(n => { var x = n.Clone(); x.Start += s.Start; return x; }).ToList();
            s.L.Mel = Seg(cycle - 1);
            if (cycle >= 2) s.L.Mel2 = Seg(cycle - 2);
            if (cycle >= 3) s.L.Mel3 = Seg(cycle - 3);
        }

        [ThreadStatic] private static List<List<MelNote>>? CanonSegs;
        [ThreadStatic] private static Score? CanonOwner;

        // ---------------------------------------------------------------- expression

        private static double Level(int intensity)
        {
            switch (intensity)
            {
                case 0: return 0.30;
                case 1: return 0.47;
                case 2: return 0.66;
                default: return 0.86;
            }
        }

        private static void BuildDynamics(Ctx c, List<Section> plan)
        {
            var sc = c.Sc; var m = c.M;
            var d = sc.Dynamics;
            for (var i = 0; i < plan.Count; i++)
            {
                var s = plan[i];
                var a = Level(s.Int0); var b = Level(s.Int1);
                if (s.Light) { a -= 0.06; b -= 0.06; }
                var end = s.Start + s.Bars * m.BarLen;
                d.Add((s.Start + 0.01, a));
                // phrase arches every 4 bars
                var phraseLen = 4 * m.BarLen;
                for (var ph = s.Start; ph < end - 1e-6; ph += phraseLen)
                {
                    var mid = Math.Min(end, ph + phraseLen * 0.6);
                    var t = (mid - s.Start) / Math.Max(1e-6, end - s.Start);
                    d.Add((mid, a + (b - a) * t + 0.06));
                    var pe = Math.Min(end, ph + phraseLen) - 0.05;
                    var t2 = (pe - s.Start) / Math.Max(1e-6, end - s.Start);
                    d.Add((pe, a + (b - a) * t2 - 0.03));
                }
                d.Add((end - 0.02, b));
            }
            // final fade for gentle pieces
            var last = plan[plan.Count - 1];
            if (c.St.Gentle)
            {
                var endBeat = last.Start + last.Bars * m.BarLen;
                d.Add((endBeat + 8, 0.22));
            }
            d.Sort((x, y) => x.beat.CompareTo(y.beat));
        }

        private static void BuildTempo(Ctx c, List<Section> plan)
        {
            var sc = c.Sc; var m = c.M; var st = c.St;
            var tc = sc.TempoCurve;
            tc.Add((0, 1.0));
            var rub = st.Rubato;
            foreach (var s in plan)
            {
                var end = s.Start + s.Bars * m.BarLen;
                var phraseLen = 4 * m.BarLen;
                for (var ph = s.Start; ph < end - 1e-6; ph += phraseLen)
                {
                    var pe = Math.Min(end, ph + phraseLen);
                    tc.Add((ph + 0.01, 1.0 - 0.02 * rub));
                    tc.Add((ph + (pe - ph) * 0.55, 1.0 + 0.10 * rub));
                    tc.Add((pe - m.BarLen * 0.5, 1.0 - 0.05 * rub));
                    tc.Add((pe - 0.05, 1.0 - 0.28 * rub - (s.Kind == SecKind.ChoraleVerse ? 0.25 : 0)));
                }
                if (s.Kind == SecKind.Retransition)
                {
                    tc.Add((end - m.BarLen, 1.0));
                    tc.Add((end - 0.05, 0.86));
                }
            }
            var lastSec = plan[plan.Count - 1];
            var endBeat = lastSec.Start + lastSec.Bars * m.BarLen;
            tc.RemoveAll(x => x.beat > endBeat - 3 * m.BarLen);
            tc.Add((endBeat - 3 * m.BarLen, 1.0));
            tc.Add((endBeat - m.BarLen, st.Gentle ? 0.72 : 0.82));
            tc.Add((endBeat, st.Gentle ? 0.62 : 0.72));
            tc.Sort((x, y) => x.beat.CompareTo(y.beat));
            sc.FinalFermata = st.Gentle ? 3.5 : 2.5;
        }
    }
}
