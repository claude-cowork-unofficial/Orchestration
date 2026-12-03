using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public struct RhythmEv
    {
        public double Start, Dur;
        public bool Rest;
        public RhythmEv(double s, double d, bool r) { Start = s; Dur = d; Rest = r; }
    }

    public sealed class MelNote
    {
        public double Start, Dur;
        public int Pitch;
        public bool Rest;
        public bool Trill;
        public MelNote Clone() => (MelNote)MemberwiseClone();
    }

    public sealed class Meter
    {
        public int BeatsPerBar = 4;
        public int UnitsPerBeat = 4;    // 4 = sixteenths in simple meter, 6 = sixteenths in compound meter
        public bool Compound => UnitsPerBeat == 6;
        public double BarLen => BeatsPerBar;

        // 3 downbeat, 2 strong beat, 1 other beat, 0 subdivision
        public int Strength(double beatInBar)
        {
            var b = beatInBar;
            if (Math.Abs(b) < 1e-6) return 3;
            var onBeat = Math.Abs(b - Math.Round(b)) < 1e-6;
            if (!onBeat) return 0;
            var bi = (int)Math.Round(b);
            if (BeatsPerBar == 4 && bi == 2) return 2;
            return 1;
        }
    }

    public sealed class MelodyParams
    {
        public int Lo = 60, Hi = 84;
        public double StartTarget = 67, PeakTarget = 79, EndTarget = 67, PeakPos = 0.65;
        public double Temperature = 0.7;
        public double StepPref = 1.0;      // larger: more stepwise motion
        public double LeapPref = 0.0;      // larger: more arpeggiated, leaping lines
        public int?[]? MotifIntervals;     // per note index, preferred interval from the previous note
        public double MotifWeight = 1.6;
        public Cadence Cadence = Cadence.None;
        public List<MelNote>? Against;     // line to stay consonant with (countermelody)
        public bool ChordTonesOnly;        // for simple bass-like or arpeggio lines
        public bool AllowAppoggiatura;
    }

    public static class MelodyGen
    {
        public static List<MelNote> Generate(List<RhythmEv> rhythm, Score ctx, Meter meter, MelodyParams p, Rng rng, int? prevPitch)
        {
            var res = new List<MelNote>();
            if (rhythm.Count == 0) return res;
            var t0 = rhythm[0].Start;
            var t1 = rhythm[rhythm.Count - 1].Start + rhythm[rhythm.Count - 1].Dur;
            var span = Math.Max(1e-6, t1 - t0);
            int? prev = prevPitch;
            int? prevInterval = null;
            var prevWasNonChord = false;
            var repeatCount = 0;
            var noteIndex = 0;
            var lastSounding = rhythm.FindLastIndex(r => !r.Rest);
            var penult = -1;
            for (var i = lastSounding - 1; i >= 0; i--) if (!rhythm[i].Rest) { penult = i; break; }

            for (var i = 0; i < rhythm.Count; i++)
            {
                var r = rhythm[i];
                if (r.Rest)
                {
                    res.Add(new MelNote { Start = r.Start, Dur = r.Dur, Rest = true });
                    continue;
                }
                var h = ctx.HarmonyAt(r.Start + 1e-6);
                if (h == null) continue;
                var key = h.Key;
                var chord = h.Chord;
                var pos = (r.Start - t0) / span;
                var target = pos < p.PeakPos
                    ? p.StartTarget + (p.PeakTarget - p.StartTarget) * Smooth(pos / p.PeakPos)
                    : p.PeakTarget + (p.EndTarget - p.PeakTarget) * Smooth((pos - p.PeakPos) / (1 - p.PeakPos));
                var beatInBar = r.Start - Math.Floor(r.Start / meter.BarLen + 1e-9) * meter.BarLen;
                var strength = meter.Strength(beatInBar);
                var structural = strength >= 2 || r.Dur >= 1.0 - 1e-6 || Math.Abs(r.Start - h.Start) < 1e-6;
                var isLast = i == lastSounding;
                var isPenult = i == penult;
                // a note sounding over a following chord change must also fit the next chord
                HarmonySlot? h2 = null;
                if (r.Start + r.Dur > h.End + 0.25 && r.Dur > 0.5) h2 = ctx.HarmonyAt(h.End + 1e-6);

                var prevH = ctx.HarmonyAt(Math.Max(0, r.Start - 0.01));
                MelNote? other = null; MelNote? otherPrev = null;
                if (p.Against != null)
                {
                    other = p.Against.FirstOrDefault(n => !n.Rest && n.Start <= r.Start + 1e-6 && n.Start + n.Dur > r.Start + 1e-6);
                    if (other != null) otherPrev = p.Against.LastOrDefault(n => !n.Rest && n.Start < other.Start - 1e-6);
                }
                var best = -1; var bestScore = double.NegativeInfinity;
                var lo = p.Lo; var hi = p.Hi;
                if (prev.HasValue) { lo = Math.Max(lo, prev.Value - 12); hi = Math.Min(hi, prev.Value + 12); }
                for (var cand = lo; cand <= hi; cand++)
                {
                    var pc = Pc.Mod12(cand);
                    var isCT = chord.Contains(pc);
                    var inScale = key.IsScaleTone(pc);
                    if (!isCT && !inScale) continue;
                    double s = 0;
                    // minor-mode 6th/7th choice must agree with the chord
                    if (key.Minor)
                    {
                        var rel = Pc.Mod12(pc - key.Tonic);
                        if (rel == 10 && chord.Contains(key.Tonic + 11)) continue;
                        if (rel == 11 && chord.Contains(key.Tonic + 10)) continue;
                        if (rel == 9 && chord.Contains(key.Tonic + 8)) continue;
                        if (rel == 8 && chord.Contains(key.Tonic + 9)) continue;
                        if (rel == 11 && !isCT && prev.HasValue && cand < prev.Value) s -= 1.0; // raised 7 prefers to rise
                        if (rel == 9 && !isCT && prev.HasValue && cand < prev.Value) s -= 0.8;
                    }
                    // cross relations with chromatic chord tones
                    if (!isCT)
                    {
                        var clash = false;
                        foreach (var ct in chord.Tones)
                            if (!key.IsScaleTone(ct) && (Pc.Mod12(pc - ct) == 1 || Pc.Mod12(ct - pc) == 1)) clash = true;
                        if (clash) continue;
                    }
                    if (h2 != null && !h2.Chord.Contains(pc) && structural) s -= 1.2;

                    if (structural || p.ChordTonesOnly)
                    {
                        if (!isCT)
                        {
                            if (p.AllowAppoggiatura && strength >= 2 && prev.HasValue && Math.Abs(cand - prev.Value) <= 2 && !isLast && r.Dur <= 1.0) s -= 1.5;
                            else continue;
                        }
                        else s += 1.0;
                    }
                    else
                    {
                        if (isCT) s += 0.8;
                        else
                        {
                            // passing / neighbour tones must be approached by step
                            if (!prev.HasValue || Math.Abs(cand - prev.Value) > 2) continue;
                            s += 0.35;
                        }
                    }
                    if (prevWasNonChord && prev.HasValue)
                    {
                        // resolve a non-chord tone by step
                        if (Math.Abs(cand - prev.Value) > 2) s -= 2.5;
                    }
                    if (prev.HasValue)
                    {
                        var iv = cand - prev.Value;
                        var a = Math.Abs(iv);
                        if (a == 0) s += repeatCount >= 1 ? -2.0 : -0.4;
                        else if (a <= 2) s += 1.2 * p.StepPref;
                        else if (a <= 4) s += 0.55 + 0.4 * p.LeapPref;
                        else if (a == 5) s += 0.15 + 0.5 * p.LeapPref;
                        else if (a == 7) s += 0.0 + 0.5 * p.LeapPref;
                        else if (a == 6) s -= 3.0;
                        else if (a <= 9) s -= 0.8 - 0.3 * p.LeapPref;
                        else if (a == 12) s -= 0.9;
                        else s -= 2.5;
                        // augmented second in minor
                        if (key.Minor && a == 3)
                        {
                            var r1 = Pc.Mod12(prev.Value - key.Tonic); var r2 = Pc.Mod12(cand - key.Tonic);
                            if ((r1 == 8 && r2 == 11) || (r1 == 11 && r2 == 8)) s -= 3;
                        }
                        // gap fill after a leap
                        if (prevInterval.HasValue && Math.Abs(prevInterval.Value) >= 5)
                        {
                            if (Math.Sign(iv) == -Math.Sign(prevInterval.Value) && a <= 2) s += 1.2;
                            else if (Math.Sign(iv) == Math.Sign(prevInterval.Value) && a >= 3) s -= 1.6;
                        }
                        // leading tone / seventh resolution
                        var ppc = Pc.Mod12(prev.Value);
                        if (prevH != null && prevH != h)
                        {
                            if (ppc == prevH.Chord.LeadingTone && prevH.Chord.DominantFunction && iv != 1 && a <= 12) s -= 1.0;
                            if (ppc == prevH.Chord.Seventh && !(iv == -1 || iv == -2)) s -= 0.8;
                        }
                        // motif adherence
                        if (p.MotifIntervals != null && noteIndex < p.MotifIntervals.Length && p.MotifIntervals[noteIndex].HasValue)
                        {
                            var m = p.MotifIntervals[noteIndex]!.Value;
                            if (iv == m) s += p.MotifWeight;
                            else if (Math.Sign(iv) == Math.Sign(m) && Math.Abs(a - Math.Abs(m)) <= 1) s += p.MotifWeight * 0.55;
                            else if (Math.Sign(iv) != Math.Sign(m) && m != 0) s -= p.MotifWeight * 0.3;
                        }
                    }
                    // contour
                    s -= 0.13 * Math.Abs(cand - target);
                    // stay in the comfortable range
                    if (cand > p.Hi - 2) s -= 0.6;
                    // counterpoint against another line
                    if (p.Against != null)
                    {
                        if (other != null)
                        {
                            var d = Pc.Mod12(other.Pitch - cand);
                            if (cand >= other.Pitch - 2) s -= 2.5; // stay below the melody
                            if (d == 3 || d == 4 || d == 8 || d == 9) s += 1.0;
                            else if (d == 0 || d == 7) s += structural ? -0.3 : 0.1;
                            else if (d == 1 || d == 2 || d == 10 || d == 11 || d == 6) s -= structural ? 2.0 : 0.5;
                            // contrary motion
                            if (otherPrev != null && prev.HasValue)
                            {
                                var mo = Math.Sign(other.Pitch - otherPrev.Pitch); var me = Math.Sign(cand - prev.Value);
                                if (mo != 0 && me == -mo) s += 0.5;
                                // parallel fifths / octaves
                                var dPrev = Pc.Mod12(otherPrev.Pitch - prev.Value);
                                if ((d == 0 || d == 7) && d == dPrev && mo == me && mo != 0) s -= 3;
                            }
                        }
                    }
                    // cadence constraints
                    if (isLast && p.Cadence != Cadence.None)
                    {
                        var rel = Pc.Mod12(pc - key.Tonic);
                        if (p.Cadence == Cadence.Authentic || p.Cadence == Cadence.Plagal)
                        { if (rel != 0) continue; s += 2; }
                        else if (p.Cadence == Cadence.Imperfect)
                        { if (!(rel == 0 || rel == 4 || rel == 3)) continue; }
                        else if (p.Cadence == Cadence.Half)
                        { if (!chord.Contains(pc)) continue; if (rel == 2 || rel == 11) s += 1.2; }
                        else if (p.Cadence == Cadence.Deceptive)
                        { if (!(rel == 0 || rel == 4 || rel == 3)) s -= 1; }
                        s -= 0.25 * Math.Abs(cand - p.EndTarget);
                    }
                    if (isPenult && (p.Cadence == Cadence.Authentic))
                    {
                        var rel = Pc.Mod12(pc - key.Tonic);
                        if (rel == 2 || rel == 11) s += 1.5;
                    }
                    s += rng.Gumbel() * p.Temperature;
                    if (s > bestScore) { bestScore = s; best = cand; }
                }
                if (best < 0)
                {
                    // fallback: nearest chord tone
                    var refp = prev ?? (int)Math.Round(target);
                    best = Pc.InRange(chord.Tones[0], p.Lo, p.Hi, refp);
                    foreach (var t in chord.Tones)
                    {
                        var c2 = Pc.InRange(t, p.Lo, p.Hi, refp);
                        if (Math.Abs(c2 - refp) < Math.Abs(best - refp)) best = c2;
                    }
                }
                var bpc = Pc.Mod12(best);
                prevWasNonChord = !chord.Contains(bpc);
                if (prev.HasValue)
                {
                    var iv = best - prev.Value;
                    repeatCount = iv == 0 ? repeatCount + 1 : 0;
                    prevInterval = iv;
                }
                prev = best;
                res.Add(new MelNote { Start = r.Start, Dur = r.Dur, Pitch = best });
                noteIndex++;
            }
            return res;
        }

        private static double Smooth(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        public static int?[] IntervalsOf(List<MelNote> notes)
        {
            var s = notes.Where(n => !n.Rest).ToList();
            var res = new int?[s.Count];
            for (var i = 1; i < s.Count; i++) res[i] = s[i].Pitch - s[i - 1].Pitch;
            return res;
        }
    }

    public static class RhythmLib
    {
        // Patterns are written in units (sixteenths). Negative values are rests.
        public static readonly Dictionary<string, string[]> Sets = new Dictionary<string, string[]>
        {
            // 4/4 (16 units)
            ["4/4 calm"] = new[] { "16", "8 8", "12 4", "8 4 4", "4 4 8", "6 2 8", "4 4 4 4", "12 2 2", "8 6 2" },
            ["4/4 moderate"] = new[] { "4 4 4 4", "6 2 4 4", "4 2 2 4 4", "2 2 2 2 4 4", "4 4 2 2 4", "8 4 4", "4 4 8", "6 2 6 2", "4 2 2 8", "4 4 4 2 2" },
            ["4/4 lively"] = new[] { "2 2 2 2 2 2 2 2", "4 2 2 2 2 4", "2 2 4 2 2 4", "1 1 1 1 2 2 4 4", "4 1 1 1 1 4 4", "2 2 2 2 4 2 2", "4 2 2 4 2 2", "2 2 2 2 2 2 4" },
            ["4/4 baroque"] = new[] { "2 2 2 2 2 2 2 2", "1 1 1 1 2 2 2 2 4", "2 1 1 2 1 1 4 4", "4 2 2 2 2 2 2", "1 1 1 1 1 1 1 1 2 2 4", "3 1 2 2 4 4" },
            ["4/4 perpetual"] = new[] { "1 1 1 1 1 1 1 1 1 1 1 1 1 1 1 1", "2 1 1 1 1 1 1 2 1 1 1 1 1 1", "1 1 1 1 1 1 1 1 2 2 2 2" },
            ["4/4 dotted"] = new[] { "6 2 6 2", "6 2 4 4", "4 3 1 4 4", "12 2 2", "3 1 3 1 8", "6 2 8", "4 4 6 2" },
            ["4/4 cad"] = new[] { "4 4 8", "8 8", "6 2 8", "4 2 2 8", "12 -4" },
            ["4/4 end"] = new[] { "16", "12 -4", "8 -8" },
            // 3/4 (12 units)
            ["3/4 calm"] = new[] { "12", "8 4", "4 8", "6 2 4", "4 4 4" },
            ["3/4 moderate"] = new[] { "4 4 4", "6 2 4", "4 2 2 4", "2 2 4 4", "8 2 2", "4 4 2 2", "8 4" },
            ["3/4 lively"] = new[] { "2 2 2 2 2 2", "4 2 2 2 2", "2 2 2 2 4", "3 1 4 4", "4 2 2 4" },
            ["3/4 waltz"] = new[] { "8 4", "4 4 4", "10 2", "2 2 8", "6 2 4", "12", "4 8" },
            ["3/4 cad"] = new[] { "8 4", "4 8", "12" },
            ["3/4 end"] = new[] { "12", "8 -4" },
            // 2/4 (8 units)
            ["2/4 moderate"] = new[] { "4 4", "2 2 4", "2 2 2 2", "6 2", "8", "3 1 4", "4 2 2" },
            ["2/4 lively"] = new[] { "2 2 2 2", "1 1 2 2 2", "2 1 1 2 2", "2 2 1 1 2", "4 2 2", "1 1 1 1 2 2" },
            ["2/4 perpetual"] = new[] { "1 1 1 1 1 1 1 1", "2 1 1 1 1 1 1", "1 1 1 1 2 2" },
            ["2/4 dotted"] = new[] { "3 1 3 1", "3 1 4", "6 2", "2 1 1 3 1" },
            ["2/4 cad"] = new[] { "4 4", "2 2 4", "8" },
            ["2/4 end"] = new[] { "8", "4 -4" },
            // 6/8 as two compound beats (12 units of sixteenths)
            ["6/8 calm"] = new[] { "6 6", "12", "8 4", "4 2 6", "6 4 2" },
            ["6/8 moderate"] = new[] { "4 2 4 2", "6 4 2", "4 2 6", "2 2 2 6", "6 2 2 2", "3 1 2 4 2", "4 2 2 2 2" },
            ["6/8 lively"] = new[] { "2 2 2 2 2 2", "4 2 2 2 2", "2 2 2 4 2", "3 1 2 3 1 2" },
            ["6/8 cad"] = new[] { "4 2 6", "6 6", "12" },
            ["6/8 end"] = new[] { "12", "6 -6" },
        };

        public static List<RhythmEv> Parse(string pattern, double start, int unitsPerBeat)
        {
            var res = new List<RhythmEv>();
            var t = start;
            foreach (var tok in pattern.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var u = int.Parse(tok);
                var d = Math.Abs(u) / (double)unitsPerBeat;
                res.Add(new RhythmEv(t, d, u < 0));
                t += d;
            }
            return res;
        }

        public static string Pick(string meter, string feel, Rng rng)
        {
            var key = meter + " " + feel;
            if (!Sets.ContainsKey(key)) key = meter + " moderate";
            if (!Sets.ContainsKey(key)) key = "4/4 moderate";
            return rng.Pick(Sets[key]);
        }
    }
}
