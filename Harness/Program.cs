using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MeltySynth;
using Orchestrion.Audio;
using Orchestrion.Music;

static class P
{
    static SoundFont LoadBank(string path)
    {
        using var fs = File.OpenRead(path);
        return BankLoader.Load(fs);
    }

    static void WriteWav(string path, float[] l, float[] r, int n, int sr)
    {
        using var bw = new BinaryWriter(File.Create(path));
        bw.Write("RIFF".ToCharArray()); bw.Write(36 + n * 4); bw.Write("WAVE".ToCharArray());
        bw.Write("fmt ".ToCharArray()); bw.Write(16); bw.Write((short)1); bw.Write((short)2); bw.Write(sr); bw.Write(sr * 4); bw.Write((short)4); bw.Write((short)16);
        bw.Write("data".ToCharArray()); bw.Write(n * 4);
        for (var i = 0; i < n; i++)
        {
            bw.Write((short)Math.Round(Math.Max(-1, Math.Min(1, l[i])) * 32767));
            bw.Write((short)Math.Round(Math.Max(-1, Math.Min(1, r[i])) * 32767));
        }
    }

    static int Main(string[] args)
    {
        var mode = args[0];
        if (mode == "compose")
        {
            var seeds = args.Length > 1 ? int.Parse(args[1]) : 10;
            var errors = 0;
            var sw = Stopwatch.StartNew();
            for (var s = 0; s < StyleDef.All.Count; s++)
            {
                foreach (var full in new[] { true, false })
                {
                    double totalLen = 0; int notes = 0; int parts = 0; long ms = 0;
                    for (var seed = 1; seed <= seeds; seed++)
                    {
                        try
                        {
                            var t0 = sw.ElapsedMilliseconds;
                            var sc = Composer.Compose(StyleDef.All[s], seed * 1000 + s, full);
                            var perf = Performer.Render(sc, seed);
                            ms += sw.ElapsedMilliseconds - t0;
                            totalLen += perf.Length; notes += perf.NoteCount; parts = Math.Max(parts, sc.Parts.Count(p => p.Notes.Count > 0));
                            // sanity checks
                            for (var i = 1; i < perf.Events.Count; i++) if (perf.Events[i].Time < perf.Events[i - 1].Time) throw new Exception("events unsorted");
                            foreach (var p in sc.Parts)
                                foreach (var n in p.Notes)
                                    if (n.Pitch < p.Info.Lo - 12 || n.Pitch > p.Info.Hi + 12 || n.Dur <= 0) throw new Exception($"bad note {p.Inst} {n.Pitch} {n.Dur}");
                            if (seed == 1 && args.Length > 2) Console.WriteLine("   " + sc.Title + "  parts: " + string.Join(",", sc.Parts.Where(p => p.Notes.Count > 0).Select(p => p.Inst + p.Tag + ":" + p.Notes.Count)));
                        }
                        catch (Exception ex)
                        {
                            errors++;
                            Console.WriteLine($"ERROR style {StyleDef.All[s].Name} full={full} seed={seed}: {ex.GetType().Name} {ex.Message}\n{ex.StackTrace?.Split('\n').FirstOrDefault()}");
                        }
                    }
                    Console.WriteLine($"{StyleDef.All[s].Name,-26} full={full,-5} avgLen={totalLen / seeds,6:0.0}s notes/piece={notes / seeds,6} maxParts={parts} ms/piece={ms / seeds}");
                }
            }
            Console.WriteLine($"errors: {errors}");
            return errors == 0 ? 0 : 1;
        }
        if (mode == "render")
        {
            // render <bank> <style> <full> <seconds> <out.wav> [seed]
            var sf = LoadBank(args[1]);
            var style = int.Parse(args[2]); var full = bool.Parse(args[3]); var secs = double.Parse(args[4]);
            var seed = args.Length > 6 ? int.Parse(args[6]) : 1;
            var perf = MusicEngine.Build(style, full, seed);
            Console.WriteLine(perf.Title + $"  length {perf.Length:0.0}s notes {perf.NoteCount}");
            var eng = new MusicEngine(sf);
            var total = (int)(Math.Min(secs, perf.Length) * MusicEngine.SampleRate);
            var L = new float[total]; var R = new float[total];
            eng.SelectStyle(style);
            // swap in our deterministic piece
            typeof(MusicEngine).GetField("pending", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .SetValue(eng, System.Threading.Tasks.Task.FromResult(perf));
            var chunk = 4096; var pos = 0;
            var bl = new float[chunk]; var br = new float[chunk];
            var sw = Stopwatch.StartNew();
            while (pos < total)
            {
                var n = Math.Min(chunk, total - pos);
                eng.Render(bl, br, n);
                Array.Copy(bl, 0, L, pos, n); Array.Copy(br, 0, R, pos, n);
                pos += n;
            }
            var rt = total / (double)MusicEngine.SampleRate / sw.Elapsed.TotalSeconds;
            double sum = 0; float peak = 0; int clipped = 0;
            for (var i = 0; i < total; i++) { sum += L[i] * L[i] + R[i] * R[i]; peak = Math.Max(peak, Math.Max(Math.Abs(L[i]), Math.Abs(R[i]))); if (Math.Abs(L[i]) > 0.88f) clipped++; }
            var rms = Math.Sqrt(sum / (2.0 * total));
            Console.WriteLine($"rendered {total / 48000.0:0.0}s at {rt:0.0}x realtime; RMS {20 * Math.Log10(rms + 1e-12):0.0} dBFS, peak {20 * Math.Log10(peak + 1e-12):0.0} dBFS, limited samples {clipped}");
            WriteWav(args[5], L, R, total, MusicEngine.SampleRate);
            return 0;
        }
        if (mode == "calib")
        {
            // play one mf note per instrument and measure its level
            var sf = LoadBank(args[1]);
            foreach (var info in InstInfo.All.Values)
            {
                foreach (var tech in new[] { Tech.Normal, Tech.Legato, Tech.Pizz })
                {
                    if (tech == Tech.Legato && info.LegatoProgram < 0) continue;
                    if (tech == Tech.Pizz && info.PizzProgram < 0) continue;
                    var synth = new Synthesizer(sf, new SynthesizerSettings(48000) { EnableReverbAndChorus = false, MaximumPolyphony = 64 });
                    int bank = info.Bank, prog = info.Program;
                    if (tech == Tech.Legato) { bank = info.LegatoBank; prog = info.LegatoProgram; }
                    if (tech == Tech.Pizz) { bank = info.PizzBank; prog = info.PizzProgram; }
                    synth.ProcessMidiMessage(0, 0xB0, 0, bank);
                    synth.ProcessMidiMessage(0, 0xC0, prog, 0);
                    var pitch = (info.SweetLo + info.SweetHi) / 2;
                    var n = 48000 * 2;
                    var l = new float[n]; var r = new float[n]; var sl = new float[n]; var sr = new float[n];
                    synth.NoteOn(0, pitch, 90);
                    synth.Render(l, r, sl, sr, 0, n);
                    double e = 0; float pk = 0;
                    var win = tech == Tech.Pizz || info.Kind != InstKind.Sustained ? 24000 : 48000;
                    for (var i = 0; i < win; i++) { e += l[i] * l[i] + r[i] * r[i]; pk = Math.Max(pk, Math.Abs(l[i])); }
                    var rms = Math.Sqrt(e / (2 * win));
                    Console.WriteLine($"{info.Id,-14} {tech,-7} pitch {pitch} rms {20 * Math.Log10(rms + 1e-12),6:0.0} dB peak {20 * Math.Log10(pk + 1e-12),6:0.0} dB");
                }
            }
            return 0;
        }
        if (mode == "nan")
        {
            var sf = LoadBank(args[1]);
            var style = int.Parse(args[2]); var full = bool.Parse(args[3]); var seed = int.Parse(args[4]);
            var perf = MusicEngine.Build(style, full, seed);
            var synth = new Synthesizer(sf, new SynthesizerSettings(48000) { EnableReverbAndChorus = false, MaximumPolyphony = 400 });
            var l = new float[64]; var r = new float[64]; var sl = new float[64]; var sr2 = new float[64];
            var ei = 0; double t = 0; var recent = new List<MidiEv>();
            while (t < perf.Length)
            {
                var te = t + 64 / 48000.0;
                while (ei < perf.Events.Count && perf.Events[ei].Time < te) { var e = perf.Events[ei++]; synth.ProcessMidiMessage(e.Channel, e.Command, e.Data1, e.Data2); recent.Add(e); if (recent.Count > 12) recent.RemoveAt(0); }
                synth.Render(l, r, sl, sr2, 0, 64);
                if (l.Any(float.IsNaN) || r.Any(float.IsNaN))
                {
                    Console.WriteLine($"NaN at {t:0.000}s");
                    foreach (var e in recent) Console.WriteLine($"  {e.Time:0.000} ch{e.Channel} {e.Command:X2} {e.Data1} {e.Data2}");
                    return 1;
                }
                t = te;
            }
            Console.WriteLine("no NaN");
            return 0;
        }
        if (mode == "mods")
        {
            var sf = LoadBank(args[1]);
            int bank = int.Parse(args[2]), prog = int.Parse(args[3]), key = int.Parse(args[4]), vel = int.Parse(args[5]);
            var preset = sf.Presets.First(p => p.BankNumber == bank && p.PatchNumber == prog);
            foreach (var pr in preset.RegionArray)
            {
                if (!pr.Contains(key, vel)) continue;
                foreach (var ir in pr.Instrument.RegionArray)
                {
                    if (!ir.Contains(key, vel)) continue;
                    var off = new int[61];
                    ModulatorEval.Accumulate(ir.Modulators, key, vel, off);
                    ModulatorEval.Accumulate(pr.Modulators, key, vel, off);
                    Console.WriteLine($"region sample {ir.Sample.Name}");
                    foreach (var m in ir.Modulators) Console.WriteLine($"   imod src {m.Source} dst {m.Destination} amt {m.Amount} amtsrc {m.AmountSource} tr {m.Transform}");
                    foreach (var m in pr.Modulators) Console.WriteLine($"   pmod src {m.Source} dst {m.Destination} amt {m.Amount} amtsrc {m.AmountSource} tr {m.Transform}");
                    for (var g = 0; g < 61; g++) if (off[g] != 0) Console.WriteLine($"   gen {(GeneratorType)g} base {ir[(GeneratorType)g] + pr[(GeneratorType)g]} + {off[g]}");
                }
            }
            return 0;
        }
        if (mode == "analyze")
        {
            var seeds = int.Parse(args[1]);
            for (var st = 0; st < StyleDef.All.Count; st++)
            {
                foreach (var full in new[] { true, false })
                {
                    long strong = 0, strongBad = 0, vert = 0, vertBad = 0; int maxPoly = 0; double maxLeap = 0; long leaps = 0, mel = 0;
                    for (var seed = 1; seed <= seeds; seed++)
                    {
                        var sc = Composer.Compose(StyleDef.All[st], seed * 31 + st, full);
                        foreach (var p in sc.Parts)
                        {
                            var notes = p.Notes.OrderBy(n => n.Start).ToList();
                            NoteEv? prev = null;
                            foreach (var n in notes)
                            {
                                if (!n.Melody) continue;
                                mel++;
                                if (prev != null && Math.Abs(n.Pitch - prev.Pitch) > 9 && n.Start - (prev.Start + prev.Dur) < 0.01) leaps++;
                                prev = n;
                                var b = n.Start % sc.BeatsPerBar;
                                if (Math.Abs(b) < 1e-6 || n.Dur >= 1)
                                {
                                    var h = sc.HarmonyAt(n.Start + 1e-6);
                                    strong++;
                                    if (h != null && !h.Chord.Contains(n.Pitch)) strongBad++;
                                }
                            }
                        }
                        // vertical check on every downbeat
                        for (double t = 0; t < sc.TotalBeats; t += sc.BeatsPerBar)
                        {
                            var h = sc.HarmonyAt(t + 1e-6); if (h == null) continue;
                            var sounding = sc.Parts.SelectMany(p => p.Notes.Where(n => n.Start <= t + 1e-6 && n.Start + n.Dur > t + 1e-6 && p.Inst != Inst.Timpani)).ToList();
                            maxPoly = Math.Max(maxPoly, sounding.Count);
                            foreach (var n in sounding) { vert++; if (!h.Chord.Contains(n.Pitch)) vertBad++; }
                        }
                    }
                    Console.WriteLine($"{StyleDef.All[st].Name,-26} full={full,-5} melody strong non-chord {100.0 * strongBad / Math.Max(1, strong),5:0.0}%  downbeat non-chord {100.0 * vertBad / Math.Max(1, vert),5:0.0}%  big leaps {100.0 * leaps / Math.Max(1, mel),4:0.0}%  max notes {maxPoly}");
                }
            }
            return 0;
        }
        if (mode == "measure")
        {
            var sf = LoadBank(args[1]);
            var seed = int.Parse(args[2]);
            var from = args.Length > 3 ? int.Parse(args[3]) : 0;
            var to = args.Length > 4 ? int.Parse(args[4]) : StyleDef.All.Count - 1;
            for (var st = from; st <= to; st++)
            {
                foreach (var full in new[] { true, false })
                {
                    var stl = StyleDef.All[st];
                    if (!full && stl.Chamber == stl.Orchestral) continue;
                    var perf = MusicEngine.Build(st, full, seed);
                    var eng = new MusicEngine(sf);
                    typeof(MusicEngine).GetField("pending", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(eng, System.Threading.Tasks.Task.FromResult(perf));
                    typeof(MusicEngine).GetField("pendingStyle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(eng, st);
                    var total = (int)(perf.Length * 48000);
                    var bl = new float[4800]; var br = new float[4800];
                    var wins = new List<double>(); float peak = 0;
                    for (var pos = 0; pos + 4800 <= total; pos += 4800)
                    {
                        eng.Render(bl, br, 4800);
                        double e = 0; for (var i = 0; i < 4800; i++) { e += bl[i] * bl[i] + br[i] * br[i]; peak = Math.Max(peak, Math.Max(Math.Abs(bl[i]), Math.Abs(br[i]))); }
                        wins.Add(e / 9600);
                    }
                    wins.Sort();
                    var loud = wins.Skip(wins.Count / 2).Average();
                    var all = wins.Average();
                    Console.WriteLine($"{st,2} {stl.Name,-26} full={full,-5} len {perf.Length,5:0}s  RMS {10 * Math.Log10(all + 1e-12),6:0.0}  loudHalf {10 * Math.Log10(loud + 1e-12),6:0.0}  top5% {10 * Math.Log10(wins[(int)(wins.Count * 0.95)] + 1e-12),6:0.0}  peak {20 * Math.Log10(peak + 1e-12),5:0.0}");
                }
            }
            return 0;
        }
        if (mode == "cont")
        {
            // cont <bank> <styleOrShuffle> <seconds> <out.wav> <continuous>: real engine, pieces back to back
            var sf = LoadBank(args[1]);
            var style = int.Parse(args[2]); var secs = double.Parse(args[3]);
            var eng = new MusicEngine(sf);
            eng.Continuous = bool.Parse(args[5]);
            if (args.Length > 6) eng.SetOptions(new PieceOptions { LengthScale = double.Parse(args[6]) });
            eng.SelectStyle(style);
            eng.NowPlayingChanged += t => Console.WriteLine($"  now: {t}");
            var total = (int)(secs * 48000);
            var L = new float[total]; var R = new float[total];
            var chunk = 2048; var bl = new float[chunk]; var br = new float[chunk];
            var sw = Stopwatch.StartNew();
            var quiet = 0; var maxQuiet = 0; var started = false;
            for (var pos = 0; pos < total; pos += chunk)
            {
                var n = Math.Min(chunk, total - pos);
                eng.Render(bl, br, n);
                // the engine composes on a worker thread; give it real time to finish like a live player would
                if (!started) System.Threading.Thread.Sleep(2);
                Array.Copy(bl, 0, L, pos, n); Array.Copy(br, 0, R, pos, n);
                double e = 0; for (var i = 0; i < n; i++) e += bl[i] * bl[i];
                var db = 10 * Math.Log10(e / n + 1e-12);
                if (db > -60) started = true;
                if (started) { if (db < -60) { quiet += n; maxQuiet = Math.Max(maxQuiet, quiet); } else quiet = 0; }
            }
            Console.WriteLine($"rendered {secs}s at {secs / sw.Elapsed.TotalSeconds:0.0}x realtime; longest silence after start {maxQuiet / 48000.0:0.00}s; pieces {eng.PieceNumber}");
            WriteWav(args[4], L, R, total, 48000);
            return 0;
        }
        if (mode == "dump")
        {
            // dump <style> <full> <seed> <fromBeat> <toBeat>
            var style = int.Parse(args[1]); var full = bool.Parse(args[2]); var seed = int.Parse(args[3]);
            double from = double.Parse(args[4]), to = double.Parse(args[5]);
            var sc = Composer.Compose(StyleDef.All[style], seed, full);
            Console.WriteLine(sc.Title + $"  total beats {sc.TotalBeats}");
            string N(int p) => Pc.SharpNames[Pc.Mod12(p)] + (p / 12 - 1);
            foreach (var part in sc.Parts.Where(p => p.Notes.Count > 0))
            {
                var ns = part.Notes.Where(n => n.Start >= from && n.Start < to).OrderBy(n => n.Start).ThenBy(n => n.Pitch).ToList();
                Console.WriteLine($"-- {part.Inst}{part.Tag} ({ns.Count})");
                Console.WriteLine(string.Join(" ", ns.GroupBy(n => n.Start).Select(g => $"{g.Key:0.##}:{string.Join("/", g.Select(n => N(n.Pitch)))}" + (g.First().Dur != 0.5 ? $"({g.First().Dur:0.##})" : ""))));
            }
            return 0;
        }
        if (mode == "stems")
        {
            // stems <bank> <style> <full> <seed>: loudness of each channel on its own
            var sf = LoadBank(args[1]);
            var style = int.Parse(args[2]); var full = bool.Parse(args[3]); var seed = int.Parse(args[4]);
            var perf = MusicEngine.Build(style, full, seed);
            Console.WriteLine(perf.Title);
            var chans = perf.Events.Select(e => (int)e.Channel).Distinct().OrderBy(x => x).ToList();
            foreach (var ch in chans)
            {
                var synth = new Synthesizer(sf, new SynthesizerSettings(48000) { EnableReverbAndChorus = false, MaximumPolyphony = 256 });
                var evs = perf.Events.Where(e => e.Channel == ch).ToList();
                var prog = evs.FirstOrDefault(e => e.Command == 0xC0).Data1;
                var total = (int)(Math.Min(perf.Length, 120) * 48000);
                var blk = 480; var l = new float[blk]; var r = new float[blk]; var sl = new float[blk]; var sr2 = new float[blk];
                int ei = 0; double e2 = 0; float pk = 0; int notes = evs.Count(e => e.Command == 0x90);
                for (var pos = 0; pos < total; pos += blk)
                {
                    var tEnd = (pos + blk) / 48000.0;
                    while (ei < evs.Count && evs[ei].Time < tEnd) { var e = evs[ei++]; synth.ProcessMidiMessage(e.Channel, e.Command, e.Data1, e.Data2); }
                    synth.Render(l, r, sl, sr2, 0, blk);
                    for (var i = 0; i < blk; i++) { e2 += l[i] * l[i] + r[i] * r[i]; pk = Math.Max(pk, Math.Abs(l[i])); }
                }
                Console.WriteLine($"ch {ch,2} prog {prog,3} notes {notes,5}  rms {10 * Math.Log10(e2 / (2.0 * total) + 1e-12),6:0.0} dB  peak {20 * Math.Log10(pk + 1e-12),6:0.0}");
            }
            return 0;
        }
        if (mode == "opts")
        {
            var err = 0;
            foreach (var o in new[] { new PieceOptions { TempoScale = 0.7, Energy = -1, Mode = 1, LengthScale = 0.6 }, new PieceOptions { TempoScale = 1.4, Energy = 1, Mode = 2, LengthScale = 1.7 } })
                for (var st = 0; st < StyleDef.All.Count; st++)
                    foreach (var full in new[] { true, false })
                        for (var seed = 1; seed <= 3; seed++)
                            try { var p = MusicEngine.Build(st, full, seed * 97 + st, o); if (p.NoteCount == 0) throw new Exception("empty"); }
                            catch (Exception ex) { err++; Console.WriteLine($"{StyleDef.All[st].Name} {full} {ex.GetBaseException().Message}"); }
            Console.WriteLine("errors " + err);
            return err;
        }
        if (mode == "irtest")
        {
            foreach (var pr in new[] { "hall", "chamber", "cathedral" })
            {
                var rv = new ConvolutionReverb();
                rv.Load(pr, 48000);
                var n = 48000 * 3;
                var a = new float[n]; var b = new float[n]; var oa = new float[n]; var ob = new float[n];
                a[100] = 1; b[100] = 1;
                rv.Process(a, b, oa, ob, 0, n);
                var nan = oa.Count(float.IsNaN) + ob.Count(float.IsNaN);
                double e = 0; foreach (var v in oa) e += v * v;
                Console.WriteLine($"{pr}: nan {nan} energy {e:0.000} max {oa.Max(Math.Abs):0.000}");
            }
            return 0;
        }
        return 2;
    }
}
