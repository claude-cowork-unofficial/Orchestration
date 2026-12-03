using System;
using System.IO;
using System.Threading.Tasks;
using MeltySynth;

namespace Orchestrion.Audio
{
    /// <summary>
    /// Loads the bundled orchestra bank: an SF2 skeleton plus losslessly packed sample data
    /// (fixed linear prediction + Rice coding in 4096-sample blocks).
    /// </summary>
    public static class BankLoader
    {
        private const int BlockSize = 4096;
        private const int Esc = 24;
        private const int EscBits = 24;

        public static SoundFont Load(Stream stream)
        {
            var br = new BinaryReader(stream);
            var magic = new string(br.ReadChars(4));
            if (magic != "ORCR") throw new InvalidDataException("Not an Orchestrion bank.");
            var version = br.ReadInt32();
            var preLen = br.ReadInt32();
            var postLen = br.ReadInt32();
            var sampleCount = br.ReadInt32();
            var blockCount = br.ReadInt32();
            var pre = br.ReadBytes(preLen);
            var post = br.ReadBytes(postLen);
            var offsets = new uint[blockCount + 1];
            for (var i = 0; i <= blockCount; i++) offsets[i] = br.ReadUInt32();
            var payload = ReadFully(br, (int)offsets[blockCount]);

            var samples = new short[sampleCount];
            Parallel.For(0, blockCount, b =>
            {
                var start = b * BlockSize;
                var n = Math.Min(BlockSize, sampleCount - start);
                DecodeBlock(payload, (int)offsets[b], samples, start, n);
            });

            var skeleton = new byte[preLen + postLen];
            Buffer.BlockCopy(pre, 0, skeleton, 0, preLen);
            Buffer.BlockCopy(post, 0, skeleton, preLen, postLen);
            using (var ms = new MemoryStream(skeleton))
            {
                return new SoundFont(ms, samples);
            }
        }

        private static byte[] ReadFully(BinaryReader br, int count)
        {
            var buf = new byte[count];
            var read = 0;
            while (read < count)
            {
                var r = br.Read(buf, read, count - read);
                if (r <= 0) throw new EndOfStreamException();
                read += r;
            }
            return buf;
        }

        private struct BitReader
        {
            private readonly byte[] data;
            private int pos;      // next byte
            private ulong cache;  // bits left-aligned
            private int bits;

            public BitReader(byte[] data, int pos)
            {
                this.data = data; this.pos = pos; cache = 0; bits = 0;
            }

            private void Fill()
            {
                while (bits <= 56)
                {
                    ulong b = pos < data.Length ? data[pos] : (byte)0;
                    pos++;
                    cache |= b << (56 - bits);
                    bits += 8;
                }
            }

            public int Read(int n)
            {
                if (n == 0) return 0;
                if (bits < n) Fill();
                var v = (int)(cache >> (64 - n));
                cache <<= n;
                bits -= n;
                return v;
            }

            public int ReadUnary()
            {
                var q = 0;
                while (true)
                {
                    if (bits == 0) Fill();
                    if (cache == 0)
                    {
                        q += bits; cache = 0; bits = 0;
                        continue;
                    }
                    // count leading zeros within the valid bits
                    while ((cache & 0x8000000000000000UL) == 0)
                    {
                        cache <<= 1; bits--; q++;
                        if (bits == 0) break;
                    }
                    if (bits == 0) continue;
                    cache <<= 1; bits--; // consume the terminating 1
                    return q;
                }
            }
        }

        private static void DecodeBlock(byte[] payload, int offset, short[] dst, int start, int n)
        {
            var br = new BitReader(payload, offset);
            var order = br.Read(3);
            var k = br.Read(5);
            var x = new int[n];
            for (var i = 0; i < order && i < n; i++) x[i] = (short)br.Read(16);
            for (var i = order; i < n; i++)
            {
                var q = br.ReadUnary();
                int u;
                if (q >= Esc) u = br.Read(EscBits);
                else u = (q << k) | br.Read(k);
                var r = (u >> 1) ^ -(u & 1);
                switch (order)
                {
                    case 0: x[i] = r; break;
                    case 1: x[i] = r + x[i - 1]; break;
                    case 2: x[i] = r + 2 * x[i - 1] - x[i - 2]; break;
                    case 3: x[i] = r + 3 * x[i - 1] - 3 * x[i - 2] + x[i - 3]; break;
                    default: x[i] = r + 4 * x[i - 1] - 6 * x[i - 2] + 4 * x[i - 3] - x[i - 4]; break;
                }
            }
            for (var i = 0; i < n; i++) dst[start + i] = (short)x[i];
        }
    }
}
