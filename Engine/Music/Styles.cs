using System;
using System.Collections.Generic;

namespace Orchestrion.Music
{
    public enum Form { Ternary, Binary, MinuetTrio, Canon, Chorale }

    public enum Ens
    {
        SoloPiano, SoloHarpsichord, SoloOrgan, SoloGuitar, StringQuartet, ViolinPiano, CelloPiano,
        StringOrchestra, ChamberOrchestra, FullOrchestra, BaroqueOrchestra, ChoirOrchestra, HarpEnsemble
    }

    public sealed class StyleDef
    {
        public string Name = "";
        public string Blurb = "";
        public string[] Meters = { "4/4" };
        public double TempoLo = 90, TempoHi = 110;
        public double MinorProb = 0.3;
        public HarmonyStyle Harm = new HarmonyStyle();
        public int ChordsPerBar = 1;
        public string FeelA = "moderate", FeelB = "calm";
        public Tex TexA = Tex.Block, TexB = Tex.Block;
        public BassMode BassA = BassMode.Sustain, BassB = BassMode.Sustain;
        public Form Form = Form.Ternary;
        public Ens Chamber = Ens.FullOrchestra;
        public Ens Orchestral = Ens.FullOrchestra;
        public Inst? Feature;                 // soloist when the full orchestra is on
        public Inst[] Colors = { Inst.Oboe, Inst.Flute, Inst.Clarinet };  // woodwind solo colours
        public double Rubato = 0.1;
        public string Reverb = "hall";
        public double Wet = 0.3;
        public bool Ornaments;
        public bool Grace;                    // romantic grace notes / turns
        public double StepPref = 1.0, LeapPref = 0.0;
        public int MelodyCenter = 74;
        public double TargetSeconds = 190;
        public bool Gentle;                   // never reaches full tutti, ends quietly
        public bool Timpani = true;
        public bool PizzBass;                 // pizzicato bass in light sections
        public bool Legato;                   // slow-attack string articulation
        public bool Lilt;                     // Viennese waltz second-beat anticipation
        public bool Fanfare;                  // brass-forward tuttis
        public bool TuttiIntro;               // dramatic tutti chords in the introduction
        public double TrimFull, TrimChamber;
        public bool HighEnergy;
        public JazzKind Jazz = JazzKind.None; // composed by the jazz composer
        public bool Steady;                   // even, unobtrusive dynamics for focus (no climaxes)               // louder sections and sudden tutti stabs  // loudness trims (dB) measured from renders

        public static readonly List<StyleDef> All = Build();
        public bool IsJazz => Jazz != JazzKind.None;

        private static HarmonyStyle H(HarmFlavor f, double sec = 0.15, double dim7 = 0, double borrowed = 0, double nea = 0, double aug6 = 0, double sev = 0.3, double inv = 0.4, double ninth = 0)
            => new HarmonyStyle { Flavor = f, SecDom = sec, Dim7 = dim7, Borrowed = borrowed, Neapolitan = nea, AugSixth = aug6, Sevenths = sev, Inversions = inv, Ninths = ninth };

        private static List<StyleDef> Build()
        {
            var l = new List<StyleDef>();
            l.Add(new StyleDef
            {
                Name = "Symphonic Allegro", Blurb = "Bright Classical-era symphony: driving strings, singing winds, horns and timpani.",
                Meters = new[] { "4/4" }, TempoLo = 116, TempoHi = 136, MinorProb = 0.25,
                Harm = H(HarmFlavor.Classical, 0.18, 0.03, 0, 0, 0, 0.4, 0.4), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.Pulse8, TexB = Tex.Alberti, BassA = BassMode.Pulse8, BassB = BassMode.Half,
                Chamber = Ens.FullOrchestra, Orchestral = Ens.FullOrchestra, Ornaments = true, Rubato = 0.04, Wet = 0.27, TargetSeconds = 200,
            });
            l.Add(new StyleDef
            {
                Name = "Romantic Symphony", Blurb = "Sweeping late-Romantic orchestra with rich chromatic harmony and big climaxes.",
                Meters = new[] { "3/4", "4/4" }, TempoLo = 76, TempoHi = 94, MinorProb = 0.6,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.12, 0.2, 0.08, 0.1, 0.5, 0.4, 0.2), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Arpeggio, TexB = Tex.Block, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Colors = new[] { Inst.Horn, Inst.Clarinet, Inst.Oboe, Inst.Celli }, Rubato = 0.2, Wet = 0.34, TargetSeconds = 220, Legato = true,
            });
            l.Add(new StyleDef
            {
                Name = "Heroic Overture", Blurb = "Dramatic concert overture: tutti chords, dotted rhythms, brass and thundering timpani.",
                Meters = new[] { "4/4" }, TempoLo = 126, TempoHi = 148, MinorProb = 0.7,
                Harm = H(HarmFlavor.Classical, 0.2, 0.1, 0.05, 0.05, 0.05, 0.4, 0.3), ChordsPerBar = 2,
                FeelA = "dotted", FeelB = "lively", TexA = Tex.Pulse16, TexB = Tex.Pulse8, BassA = BassMode.Pulse8, BassB = BassMode.Pulse8,
                Ornaments = false, Rubato = 0.05, Wet = 0.28, TargetSeconds = 190, Fanfare = true, TuttiIntro = true,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Adagio for Strings", Blurb = "Slow, aching string orchestra with long lines and suspensions.",
                Meters = new[] { "4/4" }, TempoLo = 50, TempoHi = 60, MinorProb = 0.6,
                Harm = H(HarmFlavor.Romantic, 0.25, 0.05, 0.15, 0, 0, 0.5, 0.5), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Block, TexB = Tex.Block, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.StringOrchestra, Orchestral = Ens.StringOrchestra, Rubato = 0.15, Wet = 0.38, TargetSeconds = 230, Legato = true, Gentle = true,
                StepPref = 1.5, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Pastoral Symphony", Blurb = "Countryside calm in 6/8: oboe and flute melodies over drones and rustling strings.",
                Meters = new[] { "6/8" }, TempoLo = 54, TempoHi = 66, MinorProb = 0.1,
                Harm = H(HarmFlavor.Modal, 0.06, 0, 0, 0, 0, 0.15, 0.2), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.Broken, BassA = BassMode.Drone, BassB = BassMode.Sustain,
                Colors = new[] { Inst.Oboe, Inst.Flute, Inst.Clarinet, Inst.Horn }, Rubato = 0.1, Wet = 0.32, TargetSeconds = 200, Gentle = true,
            });
            l.Add(new StyleDef
            {
                Name = "Grand Viennese Waltz", Blurb = "Ballroom waltz with lilting oom-pah-pah, soaring violins and sparkling winds.",
                Meters = new[] { "3/4" }, TempoLo = 158, TempoHi = 180, MinorProb = 0.15,
                Harm = H(HarmFlavor.Classical, 0.25, 0.05, 0.05, 0, 0, 0.4, 0.2), ChordsPerBar = 1,
                FeelA = "waltz", FeelB = "waltz", TexA = Tex.Waltz, TexB = Tex.Waltz, BassA = BassMode.Waltz, BassB = BassMode.Waltz,
                Rubato = 0.1, Wet = 0.3, TargetSeconds = 200, Lilt = true,
            });
            l.Add(new StyleDef
            {
                Name = "Ceremonial March", Blurb = "Stately processional march with noble brass and a broad singing trio.",
                Meters = new[] { "4/4" }, TempoLo = 100, TempoHi = 114, MinorProb = 0.1,
                Harm = H(HarmFlavor.Classical, 0.22, 0.03, 0.05, 0, 0, 0.35, 0.3), ChordsPerBar = 1,
                FeelA = "dotted", FeelB = "calm", TexA = Tex.March, TexB = Tex.March, BassA = BassMode.March, BassB = BassMode.March,
                Rubato = 0.03, Wet = 0.3, TargetSeconds = 200, Fanfare = true,
            });
            l.Add(new StyleDef
            {
                Name = "Ballet Scherzo", Blurb = "Playful ballet number: pizzicato strings, dancing woodwinds and celesta sparkle.",
                Meters = new[] { "2/4" }, TempoLo = 104, TempoHi = 122, MinorProb = 0.45,
                Harm = H(HarmFlavor.Classical, 0.25, 0.06, 0, 0, 0, 0.3, 0.3), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.OffbeatPizz, TexB = Tex.OffbeatPizz, BassA = BassMode.Beats, BassB = BassMode.Beats,
                Colors = new[] { Inst.Flute, Inst.Clarinet, Inst.Oboe }, Feature = Inst.Celesta, Rubato = 0.06, Wet = 0.3, TargetSeconds = 170,
                PizzBass = true, Gentle = false,
            });
            l.Add(new StyleDef
            {
                Name = "Sacred Requiem", Blurb = "Solemn choir and orchestra in a vast cathedral acoustic.",
                Meters = new[] { "4/4" }, TempoLo = 54, TempoHi = 66, MinorProb = 0.8,
                Harm = H(HarmFlavor.Chorale, 0.15, 0.05, 0.05, 0.05, 0, 0.3, 0.6), ChordsPerBar = 2,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Chorale, TexB = Tex.Chorale, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.ChoirOrchestra, Orchestral = Ens.ChoirOrchestra, Feature = Inst.Choir, Form = Form.Chorale, Reverb = "cathedral", Wet = 0.44,
                TargetSeconds = 210, StepPref = 1.6, Legato = true, Rubato = 0.08,
            });
            l.Add(new StyleDef
            {
                Name = "Baroque Concerto Grosso", Blurb = "Energetic Baroque strings with harpsichord continuo, sequences and terraced dynamics.",
                Meters = new[] { "4/4" }, TempoLo = 104, TempoHi = 122, MinorProb = 0.5,
                Harm = H(HarmFlavor.Baroque, 0.2, 0.02, 0, 0, 0, 0.5, 0.5), ChordsPerBar = 2,
                FeelA = "baroque", FeelB = "baroque", TexA = Tex.Pulse8, TexB = Tex.Pulse8, BassA = BassMode.Walking, BassB = BassMode.Walking,
                Chamber = Ens.BaroqueOrchestra, Orchestral = Ens.BaroqueOrchestra, Form = Form.Binary, Ornaments = true, Rubato = 0.02, Wet = 0.25,
                Reverb = "chamber", TargetSeconds = 170, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Impressionist Reverie", Blurb = "Dreamy colours: harp, flute and hushed strings drifting through ninth chords.",
                Meters = new[] { "4/4", "3/4" }, TempoLo = 54, TempoHi = 66, MinorProb = 0.3,
                Harm = H(HarmFlavor.Impressionist), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "moderate", TexA = Tex.HarpSweep, TexB = Tex.HarpSweep, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.HarpEnsemble, Orchestral = Ens.HarpEnsemble, Colors = new[] { Inst.Flute, Inst.Clarinet, Inst.Oboe, Inst.EnglishHorn },
                Rubato = 0.2, Wet = 0.42, TargetSeconds = 200, Gentle = true, Legato = true, Timpani = false, StepPref = 1.3,
            });
            l.Add(new StyleDef
            {
                Name = "Minuet and Trio", Blurb = "Elegant Classical minuet for chamber orchestra with a gentle contrasting trio.",
                Meters = new[] { "3/4" }, TempoLo = 112, TempoHi = 130, MinorProb = 0.2,
                Harm = H(HarmFlavor.Classical, 0.15, 0, 0, 0, 0, 0.3, 0.4), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Waltz, TexB = Tex.Broken, BassA = BassMode.Waltz, BassB = BassMode.Sustain,
                Chamber = Ens.ChamberOrchestra, Orchestral = Ens.ChamberOrchestra, Form = Form.MinuetTrio, Ornaments = true, Rubato = 0.04, Wet = 0.27,
                TargetSeconds = 180,
            });
            l.Add(new StyleDef
            {
                Name = "String Serenade", Blurb = "Warm, songful string orchestra in the late-Romantic serenade tradition.",
                Meters = new[] { "3/4", "4/4" }, TempoLo = 82, TempoHi = 98, MinorProb = 0.3,
                Harm = H(HarmFlavor.Romantic, 0.22, 0.05, 0.1, 0, 0, 0.4, 0.4), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.Block, BassA = BassMode.Half, BassB = BassMode.Sustain,
                Chamber = Ens.StringOrchestra, Orchestral = Ens.StringOrchestra, Rubato = 0.12, Wet = 0.34, TargetSeconds = 200, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Canon on a Ground", Blurb = "Strings in canon over a repeating ground bass, growing ever richer.",
                Meters = new[] { "4/4" }, TempoLo = 56, TempoHi = 70, MinorProb = 0.25,
                Harm = H(HarmFlavor.Baroque, 0, 0, 0, 0, 0, 0.2, 0.2), ChordsPerBar = 2,
                Chamber = Ens.BaroqueOrchestra, Orchestral = Ens.BaroqueOrchestra, Form = Form.Canon, Rubato = 0.03, Wet = 0.36, TargetSeconds = 220,
                Timpani = false, Gentle = true,
            });
            l.Add(new StyleDef
            {
                Name = "Nocturne", Blurb = "Intimate night piece: singing piano melody over wide, rippling left-hand arpeggios.",
                Meters = new[] { "4/4", "3/4" }, TempoLo = 54, TempoHi = 68, MinorProb = 0.5,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.15, 0.2, 0.05, 0.05, 0.5, 0.3, 0.1), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "moderate", TexA = Tex.Arpeggio, TexB = Tex.Arpeggio, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.SoloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.Piano, Rubato = 0.35, Wet = 0.3, TargetSeconds = 210,
                Gentle = true, Grace = true, Timpani = false, Reverb = "chamber",
            });
            l.Add(new StyleDef
            {
                Name = "Classical Piano Sonata", Blurb = "Crisp Classical-era sonata allegro with Alberti bass and graceful trills.",
                Meters = new[] { "4/4" }, TempoLo = 112, TempoHi = 132, MinorProb = 0.3,
                Harm = H(HarmFlavor.Classical, 0.15, 0.02, 0, 0, 0, 0.35, 0.4), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.Alberti, TexB = Tex.Alberti, BassA = BassMode.Half, BassB = BassMode.Half,
                Chamber = Ens.SoloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.Piano, Ornaments = true, Rubato = 0.05, Wet = 0.26, TargetSeconds = 190,
                Reverb = "chamber",
            });
            l.Add(new StyleDef
            {
                Name = "Harpsichord Invention", Blurb = "Two-voice Baroque counterpoint, bright and busy, in the style of a keyboard invention.",
                Meters = new[] { "4/4" }, TempoLo = 84, TempoHi = 100, MinorProb = 0.5,
                Harm = H(HarmFlavor.Baroque, 0.2, 0.02, 0, 0, 0, 0.5, 0.5), ChordsPerBar = 2,
                FeelA = "baroque", FeelB = "baroque", TexA = Tex.Block, TexB = Tex.Block, BassA = BassMode.Walking, BassB = BassMode.Walking,
                Chamber = Ens.SoloHarpsichord, Orchestral = Ens.BaroqueOrchestra, Feature = Inst.Harpsichord, Form = Form.Binary, Ornaments = true,
                Rubato = 0.02, Wet = 0.22, Reverb = "chamber", TargetSeconds = 150, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Organ Chorale Prelude", Blurb = "A chorale tune on the pipe organ with flowing inner voices and a pedal bass.",
                Meters = new[] { "4/4" }, TempoLo = 60, TempoHi = 74, MinorProb = 0.5,
                Harm = H(HarmFlavor.Chorale, 0.15, 0.03, 0, 0, 0, 0.4, 0.6), ChordsPerBar = 2,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.Broken, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.SoloOrgan, Orchestral = Ens.FullOrchestra, Feature = Inst.Organ, Form = Form.Chorale, Reverb = "cathedral", Wet = 0.45,
                TargetSeconds = 200, StepPref = 1.6, Timpani = true,
            });
            l.Add(new StyleDef
            {
                Name = "Spanish Guitar Romance", Blurb = "Classical guitar with Andalusian harmony, warm strings and an English horn.",
                Meters = new[] { "3/4" }, TempoLo = 76, TempoHi = 92, MinorProb = 0.85,
                Harm = H(HarmFlavor.Spanish, 0.15, 0.03, 0, 0.05, 0, 0.3, 0.3), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Guitar, TexB = Tex.Guitar, BassA = BassMode.Waltz, BassB = BassMode.Waltz,
                Chamber = Ens.SoloGuitar, Orchestral = Ens.FullOrchestra, Feature = Inst.Guitar, Colors = new[] { Inst.EnglishHorn, Inst.Flute, Inst.Oboe },
                Rubato = 0.2, Wet = 0.28, Reverb = "chamber", TargetSeconds = 190, Gentle = true, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Violin Romance", Blurb = "A lyrical violin solo, tender and expressive, with piano or orchestra.",
                Meters = new[] { "4/4", "3/4" }, TempoLo = 64, TempoHi = 78, MinorProb = 0.5,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.1, 0.15, 0.03, 0.05, 0.5, 0.4, 0.1), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Arpeggio, TexB = Tex.Block, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.ViolinPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.SoloViolin, Rubato = 0.25, Wet = 0.32, TargetSeconds = 200,
                Gentle = true, MelodyCenter = 76, Legato = true,
            });
            l.Add(new StyleDef
            {
                Name = "Cello Elegy", Blurb = "A mournful cello song in the tenor register, deeply expressive.",
                Meters = new[] { "4/4" }, TempoLo = 52, TempoHi = 64, MinorProb = 0.85,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.12, 0.15, 0.06, 0.08, 0.5, 0.4, 0.1), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Arpeggio, TexB = Tex.Block, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.CelloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.SoloCello, Rubato = 0.25, Wet = 0.34, TargetSeconds = 200,
                Gentle = true, MelodyCenter = 74, Legato = true, StepPref = 1.3,
            });
            l.Add(new StyleDef
            {
                Name = "Gymnopedie", Blurb = "Slow, hypnotic 3/4 with gently swaying major-seventh chords and a floating melody.",
                Meters = new[] { "3/4" }, TempoLo = 66, TempoHi = 76, MinorProb = 0.0,
                Harm = H(HarmFlavor.Satie), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Gymno, TexB = Tex.Gymno, BassA = BassMode.Gymno, BassB = BassMode.Gymno,
                Chamber = Ens.SoloPiano, Orchestral = Ens.HarpEnsemble, Colors = new[] { Inst.Oboe, Inst.Flute },
                Rubato = 0.1, Wet = 0.34, TargetSeconds = 190, Gentle = true, Timpani = false, StepPref = 1.4, Reverb = "chamber",
            });
            l.Add(new StyleDef
            {
                Name = "Berceuse (Lullaby)", Blurb = "A rocking 6/8 lullaby with celesta, harp and muted strings.",
                Meters = new[] { "6/8" }, TempoLo = 48, TempoHi = 56, MinorProb = 0.15,
                Harm = H(HarmFlavor.Classical, 0.1, 0, 0.05, 0, 0, 0.2, 0.3), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.HarpSweep, BassA = BassMode.Drone, BassB = BassMode.Sustain,
                Chamber = Ens.HarpEnsemble, Orchestral = Ens.HarpEnsemble, Feature = Inst.Celesta, Colors = new[] { Inst.Flute, Inst.Clarinet },
                Rubato = 0.12, Wet = 0.38, TargetSeconds = 180, Gentle = true, Timpani = false, StepPref = 1.4,
            });
            l.Add(new StyleDef
            {
                Name = "Romantic Piano Waltz", Blurb = "A salon waltz for piano: elegant, wistful and full of rubato.",
                Meters = new[] { "3/4" }, TempoLo = 138, TempoHi = 162, MinorProb = 0.5,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.1, 0.15, 0.05, 0.05, 0.4, 0.3), ChordsPerBar = 1,
                FeelA = "waltz", FeelB = "moderate", TexA = Tex.Waltz, TexB = Tex.Waltz, BassA = BassMode.Waltz, BassB = BassMode.Waltz,
                Chamber = Ens.SoloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.Piano, Rubato = 0.28, Wet = 0.28, TargetSeconds = 180,
                Grace = true, Reverb = "chamber", Lilt = true,
            });
            l.Add(new StyleDef
            {
                Name = "String Quartet", Blurb = "Four solo strings in Classical conversation: violin melody, inner voices and cello.",
                Meters = new[] { "4/4", "3/4" }, TempoLo = 86, TempoHi = 108, MinorProb = 0.4,
                Harm = H(HarmFlavor.Classical, 0.2, 0.04, 0.05, 0, 0, 0.35, 0.4), ChordsPerBar = 1,
                FeelA = "moderate", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.Block, BassA = BassMode.Half, BassB = BassMode.Sustain,
                Chamber = Ens.StringQuartet, Orchestral = Ens.StringOrchestra, Ornaments = true, Rubato = 0.08, Wet = 0.26, Reverb = "chamber",
                TargetSeconds = 190, Timpani = false,
            });
            l.Add(new StyleDef
            {
                Name = "Presto Finale", Blurb = "A whirlwind symphonic finale: racing strings, brass fanfares and pounding timpani.",
                Meters = new[] { "2/4", "4/4" }, TempoLo = 152, TempoHi = 176, MinorProb = 0.35,
                Harm = H(HarmFlavor.Classical, 0.2, 0.05, 0, 0, 0, 0.4, 0.3), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "lively", TexA = Tex.Pulse16, TexB = Tex.Pulse8, BassA = BassMode.Pulse8, BassB = BassMode.Beats,
                Ornaments = true, Rubato = 0.02, Wet = 0.26, TargetSeconds = 170, Fanfare = true,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Galop", Blurb = "A breakneck dance-hall galop with oom-pah brass, snapping strings and dazzling winds.",
                Meters = new[] { "2/4" }, TempoLo = 138, TempoHi = 156, MinorProb = 0.15,
                Harm = H(HarmFlavor.Classical, 0.22, 0.03, 0, 0, 0, 0.3, 0.2), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.March, TexB = Tex.OffbeatPizz, BassA = BassMode.March, BassB = BassMode.Beats,
                Colors = new[] { Inst.Flute, Inst.Clarinet, Inst.Oboe }, Rubato = 0.02, Wet = 0.27, TargetSeconds = 150, Fanfare = true,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Tarantella", Blurb = "A feverish southern-Italian dance in fast 6/8, spinning ever faster in a minor key.",
                Meters = new[] { "6/8" }, TempoLo = 126, TempoHi = 144, MinorProb = 0.85,
                Harm = H(HarmFlavor.Classical, 0.2, 0.08, 0, 0.05, 0, 0.35, 0.2), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.Broken, TexB = Tex.Pulse8, BassA = BassMode.Beats, BassB = BassMode.Beats,
                Colors = new[] { Inst.Clarinet, Inst.Flute, Inst.Oboe }, Rubato = 0.03, Wet = 0.27, TargetSeconds = 160,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Baroque Storm", Blurb = "A furious Baroque presto: driving sixteenth-note strings and harpsichord in a minor key.",
                Meters = new[] { "4/4" }, TempoLo = 132, TempoHi = 150, MinorProb = 0.9,
                Harm = H(HarmFlavor.Baroque, 0.2, 0.05, 0, 0, 0, 0.5, 0.5), ChordsPerBar = 2,
                FeelA = "baroque", FeelB = "lively", TexA = Tex.Pulse16, TexB = Tex.Pulse16, BassA = BassMode.Pulse8, BassB = BassMode.Pulse8,
                Chamber = Ens.BaroqueOrchestra, Orchestral = Ens.BaroqueOrchestra, Form = Form.Binary, Ornaments = true, Rubato = 0.01, Wet = 0.24,
                Reverb = "chamber", TargetSeconds = 150, Timpani = false,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Hungarian Dance", Blurb = "Fiery Romantic dance with sudden swings of mood, offbeat accents and a racing coda.",
                Meters = new[] { "2/4" }, TempoLo = 120, TempoHi = 140, MinorProb = 0.85,
                Harm = H(HarmFlavor.Romantic, 0.3, 0.12, 0.1, 0.05, 0.08, 0.4, 0.3), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "dotted", TexA = Tex.OffbeatPizz, TexB = Tex.March, BassA = BassMode.Beats, BassB = BassMode.March,
                Colors = new[] { Inst.Clarinet, Inst.Oboe, Inst.Flute }, Rubato = 0.12, Wet = 0.28, TargetSeconds = 160,
                HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Piano Toccata", Blurb = "A brilliant virtuoso showpiece: rapid-fire piano figuration, solo or with orchestra.",
                Meters = new[] { "4/4" }, TempoLo = 138, TempoHi = 156, MinorProb = 0.6,
                Harm = H(HarmFlavor.Romantic, 0.25, 0.1, 0.05, 0.03, 0.03, 0.4, 0.3), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "moderate", TexA = Tex.Broken, TexB = Tex.Alberti, BassA = BassMode.Pulse8, BassB = BassMode.Half,
                Chamber = Ens.SoloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.Piano, Rubato = 0.05, Wet = 0.26, Reverb = "chamber", TargetSeconds = 160,
            });
            l.Add(new StyleDef
            {
                Name = "Violin Moto Perpetuo", Blurb = "A dazzling perpetual-motion violin solo in nonstop rapid notes.",
                Meters = new[] { "4/4", "2/4" }, TempoLo = 120, TempoHi = 138, MinorProb = 0.5,
                Harm = H(HarmFlavor.Classical, 0.2, 0.05, 0, 0, 0, 0.35, 0.3), ChordsPerBar = 1,
                FeelA = "perpetual", FeelB = "perpetual", TexA = Tex.OffbeatPizz, TexB = Tex.Block, BassA = BassMode.Beats, BassB = BassMode.Half,
                Chamber = Ens.ViolinPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.SoloViolin, Rubato = 0.02, Wet = 0.27, TargetSeconds = 150,
                MelodyCenter = 79, StepPref = 1.4, LeapPref = 0.4, PizzBass = true,
            });
            l.Add(new StyleDef
            {
                Name = "Epic Battle", Blurb = "Thundering minor-key orchestra: hammering strings, roaring brass, timpani and sudden blasts.",
                Meters = new[] { "4/4" }, TempoLo = 144, TempoHi = 162, MinorProb = 1.0,
                Harm = H(HarmFlavor.Romantic, 0.15, 0.1, 0.2, 0.05, 0.05, 0.3, 0.2), ChordsPerBar = 1,
                FeelA = "dotted", FeelB = "lively", TexA = Tex.Pulse16, TexB = Tex.Pulse16, BassA = BassMode.Pulse8, BassB = BassMode.Pulse8,
                Colors = new[] { Inst.Horn, Inst.Celli, Inst.Clarinet }, Rubato = 0.02, Wet = 0.3, TargetSeconds = 170, Fanfare = true, TuttiIntro = true, HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Festive Overture", Blurb = "Bright, bouncing celebration: brass fanfares, sparkling strings and joyful crashes of sound.",
                Meters = new[] { "2/4", "4/4" }, TempoLo = 150, TempoHi = 170, MinorProb = 0.0,
                Harm = H(HarmFlavor.Classical, 0.25, 0.03, 0.05, 0, 0, 0.35, 0.3), ChordsPerBar = 1,
                FeelA = "lively", FeelB = "dotted", TexA = Tex.Pulse8, TexB = Tex.March, BassA = BassMode.Pulse8, BassB = BassMode.March,
                Colors = new[] { Inst.Flute, Inst.Trumpet, Inst.Clarinet }, Rubato = 0.02, Wet = 0.28, TargetSeconds = 170, Fanfare = true, TuttiIntro = true, HighEnergy = true,
            });
            l.Add(new StyleDef
            {
                Name = "Study", Blurb = "Calm, steady background music for studying: gentle piano and soft strings, no sudden changes.",
                Meters = new[] { "4/4", "3/4" }, TempoLo = 72, TempoHi = 84, MinorProb = 0.2,
                Harm = H(HarmFlavor.Classical, 0.12, 0, 0.05, 0, 0, 0.35, 0.4), ChordsPerBar = 1,
                FeelA = "calm", FeelB = "calm", TexA = Tex.Broken, TexB = Tex.Arpeggio, BassA = BassMode.Sustain, BassB = BassMode.Sustain,
                Chamber = Ens.SoloPiano, Orchestral = Ens.FullOrchestra, Feature = Inst.Piano, Rubato = 0.06, Wet = 0.3, Reverb = "chamber",
                TargetSeconds = 300, Gentle = true, Steady = true, Timpani = false, StepPref = 1.5, Legato = true,
            });
            // ---- jazz
            StyleDef J(string name, string blurb, JazzKind k, double lo, double hi, double minor, string rev, double wet, string meter = "4/4")
                => new StyleDef { Name = name, Blurb = blurb, Jazz = k, TempoLo = lo, TempoHi = hi, MinorProb = minor, Reverb = rev, Wet = wet, Meters = new[] { meter }, Timpani = false,
                     Chamber = k == JazzKind.BigBand ? Ens.FullOrchestra : Ens.ChamberOrchestra, Orchestral = Ens.FullOrchestra };
            l.Add(J("Medium Swing", "A swinging small group: walking bass, ride cymbal, piano comping, a sax on the tune and improvised solos.", JazzKind.Swing, 132, 176, 0.25, "chamber", 0.2));
            l.Add(J("Bebop", "Fast and fiery: alto sax and trumpet in unison, racing solos, crackling drums.", JazzKind.Bebop, 216, 268, 0.2, "chamber", 0.18));
            l.Add(J("Jazz Ballad", "A late-night ballad: brushes, rich piano chords and a slow, singing tenor sax.", JazzKind.Ballad, 56, 70, 0.3, "chamber", 0.26));
            l.Add(J("Bossa Nova", "Gentle Brazilian groove: nylon-soft guitar rhythm, cross-stick drums and a breathy melody.", JazzKind.Bossa, 124, 142, 0.35, "chamber", 0.22));
            l.Add(J("Cool Jazz", "Relaxed West Coast cool: muted trumpet, vibraphone and a light, floating swing.", JazzKind.Cool, 112, 140, 0.3, "chamber", 0.22));
            l.Add(J("Jazz Blues", "Twelve-bar jazz blues: bluesy heads, call-and-response riffs and swinging solos.", JazzKind.Blues, 112, 156, 0.25, "chamber", 0.2));
            l.Add(J("Big Band Swing", "A full swing band: sax section soli, punching brass, a shout chorus and driving drums.", JazzKind.BigBand, 148, 196, 0.15, "hall", 0.2));
            l.Add(J("Jazz Waltz", "Swinging in three: a lilting piano-trio waltz with flowing lines.", JazzKind.Waltz, 150, 186, 0.35, "chamber", 0.22, "3/4"));
            l.Add(J("Gypsy Swing", "Hot club swing: pumping rhythm guitar, a dazzling lead guitar and violin.", JazzKind.Gypsy, 176, 224, 0.7, "chamber", 0.2));
            // loudness trims so styles sit at similar listening levels
            double[] full = { 0.5, -0.5, 0, 4.5, 3.5, 0, 0.5, -0.5, -2.5, 2, 3.5, 3.5, 2.5, 3, 2.5, 0, 1.5, -1, 4, 2, 1.5, 4, 4, 0, 2.5, -2, -2, -2, 0, -2, 0, 0, -2, -2, 6,
                8, 6.3, 8, 8.3, 7.7, 7, 2, 8.4, 7 };
            double[] chamber = { 0.5, -0.5, 0, 4.5, 3.5, 0, 0.5, -0.5, -2.5, 2, 3.5, 3.5, 2.5, 3, 7, 3, 2, -1, 5, 6, 4.5, 7, 4, 1.5, -1, -2, -2, -2, 0, -2, 0, 2.5, -2, -2, 8,
                8, 6.3, 11, 8.3, 7.7, 6.4, 2, 6.9, 6.4 };
            for (var i = 0; i < l.Count && i < full.Length; i++) { l[i].TrimFull = full[i]; l[i].TrimChamber = chamber[i]; }
            return l;
        }
    }
}
