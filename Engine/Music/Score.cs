using System;
using System.Collections.Generic;
using System.Linq;

namespace Orchestrion.Music
{
    public enum Inst
    {
        Piano, Harpsichord, Celesta, Glockenspiel, MusicBox, Bells, Organ, Guitar,
        SoloViolin, SoloViola, SoloCello, Harp, Timpani, Choir, Oohs,
        Trumpet, Trombone, Tuba, Horn, Oboe, EnglishHorn, Bassoon, Clarinet, Piccolo, Flute,
        Violins1, Violins2, Violas, Celli, Basses,
        AltoSax, TenorSax, BariSax, MutedTrumpet, Vibes, JazzGuitar, UpBass, Drums, Brushes
    }

    public enum Tech { Normal, Legato, Pizz }

    public enum InstKind { Keyboard, Plucked, Sustained, Percussion }

    public sealed class InstInfo
    {
        public Inst Id;
        public string Name = "";
        public int Bank, Program;
        public int LegatoBank = -1, LegatoProgram = -1;
        public int PizzBank = -1, PizzProgram = -1;
        public int Lo, Hi;          // usable range
        public int SweetLo, SweetHi; // most idiomatic range for melody
        public int Pan = 64;        // 0..127
        public double Reverb = 0.4; // 0..1 send
        public double Gain = 0.0;   // loudness trim (dB)
        public double PizzGain = 4.0; // extra trim for pizzicato (dB)
        public InstKind Kind;
        public bool Monophonic;
        public bool DrumKit;        // plays on the percussion channel

        public static readonly Dictionary<Inst, InstInfo> All = Build();

        private static InstInfo I(Inst id, string name, int bank, int prog, int lo, int hi, int slo, int shi, int pan, double rev, double gainDb, InstKind kind, bool mono)
            => new InstInfo { Id = id, Name = name, Bank = bank, Program = prog, Lo = lo, Hi = hi, SweetLo = slo, SweetHi = shi, Pan = pan, Reverb = rev, Gain = gainDb, Kind = kind, Monophonic = mono };

        private static Dictionary<Inst, InstInfo> Build()
        {
            var d = new Dictionary<Inst, InstInfo>();
            void Add(InstInfo i) => d[i.Id] = i;
            Add(I(Inst.Piano, "Grand Piano", 0, 0, 21, 108, 55, 88, 64, 0.32, 1.9, InstKind.Keyboard, false));
            Add(I(Inst.Harpsichord, "Harpsichord", 0, 6, 29, 89, 60, 84, 64, 0.30, 5.5, InstKind.Keyboard, false));
            Add(I(Inst.Celesta, "Celesta", 0, 8, 60, 108, 72, 96, 58, 0.45, 1.2, InstKind.Keyboard, false));
            Add(I(Inst.Glockenspiel, "Glockenspiel", 0, 9, 79, 108, 79, 100, 70, 0.45, 5.0, InstKind.Percussion, false));
            Add(I(Inst.MusicBox, "Music Box", 0, 10, 60, 100, 72, 96, 64, 0.40, 4.0, InstKind.Keyboard, false));
            Add(I(Inst.Bells, "Tubular Bells", 0, 14, 60, 77, 60, 77, 76, 0.55, 2.6, InstKind.Percussion, false));
            Add(I(Inst.Organ, "Pipe Organ", 0, 19, 24, 96, 60, 84, 64, 0.60, 2.7, InstKind.Sustained, false));
            Add(I(Inst.Guitar, "Classical Guitar", 0, 24, 40, 83, 55, 79, 64, 0.30, 2.2, InstKind.Plucked, false));
            Add(I(Inst.SoloViolin, "Solo Violin", 0, 40, 55, 100, 62, 91, 58, 0.32, 1.6, InstKind.Sustained, true));
            Add(I(Inst.SoloViola, "Solo Viola", 0, 41, 48, 88, 55, 79, 66, 0.32, 3.7, InstKind.Sustained, true));
            Add(I(Inst.SoloCello, "Solo Cello", 0, 42, 36, 81, 45, 72, 70, 0.32, 0.5, InstKind.Sustained, true));
            Add(I(Inst.Harp, "Harp", 0, 46, 24, 103, 48, 91, 30, 0.45, -2.1, InstKind.Plucked, false));
            Add(I(Inst.Timpani, "Timpani", 0, 47, 38, 57, 38, 57, 60, 0.55, 0.0, InstKind.Percussion, false));
            Add(I(Inst.Choir, "Choir", 0, 52, 43, 81, 55, 76, 64, 0.55, 4.1, InstKind.Sustained, false));
            Add(I(Inst.Oohs, "Voices", 0, 53, 48, 79, 55, 76, 64, 0.55, 1.9, InstKind.Sustained, false));
            Add(I(Inst.Trumpet, "Trumpets", 0, 56, 55, 82, 62, 79, 78, 0.50, 1.0, InstKind.Sustained, true));
            Add(I(Inst.Trombone, "Trombones", 0, 57, 40, 72, 45, 67, 88, 0.50, 1.2, InstKind.Sustained, false));
            Add(I(Inst.Tuba, "Tuba", 0, 58, 28, 58, 33, 53, 96, 0.50, 1.6, InstKind.Sustained, true));
            Add(I(Inst.Horn, "French Horns", 0, 60, 41, 77, 50, 72, 42, 0.55, 0.0, InstKind.Sustained, false));
            Add(I(Inst.Oboe, "Oboe", 0, 68, 58, 91, 62, 86, 68, 0.42, -4.9, InstKind.Sustained, true));
            Add(I(Inst.EnglishHorn, "English Horn", 0, 69, 52, 81, 57, 76, 70, 0.42, -0.4, InstKind.Sustained, true));
            Add(I(Inst.Bassoon, "Bassoon", 0, 70, 34, 72, 41, 65, 74, 0.42, -3.0, InstKind.Sustained, true));
            Add(I(Inst.Clarinet, "Clarinet", 0, 71, 50, 91, 55, 84, 56, 0.42, -3.4, InstKind.Sustained, true));
            Add(I(Inst.Piccolo, "Piccolo", 0, 72, 74, 105, 79, 100, 60, 0.42, -6.3, InstKind.Sustained, true));
            Add(I(Inst.Flute, "Flute", 0, 73, 60, 96, 67, 91, 58, 0.42, -7.1, InstKind.Sustained, true));
            InstInfo S(Inst id, string name, int bank, int lo, int hi, int slo, int shi, int pan) =>
                new InstInfo { Id = id, Name = name, Bank = bank, Program = 48, LegatoBank = bank, LegatoProgram = 49, PizzBank = bank, PizzProgram = 45, Lo = lo, Hi = hi, SweetLo = slo, SweetHi = shi, Pan = pan, Reverb = 0.42, Gain = 0.0, Kind = InstKind.Sustained, Monophonic = false };
            Add(S(Inst.Violins1, "Violins I", 20, 55, 98, 64, 91, 30));
            Add(S(Inst.Violins2, "Violins II", 25, 55, 93, 60, 84, 48));
            { var v = S(Inst.Violas, "Violas", 30, 48, 86, 53, 76, 78); v.Gain = 1.0; Add(v); }
            Add(S(Inst.Celli, "Celli", 40, 36, 79, 43, 72, 92));
            Add(S(Inst.Basses, "Basses", 50, 24, 62, 28, 52, 104));
            // jazz
            Add(I(Inst.AltoSax, "Alto Sax", 0, 65, 49, 81, 58, 77, 54, 0.30, -1.5, InstKind.Sustained, true));
            Add(I(Inst.TenorSax, "Tenor Sax", 0, 66, 44, 76, 51, 72, 70, 0.30, -1.0, InstKind.Sustained, true));
            Add(I(Inst.BariSax, "Baritone Sax", 0, 67, 36, 69, 41, 60, 76, 0.28, 2.0, InstKind.Sustained, true));
            Add(I(Inst.MutedTrumpet, "Muted Trumpet", 0, 59, 54, 82, 62, 77, 56, 0.32, 1.5, InstKind.Sustained, true));
            Add(I(Inst.Vibes, "Vibraphone", 0, 11, 53, 89, 60, 84, 46, 0.32, 0.0, InstKind.Percussion, false));
            Add(I(Inst.JazzGuitar, "Jazz Guitar", 0, 26, 40, 84, 55, 79, 40, 0.26, -0.5, InstKind.Plucked, false));
            Add(I(Inst.UpBass, "Double Bass", 0, 32, 28, 60, 31, 52, 70, 0.20, -6.0, InstKind.Plucked, true));
            { var k = I(Inst.Drums, "Drums", 0, 32, 27, 87, 27, 87, 64, 0.22, 0.0, InstKind.Percussion, false); k.DrumKit = true; Add(k); }
            { var k = I(Inst.Brushes, "Brushes", 0, 40, 27, 87, 27, 87, 64, 0.24, 6.0, InstKind.Percussion, false); k.DrumKit = true; Add(k); }
            return d;
        }
    }

    public sealed class NoteEv
    {
        public double Start;   // beats
        public double Dur;     // beats
        public int Pitch;
        public double Accent;  // additive dynamic accent (-0.3 .. +0.3)
        public bool Staccato;
        public bool Legato;
        public bool Trill;
        public bool Roll;      // percussion roll
        public bool Arpeggiate; // roll a chord (keyboard/harp)
        public bool Melody;    // melodic voice (gets a little lead in time and level)
        public Tech Tech = Tech.Normal;
        public int Vel;        // exact velocity (jazz rhythm section); 0 = from dynamics
        public bool Scoop;     // horn bends up into the note
        public bool Fall;      // horn falls off the end of the note
        public NoteEv Clone() => (NoteEv)MemberwiseClone();
    }

    public sealed class Part
    {
        public Inst Inst;
        public string Tag = "";
        public double Level = 1.0;          // balance trim inside the arrangement
        public List<NoteEv> Notes = new List<NoteEv>();
        public bool Pedal;                  // sustain pedal following the harmony (keyboards)
        public bool Solo;                   // featured soloist
        public InstInfo Info => InstInfo.All[Inst];

        public NoteEv Add(double start, double dur, int pitch, double accent = 0, bool melody = false)
        {
            var n = new NoteEv { Start = start, Dur = dur, Pitch = pitch, Accent = accent, Melody = melody };
            Notes.Add(n);
            return n;
        }
    }

    public sealed class HarmonySlot
    {
        public double Start, Dur;
        public Chord Chord = new Chord();
        public ChordSpec Spec;
        public Key Key = new Key(0, false);
        public bool CadenceEnd;
        public double End => Start + Dur;
    }

    public sealed class Score
    {
        public string StyleName = "";
        public string Title = "";
        public Key Key = new Key(0, false);
        public double Tempo = 100;          // beats per minute
        public int BeatsPerBar = 4;
        public int Subdiv = 2;              // 2 = simple meter, 3 = compound
        public double TotalBeats;
        public List<Part> Parts = new List<Part>();
        public List<HarmonySlot> Harmony = new List<HarmonySlot>();
        public List<(double beat, double level)> Dynamics = new List<(double, double)>();
        public List<(double beat, double factor)> TempoCurve = new List<(double, double)>();
        public double Rubato;               // 0..1
        public double Swing;                // humanization spread
        public double FinalFermata = 2.0;   // seconds of extra hold on the last chord
        public string Reverb = "hall";
        public double ReverbWet = 0.3;
        public bool Lilt;                   // Viennese waltz: second beat slightly early
        public bool Grace;                  // romantic grace notes in the melody
        public double Humanize = 1.0;       // amount of human timing, dynamics and tuning variation
        public double SwingRatio;           // 0 = straight; 0.5..0.7 = swung eighths (long-short)
        public bool Jazz;                   // steady time, no phrase breaths, laid-back soloists
        public int Style = -1;              // index of the style (set by the engine)

        public Part GetPart(Inst inst)
        {
            var p = Parts.FirstOrDefault(x => x.Inst == inst);
            if (p == null) { p = new Part { Inst = inst }; Parts.Add(p); }
            return p;
        }

        public double DynamicAt(double beat)
        {
            if (Dynamics.Count == 0) return 0.6;
            if (beat <= Dynamics[0].beat) return Dynamics[0].level;
            for (var i = 1; i < Dynamics.Count; i++)
            {
                if (beat <= Dynamics[i].beat)
                {
                    var a = Dynamics[i - 1]; var b = Dynamics[i];
                    var t = (beat - a.beat) / Math.Max(1e-9, b.beat - a.beat);
                    return a.level + (b.level - a.level) * t;
                }
            }
            return Dynamics[Dynamics.Count - 1].level;
        }

        public double TempoFactorAt(double beat)
        {
            if (TempoCurve.Count == 0) return 1.0;
            if (beat <= TempoCurve[0].beat) return TempoCurve[0].factor;
            for (var i = 1; i < TempoCurve.Count; i++)
            {
                if (beat <= TempoCurve[i].beat)
                {
                    var a = TempoCurve[i - 1]; var b = TempoCurve[i];
                    var t = (beat - a.beat) / Math.Max(1e-9, b.beat - a.beat);
                    return a.factor + (b.factor - a.factor) * t;
                }
            }
            return TempoCurve[TempoCurve.Count - 1].factor;
        }

        public HarmonySlot? HarmonyAt(double beat)
        {
            // binary search
            int lo = 0, hi = Harmony.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var h = Harmony[mid];
                if (beat < h.Start) hi = mid - 1;
                else if (beat >= h.End) lo = mid + 1;
                else return h;
            }
            return Harmony.Count > 0 ? Harmony[Math.Max(0, Math.Min(Harmony.Count - 1, lo))] : null;
        }
    }
}
