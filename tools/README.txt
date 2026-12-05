Building the sound bank (Orchestrion.bank)

1. Get MuseScore_General_Full.sf2 (Debian/Ubuntu package musescore-general-soundfont-lossless)
   and GeneralUser-GS.sf2 (https://github.com/mrbumpy409/GeneralUser-GS).
2. python3 build_bank.py Orchestrion.sf2 /path/to/MuseScore_General_Full.sf2 /path/to/GeneralUser-GS.sf2
3. (the jazz instruments and drum kits come from MuseScore_General_Full.sf2)
4. python3 pack_rice.py Orchestrion.sf2 Orchestrion.bank
5. Put Orchestrion.bank in this tools folder, then build App/Orchestrion.csproj.
