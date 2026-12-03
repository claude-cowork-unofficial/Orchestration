using System;
using System.IO;

namespace MeltySynth
{
    internal struct Zone
    {
        private ArraySegment<Generator> generators;
        private ArraySegment<ModulatorRecord> modulators;

        private Zone(ArraySegment<Generator> generators, ArraySegment<ModulatorRecord> modulators)
        {
            this.generators = generators;
            this.modulators = modulators;
        }

        private Zone(ZoneInfo info, Generator[] generators, ModulatorRecord[] modulators)
        {
            this.generators = new ArraySegment<Generator>(generators, info.GeneratorIndex, info.GeneratorCount);
            var mi = Math.Min(info.ModulatorIndex, modulators.Length);
            var mc = Math.Max(0, Math.Min(info.ModulatorCount, modulators.Length - mi));
            this.modulators = new ArraySegment<ModulatorRecord>(modulators, mi, mc);
        }

        internal static Zone[] Create(ZoneInfo[] infos, Generator[] generators, ModulatorRecord[] modulators)
        {
            if (infos.Length <= 1)
            {
                throw new InvalidDataException("No valid zone was found.");
            }

            // The last one is the terminator.
            var zones = new Zone[infos.Length - 1];
            for (var i = 0; i < zones.Length; i++)
            {
                zones[i] = new Zone(infos[i], generators, modulators);
            }

            return zones;
        }

        public static Zone Empty => new Zone(new ArraySegment<Generator>(new Generator[0]), new ArraySegment<ModulatorRecord>(new ModulatorRecord[0]));

        public ArraySegment<Generator> Generators => generators;
        public ArraySegment<ModulatorRecord> Modulators => modulators;
    }
}
