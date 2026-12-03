using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    internal static class Arranger
    {
        // ------------------------------------------------------------ helpers

        private static Part P(Composer.Ctx c, Inst i, string tag = "")
        {
            var sc = c.Sc;
            var p = sc.Parts.FirstOrDefault(x => x.Inst == i && x.Tag == tag);
            if (p == null) { p = new Part { Inst = i, Tag = tag }; sc.Parts.Add(p); }
            return p;
        }

        private static int BestShift(IEnumerable<int> pitches, int lo, int hi, int pref)
        {
            var list = pitches.ToList();
            if (list.Count == 0) return pref;
            var best = pref; var bestBad = int.MaxValue; var bestDist = int.MaxValue;
            foreach (var sh in new[] { -36, -24, -12, 0, 12, 24 })
            {
                var bad = list.Count(p => p + sh < lo || p + sh > hi);
                var dist = Math.Abs(sh - pref);
                if (bad < bestBad || bad == bestBad && dist < bestDist) { bestBad = bad; bestDist = dist; best = sh; }
            }
            return best;
        }

        private static int Fold(int p, int lo, int hi)
        {
            while (p < lo) p += 12;
            while (p > hi) p -= 12;
            return p;
        }

        private static Tech ArcoFor(Composer.Ctx c, IEnumerable<MelNote> notes)
        {
            if (c.St.Legato) return Tech.Legato;
            var s = notes.Where(n => !n.Rest).ToList();
            if (s.Count == 0) return Tech.Normal;
            var avg = s.Average(n => n.Dur) * 60.0 / c.Tempo;
            return avg > 0.7 ? Tech.Legato : Tech.Normal;
        }

        private static void Line(Composer.Ctx c, Inst inst, List<MelNote> notes, int pref, Tech tech, double accent, bool melody, bool stac = false, string tag = "", bool useSweet = false)
        {
            if (notes.Count == 0) return;
            var info = InstInfo.All[inst];
            var lo = useSweet ? info.SweetLo : info.Lo; var hi = useSweet ? info.SweetHi : info.Hi;
            var sh = BestShift(notes.Where(n => !n.Rest).Select(n => n.Pitch), lo, hi, pref);
            var part = P(c, inst, tag);
            foreach (var n in notes)
            {
                if (n.Rest) continue;
                var e = part.Add(n.Start, n.Dur, Fold(n.Pitch + sh, info.Lo, info.Hi), accent, melody);
                e.Tech = tech; e.Staccato = stac; e.Trill = n.Trill && melody; e.Legato = melody && tech != Tech.Pizz;
            }
        }

        private static void PadPart(Composer.Ctx c, Inst inst, Layers L, Func<int, int[]> voicesOf, int pref, Tech tech, double accent, string tag = "", bool roll = false)
        {
            if (L.Pad.Count == 0) return;
            var info = InstInfo.All[inst];
            var all = L.Pad.SelectMany(x => voicesOf(x.v.Length).Where(i => i >= 0 && i < x.v.Length).Select(i => x.v[i])).ToList();
            var sh = BestShift(all, info.Lo, info.Hi, pref);
            var part = P(c, inst, tag);
            var last = new Dictionary<int, NoteEv>();
            foreach (var (slot, v) in L.Pad)
            {
                var idxs = voicesOf(v.Length);
                var seen = new HashSet<int>();
                foreach (var i in idxs)
                {
                    if (i < 0 || i >= v.Length) continue;
                    var p = Fold(v[i] + sh, info.Lo, info.Hi);
                    if (!seen.Add(p)) continue;
                    if (last.TryGetValue(i, out var prev) && prev.Pitch == p && Math.Abs(prev.Start + prev.Dur - slot.Start) < 1e-6 && !roll && info.Kind == InstKind.Sustained)
                    {
                        prev.Dur += slot.Dur; // hold common tones
                        continue;
                    }
                    var e = part.Add(slot.Start, slot.Dur, p, accent);
                    e.Tech = tech; e.Arpeggiate = roll;
                    last[i] = e;
                }
            }
        }

        private static void Notes(Composer.Ctx c, Inst inst, List<MelNote> notes, int pref, Tech tech, double accent, bool stac, string tag = "")
        {
            if (notes.Count == 0) return;
            var info = InstInfo.All[inst];
            var sh = BestShift(notes.Select(n => n.Pitch), info.Lo, info.Hi, pref);
            var part = P(c, inst, tag);
            foreach (var n in notes)
            {
                if (n.Rest) continue;
                var e = part.Add(n.Start, n.Dur, Fold(n.Pitch + sh, info.Lo, info.Hi), accent);
                e.Tech = tech; e.Staccato = stac;
            }
        }

        private static int[] Top(int n, int k) => Enumerable.Range(Math.Max(0, n - k), Math.Min(k, n)).ToArray();
        private static int[] Bottom(int n, int k) => Enumerable.Range(0, Math.Min(k, n)).ToArray();
        private static int[] AllV(int n) => Enumerable.Range(0, n).ToArray();

        private static bool HasFig(Layers L) => L.Fig.Count > 0;

        private static void Timpani(Composer.Ctx c, Section s, int lvl)
        {
            if (!c.St.Timpani || lvl < 2) return;
            var k = s.Key;
            var tonic = Pc.InRange(k.Tonic, 41, 52, 46);
            var dom = Pc.InRange(k.Tonic + 7, 38, 50, tonic - 5);
            var part = P(c, Inst.Timpani);
            var bar = c.M.BarLen;
            if (s.Kind == SecKind.Retransition)
            {
                var e = part.Add(s.Start, s.Bars * bar - 0.5, dom, 0.05); e.Roll = true;
                return;
            }
            if (s.Kind == SecKind.Intro && c.St.TuttiIntro)
            {
                foreach (var sl in s.Slots)
                {
                    var p = sl.Chord.Root == Pc.Mod12(k.Tonic + 7) ? dom : tonic;
                    part.Add(sl.Start, 0.5, p, 0.02);
                    part.Add(sl.Start + 0.75, 0.25, p, -0.1);
                }
                return;
            }
            foreach (var sl in s.Slots)
            {
                var onBar = Math.Abs(sl.Start / bar - Math.Round(sl.Start / bar)) < 1e-6;
                if (!onBar) continue;
                int? p = null;
                if (sl.Chord.Root == Pc.Mod12(k.Tonic)) p = tonic;
                else if (sl.Chord.Root == Pc.Mod12(k.Tonic + 7)) p = dom;
                if (!p.HasValue) continue;
                if (sl.CadenceEnd)
                {
                    if (lvl >= 3) { var r = part.Add(sl.Start - 1, 1, dom, -0.05); r.Roll = true; }
                    part.Add(sl.Start, 1, p.Value, 0.12);
                }
                else if (lvl >= 3 || c.Rng.Chance(0.35)) part.Add(sl.Start, 1, p.Value, lvl >= 3 ? 0.0 : -0.1);
            }
        }

        // ------------------------------------------------------------ entry points

        public static void Arrange(Composer.Ctx c, Section s)
        {
            var L = s.L;
            var lvl = Math.Max(s.Int0, s.Int1);
            if (s.Light) lvl = Math.Min(lvl, 1);
            if (c.St.Gentle) lvl = Math.Min(lvl, 2);
            if (s.Kind == SecKind.Coda && s.Int1 < s.Int0) lvl = Math.Min(lvl, s.Int0);

            if (c.Concerto && s.Solo)
            {
                Soloist(c, s, true);
                OrchestraAccompaniment(c, s, lvl);
                return;
            }
            switch (c.Ens)
            {
                case Ens.SoloPiano: Piano(c, s, Inst.Piano, "", true); break;
                case Ens.SoloHarpsichord: Harpsichord(c, s, ""); break;
                case Ens.SoloOrgan: Organ(c, s, ""); break;
                case Ens.SoloGuitar: Guitar(c, s); break;
                case Ens.StringQuartet: Quartet(c, s); break;
                case Ens.ViolinPiano:
                    Line(c, Inst.SoloViolin, L.Mel, 0, Tech.Normal, 0.05, true, tag: "", useSweet: true);
                    Piano(c, s, Inst.Piano, "", false);
                    break;
                case Ens.CelloPiano:
                    Line(c, Inst.SoloCello, L.Mel, -12, Tech.Normal, 0.05, true, useSweet: true);
                    Piano(c, s, Inst.Piano, "", false, lowMel: true);
                    break;
                case Ens.StringOrchestra: Strings(c, s, lvl); break;
                case Ens.ChamberOrchestra: Chamber(c, s, lvl); break;
                case Ens.BaroqueOrchestra: Baroque(c, s, lvl); break;
                case Ens.ChoirOrchestra: Choir(c, s, lvl); break;
                case Ens.HarpEnsemble: HarpEns(c, s, lvl); break;
                default: Full(c, s, lvl, true); break;
            }
            if (c.Concerto && !s.Solo) Soloist(c, s, false);
        }

        // ------------------------------------------------------------ chamber textures

        private static void Piano(Composer.Ctx c, Section s, Inst inst, string tag, bool solo, bool lowMel = false)
        {
            var L = s.L;
            var part = P(c, inst, tag);
            part.Pedal = c.St.Rubato >= 0.1 || c.St.Gentle || c.St.Harm.Flavor == HarmFlavor.Romantic || c.St.Harm.Flavor == HarmFlavor.Impressionist;
            if (solo) Line(c, inst, L.Mel, 0, Tech.Normal, 0.08, true, tag: tag);
            if (L.Mel2.Count > 0 && solo) Line(c, inst, L.Mel2, 0, Tech.Normal, -0.02, false, tag: tag);
            var figPref = lowMel ? -12 : 0;
            if (HasFig(L))
            {
                // keep the accompaniment below the melody
                var fig = L.Fig;
                if (solo && L.Mel.Count > 0)
                {
                    var melLo = L.Mel.Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(72).Min();
                    var figHi = fig.Max(n => n.Pitch);
                    if (figHi >= melLo - 1 && s.Tex != Tex.Arpeggio) figPref -= 12;
                }
                Notes(c, inst, fig, figPref, Tech.Normal, -0.12, L.FigStaccato && c.St.Rubato < 0.1, tag);
            }
            else if (s.Tex == Tex.Block || s.Tex == Tex.Chorale || L.Pad.Count > 0 && !HasFig(L))
            {
                PadPart(c, inst, L, n => AllV(n), lowMel ? -12 : -5, Tech.Normal, -0.12, tag, roll: c.St.Rubato >= 0.15);
            }
            // bass (the arpeggio texture already contains it)
            if (s.Tex != Tex.Arpeggio) Notes(c, inst, L.Bass, -12, Tech.Normal, -0.06, false, tag);
            if (L.Ctr.Count > 0 && solo && s.Tex != Tex.Alberti) Line(c, inst, L.Ctr, 0, Tech.Normal, -0.06, false, tag: tag);
        }

        private static void Harpsichord(Composer.Ctx c, Section s, string tag)
        {
            var L = s.L;
            Line(c, Inst.Harpsichord, L.Mel, 0, Tech.Normal, 0, true, tag: tag);
            Notes(c, Inst.Harpsichord, L.Bass, 0, Tech.Normal, 0, false, tag);
            if (s.Kind == SecKind.Coda || s.Kind == SecKind.Retransition)
                PadPart(c, Inst.Harpsichord, L, n => Top(n, 2), 0, Tech.Normal, -0.05, tag, roll: true);
        }

        private static void Organ(Composer.Ctx c, Section s, string tag)
        {
            var L = s.L;
            Line(c, Inst.Organ, L.Mel, 0, Tech.Normal, 0.05, true, tag: tag);
            if (HasFig(L) && s.Kind != SecKind.Intro) Notes(c, Inst.Organ, L.Fig, 0, Tech.Normal, -0.08, false, tag);
            else PadPart(c, Inst.Organ, L, n => AllV(n), 0, Tech.Normal, -0.06, tag);
            // pedal division an octave down
            Notes(c, Inst.Organ, L.Bass, -12, Tech.Normal, 0, false, tag);
        }

        private static void Guitar(Composer.Ctx c, Section s)
        {
            var L = s.L;
            Line(c, Inst.Guitar, L.Mel, -12, Tech.Normal, 0.1, true);
            Notes(c, Inst.Guitar, L.Fig, -12, Tech.Normal, -0.12, false);
            Notes(c, Inst.Guitar, L.Bass, 0, Tech.Normal, -0.02, false);
        }

        private static void Quartet(Composer.Ctx c, Section s)
        {
            var L = s.L;
            var arco = ArcoFor(c, L.Mel);
            Line(c, Inst.SoloViolin, L.Mel, 0, arco, 0.06, true, tag: "1");
            if (HasFig(L))
            {
                Notes(c, Inst.SoloViola, L.Fig, 0, Tech.Normal, -0.1, false);
                PadPart(c, Inst.SoloViolin, L, n => Top(n, 1), 0, Tech.Normal, -0.12, "2");
            }
            else
            {
                PadPart(c, Inst.SoloViolin, L, n => Top(n, 1), 0, Tech.Normal, -0.1, "2");
                PadPart(c, Inst.SoloViola, L, n => Bottom(n, 1), 0, Tech.Normal, -0.1);
            }
            Notes(c, Inst.SoloCello, L.Bass, 0, Tech.Normal, -0.04, false);
        }

        // ------------------------------------------------------------ orchestral textures

        private static void Strings(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L;
            var arco = ArcoFor(c, L.Mel);
            Line(c, Inst.Violins1, L.Mel, 0, arco, 0.06, true);
            if (lvl >= 3) Line(c, Inst.Violins2, L.Mel, -12, arco, 0.0, true);
            var ctrOnCelli = L.Ctr.Count > 0;
            if (ctrOnCelli) Line(c, Inst.Celli, L.Ctr, 0, Tech.Legato, -0.02, false);
            if (HasFig(L))
            {
                Notes(c, lvl >= 3 ? Inst.Violas : Inst.Violins2, L.Fig, 0, Tech.Normal, -0.12, L.FigStaccato);
                PadPart(c, Inst.Violas, L, n => Bottom(n, 1), 0, Tech.Legato, -0.14);
            }
            else
            {
                if (lvl < 3) PadPart(c, Inst.Violins2, L, n => Top(n, 2), 0, Tech.Legato, -0.1);
                PadPart(c, Inst.Violas, L, n => Bottom(n, lvl >= 3 ? 2 : 1), 0, Tech.Legato, -0.1);
            }
            if (!ctrOnCelli) Notes(c, Inst.Celli, L.Bass, 0, Tech.Legato, -0.04, false);
            Notes(c, Inst.Basses, L.Bass, -12, c.St.PizzBass && lvl <= 1 ? Tech.Pizz : Tech.Legato, -0.08, false);
        }

        private static void Chamber(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L;
            var arco = ArcoFor(c, L.Mel);
            if (s.Light)
            {
                Line(c, s.Color ?? Inst.Oboe, L.Mel, 0, Tech.Normal, 0.05, true, useSweet: true);
                if (HasFig(L)) Notes(c, Inst.Violas, L.Fig, 0, Tech.Normal, -0.15, L.FigStaccato);
                else PadPart(c, Inst.Violas, L, n => Bottom(n, 2), 0, Tech.Legato, -0.15);
                PadPart(c, Inst.Violins2, L, n => Top(n, 1), 0, Tech.Legato, -0.16);
                Notes(c, Inst.Celli, L.Bass, 0, Tech.Normal, -0.06, false);
                return;
            }
            Line(c, Inst.Violins1, L.Mel, 0, arco, 0.05, true);
            if (lvl >= 2) Line(c, Inst.Flute, L.Mel, 12, Tech.Normal, -0.04, true, useSweet: true);
            if (lvl >= 3) Line(c, Inst.Oboe, L.Mel, 0, Tech.Normal, -0.06, true);
            if (HasFig(L))
            {
                Notes(c, Inst.Violins2, L.Fig, 0, Tech.Normal, -0.12, L.FigStaccato);
                Notes(c, Inst.Violas, L.Fig, -12, Tech.Normal, -0.14, L.FigStaccato);
            }
            else
            {
                PadPart(c, Inst.Violins2, L, n => Top(n, 1), 0, Tech.Legato, -0.12);
                PadPart(c, Inst.Violas, L, n => Bottom(n, 2), 0, Tech.Legato, -0.12);
            }
            if (lvl >= 2) PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.16);
            if (L.Ctr.Count > 0) Line(c, Inst.Bassoon, L.Ctr, 0, Tech.Normal, -0.08, false);
            Notes(c, Inst.Celli, L.Bass, 0, Tech.Normal, -0.04, false);
            Notes(c, Inst.Basses, L.Bass, -12, Tech.Normal, -0.08, false);
            Timpani(c, s, lvl);
        }

        private static void Baroque(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L;
            if (s.Kind == SecKind.Canon || L.Mel2.Count > 0 || L.Mel3.Count > 0)
            {
                Line(c, Inst.Violins1, L.Mel, 0, Tech.Normal, 0.02, true);
                Line(c, Inst.Violins2, L.Mel2, 0, Tech.Normal, 0.0, true);
                Line(c, Inst.Violas, L.Mel3, -12, Tech.Normal, -0.02, true);
            }
            else
            {
                Line(c, Inst.Violins1, L.Mel, 0, Tech.Normal, s.Light ? -0.04 : 0.04, true);
                if (!s.Light)
                {
                    if (HasFig(L) && lvl >= 2) Notes(c, Inst.Violins2, L.Fig, 0, Tech.Normal, -0.12, false);
                    else PadPart(c, Inst.Violins2, L, n => Top(n, 1), 0, Tech.Normal, -0.1);
                    if (HasFig(L)) Notes(c, Inst.Violas, L.Fig, -12, Tech.Normal, -0.14, false);
                    else PadPart(c, Inst.Violas, L, n => Bottom(n, 1), 0, Tech.Normal, -0.1);
                    if (lvl >= 3) Line(c, Inst.Oboe, L.Mel, 0, Tech.Normal, -0.08, true);
                }
            }
            // continuo: cello + bass + harpsichord chords
            var walking = s.Bass == BassMode.Walking && s.Kind != SecKind.Canon;
            if (s.Kind == SecKind.Canon)
            {
                // ground bass in steady quarter notes
                var q = new List<MelNote>();
                foreach (var n in L.Bass)
                    for (var t = n.Start; t < n.Start + n.Dur - 1e-6; t += 1)
                        q.Add(new MelNote { Start = t, Dur = 1, Pitch = n.Pitch });
                Notes(c, Inst.Celli, q, 0, Tech.Normal, -0.02, false);
                if (s.Variation >= 1) Notes(c, Inst.Basses, q, -12, Tech.Normal, -0.06, false);
            }
            else
            {
                Notes(c, Inst.Celli, L.Bass, 0, Tech.Normal, -0.02, false);
                if (!s.Light) Notes(c, Inst.Basses, L.Bass, -12, Tech.Normal, -0.06, false);
            }
            // harpsichord continuo: chords on the beats
            var hc = new List<MelNote>();
            foreach (var (slot, v) in L.Pad)
            {
                for (var t = slot.Start; t < slot.End - 1e-6; t += (c.Tempo > 90 ? 2 : 1))
                    foreach (var p in v) hc.Add(new MelNote { Start = t, Dur = 0.9, Pitch = p });
            }
            Notes(c, Inst.Harpsichord, hc, -5, Tech.Normal, -0.1, false, "cont");
            if (!walking) Notes(c, Inst.Harpsichord, L.Bass, -12, Tech.Normal, -0.1, false, "cont");
        }

        private static void Choir(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L;
            var sing = s.Kind == SecKind.ChoraleVerse || s.Kind == SecKind.Coda && L.Mel.Count > 0;
            if (sing)
            {
                Line(c, Inst.Choir, L.Mel, 0, Tech.Normal, 0.06, true);
                PadPart(c, Inst.Choir, L, n => AllV(n), 0, Tech.Normal, -0.02);
                Notes(c, Inst.Choir, L.Bass.Select(n => { var x = n.Clone(); x.Pitch = Fold(x.Pitch, 43, 60); return x; }).ToList(), 0, Tech.Normal, 0, false);
                if (lvl >= 2) Line(c, Inst.Violins1, L.Mel, 0, Tech.Legato, -0.06, true);
            }
            else
            {
                Line(c, s.Color ?? Inst.Oboe, L.Mel, 0, Tech.Normal, 0.04, true, useSweet: true);
            }
            PadPart(c, Inst.Violins2, L, n => Top(n, 1), 0, Tech.Legato, -0.12);
            PadPart(c, Inst.Violas, L, n => Bottom(n, 1), 0, Tech.Legato, -0.12);
            Notes(c, Inst.Celli, L.Bass, 0, Tech.Legato, -0.04, false);
            Notes(c, Inst.Basses, L.Bass, -12, Tech.Legato, -0.08, false);
            PadPart(c, Inst.Organ, L, n => AllV(n), 0, Tech.Normal, lvl >= 2 ? -0.1 : -0.16);
            Notes(c, Inst.Organ, L.Bass, -12, Tech.Normal, -0.14, false);
            if (HasFig(L) && lvl <= 1) Notes(c, Inst.Clarinet, L.Fig, 0, Tech.Normal, -0.18, false);
            if (lvl >= 3)
            {
                PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.1);
                PadPart(c, Inst.Trombone, L, n => Bottom(n, 2), -12, Tech.Normal, -0.12);
            }
            if (lvl >= 2 && s.Kind != SecKind.Intro)
            {
                // soft rolls on the cadences
                var k = s.Key;
                var tonic = Pc.InRange(k.Tonic, 41, 52, 46);
                var dom = Pc.InRange(k.Tonic + 7, 38, 50, tonic - 5);
                foreach (var sl in s.Slots.Where(x => x.Chord.Root == Pc.Mod12(k.Tonic + 7) && x.Dur >= 2))
                {
                    var e = P(c, Inst.Timpani).Add(sl.Start, sl.Dur, dom, -0.15); e.Roll = true;
                }
                foreach (var sl in s.Slots.Where(x => x.CadenceEnd && x.Chord.Root == Pc.Mod12(k.Tonic)))
                    P(c, Inst.Timpani).Add(sl.Start, 1, tonic, 0);
            }
        }

        private static void HarpEns(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L;
            var featureCelesta = c.FeatureActive && c.St.Feature == Inst.Celesta;
            var melInst = lvl >= 2 ? Inst.Violins1 : (s.Color ?? Inst.Flute);
            if (featureCelesta && s.Kind == SecKind.ThemeA && s.Variation == 0) melInst = Inst.Celesta;
            Line(c, melInst, L.Mel, 0, Tech.Legato, 0.05, true, useSweet: melInst != Inst.Celesta && melInst != Inst.Violins1);
            if (lvl >= 2) Line(c, Inst.Flute, L.Mel, 12, Tech.Normal, -0.08, true, useSweet: true);
            if (featureCelesta && s.Kind == SecKind.ThemeB) Line(c, Inst.Celesta, L.Mel, 12, Tech.Normal, -0.1, true);
            if (HasFig(L))
            {
                Notes(c, Inst.Harp, L.Fig, 0, Tech.Normal, -0.08, false);
            }
            else PadPart(c, Inst.Harp, L, n => AllV(n), 0, Tech.Normal, -0.1, roll: true);
            if (s.Tex == Tex.Gymno) Notes(c, Inst.Harp, L.Bass, -12, Tech.Normal, -0.06, false);
            PadPart(c, Inst.Violas, L, n => Top(n, 2), 0, Tech.Legato, -0.18);
            PadPart(c, Inst.Celli, L, n => Bottom(n, 1), -12, Tech.Legato, -0.18);
            Notes(c, Inst.Basses, L.Bass, -12, Tech.Legato, -0.16, false);
            if (lvl >= 1 && L.Ctr.Count > 0) Line(c, Inst.Clarinet, L.Ctr, 0, Tech.Normal, -0.1, false);
            if (lvl >= 2) PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.2);
            if (lvl >= 1 && !HasFig(L) && L.Pad.Count > 0) PadPart(c, Inst.Violins2, L, n => Top(n, 1), 12, Tech.Legato, -0.22);
        }

        private static void Full(Composer.Ctx c, Section s, int lvl, bool withMelody)
        {
            var L = s.L; var st = c.St; var rng = c.Rng;
            var arco = ArcoFor(c, L.Mel);
            var pizzLight = st.PizzBass && lvl <= 2;
            var celesta = c.FeatureActive && st.Feature == Inst.Celesta;
            if (s.Kind == SecKind.Intro && st.TuttiIntro)
            {
                // hammer-stroke tutti chords
                foreach (var (slot, v) in L.Pad)
                {
                    var hits = new List<MelNote>();
                    foreach (var p in v) hits.Add(new MelNote { Start = slot.Start, Dur = 1.5, Pitch = p });
                    Notes(c, Inst.Violins1, hits, 12, Tech.Normal, 0.04, false);
                    Notes(c, Inst.Violins2, hits, 0, Tech.Normal, 0.0, false);
                    Notes(c, Inst.Violas, hits, -12, Tech.Normal, 0.0, false);
                    Notes(c, Inst.Horn, hits, -12, Tech.Normal, -0.04, false);
                    Notes(c, Inst.Trumpet, hits.Take(2).ToList(), 0, Tech.Normal, -0.06, false);
                    Notes(c, Inst.Trombone, hits, -12, Tech.Normal, -0.06, false);
                    Notes(c, Inst.Oboe, hits.Skip(1).Take(1).ToList(), 12, Tech.Normal, 0, false);
                    Notes(c, Inst.Flute, hits.Skip(2).Take(1).ToList(), 12, Tech.Normal, 0, false);
                }
                foreach (var b in L.Bass.Where(n => Math.Abs(n.Start % c.M.BarLen) < 1e-6))
                {
                    var hit = new List<MelNote> { new MelNote { Start = b.Start, Dur = 1.5, Pitch = b.Pitch } };
                    Notes(c, Inst.Celli, hit, 0, Tech.Normal, 0.03, false);
                    Notes(c, Inst.Basses, hit, -12, Tech.Normal, 0.0, false);
                    Notes(c, Inst.Bassoon, hit, 0, Tech.Normal, 0.05, false);
                }
                Timpani(c, s, 3);
                return;
            }

            // ---- sudden tutti stabs that jolt the listener at the start of big sections
            if (st.HighEnergy && lvl >= 3 && s.Kind != SecKind.Intro && L.Pad.Count > 0 && rng.Chance(0.8))
            {
                var (slot0, v0) = L.Pad[0];
                var stab = v0.Select(p => new MelNote { Start = slot0.Start, Dur = 0.5, Pitch = p }).ToList();
                Notes(c, Inst.Trombone, stab, -12, Tech.Normal, 0.12, false);
                Notes(c, Inst.Horn, stab, -12, Tech.Normal, 0.1, false);
                Notes(c, Inst.Trumpet, stab.Take(2).ToList(), 0, Tech.Normal, 0.1, false);
                if (st.Timpani)
                {
                    var tp = Pc.InRange(s.Key.Tonic, 41, 52, 46);
                    var r0 = P(c, Inst.Timpani).Add(slot0.Start - 0.5, 0.5, tp, 0.05); r0.Roll = true;
                    P(c, Inst.Timpani).Add(slot0.Start, 1, tp, 0.18);
                }
            }
            // ---- melody
            if (withMelody && L.Mel.Count > 0)
            {
                if (lvl <= 0 || (lvl == 1 && s.Kind == SecKind.ThemeB && rng.Chance(0.5)))
                {
                    var col = s.Color ?? Inst.Oboe;
                    if (col == Inst.Celli) Line(c, Inst.Celli, L.Mel, -12, Tech.Legato, 0.05, true);
                    else if (col == Inst.Horn) Line(c, Inst.Horn, L.Mel, -12, Tech.Normal, 0.05, true, useSweet: true);
                    else Line(c, col, L.Mel, 0, Tech.Normal, 0.05, true, useSweet: true);
                }
                else
                {
                    Line(c, Inst.Violins1, L.Mel, 0, arco, 0.05, true);
                    if (lvl >= 2)
                    {
                        var hi = L.Mel.Where(n => !n.Rest).Select(n => n.Pitch).DefaultIfEmpty(74).Max();
                        if (hi + 12 <= InstInfo.All[Inst.Flute].Hi) Line(c, Inst.Flute, L.Mel, 12, Tech.Normal, -0.04, true);
                        else Line(c, Inst.Flute, L.Mel, 0, Tech.Normal, -0.04, true);
                    }
                    if (lvl >= 3)
                    {
                        Line(c, Inst.Violins2, L.Mel, -12, arco, 0.0, true);
                        Line(c, Inst.Oboe, L.Mel, 0, Tech.Normal, -0.04, true);
                        if (st.Fanfare || rng.Chance(0.4))
                        {
                            // trumpets take the melody's long notes
                            var longs = L.Mel.Where(n => !n.Rest && n.Dur >= 0.99).ToList();
                            Line(c, Inst.Trumpet, longs, 0, Tech.Normal, -0.02, true, useSweet: true);
                        }
                    }
                    if (celesta && (s.Kind == SecKind.ThemeB || s.Variation == 1)) Line(c, Inst.Celesta, L.Mel, 12, Tech.Normal, -0.06, true);
                }
            }

            // ---- countermelody
            var celliBusy = false;
            if (L.Ctr.Count > 0)
            {
                if (lvl >= 3) { Line(c, Inst.Horn, L.Ctr, 0, Tech.Normal, -0.02, false, useSweet: true); Line(c, Inst.Celli, L.Ctr, 0, Tech.Legato, -0.02, false); celliBusy = true; }
                else if (rng.Chance(0.5)) { Line(c, Inst.Celli, L.Ctr, 0, Tech.Legato, -0.02, false); celliBusy = true; }
                else Line(c, rng.Chance(0.5) ? Inst.Horn : Inst.Clarinet, L.Ctr, 0, Tech.Normal, -0.04, false, useSweet: true);
            }

            // ---- figuration / rhythmic accompaniment
            var afterbeats = s.Tex == Tex.Waltz || s.Tex == Tex.March || s.Tex == Tex.OffbeatPizz || s.Tex == Tex.Gymno;
            if (HasFig(L))
            {
                if (afterbeats)
                {
                    var tech = s.Tex == Tex.OffbeatPizz || pizzLight ? Tech.Pizz : Tech.Normal;
                    Notes(c, Inst.Violins2, L.Fig, 0, tech, -0.1, L.FigStaccato);
                    Notes(c, Inst.Violas, L.Fig, -12, tech, -0.12, L.FigStaccato);
                    if (lvl >= 2) Notes(c, Inst.Horn, L.Fig, -12, Tech.Normal, -0.12, true);
                    if (lvl >= 3 && s.Tex == Tex.March) Notes(c, Inst.Trombone, L.Fig, -12, Tech.Normal, -0.12, true);
                    if (celesta && lvl <= 1 && s.Kind != SecKind.Intro) Notes(c, Inst.Celesta, L.Fig.Where((n, i) => i % 6 == 0).ToList(), 24, Tech.Normal, -0.25, true);
                }
                else if (s.Tex == Tex.Arpeggio || s.Tex == Tex.HarpSweep)
                {
                    Notes(c, Inst.Harp, L.Fig, 0, Tech.Normal, -0.06, false);
                    if (lvl >= 1) Notes(c, Inst.Violas, L.Fig.Where(n => n.Pitch >= 52).ToList(), 0, Tech.Normal, -0.2, false);
                }
                else
                {
                    Notes(c, Inst.Violins2, L.Fig, 0, Tech.Normal, -0.12, false);
                    if (lvl >= 2 || s.Tex == Tex.Alberti) Notes(c, Inst.Violas, L.Fig, -12, Tech.Normal, -0.14, false);
                    if (lvl >= 3) Notes(c, Inst.Clarinet, L.Fig, 0, Tech.Normal, -0.18, false);
                }
            }

            // ---- sustained harmony
            var stringsPad = !HasFig(L) || s.Tex == Tex.Arpeggio || s.Tex == Tex.HarpSweep;
            if (stringsPad)
            {
                if (lvl < 3 || !withMelody) PadPart(c, Inst.Violins2, L, n => Top(n, 2), 0, Tech.Legato, -0.12);
                PadPart(c, Inst.Violas, L, n => Bottom(n, 2), 0, Tech.Legato, -0.12);
            }
            switch (lvl)
            {
                case 0:
                    if (!stringsPad) PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.2);
                    break;
                case 1:
                    PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.18);
                    if (rng.Chance(0.5)) PadPart(c, Inst.Clarinet, L, n => Top(n, 1), 0, Tech.Normal, -0.2);
                    break;
                case 2:
                    PadPart(c, Inst.Clarinet, L, n => Top(n, 2), 0, Tech.Normal, -0.14);
                    PadPart(c, Inst.Horn, L, n => Bottom(n, 2), -12, Tech.Normal, -0.12);
                    PadPart(c, Inst.Bassoon, L, n => Bottom(n, 1), -12, Tech.Normal, -0.14);
                    break;
                default:
                    PadPart(c, Inst.Clarinet, L, n => Top(n, 2), 0, Tech.Normal, -0.1);
                    PadPart(c, Inst.Horn, L, n => AllV(n), -12, Tech.Normal, -0.06);
                    PadPart(c, Inst.Trombone, L, n => AllV(n), -12, Tech.Normal, -0.1);
                    if (st.Fanfare && !withMelody) PadPart(c, Inst.Trumpet, L, n => Top(n, 1), 0, Tech.Normal, -0.08);
                    break;
            }
            if (lvl <= 1 && (st.Harm.Flavor == HarmFlavor.Romantic || st.Rubato >= 0.15) && !HasFig(L))
                PadPart(c, Inst.Harp, L, n => AllV(n), 0, Tech.Normal, -0.12, roll: true);

            // ---- bass
            var bassTech = pizzLight ? Tech.Pizz : (s.Bass == BassMode.Sustain || s.Bass == BassMode.Drone ? Tech.Legato : Tech.Normal);
            if (!celliBusy) Notes(c, Inst.Celli, L.Bass, 0, bassTech, -0.04, false);
            Notes(c, Inst.Basses, L.Bass, -12, bassTech, -0.06, false);
            if (lvl >= 2 && !pizzLight) Notes(c, Inst.Bassoon, L.Bass, 0, Tech.Normal, -0.12, false);
            Timpani(c, s, lvl);
        }

        // ------------------------------------------------------------ concerto

        private static void Soloist(Composer.Ctx c, Section s, bool leading)
        {
            var f = c.St.Feature!.Value;
            var L = s.L;
            switch (f)
            {
                case Inst.Piano:
                    if (leading) Piano(c, s, Inst.Piano, "", true);
                    else if (HasFig(L) && s.Kind != SecKind.Intro)
                    {
                        // brilliant accompaniment figuration in the tuttis
                        var part = P(c, Inst.Piano); part.Pedal = true;
                        Notes(c, Inst.Piano, L.Fig, 12, Tech.Normal, -0.06, false);
                        Notes(c, Inst.Piano, L.Bass, -12, Tech.Normal, -0.06, false);
                    }
                    break;
                case Inst.Harpsichord:
                    if (leading) Harpsichord(c, s, "");
                    break;
                case Inst.Organ:
                    if (leading) Organ(c, s, "");
                    else { PadPart(c, Inst.Organ, L, n => AllV(n), 0, Tech.Normal, -0.06); Notes(c, Inst.Organ, L.Bass, -12, Tech.Normal, -0.04, false); }
                    break;
                case Inst.Guitar:
                    if (leading) Guitar(c, s);
                    break;
                case Inst.SoloViolin:
                    if (leading || s.Kind == SecKind.ThemeA || s.Kind == SecKind.Coda) Line(c, Inst.SoloViolin, L.Mel, leading ? 0 : 12, Tech.Normal, leading ? 0.1 : 0.02, true, useSweet: true);
                    break;
                case Inst.SoloCello:
                    if (leading || s.Kind == SecKind.ThemeA || s.Kind == SecKind.Coda) Line(c, Inst.SoloCello, L.Mel, -12, Tech.Normal, leading ? 0.1 : 0.02, true, useSweet: true);
                    break;
            }
        }

        private static void OrchestraAccompaniment(Composer.Ctx c, Section s, int lvl)
        {
            var L = s.L; var f = c.St.Feature!.Value;
            var keyboardLike = f == Inst.Piano || f == Inst.Guitar || f == Inst.Harpsichord || f == Inst.Organ;
            // strings: soft sustained harmony; lower strings support
            PadPart(c, Inst.Violins2, L, n => Top(n, 2), 0, Tech.Legato, -0.2);
            PadPart(c, Inst.Violas, L, n => Bottom(n, 1), 0, Tech.Legato, -0.2);
            if (!keyboardLike && HasFig(L)) Notes(c, Inst.Harp, L.Fig, 0, Tech.Normal, -0.1, false);
            var pizz = lvl <= 1 && (keyboardLike || c.Rng.Chance(0.5));
            Notes(c, Inst.Celli, L.Bass, 0, pizz ? Tech.Pizz : Tech.Legato, -0.12, false);
            Notes(c, Inst.Basses, L.Bass, -12, pizz ? Tech.Pizz : Tech.Legato, -0.14, false);
            if (L.Ctr.Count > 0) Line(c, c.Rng.Chance(0.5) ? Inst.Clarinet : Inst.Horn, L.Ctr, 0, Tech.Normal, -0.1, false, useSweet: true);
            if (lvl >= 2) PadPart(c, Inst.Horn, L, n => Top(n, 2), -12, Tech.Normal, -0.2);
            if (f == Inst.Guitar && s.Kind == SecKind.ThemeB && L.Mel.Count > 0 && c.Rng.Chance(0.5))
                Line(c, Inst.EnglishHorn, L.Mel, -12, Tech.Normal, -0.12, false, useSweet: true);
        }

        // ------------------------------------------------------------ ending

        public static void FinalChord(Composer.Ctx c, Section last)
        {
            var sc = c.Sc;
            var end = sc.TotalBeats;
            var finalSlot = last.Slots.LastOrDefault();
            if (finalSlot == null) return;
            foreach (var part in sc.Parts)
            {
                // nothing keeps ticking through the final chord
                part.Notes.RemoveAll(n => n.Start > finalSlot.Start + 1e-6 && part.Inst != Inst.Timpani);
                foreach (var n in part.Notes)
                {
                    if (n.Start + n.Dur >= finalSlot.Start - 1e-6 && n.Start >= finalSlot.Start - c.M.BarLen - 1e-6 && part.Inst != Inst.Timpani)
                    {
                        if (n.Start >= finalSlot.Start - 1e-6) { n.Dur = end - n.Start; n.Staccato = false; }
                    }
                }
            }
            // make sure the final tonic chord is complete for keyboards and sustained instruments
            var chord = finalSlot.Chord;
            if (!c.St.Gentle && c.Ens != Ens.SoloPiano && c.Ens != Ens.SoloHarpsichord && c.Ens != Ens.SoloGuitar && c.Ens != Ens.SoloOrgan)
            {
                var hasTimp = sc.Parts.Any(p => p.Inst == Inst.Timpani);
                if (hasTimp && c.St.Timpani)
                {
                    var tonic = Pc.InRange(finalSlot.Key.Tonic, 41, 52, 46);
                    var e = P(c, Inst.Timpani).Add(finalSlot.Start, end - finalSlot.Start, tonic, 0.05); e.Roll = true;
                }
            }
            foreach (var part in sc.Parts.Where(p => p.Info.Kind == InstKind.Keyboard || p.Inst == Inst.Harp))
            {
                var finals = part.Notes.Where(n => n.Start >= finalSlot.Start - 1e-6).ToList();
                if (finals.Count == 0) continue;
                var lo = finals.Min(n => n.Pitch); var hi = finals.Max(n => n.Pitch);
                foreach (var pc in chord.Tones)
                {
                    var pch = Pc.InRange(pc, lo, Math.Max(lo + 11, hi), (lo + hi) / 2);
                    if (!finals.Any(n => n.Pitch == pch)) { var e = part.Add(finalSlot.Start, end - finalSlot.Start, pch, -0.1); e.Arpeggiate = c.St.Rubato >= 0.15; }
                }
            }
        }
    }
}
