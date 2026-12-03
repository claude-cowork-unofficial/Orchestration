using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public sealed class Rng
    {
        private readonly Random r;
        public Rng(int seed) { r = new Random(seed); }
        public double Next() => r.NextDouble();
        public int Int(int lo, int hiExclusive) => r.Next(lo, hiExclusive);
        public bool Chance(double p) => r.NextDouble() < p;
        public double Range(double lo, double hi) => lo + (hi - lo) * r.NextDouble();
        public double Gauss(double sigma)
        {
            var u1 = 1.0 - r.NextDouble();
            var u2 = r.NextDouble();
            return sigma * Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2);
        }
        public double Gumbel()
        {
            var u = r.NextDouble();
            if (u < 1e-12) u = 1e-12;
            return -Math.Log(-Math.Log(u));
        }
        public T Pick<T>(IList<T> items) => items[r.Next(items.Count)];
        public int WeightedIndex(IList<double> w)
        {
            var total = 0.0;
            foreach (var x in w) total += Math.Max(0, x);
            if (total <= 0) return r.Next(w.Count);
            var t = r.NextDouble() * total;
            for (var i = 0; i < w.Count; i++)
            {
                t -= Math.Max(0, w[i]);
                if (t <= 0) return i;
            }
            return w.Count - 1;
        }
        public T Weighted<T>(IList<(T item, double w)> items)
        {
            var idx = WeightedIndex(items.Select(x => x.w).ToList());
            return items[idx].item;
        }
        public int Seed() => r.Next();
    }

    public static class Pc
    {
        public static int Mod12(int x) => ((x % 12) + 12) % 12;
        public static readonly string[] SharpNames = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
        // Nearest pitch with pitch class pc to the reference pitch.
        public static int Nearest(int pc, int reference)
        {
            var p = reference - Mod12(reference) + Mod12(pc);
            if (p - reference > 6) p -= 12;
            if (reference - p > 6) p += 12;
            return p;
        }
        public static int InRange(int pc, int lo, int hi, int reference)
        {
            var p = Nearest(pc, reference);
            while (p < lo) p += 12;
            while (p > hi) p -= 12;
            if (p < lo) p += 12;
            return p;
        }
    }

    public sealed class Key
    {
        public readonly int Tonic;
        public readonly bool Minor;
        private static readonly int[] Maj = { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly int[] Min = { 0, 2, 3, 5, 7, 8, 10 };

        public Key(int tonic, bool minor) { Tonic = Pc.Mod12(tonic); Minor = minor; }

        public int DegreePc(int degree)
        {
            var d = ((degree % 7) + 7) % 7;
            return Pc.Mod12(Tonic + (Minor ? Min : Maj)[d]);
        }

        // Pitch class of a chord tone: in minor, the 7th degree is raised inside dominant-function chords.
        public int ChordDegreePc(int degree, bool raiseSeventh)
        {
            var d = ((degree % 7) + 7) % 7;
            if (Minor && raiseSeventh && d == 6) return Pc.Mod12(Tonic + 11);
            return DegreePc(d);
        }

        public bool IsScaleTone(int pc)
        {
            var rel = Pc.Mod12(pc - Tonic);
            if (Minor) return Array.IndexOf(Min, rel) >= 0 || rel == 11 || rel == 9;
            return Array.IndexOf(Maj, rel) >= 0;
        }

        public int DegreeOf(int pc)
        {
            var rel = Pc.Mod12(pc - Tonic);
            var arr = Minor ? Min : Maj;
            var i = Array.IndexOf(arr, rel);
            if (i >= 0) return i;
            if (Minor && rel == 11) return 6;
            if (Minor && rel == 9) return 5;
            return -1;
        }

        public Key Dominant() => new Key(Tonic + 7, Minor);
        public Key Subdominant() => new Key(Tonic + 5, Minor);
        public Key Relative() => Minor ? new Key(Tonic + 3, false) : new Key(Tonic + 9, true);
        public Key Parallel() => new Key(Tonic, !Minor);
        public string Name => Pc.SharpNames[Tonic] + (Minor ? " minor" : " major");
        public bool SameAs(Key k) => k.Tonic == Tonic && k.Minor == Minor;
    }

    public enum ChordKind { Diatonic, SecDom, SecDim7, BorrowedIV, BorrowedVI, BorrowedVII, Neapolitan, Ger6, Cad64, Planed }

    public struct ChordSpec
    {
        public ChordKind Kind;
        public int Deg;        // scale degree 0..6 (target degree for applied chords)
        public int Inv;        // 0 root, 1 first inversion, 2 second, 3 third
        public bool Seventh;
        public bool Ninth;
        public bool Sus4;
        public int[]? Intervals; // for Planed chords: intervals above root
        public int RootOffset;   // for Planed chords: semitones above tonic

        public static ChordSpec D(int deg, int inv = 0, bool sev = false) => new ChordSpec { Kind = ChordKind.Diatonic, Deg = deg, Inv = inv, Seventh = sev };
        public static ChordSpec V(bool sev = true, int inv = 0) => D(4, inv, sev);
        public static ChordSpec Sec(int target, bool sev = true, int inv = 0) => new ChordSpec { Kind = ChordKind.SecDom, Deg = target, Inv = inv, Seventh = sev };
        public static ChordSpec Dim7(int target, int inv = 0) => new ChordSpec { Kind = ChordKind.SecDim7, Deg = target, Inv = inv, Seventh = true };
        public static ChordSpec K(ChordKind k, int inv = 0) => new ChordSpec { Kind = k, Inv = inv };

        public bool IsTonic => Kind == ChordKind.Diatonic && Deg == 0;
        public bool IsDominant => (Kind == ChordKind.Diatonic && (Deg == 4 || Deg == 6)) || Kind == ChordKind.Cad64;
        public bool IsSubdominant => (Kind == ChordKind.Diatonic && (Deg == 1 || Deg == 3)) || Kind == ChordKind.BorrowedIV || Kind == ChordKind.Neapolitan || Kind == ChordKind.Ger6;
    }

    public sealed class Chord
    {
        public int Root;
        public int[] Tones = new int[0];   // pitch classes, root first
        public int Bass;                   // pitch class in the bass
        public bool DominantFunction;
        public int LeadingTone = -1;       // pc that wants to resolve up (if any)
        public int Seventh = -1;           // pc that wants to resolve down (if any)

        public bool Contains(int pc)
        {
            pc = Pc.Mod12(pc);
            foreach (var t in Tones) if (t == pc) return true;
            return false;
        }

        // The essential tones (root, third, seventh); the fifth may be omitted.
        public IEnumerable<int> Essential()
        {
            yield return Tones[0];
            if (Tones.Length > 1) yield return Tones[1];
            if (Tones.Length > 3) yield return Tones[3];
        }

        public static Chord Realize(ChordSpec s, Key k)
        {
            var c = new Chord();
            int root;
            int[] iv;
            switch (s.Kind)
            {
                case ChordKind.SecDom:
                    {
                        var target = k.DegreePc(s.Deg);
                        root = target + 7;
                        iv = s.Seventh ? new[] { 0, 4, 7, 10 } : new[] { 0, 4, 7 };
                        if (s.Ninth) iv = new[] { 0, 4, 7, 10, 14 };
                        c.DominantFunction = true;
                        c.LeadingTone = Pc.Mod12(root + 4);
                        if (s.Seventh) c.Seventh = Pc.Mod12(root + 10);
                        break;
                    }
                case ChordKind.SecDim7:
                    {
                        var target = k.DegreePc(s.Deg);
                        root = target - 1;
                        iv = new[] { 0, 3, 6, 9 };
                        c.DominantFunction = true;
                        c.LeadingTone = Pc.Mod12(root);
                        c.Seventh = Pc.Mod12(root + 9);
                        break;
                    }
                case ChordKind.BorrowedIV:
                    root = k.Tonic + 5; iv = s.Seventh ? new[] { 0, 3, 7, 10 } : new[] { 0, 3, 7 }; break;
                case ChordKind.BorrowedVI:
                    root = k.Tonic + 8; iv = s.Seventh ? new[] { 0, 4, 7, 11 } : new[] { 0, 4, 7 }; break;
                case ChordKind.BorrowedVII:
                    root = k.Tonic + 10; iv = new[] { 0, 4, 7 }; break;
                case ChordKind.Neapolitan:
                    root = k.Tonic + 1; iv = new[] { 0, 4, 7 }; break;
                case ChordKind.Ger6:
                    // b6 - 1 - b3 - #4 (bass on b6)
                    root = k.Tonic + 8; iv = new[] { 0, 4, 7, 10 }; c.DominantFunction = false; break;
                case ChordKind.Cad64:
                    root = k.Tonic; iv = new[] { 0, k.Minor ? 3 : 4, 7 }; c.DominantFunction = true; break;
                case ChordKind.Planed:
                    root = k.Tonic + s.RootOffset; iv = s.Intervals ?? new[] { 0, 4, 7, 11 }; break;
                default:
                    {
                        var raise = k.Minor && (s.Deg == 4 || s.Deg == 6 || s.Deg == 2 && false);
                        root = k.ChordDegreePc(s.Deg, raise);
                        var t3 = k.ChordDegreePc(s.Deg + 2, raise);
                        var t5 = k.ChordDegreePc(s.Deg + 4, raise);
                        var list = new List<int> { 0, Pc.Mod12(t3 - root), Pc.Mod12(t5 - root) };
                        if (s.Seventh) list.Add(Pc.Mod12(k.ChordDegreePc(s.Deg + 6, raise) - root));
                        if (s.Ninth) list.Add(Pc.Mod12(k.ChordDegreePc(s.Deg + 8, raise) - root) + 12);
                        iv = list.ToArray();
                        if (s.Deg == 4 || s.Deg == 6)
                        {
                            c.DominantFunction = true;
                            c.LeadingTone = Pc.Mod12(k.Tonic + 11);
                            if (s.Seventh) c.Seventh = Pc.Mod12(k.Tonic + 5);
                        }
                        break;
                    }
            }
            if (s.Sus4 && iv.Length >= 2) { iv = (int[])iv.Clone(); iv[1] = 5; }
            c.Root = Pc.Mod12(root);
            c.Tones = iv.Select(x => Pc.Mod12(root + x)).Distinct().ToArray();
            var inv = Math.Max(0, Math.Min(s.Inv, c.Tones.Length - 1));
            c.Bass = c.Tones[inv];
            if (s.Kind == ChordKind.Cad64) c.Bass = Pc.Mod12(k.Tonic + 7);
            if (s.Kind == ChordKind.Neapolitan) c.Bass = Pc.Mod12(k.Tonic + 5);
            return c;
        }
    }

    public static class Voicing
    {
        // Picks an ascending voicing of n voices from the chord within [lo, hi] that moves smoothly from prev.
        public static int[] Lead(Chord c, int[]? prev, int n, int lo, int hi, Rng rng, int? avoidAbove = null)
        {
            var cands = new List<int>();
            for (var p = lo; p <= hi; p++) if (c.Contains(p)) cands.Add(p);
            if (cands.Count == 0) return new int[0];
            if (cands.Count < n) n = cands.Count;
            int[]? best = null;
            var bestCost = double.MaxValue;
            var cur = new int[n];
            var center = prev != null && prev.Length > 0 ? prev.Average() : (lo + hi) / 2.0;
            void Rec(int idx, int start)
            {
                if (idx == n)
                {
                    var cost = Cost(c, cur, prev, center, avoidAbove) + rng.Next() * 0.3;
                    if (cost < bestCost) { bestCost = cost; best = (int[])cur.Clone(); }
                    return;
                }
                for (var i = start; i < cands.Count; i++)
                {
                    cur[idx] = cands[i];
                    if (idx > 0 && cur[idx] - cur[idx - 1] > 12 && idx < n) continue; // no gaps above an octave
                    Rec(idx + 1, i + 1);
                }
            }
            Rec(0, 0);
            return best ?? cands.Take(n).ToArray();
        }

        private static double Cost(Chord c, int[] v, int[]? prev, double center, int? avoidAbove)
        {
            double cost = 0;
            // coverage of essential tones
            foreach (var e in c.Essential())
            {
                var found = false;
                foreach (var p in v) if (Pc.Mod12(p) == e) { found = true; break; }
                if (!found) cost += 6;
            }
            if (v.Length >= 3)
            {
                var hasAll = c.Tones.All(t => v.Any(p => Pc.Mod12(p) == t) || c.Tones.Length > v.Length);
                if (!hasAll) cost += 2;
            }
            // avoid doubling the leading tone or the seventh
            var lt = 0; var sv = 0;
            foreach (var p in v)
            {
                if (Pc.Mod12(p) == c.LeadingTone) lt++;
                if (Pc.Mod12(p) == c.Seventh) sv++;
            }
            if (lt > 1) cost += 5;
            if (sv > 1) cost += 4;
            if (prev != null && prev.Length > 0)
            {
                // match voices by order
                for (var i = 0; i < v.Length; i++)
                {
                    var j = Math.Min(i, prev.Length - 1);
                    cost += Math.Abs(v[i] - prev[j]) * 0.5;
                }
                // parallel fifths/octaves between outer voices (rough check)
                if (v.Length >= 2 && prev.Length >= 2)
                {
                    var a0 = prev[0]; var b0 = prev[prev.Length - 1];
                    var a1 = v[0]; var b1 = v[v.Length - 1];
                    var i0 = Pc.Mod12(b0 - a0); var i1 = Pc.Mod12(b1 - a1);
                    if ((i0 == 7 && i1 == 7 || i0 == 0 && i1 == 0) && a0 != a1) cost += 3;
                }
            }
            else
            {
                cost += Math.Abs(v.Average() - center) * 0.2;
            }
            // spacing: prefer close-ish upper voices
            for (var i = 1; i < v.Length; i++)
            {
                var gap = v[i] - v[i - 1];
                if (gap < 3) cost += 0.6;
                if (gap > 9) cost += 0.5;
            }
            if (avoidAbove.HasValue) foreach (var p in v) if (p > avoidAbove.Value) cost += 2 * (p - avoidAbove.Value);
            return cost;
        }
    }
}
