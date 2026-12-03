Building the sound bank (Orchestrion.bank)

1. Get MuseScore_General_Full.sf2 (Debian/Ubuntu package musescore-general-soundfont-lossless)
   and GeneralUser-GS.sf2 (https://github.com/mrbumpy409/GeneralUser-GS).
2. Edit the two paths at the top of build_bank.py.
3. python3 build_bank.py Orchestrion.sf2
4. python3 pack_rice.py Orchestrion.sf2 Orchestrion.bank
5. Put Orchestrion.bank in this tools folder, then build App/Orchestrion.csproj.
