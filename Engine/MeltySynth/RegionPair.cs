using System;

namespace MeltySynth
{
    internal struct RegionPair
    {
        private readonly PresetRegion preset;
        private readonly InstrumentRegion instrument;
        private readonly int[]? mods;

        internal RegionPair(PresetRegion preset, InstrumentRegion instrument)
        {
            this.preset = preset;
            this.instrument = instrument;
            this.mods = null;
        }

        internal RegionPair(PresetRegion preset, InstrumentRegion instrument, int[]? mods)
        {
            this.preset = preset;
            this.instrument = instrument;
            this.mods = mods;
        }

        private int M(GeneratorType g) => mods != null ? mods[(int)g] : 0;

        private int this[GeneratorType generatortType]
        {
            get
            {
                var v = instrument[generatortType] + preset[generatortType] + M(generatortType);
                // Keep summed (and modulated) values inside the ranges the SoundFont spec allows.
                switch (generatortType)
                {
                    case GeneratorType.InitialFilterQ: return MathEx.Clamp(v, 0, 960);
                    case GeneratorType.InitialFilterCutoffFrequency: return MathEx.Clamp(v, 1500, 13500);
                    case GeneratorType.InitialAttenuation: return MathEx.Clamp(v, 0, 1440);
                    case GeneratorType.SustainVolumeEnvelope: return MathEx.Clamp(v, 0, 1440);
                    case GeneratorType.SustainModulationEnvelope: return MathEx.Clamp(v, 0, 1000);
                    case GeneratorType.AttackVolumeEnvelope:
                    case GeneratorType.DecayVolumeEnvelope:
                    case GeneratorType.ReleaseVolumeEnvelope:
                    case GeneratorType.HoldVolumeEnvelope:
                    case GeneratorType.DelayVolumeEnvelope:
                    case GeneratorType.AttackModulationEnvelope:
                    case GeneratorType.DecayModulationEnvelope:
                    case GeneratorType.ReleaseModulationEnvelope:
                    case GeneratorType.HoldModulationEnvelope:
                    case GeneratorType.DelayModulationEnvelope:
                        return MathEx.Clamp(v, -12000, 8000);
                    case GeneratorType.ModulationEnvelopeToFilterCutoffFrequency:
                    case GeneratorType.ModulationLfoToFilterCutoffFrequency:
                    case GeneratorType.ModulationEnvelopeToPitch:
                    case GeneratorType.ModulationLfoToPitch:
                    case GeneratorType.VibratoLfoToPitch:
                        return MathEx.Clamp(v, -12000, 12000);
                    case GeneratorType.Pan: return MathEx.Clamp(v, -500, 500);
                    default: return v;
                }
            }
        }

        public PresetRegion Preset => preset;
        public InstrumentRegion Instrument => instrument;

        public int SampleStart => instrument.SampleStart + 32768 * M(GeneratorType.StartAddressCoarseOffset) + M(GeneratorType.StartAddressOffset);
        public int SampleEnd => instrument.SampleEnd + 32768 * M(GeneratorType.EndAddressCoarseOffset) + M(GeneratorType.EndAddressOffset);
        public int SampleStartLoop => instrument.SampleStartLoop + 32768 * M(GeneratorType.StartLoopAddressCoarseOffset) + M(GeneratorType.StartLoopAddressOffset);
        public int SampleEndLoop => instrument.SampleEndLoop + 32768 * M(GeneratorType.EndLoopAddressCoarseOffset) + M(GeneratorType.EndLoopAddressOffset);

        public int StartAddressOffset => instrument.StartAddressOffset;
        public int EndAddressOffset => instrument.EndAddressOffset;
        public int StartLoopAddressOffset => instrument.StartLoopAddressOffset;
        public int EndLoopAddressOffset => instrument.EndLoopAddressOffset;

        public int ModulationLfoToPitch => this[GeneratorType.ModulationLfoToPitch];
        public int VibratoLfoToPitch => this[GeneratorType.VibratoLfoToPitch];
        public int ModulationEnvelopeToPitch => this[GeneratorType.ModulationEnvelopeToPitch];
        public float InitialFilterCutoffFrequency => SoundFontMath.CentsToHertz(this[GeneratorType.InitialFilterCutoffFrequency]);
        public float InitialFilterQ => 0.1F * this[GeneratorType.InitialFilterQ];
        public int ModulationLfoToFilterCutoffFrequency => this[GeneratorType.ModulationLfoToFilterCutoffFrequency];
        public int ModulationEnvelopeToFilterCutoffFrequency => this[GeneratorType.ModulationEnvelopeToFilterCutoffFrequency];

        public float ModulationLfoToVolume => 0.1F * this[GeneratorType.ModulationLfoToVolume];

        public float ChorusEffectsSend => 0.1F * this[GeneratorType.ChorusEffectsSend];
        public float ReverbEffectsSend => 0.1F * this[GeneratorType.ReverbEffectsSend];
        public float Pan => 0.1F * this[GeneratorType.Pan];

        public float DelayModulationLfo => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DelayModulationLfo]);
        public float FrequencyModulationLfo => SoundFontMath.CentsToHertz(this[GeneratorType.FrequencyModulationLfo]);
        public float DelayVibratoLfo => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DelayVibratoLfo]);
        public float FrequencyVibratoLfo => SoundFontMath.CentsToHertz(this[GeneratorType.FrequencyVibratoLfo]);
        public float DelayModulationEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DelayModulationEnvelope]);
        public float AttackModulationEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.AttackModulationEnvelope]);
        public float HoldModulationEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.HoldModulationEnvelope]);
        public float DecayModulationEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DecayModulationEnvelope]);
        public float SustainModulationEnvelope => 0.1F * this[GeneratorType.SustainModulationEnvelope];
        public float ReleaseModulationEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.ReleaseModulationEnvelope]);
        public int KeyNumberToModulationEnvelopeHold => this[GeneratorType.KeyNumberToModulationEnvelopeHold];
        public int KeyNumberToModulationEnvelopeDecay => this[GeneratorType.KeyNumberToModulationEnvelopeDecay];
        public float DelayVolumeEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DelayVolumeEnvelope]);
        public float AttackVolumeEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.AttackVolumeEnvelope]);
        public float HoldVolumeEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.HoldVolumeEnvelope]);
        public float DecayVolumeEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.DecayVolumeEnvelope]);
        public float SustainVolumeEnvelope => 0.1F * this[GeneratorType.SustainVolumeEnvelope];
        public float ReleaseVolumeEnvelope => SoundFontMath.TimecentsToSeconds(this[GeneratorType.ReleaseVolumeEnvelope]);
        public int KeyNumberToVolumeEnvelopeHold => this[GeneratorType.KeyNumberToVolumeEnvelopeHold];
        public int KeyNumberToVolumeEnvelopeDecay => this[GeneratorType.KeyNumberToVolumeEnvelopeDecay];

        // public int KeyRangeStart => this[GeneratorParameterType.KeyRange] & 0xFF;
        // public int KeyRangeEnd => (this[GeneratorParameterType.KeyRange] >> 8) & 0xFF;
        // public int VelocityRangeStart => this[GeneratorParameterType.VelocityRange] & 0xFF;
        // public int VelocityRangeEnd => (this[GeneratorParameterType.VelocityRange] >> 8) & 0xFF;

        public float InitialAttenuation => 0.1F * this[GeneratorType.InitialAttenuation];

        public int CoarseTune => this[GeneratorType.CoarseTune];
        public int FineTune => this[GeneratorType.FineTune] + instrument.Sample.PitchCorrection;
        public LoopMode SampleModes => instrument.SampleModes;

        public int ScaleTuning => this[GeneratorType.ScaleTuning];
        public int ExclusiveClass => instrument.ExclusiveClass;
        public int RootKey => instrument.RootKey;
    }
}
