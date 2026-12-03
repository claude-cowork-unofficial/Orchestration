using System;
using System.Collections.Generic;
using System.IO;

namespace MeltySynth
{
    // SoundFont 2.01 modulator record. This engine evaluates modulators whose sources are
    // fixed for the life of a note (note-on velocity and key number), which is what the
    // bundled instruments use for velocity-dependent brightness, attack and sample offset.
    internal struct ModulatorRecord
    {
        public ushort Source;
        public ushort Destination;
        public short Amount;
        public ushort AmountSource;
        public ushort Transform;

        internal static ModulatorRecord[] ReadFromChunk(BinaryReader reader, int size)
        {
            if (size % 10 != 0)
            {
                throw new InvalidDataException("The modulator list is invalid.");
            }
            var count = size / 10;
            var mods = new ModulatorRecord[count];
            for (var i = 0; i < count; i++)
            {
                mods[i].Source = reader.ReadUInt16();
                mods[i].Destination = reader.ReadUInt16();
                mods[i].Amount = reader.ReadInt16();
                mods[i].AmountSource = reader.ReadUInt16();
                mods[i].Transform = reader.ReadUInt16();
            }
            return mods;
        }

        internal bool SameIdentity(ModulatorRecord other)
        {
            return Source == other.Source && Destination == other.Destination && AmountSource == other.AmountSource;
        }
    }

    internal static class ModulatorEval
    {
        internal static ModulatorRecord[] Merge(ArraySegment<ModulatorRecord> global, ArraySegment<ModulatorRecord> local)
        {
            var list = new List<ModulatorRecord>();
            for (var i = 0; i < local.Count; i++)
            {
                var m = local.Array![local.Offset + i];
                if (m.Source == 0 && m.Destination == 0 && m.Amount == 0) continue;
                list.Add(m);
            }
            for (var i = 0; i < global.Count; i++)
            {
                var g = global.Array![global.Offset + i];
                if (g.Source == 0 && g.Destination == 0 && g.Amount == 0) continue;
                var overridden = false;
                foreach (var m in list)
                {
                    if (m.SameIdentity(g)) { overridden = true; break; }
                }
                if (!overridden) list.Add(g);
            }
            return list.ToArray();
        }

        // Returns null if the source cannot be evaluated at note-on time.
        private static double? SourceValue(ushort src, int key, int velocity)
        {
            var index = src & 0x7F;
            var isCC = (src & 0x80) != 0;
            var negative = (src & 0x100) != 0;
            var bipolar = (src & 0x200) != 0;
            var type = src >> 10;
            if (isCC) return null;
            double x;
            switch (index)
            {
                case 0: return 1.0; // "No controller" behaves as constant 1.
                case 2: x = velocity / 127.0; break;
                case 3: x = key / 127.0; break;
                default: return null;
            }
            if (negative) x = 1.0 - x;
            if (!bipolar)
            {
                return Curve(type, x);
            }
            else
            {
                if (type == 3) return x >= 0.5 ? 1.0 : -1.0;
                if (x >= 0.5) return Curve(type, 2.0 * x - 1.0);
                return -Curve(type, 1.0 - 2.0 * x);
            }
        }

        private static double Curve(int type, double x)
        {
            switch (type)
            {
                case 0: return x;
                case 1: return Concave(x);
                case 2: return 1.0 - Concave(1.0 - x);
                case 3: return x >= 0.5 ? 1.0 : 0.0;
                default: return x;
            }
        }

        private static double Concave(double x)
        {
            if (x <= 0) return 0;
            if (x >= 0.999) return 1;
            var v = -(20.0 / 96.0) * Math.Log10((1 - x) * (1 - x));
            return v < 0 ? 0 : (v > 1 ? 1 : v);
        }

        // Accumulates generator offsets for the given modulators. Returns true if anything was added.
        internal static bool Accumulate(ModulatorRecord[] mods, int key, int velocity, int[] offsets)
        {
            var any = false;
            foreach (var m in mods)
            {
                if (m.Destination >= 61) continue;      // linked modulators are not supported
                var srcIndex = m.Source & 0x7F;
                var srcIsCC = (m.Source & 0x80) != 0;
                // Velocity-to-attenuation is handled by the voice's own velocity curve.
                if (m.Destination == (int)GeneratorType.InitialAttenuation && !srcIsCC && srcIndex == 2) continue;
                var s = SourceValue(m.Source, key, velocity);
                if (s == null) continue;
                var a = SourceValue(m.AmountSource, key, velocity);
                if (a == null) continue;
                var v = m.Amount * s.Value * a.Value;
                if (m.Transform == 2) v = Math.Abs(v);
                offsets[m.Destination] += (int)Math.Round(v);
                any = true;
            }
            return any;
        }
    }
}
