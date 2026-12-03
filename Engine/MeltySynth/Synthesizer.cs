using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace MeltySynth
{
    /// <summary>
    /// An instance of the SoundFont synthesizer.
    /// </summary>
    /// <remarks>
    /// Note that this class does not provide thread safety.
    /// If you want to send notes and render the waveform in separate threads,
    /// you must make sure that the methods are not called at the same time.
    /// </remarks>
    public sealed class Synthesizer
    {
        private static readonly int channelCount = 16;
        private static readonly int percussionChannel = 9;

        private readonly SoundFont soundFont;
        private readonly int sampleRate;
        private readonly int blockSize;
        private readonly int maximumPolyphony;
        private readonly bool enableReverbAndChorus;

        private readonly int minimumVoiceDuration;

        private readonly Dictionary<int, Preset> presetLookup;
        private readonly Preset defaultPreset = null!;

        private readonly Channel[] channels;

        private readonly VoiceCollection voices;

        private readonly float[] blockLeft;
        private readonly float[] blockRight;

        private readonly float inverseBlockSize;

        private int blockRead;

        private float masterVolume;

        private Reverb? reverb;
        private float[]? reverbInput;
        private float[]? reverbOutputLeft;
        private float[]? reverbOutputRight;

        private Chorus? chorus;
        private float[]? chorusInputLeft;
        private float[]? chorusInputRight;
        private float[]? chorusOutputLeft;
        private float[]? chorusOutputRight;

        /// <summary>
        /// Initializes a new synthesizer using a specified SoundFont and sample rate.
        /// </summary>
        /// <param name="soundFontPath">The SoundFont file name and path.</param>
        /// <param name="sampleRate">The sample rate for synthesis.</param>
        public Synthesizer(string soundFontPath, int sampleRate) : this(new SoundFont(soundFontPath), new SynthesizerSettings(sampleRate))
        {
        }

        /// <summary>
        /// Initializes a new synthesizer using a specified SoundFont and sample rate.
        /// </summary>
        /// <param name="soundFont">The SoundFont instance.</param>
        /// <param name="sampleRate">The sample rate for synthesis.</param>
        public Synthesizer(SoundFont soundFont, int sampleRate) : this(soundFont, new SynthesizerSettings(sampleRate))
        {
        }

        /// <summary>
        /// Initializes a new synthesizer using a specified SoundFont and settings.
        /// </summary>
        /// <param name="soundFontPath">The SoundFont file name and path.</param>
        /// <param name="settings">The settings for synthesis.</param>
        public Synthesizer(string soundFontPath, SynthesizerSettings settings) : this(new SoundFont(soundFontPath), settings)
        {
        }

        /// <summary>
        /// Initializes a new synthesizer using a specified SoundFont and settings.
        /// </summary>
        /// <param name="soundFont">The SoundFont instance.</param>
        /// <param name="settings">The settings for synthesis.</param>
        public Synthesizer(SoundFont soundFont, SynthesizerSettings settings)
        {
            if (soundFont == null)
            {
                throw new ArgumentNullException(nameof(soundFont));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            this.soundFont = soundFont;
            this.sampleRate = settings.SampleRate;
            this.blockSize = settings.BlockSize;
            this.maximumPolyphony = settings.MaximumPolyphony;
            this.enableReverbAndChorus = settings.EnableReverbAndChorus;

            minimumVoiceDuration = sampleRate / 500;

            presetLookup = new Dictionary<int, Preset>();

            var minPresetId = int.MaxValue;
            foreach (var preset in soundFont.PresetArray)
            {
                // The preset ID is Int32, where the upper 16 bits represent the bank number
                // and the lower 16 bits represent the patch number.
                // This ID is used to search for presets by the combination of bank number
                // and patch number.
                var presetId = (preset.BankNumber << 16) | preset.PatchNumber;
                if (!presetLookup.ContainsKey(presetId)) presetLookup.Add(presetId, preset);

                // The preset with the minimum ID number will be default.
                // If the SoundFont is GM compatible, the piano will be chosen.
                if (presetId < minPresetId)
                {
                    defaultPreset = preset;
                    minPresetId = presetId;
                }
            }
            // Default preset will never be null.
            // This assertion suppresses the nullable warning.
            Debug.Assert(defaultPreset != null);

            channels = new Channel[channelCount];
            for (var i = 0; i < channels.Length; i++)
            {
                channels[i] = new Channel(this, i == percussionChannel);
            }

            voices = new VoiceCollection(this, maximumPolyphony);

            blockLeft = new float[blockSize];
            blockRight = new float[blockSize];

            inverseBlockSize = 1F / blockSize;

            blockRead = blockSize;

            masterVolume = 0.5F;

            if (enableReverbAndChorus)
            {
                reverb = new Reverb(sampleRate);
                reverbInput = new float[blockSize];
                reverbOutputLeft = new float[blockSize];
                reverbOutputRight = new float[blockSize];

                chorus = new Chorus(sampleRate, 0.002, 0.0019, 0.4);
                chorusInputLeft = new float[blockSize];
                chorusInputRight = new float[blockSize];
                chorusOutputLeft = new float[blockSize];
                chorusOutputRight = new float[blockSize];
            }
        }

        /// <summary>
        /// Processes a MIDI message.
        /// </summary>
        /// <param name="channel">The channel to which the message is sent.</param>
        /// <param name="command">The type of the message.</param>
        /// <param name="data1">The first data part of the message.</param>
        /// <param name="data2">The second data part of the message.</param>
        public void ProcessMidiMessage(int channel, int command, int data1, int data2)
        {
            if (!(0 <= channel && channel < channels.Length))
            {
                return;
            }

            var channelInfo = channels[channel];

            switch (command)
            {
                case 0x80: // Note Off
                    NoteOff(channel, data1);
                    break;

                case 0x90: // Note On
                    NoteOn(channel, data1, data2);
                    break;

                case 0xB0: // Controller
                    switch (data1)
                    {
                        case 0x00: // Bank Selection
                            channelInfo.SetBank(data2);
                            break;

                        case 0x01: // Modulation Coarse
                            channelInfo.SetModulationCoarse(data2);
                            break;

                        case 0x21: // Modulation Fine
                            channelInfo.SetModulationFine(data2);
                            break;

                        case 0x06: // Data Entry Coarse
                            channelInfo.DataEntryCoarse(data2);
                            break;

                        case 0x26: // Data Entry Fine
                            channelInfo.DataEntryFine(data2);
                            break;

                        case 0x07: // Channel Volume Coarse
                            channelInfo.SetVolumeCoarse(data2);
                            break;

                        case 0x27: // Channel Volume Fine
                            channelInfo.SetVolumeFine(data2);
                            break;

                        case 0x0A: // Pan Coarse
                            channelInfo.SetPanCoarse(data2);
                            break;

                        case 0x2A: // Pan Fine
                            channelInfo.SetPanFine(data2);
                            break;

                        case 0x0B: // Expression Coarse
                            channelInfo.SetExpressionCoarse(data2);
                            break;

                        case 0x2B: // Expression Fine
                            channelInfo.SetExpressionFine(data2);
                            break;

                        case 0x40: // Hold Pedal
                            channelInfo.SetHoldPedal(data2);
                            break;

                        case 0x5B: // Reverb Send
                            channelInfo.SetReverbSend(data2);
                            break;

                        case 0x5D: // Chorus Send
                            channelInfo.SetChorusSend(data2);
                            break;

                        case 0x63: // NRPN Coarse
                            channelInfo.SetNrpnCoarse(data2);
                            break;

                        case 0x62: // NRPN Fine
                            channelInfo.SetNrpnFine(data2);
                            break;

                        case 0x65: // RPN Coarse
                            channelInfo.SetRpnCoarse(data2);
                            break;

                        case 0x64: // RPN Fine
                            channelInfo.SetRpnFine(data2);
                            break;

                        case 0x78: // All Sound Off
                            NoteOffAll(channel, true);
                            break;

                        case 0x79: // Reset All Controllers
                            ResetAllControllers(channel);
                            break;

                        case 0x7B: // All Note Off
                            NoteOffAll(channel, false);
                            break;
                    }
                    break;

                case 0xC0: // Program Change
                    channelInfo.SetPatch(data1);
                    break;

                case 0xE0: // Pitch Bend
                    channelInfo.SetPitchBend(data1, data2);
                    break;
            }
        }

        /// <summary>
        /// Stops a note.
        /// </summary>
        /// <param name="channel">The channel of the note.</param>
        /// <param name="key">The key of the note.</param>
        public void NoteOff(int channel, int key)
        {
            if (!(0 <= channel && channel < channels.Length))
            {
                return;
            }

            foreach (var voice in voices)
            {
                if (voice.Channel == channel && voice.Key == key)
                {
                    voice.End();
                }
            }
        }

        /// <summary>
        /// Starts a note.
        /// </summary>
        /// <param name="channel">The channel of the note.</param>
        /// <param name="key">The key of the note.</param>
        /// <param name="velocity">The velocity of the note.</param>
        public void NoteOn(int channel, int key, int velocity)
        {
            if (velocity == 0)
            {
                NoteOff(channel, key);
                return;
            }

            if (!(0 <= channel && channel < channels.Length))
            {
                return;
            }

            var channelInfo = channels[channel];

            var presetId = (channelInfo.BankNumber << 16) | channelInfo.PatchNumber;

            Preset? preset;
            if (!presetLookup.TryGetValue(presetId, out preset))
            {
                // Try fallback to the GM sound set.
                // Normally, the given patch number + the bank number 0 will work.
                // For drums (bank number >= 128), it seems to be better to select the standard set (128:0).
                var gmPresetId = channelInfo.BankNumber < 128 ? channelInfo.PatchNumber : (128 << 16);

                if (!presetLookup.TryGetValue(gmPresetId, out preset))
                {
                    // No corresponding preset was found. Use the default one...
                    preset = defaultPreset!;
                }
            }

            NoteOnCounter = VariationRandom.Next();
            foreach (var presetRegion in preset.RegionArray)
            {
                if (presetRegion.Contains(key, velocity))
                {
                    foreach (var instrumentRegion in presetRegion.Instrument.RegionArray)
                    {
                        if (instrumentRegion.Contains(key, velocity))
                        {
                            int[]? modOffsets = null;
                            if (presetRegion.Modulators.Length > 0 || instrumentRegion.Modulators.Length > 0)
                            {
                                modOffsets = new int[61];
                                var any = ModulatorEval.Accumulate(instrumentRegion.Modulators, key, velocity, modOffsets);
                                any |= ModulatorEval.Accumulate(presetRegion.Modulators, key, velocity, modOffsets);
                                if (!any) modOffsets = null;
                            }
                            var regionPair = new RegionPair(presetRegion, instrumentRegion, modOffsets);

                            var voice = voices.RequestNew(instrumentRegion, channel);
                            if (voice != null)
                            {
                                voice.Start(regionPair, channel, key, velocity);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Stops all the notes.
        /// </summary>
        /// <param name="immediate">If <c>true</c>, notes will stop immediately without the release sound.</param>
        public void NoteOffAll(bool immediate)
        {
            if (immediate)
            {
                voices.Clear();
            }
            else
            {
                foreach (var voice in voices)
                {
                    voice.End();
                }
            }
        }

        /// <summary>
        /// Stops all the notes in the specified channel.
        /// </summary>
        /// <param name="channel">The channel in which the notes will be stopped.</param>
        /// <param name="immediate">If <c>true</c>, notes will stop immediately without the release sound.</param>
        public void NoteOffAll(int channel, bool immediate)
        {
            if (immediate)
            {
                foreach (var voice in voices)
                {
                    if (voice.Channel == channel)
                    {
                        voice.Kill();
                    }
                }
            }
            else
            {
                foreach (var voice in voices)
                {
                    if (voice.Channel == channel)
                    {
                        voice.End();
                    }
                }
            }
        }

        /// <summary>
        /// Resets all the controllers.
        /// </summary>
        public void ResetAllControllers()
        {
            foreach (var channel in channels)
            {
                channel.ResetAllControllers();
            }
        }

        /// <summary>
        /// Resets all the controllers of the specified channel.
        /// </summary>
        /// <param name="channel">The channel to be reset.</param>
        public void ResetAllControllers(int channel)
        {
            if (!(0 <= channel && channel < channels.Length))
            {
                return;
            }

            channels[channel].ResetAllControllers();
        }

        /// <summary>
        /// Resets the synthesizer.
        /// </summary>
        public void Reset()
        {
            voices.Clear();

            foreach (var channel in channels)
            {
                channel.Reset();
            }

            if (enableReverbAndChorus)
            {
                reverb!.Mute();
                chorus!.Mute();
            }

            blockRead = blockSize;
        }

        /// <summary>
        /// Renders dry stereo output plus a stereo reverb-send bus (each voice weighted by its reverb send).
        /// </summary>
        public void Render(float[] left, float[] right, float[] sendLeft, float[] sendRight, int offset, int count)
        {
            var wrote = 0;
            while (wrote < count)
            {
                if (blockRead == blockSize)
                {
                    RenderBlock();
                    blockRead = 0;
                }

                var srcRem = blockSize - blockRead;
                var dstRem = count - wrote;
                var rem = Math.Min(srcRem, dstRem);

                Array.Copy(blockLeft, blockRead, left, offset + wrote, rem);
                Array.Copy(blockRight, blockRead, right, offset + wrote, rem);
                Array.Copy(sendBlockLeft, blockRead, sendLeft, offset + wrote, rem);
                Array.Copy(sendBlockRight, blockRead, sendRight, offset + wrote, rem);

                blockRead += rem;
                wrote += rem;
            }
        }

        /// <summary>Per-note random variation of pitch, tone and level (0 = none, 1 = natural, 2 = loose).</summary>
        public float NoteVariation = 1F;
        internal readonly Random VariationRandom = new Random();
        internal int NoteOnCounter;

        private float[] sendBlockLeft = new float[0];
        private float[] sendBlockRight = new float[0];

        private void RenderBlock()
        {
            if (sendBlockLeft.Length != blockSize)
            {
                sendBlockLeft = new float[blockSize];
                sendBlockRight = new float[blockSize];
            }

            voices.Process();

            Array.Clear(blockLeft, 0, blockLeft.Length);
            Array.Clear(blockRight, 0, blockRight.Length);
            Array.Clear(sendBlockLeft, 0, sendBlockLeft.Length);
            Array.Clear(sendBlockRight, 0, sendBlockRight.Length);
            foreach (var voice in voices)
            {
                var previousGainLeft = masterVolume * voice.PreviousMixGainLeft;
                var currentGainLeft = masterVolume * voice.CurrentMixGainLeft;
                WriteBlock(previousGainLeft, currentGainLeft, voice.Block, blockLeft);
                var previousGainRight = masterVolume * voice.PreviousMixGainRight;
                var currentGainRight = masterVolume * voice.CurrentMixGainRight;
                WriteBlock(previousGainRight, currentGainRight, voice.Block, blockRight);

                WriteBlock(voice.PreviousReverbSend * previousGainLeft, voice.CurrentReverbSend * currentGainLeft, voice.Block, sendBlockLeft);
                WriteBlock(voice.PreviousReverbSend * previousGainRight, voice.CurrentReverbSend * currentGainRight, voice.Block, sendBlockRight);
            }
        }

        private void WriteBlock(float previousGain, float currentGain, float[] source, float[] destination)
        {
            if (Math.Max(previousGain, currentGain) < SoundFontMath.NonAudible)
            {
                return;
            }

            if (MathF.Abs(currentGain - previousGain) < 1.0E-3)
            {
                ArrayMath.MultiplyAdd(currentGain, source, destination);
            }
            else
            {
                var step = inverseBlockSize * (currentGain - previousGain);
                ArrayMath.MultiplyAdd(previousGain, step, source, destination);
            }
        }

        /// <summary>
        /// The block size for rendering waveform.
        /// </summary>
        public int BlockSize => blockSize;

        /// <summary>
        /// The number of maximum polyphony.
        /// </summary>
        public int MaximumPolyphony => maximumPolyphony;

        /// <summary>
        /// The number of channels.
        /// </summary>
        /// <remarks>
        /// This value is always 16.
        /// </remarks>
        public int ChannelCount => channelCount;

        /// <summary>
        /// The percussion channel.
        /// </summary>
        /// <remarks>
        /// This value is always 9.
        /// </remarks>
        public int PercussionChannel => percussionChannel;

        /// <summary>
        /// The SoundFont used as the audio source.
        /// </summary>
        public SoundFont SoundFont => soundFont;

        /// <summary>
        /// The sample rate for synthesis.
        /// </summary>
        public int SampleRate => sampleRate;

        /// <summary>
        /// The number of voices currently playing.
        /// </summary>
        public int ActiveVoiceCount => voices.ActiveVoiceCount;

        /// <summary>
        /// Gets or sets the master volume.
        /// </summary>
        public float MasterVolume
        {
            get => masterVolume;
            set => masterVolume = value;
        }

        internal int MinimumVoiceDuration => minimumVoiceDuration;
        internal Channel[] Channels => channels;
    }
}
