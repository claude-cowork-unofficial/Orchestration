using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public enum Cadence { None, Half, Authentic, Imperfect, Deceptive, Plagal }

    public enum HarmFlavor { Baroque, Classical, Romantic, Impressionist, Modal, Satie, Chorale, Spanish }

    public sealed class HarmonyStyle
    {
        public HarmFlavor Flavor = HarmFlavor.Classical;
        public double SecDom = 0.15;
        public double Dim7 = 0.0;
        public double Borrowed = 0.0;
        public double Neapolitan = 0.0;
        public double AugSixth = 0.0;
        public double Sevenths = 0.3;
        public double Inversions = 0.4;
        public double Ninths = 0.0;
    }

    public static class HarmonyGen
    {
        private static readonly ChordSpec I = ChordSpec.D(0);

        private static List<(ChordSpec, double)> Next(ChordSpec c, Key k, HarmonyStyle st)
        {
            var l = new List<(ChordSpec, double)>();
            void A(ChordSpec s, double w) { if (w > 0) l.Add((s, w)); }
            var romantic = st.Flavor == HarmFlavor.Romantic;
            if (c.Kind == ChordKind.Cad64) { A(ChordSpec.V(true), 1); return l; }
            if (c.Kind == ChordKind.Neapolitan || c.Kind == ChordKind.Ger6) { A(ChordSpec.K(ChordKind.Cad64), 0.5); A(ChordSpec.V(true), 0.5); return l; }
            if (c.Kind == ChordKind.BorrowedIV) { A(ChordSpec.D(0), 0.35); A(ChordSpec.V(true), 0.45); A(ChordSpec.K(ChordKind.Cad64), 0.2); return l; }
            if (c.Kind == ChordKind.BorrowedVI) { A(ChordSpec.D(4, 0, true), 0.4); A(ChordSpec.K(ChordKind.BorrowedIV), 0.3); A(ChordSpec.D(1), 0.3); return l; }
            if (c.Kind == ChordKind.BorrowedVII)
            {
                if (k.Minor) { A(ChordSpec.D(2), 0.45); A(ChordSpec.D(5), 0.3); A(ChordSpec.D(0), 0.25); }
                else { A(ChordSpec.D(3), 0.5); A(ChordSpec.D(0), 0.5); }
                return l;
            }
            if (c.Kind == ChordKind.SecDom || c.Kind == ChordKind.SecDim7) { A(ChordSpec.D(c.Deg), 1); return l; }
            if (!k.Minor)
            {
                switch (c.Deg)
                {
                    case 0: A(ChordSpec.D(1), .12); A(ChordSpec.D(2), .04); A(ChordSpec.D(3), .24); A(ChordSpec.D(4), .2); A(ChordSpec.D(5), .18); A(ChordSpec.D(6, 1), .04);
                        if (st.Flavor == HarmFlavor.Modal) A(ChordSpec.K(ChordKind.BorrowedVII), .08);
                        break;
                    case 1: A(ChordSpec.D(4), .55); A(ChordSpec.K(ChordKind.Cad64), .14); A(ChordSpec.D(6, 1), .08); A(ChordSpec.D(3), .05); break;
                    case 2: A(ChordSpec.D(5), .5); A(ChordSpec.D(3), .35); A(ChordSpec.D(1), .15); break;
                    case 3: A(ChordSpec.D(4), .32); A(ChordSpec.D(0), .14); A(ChordSpec.D(1), .16); A(ChordSpec.K(ChordKind.Cad64), .1); A(ChordSpec.D(6, 1), .05);
                        A(ChordSpec.K(ChordKind.BorrowedIV), st.Borrowed * 0.5); break;
                    case 4: A(ChordSpec.D(0), .66); A(ChordSpec.D(5), .2); A(ChordSpec.D(2), .02); break;
                    case 5: A(ChordSpec.D(1), .34); A(ChordSpec.D(3), .34); A(ChordSpec.D(4), .1); A(ChordSpec.D(2), .06); A(ChordSpec.D(0), .04);
                        A(ChordSpec.K(ChordKind.BorrowedIV), st.Borrowed * 0.3); break;
                    default: A(ChordSpec.D(0), .9); A(ChordSpec.D(2), .1); break;
                }
            }
            else
            {
                switch (c.Deg)
                {
                    case 0: A(ChordSpec.D(3), .22); A(ChordSpec.D(5), .16); A(ChordSpec.D(4), .2); A(ChordSpec.D(1, 1), .08); A(ChordSpec.D(2), .1);
                        A(ChordSpec.K(ChordKind.BorrowedVII), st.Flavor == HarmFlavor.Spanish ? 0.35 : .08); break;
                    case 1: A(ChordSpec.D(4), .7); A(ChordSpec.K(ChordKind.Cad64), .2); A(ChordSpec.D(6), .1); break;
                    case 2: A(ChordSpec.D(5), .4); A(ChordSpec.D(3), .35); A(ChordSpec.K(ChordKind.BorrowedVII), .1); A(ChordSpec.D(1, 1), .15); break;
                    case 3: A(ChordSpec.D(4), .4); A(ChordSpec.D(0), .12); A(ChordSpec.D(1, 1), .1); A(ChordSpec.K(ChordKind.Cad64), .12);
                        A(ChordSpec.K(ChordKind.BorrowedVII), .06); A(ChordSpec.Dim7(4), st.Dim7 * 0.5); A(ChordSpec.K(ChordKind.Neapolitan, 1), st.Neapolitan); break;
                    case 4: A(ChordSpec.D(0), .68); A(ChordSpec.D(5), .25); break;
                    case 5: A(ChordSpec.D(1, 1), .25); A(ChordSpec.D(3), .3); A(ChordSpec.D(4), .25); A(ChordSpec.D(2), .1);
                        A(ChordSpec.K(ChordKind.Neapolitan, 1), st.Neapolitan * 0.5); A(ChordSpec.K(ChordKind.Ger6), st.AugSixth); break;
                    default: A(ChordSpec.D(0), .9); A(ChordSpec.D(2), .1); break;
                }
            }
            return l;
        }

        private static int Func(ChordSpec c)
        {
            // 0 tonic, 1 subdominant, 2 dominant
            if (c.IsDominant || c.Kind == ChordKind.SecDom && c.Deg == 0 || c.Kind == ChordKind.SecDim7 && c.Deg == 0) return 2;
            if (c.IsSubdominant || c.Kind == ChordKind.BorrowedVI) return 1;
            if (c.Kind == ChordKind.SecDom || c.Kind == ChordKind.SecDim7) return 1;
            if (c.Kind == ChordKind.Diatonic && c.Deg == 5) return 0;
            return 0;
        }

        private static List<ChordSpec> CadenceTail(Cadence cad, Key k, HarmonyStyle st, Rng rng, int slotsAvail)
        {
            var t = new List<ChordSpec>();
            var pre = PreDominant(k, st, rng);
            switch (cad)
            {
                case Cadence.Authentic:
                case Cadence.Imperfect:
                    t.Add(pre);
                    if (rng.Chance(0.45) && slotsAvail >= 4) t.Add(ChordSpec.K(ChordKind.Cad64));
                    t.Add(ChordSpec.V(rng.Chance(0.6 + st.Sevenths * 0.4)));
                    t.Add(I);
                    break;
                case Cadence.Half:
                    t.Add(rng.Chance(0.5) ? ChordSpec.D(0) : (rng.Chance(0.5) ? pre : ChordSpec.Sec(4, true)));
                    if (rng.Chance(0.3) && slotsAvail >= 4) t.Add(ChordSpec.Sec(4, true, 0));
                    t.Add(ChordSpec.V(false));
                    break;
                case Cadence.Deceptive:
                    t.Add(pre);
                    t.Add(ChordSpec.V(true));
                    t.Add(ChordSpec.D(5));
                    break;
                case Cadence.Plagal:
                    t.Add(ChordSpec.D(3));
                    t.Add(I);
                    break;
                default:
                    break;
            }
            return t;
        }

        private static ChordSpec PreDominant(Key k, HarmonyStyle st, Rng rng)
        {
            var opts = new List<(ChordSpec, double)>
            {
                (ChordSpec.D(1, k.Minor ? 1 : rng.Chance(0.6) ? 1 : 0, rng.Chance(st.Sevenths)), 0.45),
                (ChordSpec.D(3), 0.35),
                (ChordSpec.Sec(4, true), st.SecDom * 0.8),
                (ChordSpec.Dim7(4), st.Dim7),
                (ChordSpec.K(ChordKind.Neapolitan, 1), st.Neapolitan),
                (ChordSpec.K(ChordKind.Ger6), k.Minor ? st.AugSixth : st.AugSixth * 0.3),
                (ChordSpec.K(ChordKind.BorrowedIV), k.Minor ? 0 : st.Borrowed)
            };
            return rng.Weighted(opts);
        }

        /// <summary>
        /// Generates a phrase of harmony. Returns chord specs with durations in beats.
        /// </summary>
        public static List<(ChordSpec spec, double dur)> Phrase(Key k, int bars, int beatsPerBar, int chordsPerBar, Cadence cad, HarmonyStyle st, Rng rng, ChordSpec? first = null)
        {
            if (st.Flavor == HarmFlavor.Impressionist) return Impressionist(k, bars, beatsPerBar, chordsPerBar, cad, rng);
            if (st.Flavor == HarmFlavor.Satie) return Satie(k, bars, beatsPerBar, cad, rng);

            var slotDur = (double)beatsPerBar / chordsPerBar;
            var slots = new List<double>();
            for (var b = 0; b < bars; b++)
            {
                if (b == bars - 1 && cad != Cadence.None) { slots.Add(beatsPerBar); continue; }
                for (var j = 0; j < chordsPerBar; j++) slots.Add(slotDur);
            }
            var tail = CadenceTail(cad, k, st, rng, slots.Count);
            // If the tail is longer than available, trim from the front.
            while (tail.Count > slots.Count) tail.RemoveAt(0);
            // When chords change once per bar, let the penultimate bar split for a more natural cadence.
            if (tail.Count >= 3 && chordsPerBar == 1 && bars >= 3 && slots.Count >= 3)
            {
                // penultimate bar holds [pre, (cad64), V] -> split that bar
                if (tail.Count - 1 == 3 && beatsPerBar != 4 && beatsPerBar != 3)
                    tail.RemoveAll(x => x.Kind == ChordKind.Cad64);
                var inner = tail.Count - 1; // chords before the final one
                var idx = slots.Count - 2;  // penultimate bar slot
                slots.RemoveAt(idx);
                double[] parts;
                if (inner == 1) parts = new double[] { beatsPerBar };
                else if (inner == 2) parts = beatsPerBar == 3 ? new double[] { 2, 1 } : new double[] { beatsPerBar / 2.0, beatsPerBar / 2.0 };
                else parts = beatsPerBar == 4 ? new double[] { 2, 1, 1 } : new double[] { 1, 1, 1 };
                for (var j = parts.Length - 1; j >= 0; j--) slots.Insert(idx, parts[j]);
            }
            var n = slots.Count;
            var fillCount = n - tail.Count;
            List<ChordSpec>? best = null;
            for (var attempt = 0; attempt < 60; attempt++)
            {
                var seq = new List<ChordSpec>();
                var cur = first ?? I;
                if (fillCount > 0) seq.Add(cur);
                for (var i = 1; i < fillCount; i++)
                {
                    var nexts = Next(cur, k, st);
                    // avoid immediate repetition
                    nexts = nexts.Where(x => !(x.Item1.Kind == cur.Kind && x.Item1.Deg == cur.Deg)).ToList();
                    if (nexts.Count == 0) nexts.Add((I, 1));
                    cur = rng.Weighted(nexts);
                    seq.Add(cur);
                }
                if (tail.Count > 0 && seq.Count > 0)
                {
                    var last = seq[seq.Count - 1];
                    var t0 = tail[0];
                    var fl = Func(last); var ft = Func(t0);
                    // reject dominant -> subdominant retrogressions and identical chords at the seam
                    if (fl == 2 && ft == 1) continue;
                    if (last.Kind == t0.Kind && last.Deg == t0.Deg) continue;
                    if (last.Kind == ChordKind.Cad64) continue;
                    if ((last.Kind == ChordKind.SecDom || last.Kind == ChordKind.SecDim7) && !(t0.Kind == ChordKind.Diatonic && t0.Deg == last.Deg)) continue;
                    if (last.Kind == ChordKind.Neapolitan || last.Kind == ChordKind.Ger6) continue;
                }
                best = seq;
                break;
            }
            if (best == null)
            {
                best = new List<ChordSpec>();
                for (var i = 0; i < fillCount; i++) best.Add(i % 2 == 0 ? I : ChordSpec.D(3));
            }
            var all = best.Concat(tail).ToList();
            // Secondary dominants: place V7/x before chords x (not the first chord)
            for (var i = 1; i < all.Count; i++)
            {
                var x = all[i];
                if (x.Kind != ChordKind.Diatonic) continue;
                var okTarget = k.Minor ? (x.Deg == 2 || x.Deg == 3 || x.Deg == 4 || x.Deg == 5) : (x.Deg == 1 || x.Deg == 2 || x.Deg == 3 || x.Deg == 4 || x.Deg == 5);
                if (!okTarget) continue;
                if (i - 1 >= best.Count) continue; // do not alter the cadence formula except its first chord
                if (i - 1 == 0) continue;
                if (rng.Chance(st.SecDom))
                    all[i - 1] = rng.Chance(st.Dim7 / Math.Max(0.01, st.SecDom + st.Dim7)) ? ChordSpec.Dim7(x.Deg) : ChordSpec.Sec(x.Deg, rng.Chance(0.7));
            }
            // Sevenths & ninths on dominant / supertonic chords
            for (var i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (c.Kind == ChordKind.Diatonic && (c.Deg == 4) && !c.Seventh && i < all.Count - 1 && rng.Chance(st.Sevenths)) { c.Seventh = true; }
                if (c.Kind == ChordKind.Diatonic && (c.Deg == 1 || c.Deg == 5 || c.Deg == 3) && rng.Chance(st.Sevenths * 0.4)) c.Seventh = true;
                if (c.Kind == ChordKind.Diatonic && c.Deg == 4 && c.Seventh && rng.Chance(st.Ninths)) c.Ninth = true;
                all[i] = c;
            }
            var result = new List<(ChordSpec, double)>();
            for (var i = 0; i < all.Count && i < slots.Count; i++) result.Add((all[i], slots[i]));
            return result;
        }

        // Baroque-style descending-fifths sequence (with sevenths), e.g. I-IV-vii-iii-vi-ii-V-I
        public static List<(ChordSpec spec, double dur)> FifthsSequence(Key k, int bars, int beatsPerBar, int chordsPerBar, bool sevenths, Rng rng)
        {
            var degs = new[] { 0, 3, 6, 2, 5, 1, 4, 0 };
            var slots = bars * chordsPerBar;
            var res = new List<(ChordSpec, double)>();
            var start = Math.Max(0, degs.Length - slots);
            for (var i = 0; i < slots; i++)
            {
                var d = degs[Math.Min(degs.Length - 1, start + i)];
                var s = ChordSpec.D(d, 0, sevenths && i % 2 == 1 && i < slots - 1);
                if (k.Minor && d == 6) s = ChordSpec.K(ChordKind.BorrowedVII);
                if (i == slots - 2) s = ChordSpec.V(true);
                res.Add((s, (double)beatsPerBar / chordsPerBar));
            }
            return res;
        }

        // Ground bass (canon) progression, two chords per bar, 4 bars.
        public static List<(ChordSpec spec, double dur)> Ground(Key k, int beatsPerBar, int variant)
        {
            int[][] major = { new[] { 0, 4, 5, 2, 3, 0, 3, 4 }, new[] { 0, 4, 5, 2, 3, 0, 1, 4 }, new[] { 0, 5, 3, 4, 0, 5, 1, 4 } };
            int[][] minor = { new[] { 0, 4, 5, 2, 3, 0, 3, 4 }, new[] { 0, 6, 5, 4, 0, 6, 5, 4 } };
            var arr = k.Minor ? minor[variant % minor.Length] : major[variant % major.Length];
            var res = new List<(ChordSpec, double)>();
            var half = beatsPerBar / 2.0;
            for (var i = 0; i < arr.Length; i++)
            {
                var d = arr[i];
                ChordSpec s = ChordSpec.D(d);
                if (k.Minor && d == 6) s = ChordSpec.K(ChordKind.BorrowedVII);
                if (i == 1 && k.Minor && variant % 2 == 1) s = ChordSpec.K(ChordKind.BorrowedVII);
                res.Add((s, half));
            }
            return res;
        }

        private static readonly int[][] PlaneTypes =
        {
            new[] { 0, 4, 7, 11 },      // maj7
            new[] { 0, 4, 7, 11, 14 },  // maj9
            new[] { 0, 3, 7, 10 },      // min7
            new[] { 0, 3, 7, 10, 14 },  // min9
            new[] { 0, 4, 7, 14 },      // add9
            new[] { 0, 2, 7 },          // sus2
            new[] { 0, 4, 7, 10, 14 },  // dom9
            new[] { 0, 4, 8, 10 },      // whole-tone
        };

        private static List<(ChordSpec, double)> Impressionist(Key k, int bars, int beatsPerBar, int chordsPerBar, Cadence cad, Rng rng)
        {
            var res = new List<(ChordSpec, double)>();
            var slots = bars * Math.Max(1, chordsPerBar);
            var dur = (double)beatsPerBar / Math.Max(1, chordsPerBar);
            var root = 0;
            var type = rng.Chance(0.5) ? 0 : 1;
            for (var i = 0; i < slots; i++)
            {
                if (i == 0) { root = 0; type = rng.Chance(0.5) ? 1 : 4; }
                else if (i == slots - 1 && cad != Cadence.None)
                {
                    root = cad == Cadence.Half ? 7 : 0;
                    type = cad == Cadence.Half ? 6 : (rng.Chance(0.5) ? 1 : 4);
                }
                else
                {
                    var r = rng.Next();
                    if (r < 0.35) { root += rng.Chance(0.5) ? 2 : -2; }          // planing by whole step
                    else if (r < 0.55) { root += rng.Chance(0.5) ? 3 : -4; type = rng.Pick(new[] { 0, 2, 3 }); }
                    else if (r < 0.7) { root += 5; type = rng.Pick(new[] { 2, 3, 6 }); }
                    else if (r < 0.8) { type = 7; root += rng.Chance(0.5) ? 2 : 0; }
                    else { root = rng.Pick(new[] { 0, 5, 9, 2 }); type = rng.Pick(new[] { 0, 1, 2, 3, 4, 5 }); }
                    root = ((root % 12) + 12) % 12;
                    if (k.Minor && rng.Chance(0.5) && root == 0) type = 3;
                }
                res.Add((new ChordSpec { Kind = ChordKind.Planed, RootOffset = root, Intervals = PlaneTypes[type] }, dur));
            }
            return res;
        }

        private static List<(ChordSpec, double)> Satie(Key k, int bars, int beatsPerBar, Cadence cad, Rng rng)
        {
            var res = new List<(ChordSpec, double)>();
            var a = new ChordSpec { Kind = ChordKind.Planed, RootOffset = 0, Intervals = new[] { 0, 4, 7, 11 } };
            var bRoot = rng.Pick(new[] { 5, 7 });
            var b = new ChordSpec { Kind = ChordKind.Planed, RootOffset = bRoot, Intervals = new[] { 0, 4, 7, 11 } };
            for (var i = 0; i < bars; i++)
            {
                ChordSpec c = i % 2 == 0 ? a : b;
                if (i >= 4 && rng.Chance(0.35))
                {
                    var r = rng.Pick(new[] { 2, 9, 4 });
                    c = new ChordSpec { Kind = ChordKind.Planed, RootOffset = r, Intervals = new[] { 0, 3, 7, 10 } };
                }
                if (i == bars - 1)
                {
                    if (cad == Cadence.Half) c = new ChordSpec { Kind = ChordKind.Planed, RootOffset = 2, Intervals = new[] { 0, 3, 7, 10 } };
                    else c = a;
                }
                res.Add((c, beatsPerBar));
            }
            return res;
        }

        /// <summary>Turns specs into timed harmony slots and chooses inversions for a smooth bass.</summary>
        public static List<HarmonySlot> Realize(List<(ChordSpec spec, double dur)> specs, Key k, double start, HarmonyStyle st, Rng rng, bool cadenceAtEnd)
        {
            var res = new List<HarmonySlot>();
            var t = start;
            int prevBass = -1;
            for (var i = 0; i < specs.Count; i++)
            {
                var s = specs[i].spec;
                var isEdge = i == 0 || i >= specs.Count - 2;
                if (s.Kind == ChordKind.Diatonic && s.Inv == 0 && !isEdge && st.Flavor != HarmFlavor.Impressionist && st.Flavor != HarmFlavor.Satie)
                {
                    var bestInv = 0; var bestScore = double.MinValue;
                    var maxInv = s.Seventh ? 3 : 1;
                    for (var inv = 0; inv <= maxInv; inv++)
                    {
                        var cs = s; cs.Inv = inv;
                        var ch = Chord.Realize(cs, k);
                        var score = inv == 0 ? 1.0 : st.Inversions * (inv == 1 ? 1.0 : 0.5);
                        if (prevBass >= 0)
                        {
                            var mv = Math.Abs(Pc.Mod12(ch.Bass - prevBass));
                            mv = Math.Min(mv, 12 - mv);
                            if (mv == 1 || mv == 2) score += 0.8;
                            else if (mv == 0) score -= 0.2;
                            else if (mv == 5 && inv == 0) score += 0.5;
                        }
                        // the leading tone in the bass must go to the tonic next
                        if (ch.Bass == ch.LeadingTone && i + 1 < specs.Count && !specs[i + 1].spec.IsTonic) score -= 3;
                        score += rng.Next() * 0.6;
                        if (score > bestScore) { bestScore = score; bestInv = inv; }
                    }
                    s.Inv = bestInv;
                }
                var chord = Chord.Realize(s, k);
                res.Add(new HarmonySlot { Start = t, Dur = specs[i].dur, Chord = chord, Spec = s, Key = k, CadenceEnd = cadenceAtEnd && i == specs.Count - 1 });
                prevBass = chord.Bass;
                t += specs[i].dur;
            }
            return res;
        }
    }
}
