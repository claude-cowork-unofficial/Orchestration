using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public struct MidiEv
    {
        public double Time;
        public byte Channel, Command, Data1, Data2;
        public int Order; // 0 setup/controllers, 1 note-off, 2 note-on

        public MidiEv(double t, int ch, int cmd, int d1, int d2, int order)
        {
            Time = t; Channel = (byte)ch; Command = (byte)cmd; Data1 = (byte)Math.Max(0, Math.Min(127, d1)); Data2 = (byte)Math.Max(0, Math.Min(127, d2)); Order = order;
        }
    }

    public sealed class Performance
    {
        public List<MidiEv> Events = new List<MidiEv>();
        public double Length;       // seconds including the reverb tail
        public string Title = "";
        public string StyleName = "";
        public string Reverb = "hall";
        public double ReverbWet = 0.3;
        public int NoteCount;
        public double GainDb;       // loudness trim for this piece
        public double Humanize = 1; // human feel amount
        public double MusicEnd;     // seconds: when the final chord has sounded (the rest is its hold and the tail)
        public int KeyTonic = -1;
        public bool KeyMinor;
        public int Style = -1;
    }

    public static class Performer
    {
        private static readonly int[] Channels = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 10, 11, 12, 13, 14, 15 };

        public static Performance Render(Score sc, int seed)
        {
            var rng = new Rng(seed ^ 0x5bd1e995);
            var perf = new Performance { Humanize = sc.Humanize, Title = sc.Title, StyleName = sc.StyleName, Reverb = sc.Reverb, ReverbWet = sc.ReverbWet };
            var ev = perf.Events;

            var hum = sc.Humanize;
            // slow, irregular tempo breathing, like a conductor who is never a metronome
            var ph1 = rng.Next() * 6.28; var ph2 = rng.Next() * 6.28; var ph3 = rng.Next() * 6.28;
            var wanderAmt = sc.Jazz ? 0.25 : 1.0; // a jazz rhythm section keeps steady time
            Func<double, double> wander = b => wanderAmt * hum * (0.012 * Math.Sin(b / 7.3 * 6.283 + ph1) + 0.008 * Math.Sin(b / 3.1 * 6.283 + ph2) + 0.006 * Math.Sin(b / 17.0 * 6.283 + ph3));
            // ---- tempo map: integrate seconds per beat
            const double step = 1.0 / 48.0;
            var n = (int)Math.Ceiling((sc.TotalBeats + 16) / step) + 2;
            var secAt = new double[n];
            for (var i = 1; i < n; i++)
            {
                var b = (i - 0.5) * step;
                var f = Math.Max(0.3, sc.TempoFactorAt(b) * (1 + wander(b)));
                secAt[i] = secAt[i - 1] + step * 60.0 / (sc.Tempo * f);
            }
            var swing = sc.SwingRatio > 0.5 ? Math.Min(0.75, sc.SwingRatio) : 0.0;
            double Sec(double beat)
            {
                if (swing > 0)
                {
                    // swung eighths: the off-beat eighth is delayed (long-short)
                    var whole = Math.Floor(beat + 1e-9);
                    var sf = beat - whole;
                    beat = whole + (sf < 0.5 ? sf * 2 * swing : swing + (sf - 0.5) * 2 * (1 - swing));
                }
                if (sc.Lilt && sc.BeatsPerBar == 3)
                {
                    var bar = Math.Floor(beat / 3 + 1e-9);
                    var pos = beat - bar * 3;
                    double w;
                    if (pos < 1) w = pos * 0.9;
                    else if (pos < 2) w = 0.9 + (pos - 1) * 1.1;
                    else w = pos;
                    beat = bar * 3 + w;
                }
                if (beat <= 0) return beat * 60.0 / sc.Tempo;
                var x = beat / step;
                var i0 = (int)Math.Floor(x);
                if (i0 >= n - 1) return secAt[n - 1] + (beat - (n - 1) * step) * 60.0 / sc.Tempo;
                var fr = x - i0;
                return secAt[i0] + (secAt[i0 + 1] - secAt[i0]) * fr;
            }
            var endSec = Sec(sc.TotalBeats);

            // ---- channel assignment (largest parts first so nothing important is dropped)
            var parts = sc.Parts.Where(p => p.Notes.Count > 0).OrderByDescending(p => p.Solo ? 1 : 0).ThenByDescending(p => p.Notes.Count).ToList();
            var kit = parts.FirstOrDefault(p => p.Info.DrumKit);
            parts = parts.Where(p => !p.Info.DrumKit).ToList();
            if (parts.Count > Channels.Length) parts = parts.Take(Channels.Length).ToList();
            if (kit != null) parts.Add(kit);

            const double lead = 0.25; // seconds of silence before the first note
            for (var pi = 0; pi < parts.Count; pi++)
            {
                var part = parts[pi];
                var ch = part.Info.DrumKit ? 9 : Channels[pi];
                var info = part.Info;
                var curTech = (Tech)(-1);
                void SetTech(double t, Tech tech)
                {
                    if (tech == curTech) return;
                    curTech = tech;
                    int bank = info.Bank, prog = info.Program;
                    if (tech == Tech.Legato && info.LegatoProgram >= 0) { bank = info.LegatoBank; prog = info.LegatoProgram; }
                    if (tech == Tech.Pizz && info.PizzProgram >= 0) { bank = info.PizzBank; prog = info.PizzProgram; }
                    ev.Add(new MidiEv(t, ch, 0xB0, 0, bank, 0));
                    ev.Add(new MidiEv(t, ch, 0xC0, prog, 0, 0));
                    var db = info.Gain + (tech == Tech.Pizz ? info.PizzGain : 0) + 20 * Math.Log10(Math.Max(0.05, part.Level));
                    ev.Add(new MidiEv(t, ch, 0xB0, 7, (int)Math.Round(Math.Min(127, 90 * Math.Pow(10, db / 40.0))), 0));
                }
                // setup
                ev.Add(new MidiEv(0, ch, 0xB0, 121, 0, 0));
                var pan = info.Pan + (int)Math.Round(rng.Gauss(2));
                ev.Add(new MidiEv(0, ch, 0xB0, 10, pan, 0));
                ev.Add(new MidiEv(0, ch, 0xB0, 91, (int)Math.Round(info.Reverb * 127), 0));
                ev.Add(new MidiEv(0, ch, 0xB0, 11, 127, 0));
                ev.Add(new MidiEv(0, ch, 0xB0, 64, 0, 0));
                // each section/player is a few cents off perfect pitch, as in a real orchestra (bend range: 2 semitones)
                var cents = (info.Kind == InstKind.Sustained || info.Id == Inst.Guitar || info.Id == Inst.JazzGuitar || info.Id == Inst.UpBass) ? rng.Gauss(3.5 * hum) : 0;
                var bend = Math.Max(0, Math.Min(16383, 8192 + (int)Math.Round(cents * 40.96)));
                ev.Add(new MidiEv(0, ch, 0xE0, bend & 0x7F, bend >> 7, 0));
                void Bend(double t, double c)
                {
                    var bv = Math.Max(0, Math.Min(16383, 8192 + (int)Math.Round((cents + c) * 40.96)));
                    ev.Add(new MidiEv(Math.Max(0, t), ch, 0xE0, bv & 0x7F, bv >> 7, 0));
                }
                var firstTech = part.Notes.OrderBy(x => x.Start).First().Tech;
                SetTech(0, firstTech);

                var sustained = info.Kind == InstKind.Sustained;
                // ---- expression curve for sustained instruments
                if (sustained)
                {
                    var last = -1;
                    var firstBeat = part.Notes.Min(x => x.Start);
                    var lastBeat = part.Notes.Max(x => x.Start + x.Dur) + 4;
                    // long melody notes swell gently (messa di voce) on mostly-melodic parts
                    var melodic = part.Notes.Count(x => x.Melody) * 2 > part.Notes.Count;
                    var swells = melodic ? part.Notes.Where(x => x.Melody && x.Dur >= 1.5 && x.Dur * 60.0 / sc.Tempo >= 1.0).OrderBy(x => x.Start).ToList() : new List<NoteEv>();
                    var si = 0;
                    for (var b = Math.Max(0, firstBeat - 1); b <= lastBeat; b += 0.25)
                    {
                        var d = sc.DynamicAt(b);
                        while (si < swells.Count && swells[si].Start + swells[si].Dur < b) si++;
                        if (si < swells.Count && b >= swells[si].Start && b <= swells[si].Start + swells[si].Dur)
                        {
                            var ph = (b - swells[si].Start) / swells[si].Dur;
                            d += 0.07 * Math.Sin(Math.PI * Math.Min(1, ph * 1.15));
                        }
                        var v = (int)Math.Round(127 * (0.36 + 0.64 * Math.Max(0, Math.Min(1, d))));
                        if (Math.Abs(v - last) >= 1)
                        {
                            ev.Add(new MidiEv(lead + Sec(b), ch, 0xB0, 11, v, 0));
                            last = v;
                        }
                    }
                }

                // ---- notes
                var notes = part.Notes.OrderBy(x => x.Start).ThenBy(x => x.Pitch).ToList();
                var sectionPart = (info.Id >= Inst.Violins1 && info.Id <= Inst.Basses) || info.Id == Inst.Choir || info.Id == Inst.Horn || info.Id == Inst.Trombone;
                var ensembleSigma = hum * (info.Kind == InstKind.Keyboard ? 0.007 : (sectionPart ? 0.013 : 0.010));
                var partOffset = info.Kind == InstKind.Keyboard ? 0 : hum * (rng.Gauss(0.006) + (info.Id == Inst.Basses || info.Id == Inst.Tuba || info.Id == Inst.Celli ? 0.008 : 0));
                if (sc.Jazz)
                {
                    // the bass and the ride sit on top of the beat; horns lay back a little behind it
                    ensembleSigma = hum * (info.DrumKit ? 0.004 : info.Id == Inst.UpBass ? 0.005 : 0.008);
                    partOffset = hum * (info.DrumKit ? 0 : info.Id == Inst.UpBass ? -0.004 : info.Kind == InstKind.Sustained ? 0.012 + rng.Gauss(0.003) : 0.004);
                }
                double drift = 0; // slowly wandering push / lag of this player
                double lastOn = -1;
                var timed = new List<(double on, double off, int pitch, int vel, Tech tech)>();
                // arpeggiated chords: group by onset
                var rollOffsets = new Dictionary<NoteEv, double>();
                foreach (var g in notes.Where(x => x.Arpeggiate).GroupBy(x => Math.Round(x.Start * 96)))
                {
                    var k = 0;
                    foreach (var x in g.OrderBy(x => x.Pitch)) rollOffsets[x] = 0.028 * k++;
                }
                for (var i = 0; i < notes.Count; i++)
                {
                    var x = notes[i];
                    var on = lead + Sec(x.Start);
                    var endBeat = x.Start + x.Dur;
                    var off = lead + Sec(endBeat);
                    var isFinal = endBeat >= sc.TotalBeats - 1e-6;
                    if (isFinal) off += sc.FinalFermata;
                    // humanize
                    if (Math.Abs(x.Start - lastOn) > 1e-6)
                    {
                        drift = 0.88 * drift + rng.Gauss(0.006 * hum);
                        lastOn = x.Start;
                    }
                    on += rng.Gauss(ensembleSigma) + partOffset + (sc.Jazz ? drift * 0.4 : drift);
                    // a breath before each new phrase
                    var barPos = x.Start / sc.BeatsPerBar;
                    if (!sc.Jazz && Math.Abs(barPos - Math.Round(barPos)) < 1e-6 && ((int)Math.Round(barPos)) % 4 == 0 && x.Start > 0) on += 0.018 * hum * (0.5 + rng.Next());
                    if (x.Melody && info.Kind == InstKind.Keyboard) on -= 0.012;
                    if (rollOffsets.TryGetValue(x, out var ro)) on += ro;
                    // articulation
                    var len = off - on;
                    if (x.Tech == Tech.Pizz) len = Math.Min(len, 0.35);
                    else if (x.Staccato) len = Math.Max(0.07, Math.Min(len * 0.45, 0.22));
                    else if (sustained)
                    {
                        // legato overlap into the next melody note, small breath otherwise
                        var next = (i + 1 < notes.Count) ? notes.Skip(i + 1).FirstOrDefault(y => y.Start >= x.Start + x.Dur - 1e-6) : null;
                        var connected = next != null && Math.Abs(next.Start - endBeat) < 1e-6;
                        if (x.Legato && connected && next!.Pitch != x.Pitch) len += 0.045;
                        else if (connected && next!.Pitch == x.Pitch) len -= 0.06;
                        else if (!isFinal) len *= 0.94;
                    }
                    else if (info.Kind == InstKind.Plucked && !sc.Jazz) len = Math.Max(len, 0.6);
                    else if (info.Kind == InstKind.Percussion) len = Math.Max(len, info.DrumKit ? 0.4 : sc.Jazz ? 0.25 : 0.8);
                    if (!isFinal && x.Tech != Tech.Pizz) len *= 1 + rng.Gauss(0.06 * hum);
                    len = Math.Max(0.05, len);
                    // dynamics
                    var dyn = sc.DynamicAt(x.Start);
                    var beatInBar = x.Start - Math.Floor(x.Start / sc.BeatsPerBar + 1e-9) * sc.BeatsPerBar;
                    var metric = Math.Abs(beatInBar) < 1e-6 ? 0.05 : (Math.Abs(beatInBar - Math.Round(beatInBar)) < 1e-6 ? 0.015 : -0.025);
                    var lvl = dyn + x.Accent + metric * (0.6 + 0.4 * rng.Next()) + (x.Melody ? 0.04 : 0) + rng.Gauss(0.015 + 0.035 * hum);
                    lvl = Math.Max(0, Math.Min(1.05, lvl));
                    int vel;
                    if (sustained) vel = (int)Math.Round(127 * (0.34 + 0.6 * lvl));
                    else vel = (int)Math.Round(127 * (0.16 + 0.8 * lvl));
                    vel = Math.Max(12, Math.Min(127, vel));
                    if (x.Vel > 0)
                    {
                        // exact velocity from the part, shaded a little by the section's dynamic and by the player
                        var shade = (dyn - 0.6) * 28 + rng.Gauss(3.0 + 3.0 * hum);
                        vel = (int)Math.Round(Math.Max(8, Math.Min(127, x.Vel + shade)));
                    }
                    if (x.Scoop && len > 0.18)
                    {
                        // bend up into the note from about a quarter tone below
                        var depth = -(30 + 40 * rng.Next());
                        Bend(on - 0.002, depth);
                        Bend(on + 0.03, depth * 0.45);
                        Bend(on + 0.06, depth * 0.12);
                        Bend(on + 0.09, 0);
                    }
                    if (x.Fall && len > 0.2)
                    {
                        // fall off the end of the note
                        var t0 = on + len * 0.55;
                        for (var k = 1; k <= 6; k++) Bend(t0 + (on + len - t0) * k / 6.0, -200.0 * k * k / 36.0);
                        Bend(on + len + 0.02, 0);
                    }

                    if (x.Roll)
                    {
                        // timpani roll: rapid alternating strokes with a crescendo
                        var rate = 0.055;
                        var count = Math.Max(2, (int)((off - on) / rate));
                        for (var k = 0; k < count; k++)
                        {
                            var t = on + k * rate + rng.Gauss(0.004);
                            var cres = 0.75 + 0.35 * k / count;
                            var v = (int)Math.Round(vel * cres * (0.85 + 0.15 * rng.Next()) * (k % 2 == 0 ? 1.0 : 0.92));
                            timed.Add((t, t + 0.5, x.Pitch, Math.Max(10, Math.Min(120, v)), x.Tech));
                        }
                        continue;
                    }
                    if (x.Trill && len > 0.35)
                    {
                        var upper = x.Pitch + 2;
                        var h = sc.HarmonyAt(x.Start);
                        if (h != null && !h.Key.IsScaleTone(upper)) upper = x.Pitch + 1;
                        var rate = 0.075;
                        var t = on;
                        var k = 0;
                        var stop = on + len * 0.78;
                        while (t < stop)
                        {
                            var p = k % 2 == 0 ? upper : x.Pitch;
                            timed.Add((t, t + rate * 1.05, p, Math.Max(12, vel - 6 - (k % 2) * 4), x.Tech));
                            t += rate; k++;
                        }
                        timed.Add((t, on + len, x.Pitch, vel, x.Tech));
                        continue;
                    }
                    if (sc.Grace && x.Melody && x.Dur >= 1 && rng.Chance(0.08) && info.Kind == InstKind.Keyboard)
                    {
                        timed.Add((on - 0.07, on, x.Pitch + 2, Math.Max(12, vel - 18), x.Tech));
                    }
                    timed.Add((on, on + len, x.Pitch, vel, x.Tech));
                }
                // technique (program) switches in time order
                foreach (var t in timed.OrderBy(t => t.on))
                    if (t.tech != curTech) SetTech(Math.Max(0, t.on - 0.0005), t.tech);
                // avoid overlapping notes of the same pitch (a note-off would cut the next one)
                foreach (var grp in timed.GroupBy(t => t.pitch))
                {
                    var arr = grp.OrderBy(t => t.on).ToList();
                    for (var i = 0; i < arr.Count; i++)
                    {
                        var t = arr[i];
                        if (i + 1 < arr.Count && t.off > arr[i + 1].on - 0.004)
                            t.off = Math.Max(t.on + 0.03, arr[i + 1].on - 0.004);
                        ev.Add(new MidiEv(Math.Max(0, t.on), ch, 0x90, t.pitch, t.vel, 2));
                        ev.Add(new MidiEv(Math.Max(0.001, t.off), ch, 0x80, t.pitch, 0, 1));
                        perf.NoteCount++;
                    }
                }

                // ---- sustain pedal following the harmony
                if (part.Pedal)
                {
                    var pFirst = notes.Min(x => x.Start); var pLast = notes.Max(x => x.Start + x.Dur);
                    foreach (var h in sc.Harmony.Where(h => h.End > pFirst && h.Start < pLast))
                    {
                        var t = lead + Sec(h.Start);
                        ev.Add(new MidiEv(Math.Max(0, t - 0.015), ch, 0xB0, 64, 0, 0));
                        ev.Add(new MidiEv(t + 0.06, ch, 0xB0, 64, 110, 0));
                    }
                    ev.Add(new MidiEv(lead + endSec + sc.FinalFermata + 0.6, ch, 0xB0, 64, 0, 0));
                }
            }
            var ordered = ev.Select((e, i) => (e, i)).OrderBy(x => x.e.Time).ThenBy(x => x.e.Order).ThenBy(x => x.i).Select(x => x.e).ToList();
            perf.Events = FixTechOrder(ordered);
            perf.Length = lead + endSec + sc.FinalFermata + 5.0;
            perf.MusicEnd = lead + endSec;
            perf.KeyTonic = sc.Key.Tonic; perf.KeyMinor = sc.Key.Minor;
            return perf;
        }

        // Keeps each bank select paired with its program change and drops redundant switches.
        private static List<MidiEv> FixTechOrder(List<MidiEv> evs)
        {
            var res = new List<MidiEv>(evs.Count);
            var bank = new int[16]; var prog = new int[16];
            for (var i = 0; i < 16; i++) { bank[i] = -1; prog[i] = -1; }
            var pendingBank = new int[16];
            for (var i = 0; i < 16; i++) pendingBank[i] = -1;
            foreach (var e in evs)
            {
                if (e.Command == 0xB0 && e.Data1 == 0) { pendingBank[e.Channel] = e.Data2; continue; }
                if (e.Command == 0xC0)
                {
                    var b = pendingBank[e.Channel] >= 0 ? pendingBank[e.Channel] : bank[e.Channel];
                    if (b == bank[e.Channel] && e.Data1 == prog[e.Channel]) continue;
                    res.Add(new MidiEv(e.Time, e.Channel, 0xB0, 0, b, 0));
                    res.Add(e);
                    bank[e.Channel] = b; prog[e.Channel] = e.Data1;
                    continue;
                }
                res.Add(e);
            }
            return res;
        }
    }
}
