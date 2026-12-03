using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public enum Tex { Block, Pulse8, Pulse16, Alberti, Arpeggio, Waltz, March, HarpSweep, Guitar, Chorale, Gymno, Walking, OffbeatPizz, Drone, Broken }

    public enum BassMode { Sustain, Beats, Waltz, March, Walking, Pulse8, Drone, Gymno, Half }

    public sealed class Layers
    {
        public List<MelNote> Mel = new List<MelNote>();
        public List<MelNote> Mel2 = new List<MelNote>();   // second melodic voice (canon / imitation)
        public List<MelNote> Mel3 = new List<MelNote>();   // third canon voice
        public List<MelNote> Ctr = new List<MelNote>();
        public List<MelNote> Bass = new List<MelNote>();
        public List<(HarmonySlot slot, int[] v)> Pad = new List<(HarmonySlot, int[])>();
        public List<MelNote> Fig = new List<MelNote>();
        public List<MelNote> Timp = new List<MelNote>();   // Trill flag = roll
        public bool FigStaccato;
        public bool PadShort;   // pad chords are short (waltz/march afterbeats)
    }

    public static class TextureGen
    {
        public static void BassLine(List<HarmonySlot> slots, Meter m, BassMode mode, Rng rng, Layers L, int lo = 36, int hi = 55)
        {
            int? prev = L.Bass.LastOrDefault(n => !n.Rest)?.Pitch;
            var barLen = m.BarLen;
            foreach (var s in slots)
            {
                var pc = s.Chord.Bass;
                int pitch;
                if (!prev.HasValue) pitch = Pc.InRange(pc, lo, hi, (lo + hi) / 2 - 2);
                else
                {
                    var c1 = Pc.InRange(pc, lo, hi, prev.Value);
                    var alt = c1 + (c1 > prev.Value ? -12 : 12);
                    pitch = (alt >= lo && alt <= hi && Math.Abs(alt - prev.Value) < Math.Abs(c1 - prev.Value) - 2) ? alt : c1;
                    if (s.CadenceEnd && s.Spec.IsTonic && pitch - 12 >= lo && rng.Chance(0.5)) pitch -= 12;
                }
                var fifth = Pc.InRange(s.Chord.Tones.Length > 2 ? s.Chord.Tones[2] : pc, lo, hi + 5, pitch + 5);
                if (fifth < pitch - 7) fifth += 12;
                if (fifth > pitch + 9) fifth -= 12;
                switch (mode)
                {
                    case BassMode.Sustain:
                    case BassMode.Drone:
                        L.Bass.Add(new MelNote { Start = s.Start, Dur = s.Dur, Pitch = pitch });
                        break;
                    case BassMode.Half:
                        for (var t = s.Start; t < s.End - 1e-6; t += 2)
                            L.Bass.Add(new MelNote { Start = t, Dur = Math.Min(2, s.End - t), Pitch = pitch });
                        break;
                    case BassMode.Beats:
                        for (var t = s.Start; t < s.End - 1e-6; t += 1)
                            L.Bass.Add(new MelNote { Start = t, Dur = 1, Pitch = pitch });
                        break;
                    case BassMode.Pulse8:
                        {
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += 0.5, k++)
                                L.Bass.Add(new MelNote { Start = t, Dur = 0.5, Pitch = (k % 4 == 2 && rng.Chance(0.2)) ? pitch + 12 : pitch });
                            break;
                        }
                    case BassMode.Waltz:
                    case BassMode.Gymno:
                        {
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += barLen, k++)
                            {
                                var p = (k % 2 == 1) ? fifth - (fifth > pitch ? 12 : 0) : pitch;
                                if (p < lo) p += 12;
                                L.Bass.Add(new MelNote { Start = t, Dur = mode == BassMode.Gymno ? Math.Min(barLen, s.End - t) : 1, Pitch = p });
                            }
                            break;
                        }
                    case BassMode.March:
                        {
                            var k = 0;
                            var step = m.BeatsPerBar == 4 ? 2.0 : 1.0;
                            for (var t = s.Start; t < s.End - 1e-6; t += step, k++)
                            {
                                var p = k % 2 == 1 ? (fifth > pitch ? fifth - 12 : fifth) : pitch;
                                if (p < lo) p += 12;
                                L.Bass.Add(new MelNote { Start = t, Dur = Math.Min(1.0, s.End - t), Pitch = p });
                            }
                            break;
                        }
                    case BassMode.Walking:
                        {
                            // eighth-note continuo line: chord tones on beats, passing tones between
                            var tones = s.Chord.Tones;
                            var cur = pitch;
                            for (var t = s.Start; t < s.End - 1e-6; t += 0.5)
                            {
                                var onBeat = Math.Abs(t - Math.Round(t)) < 1e-6;
                                if (Math.Abs(t - s.Start) < 1e-6) cur = pitch;
                                else if (onBeat)
                                {
                                    var tc = rng.Pick(tones);
                                    var c = Pc.InRange(tc, lo, hi + 4, cur + (rng.Chance(0.5) ? 3 : -3));
                                    cur = c;
                                }
                                else
                                {
                                    // passing step towards the next beat's likely target
                                    var dir = rng.Chance(0.5) ? 1 : -1;
                                    var step = s.Key.IsScaleTone(cur + dir * 2) ? 2 : 1;
                                    if (!s.Key.IsScaleTone(cur + dir * step)) step = 1;
                                    var np = cur + dir * step;
                                    if (np < lo || np > hi + 4) np = cur - dir * step;
                                    L.Bass.Add(new MelNote { Start = t, Dur = 0.5, Pitch = np });
                                    cur = np;
                                    continue;
                                }
                                L.Bass.Add(new MelNote { Start = t, Dur = 0.5, Pitch = cur });
                            }
                            break;
                        }
                }
                prev = pitch;
            }
        }

        public static void PadVoices(List<HarmonySlot> slots, Rng rng, Layers L, int voices, int lo, int hi)
        {
            int[]? prev = L.Pad.Count > 0 ? L.Pad[L.Pad.Count - 1].v : null;
            foreach (var s in slots)
            {
                var v = Voicing.Lead(s.Chord, prev, voices, lo, hi, rng);
                L.Pad.Add((s, v));
                prev = v;
            }
        }

        public static void Figuration(Tex tex, List<HarmonySlot> slots, Meter m, double tempo, Rng rng, Layers L, int lo, int hi)
        {
            int[]? prev = null;
            switch (tex)
            {
                case Tex.Alberti:
                    {
                        var unit = tempo > 104 ? 0.5 : 0.25;
                        if (m.Compound) unit = 1.0 / 3.0;
                        foreach (var s in slots)
                        {
                            var v = Voicing.Lead(s.Chord, prev, 3, lo, Math.Min(hi, lo + 16), rng);
                            prev = v;
                            if (v.Length < 3) continue;
                            var pat = new[] { v[0], v[2], v[1], v[2] };
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += unit, k++)
                                L.Fig.Add(new MelNote { Start = t, Dur = unit, Pitch = pat[k % 4] });
                        }
                        break;
                    }
                case Tex.Broken:
                    {
                        var unit = m.Compound ? 1.0 / 3.0 : (tempo > 110 ? 0.5 : 0.25);
                        foreach (var s in slots)
                        {
                            var v = Voicing.Lead(s.Chord, prev, 3, lo, Math.Min(hi, lo + 17), rng);
                            prev = v;
                            if (v.Length < 3) continue;
                            var pat = new[] { v[0], v[1], v[2], v[1] };
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += unit, k++)
                                L.Fig.Add(new MelNote { Start = t, Dur = unit, Pitch = pat[k % 4] });
                        }
                        break;
                    }
                case Tex.Arpeggio:
                    {
                        // wide left-hand arpeggios (nocturne / romantic accompaniment)
                        var unit = m.Compound ? 1.0 / 3.0 : (tempo < 72 ? 0.25 : 0.5);
                        if (m.BeatsPerBar == 3 && !m.Compound) unit = tempo < 80 ? 0.5 : 1.0 / 3.0;
                        foreach (var s in slots)
                        {
                            var bass = Pc.InRange(s.Chord.Bass, lo - 12, lo + 4, lo - 2);
                            var up = new List<int> { bass };
                            var p = bass + 6;
                            while (up.Count < 7 && p < hi)
                            {
                                if (s.Chord.Contains(p) && p - up[up.Count - 1] >= 3) up.Add(p);
                                p++;
                            }
                            var seq = new List<int>(up);
                            for (var i = up.Count - 2; i >= 1; i--) seq.Add(up[i]);
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += unit, k++)
                            {
                                var idx = k % seq.Count;
                                L.Fig.Add(new MelNote { Start = t, Dur = unit, Pitch = seq[idx] });
                            }
                        }
                        break;
                    }
                case Tex.HarpSweep:
                    {
                        var unit = m.Compound ? 1.0 / 6.0 : 0.25;
                        if (tempo < 70) unit = m.Compound ? 1.0 / 3.0 : 1.0 / 3.0;
                        foreach (var s in slots)
                        {
                            var notes = new List<int>();
                            var start = Pc.InRange(s.Chord.Root, lo, lo + 11, lo);
                            for (var p = start; p <= hi && notes.Count < 12; p++) if (s.Chord.Contains(p)) notes.Add(p);
                            var count = (int)Math.Round(Math.Min(s.Dur, 2.0) / unit);
                            count = Math.Max(3, Math.Min(count, notes.Count));
                            for (var i = 0; i < count; i++)
                            {
                                var t = s.Start + i * unit;
                                if (t >= s.End - 1e-6) break;
                                L.Fig.Add(new MelNote { Start = t, Dur = s.End - t, Pitch = notes[i] });
                            }
                            // second sweep for long chords
                            if (s.Dur >= 4 - 1e-6)
                            {
                                var t2 = s.Start + s.Dur / 2;
                                for (var i = 0; i < Math.Min(count, notes.Count); i++)
                                {
                                    var t = t2 + i * unit;
                                    if (t >= s.End - 1e-6) break;
                                    L.Fig.Add(new MelNote { Start = t, Dur = s.End - t, Pitch = notes[Math.Min(notes.Count - 1, i + 1)] });
                                }
                            }
                        }
                        break;
                    }
                case Tex.Guitar:
                    {
                        var unit = m.Compound ? 1.0 / 3.0 : (m.BeatsPerBar == 3 ? 0.5 : (tempo < 80 ? 1.0 / 3.0 : 0.5));
                        foreach (var s in slots)
                        {
                            var v = Voicing.Lead(s.Chord, prev, 3, Math.Max(lo, 55), Math.Min(hi, 72), rng);
                            prev = v;
                            if (v.Length < 3) continue;
                            var pat = new[] { v[0], v[1], v[2], v[1] };
                            var k = 0;
                            for (var t = s.Start; t < s.End - 1e-6; t += unit, k++)
                            {
                                if (Math.Abs(t - Math.Round(t / m.BarLen) * m.BarLen) < 1e-6) { continue; } // thumb plays the bass on the downbeat
                                L.Fig.Add(new MelNote { Start = t, Dur = Math.Min(unit * 2, s.End - t), Pitch = pat[k % 4] });
                            }
                        }
                        break;
                    }
                case Tex.Pulse8:
                case Tex.Pulse16:
                    {
                        var unit = tex == Tex.Pulse16 ? 0.25 : 0.5;
                        if (m.Compound) unit = 1.0 / 3.0;
                        foreach (var s in slots)
                        {
                            var v = Voicing.Lead(s.Chord, prev, 2, lo, hi, rng);
                            prev = v;
                            for (var t = s.Start; t < s.End - 1e-6; t += unit)
                                foreach (var p in v) L.Fig.Add(new MelNote { Start = t, Dur = unit, Pitch = p });
                        }
                        L.FigStaccato = false;
                        break;
                    }
                case Tex.Waltz:
                case Tex.March:
                case Tex.OffbeatPizz:
                case Tex.Gymno:
                    {
                        foreach (var s in slots)
                        {
                            var v = Voicing.Lead(s.Chord, prev, 3, lo, hi, rng);
                            prev = v;
                            for (var bar = Math.Floor(s.Start / m.BarLen) * m.BarLen; bar < s.End - 1e-6; bar += m.BarLen)
                            {
                                IEnumerable<(double off, double dur)> hits;
                                if (tex == Tex.Waltz) hits = new[] { (1.0, 1.0), (2.0, 1.0) };
                                else if (tex == Tex.Gymno) hits = new[] { (1.0, 2.0) };
                                else if (tex == Tex.March) hits = m.BeatsPerBar == 4 ? new[] { (1.0, 1.0), (3.0, 1.0) } : new[] { (0.5, 0.5), (1.5, 0.5) };
                                else hits = Enumerable.Range(0, m.BeatsPerBar).Select(b => (b + 0.5, 0.5));
                                foreach (var (off, dur) in hits)
                                {
                                    var t = bar + off;
                                    if (t < s.Start - 1e-6 || t >= s.End - 1e-6) continue;
                                    foreach (var p in v) L.Fig.Add(new MelNote { Start = t, Dur = dur, Pitch = p });
                                }
                            }
                        }
                        L.FigStaccato = tex != Tex.Gymno;
                        break;
                    }
                default:
                    break;
            }
        }
    }
}
