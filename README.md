# Orchestrion

Orchestrion is a Windows app that plays endless classical music in the background. Every piece is composed live while you listen: the program writes the melody, harmony, form and orchestration on the spot, then performs it on sampled instruments. No recorded music is played.

## Download and install

**Windows 10 / 11:** download [Orchestrion.exe](https://media.githubusercontent.com/media/wvfouram/Orchestration/main/downloads/Orchestrion.exe) and run it. It is not signed, so if Windows SmartScreen appears, click "More info", then "Run anyway".

**Linux (Debian 12+, Ubuntu 22.04+, amd64):** paste this into a terminal:

```
curl -fsSL https://raw.githubusercontent.com/wvfouram/Orchestration/main/install-linux.sh | sh
```

**macOS 11+:** download [Orchestrion-macOS-AppleSilicon.zip](https://media.githubusercontent.com/media/wvfouram/Orchestration/main/downloads/Orchestrion-macOS-AppleSilicon.zip) (M1 and newer) or [Orchestrion-macOS-Intel.zip](https://media.githubusercontent.com/media/wvfouram/Orchestration/main/downloads/Orchestrion-macOS-Intel.zip), unzip it, and drag Orchestrion to Applications. It is not notarized by Apple, so run this once in Terminal before opening it:

```
xattr -cr /Applications/Orchestrion.app
```

## Controls

- **Choose a style**: pick one of the 35 styles, or "Shuffle" for a different style every piece. The current piece fades out and a new one begins.
- **Pause / Play** and **Next piece**.
- **Volume** slider.
- **Speed, Energy, Key, Length and Human feel**: shape the next piece (press Next piece to hear them now). **Reverb** changes at once.
- **Full orchestra**: when on, the solo and duo styles become concertos. For example, the Nocturne becomes piano and orchestra, and the Violin Romance becomes violin and orchestra. When off, they are played by the solo instrument or small group.
- **Start with Windows**: starts quietly in the system tray when you log in.
- **Keep playing in the tray**: closing the window keeps the music going. Right-click the tray icon (near the clock) to pause, skip, change style or exit.

## The 35 styles

Symphonic Allegro, Romantic Symphony, Heroic Overture, Adagio for Strings, Pastoral Symphony, Grand Viennese Waltz, Ceremonial March, Ballet Scherzo, Sacred Requiem, Baroque Concerto Grosso, Impressionist Reverie, Minuet and Trio, String Serenade, Canon on a Ground, Nocturne, Classical Piano Sonata, Harpsichord Invention, Organ Chorale Prelude, Spanish Guitar Romance, Violin Romance, Cello Elegy, Gymnopedie, Berceuse (Lullaby), Romantic Piano Waltz, String Quartet, Presto Finale, Galop, Tarantella, Baroque Storm, Hungarian Dance, Piano Toccata, Violin Moto Perpetuo, Epic Battle, Festive Overture, Study.

## How it works

- **Composer**: builds a piece from themes (8-bar periods with a half cadence and a full cadence), a contrasting second theme in a related key, a development that sequences the opening motif, a return of the main theme and a coda. Harmony follows functional rules for each era: Baroque sequences, Classical cadences, Romantic chromatic chords such as diminished sevenths, Neapolitan and augmented-sixth chords, and Impressionist ninth chords. Melodies are shaped by phrase contour, voice-leading and motif repetition.
- **Orchestration**: the same musical ideas are scored for the whole orchestra depending on how intense each section is. Quiet passages use a solo woodwind over soft strings. Loud ones bring in violins doubled by flute and oboe, horns, trombones and timpani.
- **Performance**: rubato, phrase-level crescendos, sustain pedal on the piano, legato overlaps, trills, timpani rolls and small timing variations.
- **Sound**: about 316 MB of sampled instruments (single recorded notes), packed losslessly inside the exe. The engine adds a convolution concert-hall reverb (chamber, hall or cathedral, depending on the style) and a peak limiter.

## Source layout

- `Engine/`: composer, performer, sound-bank loader, reverb and synthesizer (shared by all versions).
- `App/`: Windows version (.NET Framework 4.8, WinForms). Settings: `%APPDATA%\Orchestrion\settings.txt`.
- `Linux/`: Linux version (.NET 8, GTK 3). Settings: `~/.config/orchestrion/settings.txt`.
- `Mac/`: macOS version (.NET 8, Avalonia, Core Audio).
- `tools/`: scripts that build the sound bank.

## Building from source

The source builds on Linux or Windows with the .NET 8 SDK (it targets .NET Framework 4.8):

```
cd App && dotnet build -c Release -o out                                   # Windows
cd Linux && dotnet publish -c Release -r linux-x64 --self-contained -o pub  # Linux
cd Mac && dotnet publish -c Release -r osx-arm64 --self-contained -o pub    # macOS
```

The sound bank `tools/Orchestrion.bank` is built by `tools/build_bank.py` and `tools/pack_rice.py` from MuseScore_General_Full.sf2 and GeneralUser-GS.sf2.

## Credits and licences

- Grand piano and ensemble strings: MuseScore General HQ by S. Christian Collins (MIT). Strings use samples from Versilian Studios Chamber Orchestra 2 Community Edition (CC0). Piano samples are public domain.
- Winds, brass, harp, timpani, choir, organ, guitar, harpsichord and celesta: GeneralUser GS v2 by S. Christian Collins (free to use in software).
- Parts of MuseScore General derive from Fluid (R3) by Frank Wen (MIT).
- SoundFont engine based on MeltySynth by Nobuaki Tanaka (MIT). It was changed here to add cubic interpolation, SoundFont modulators and a reverb send bus.
