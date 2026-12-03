using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Orchestrion.App
{
    /// <summary>
    /// Streams audio from a render callback to the default Windows output device through the waveOut API.
    /// </summary>
    internal sealed class WaveOutPlayer : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct WaveFormatEx
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHdr
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hWaveOut, int uDeviceID, ref WaveFormatEx lpFormat, IntPtr dwCallback, IntPtr dwInstance, int dwFlags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr hWaveOut);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr hWaveOut);
        [DllImport("winmm.dll")] private static extern int waveOutPause(IntPtr hWaveOut);
        [DllImport("winmm.dll")] private static extern int waveOutRestart(IntPtr hWaveOut);

        private const int WAVE_MAPPER = -1;
        private const int CALLBACK_EVENT = 0x00050000;
        private const uint WHDR_DONE = 0x00000001;
        private const int BufferCount = 8;
        private const int Frames = 2048;

        private readonly int sampleRate;
        private readonly Action<float[], float[], int> render;
        private readonly AutoResetEvent bufferDone = new AutoResetEvent(false);
        private readonly Thread thread;
        private volatile bool running = true;
        private volatile bool paused;
        private IntPtr handle = IntPtr.Zero;
        private readonly IntPtr[] headers = new IntPtr[BufferCount];
        private readonly IntPtr[] data = new IntPtr[BufferCount];
        private readonly bool[] queued = new bool[BufferCount];
        private readonly float[] left = new float[Frames], right = new float[Frames];
        private readonly short[] pcm = new short[Frames * 2];
        private uint dither = 22222;
        private readonly object devLock = new object();

        public event Action<Exception>? Error;

        public WaveOutPlayer(int sampleRate, Action<float[], float[], int> render)
        {
            this.sampleRate = sampleRate;
            this.render = render;
            var hdrSize = Marshal.SizeOf(typeof(WaveHdr));
            for (var i = 0; i < BufferCount; i++)
            {
                headers[i] = Marshal.AllocHGlobal(hdrSize);
                data[i] = Marshal.AllocHGlobal(Frames * 4);
            }
            thread = new Thread(Loop) { IsBackground = true, Name = "Orchestrion audio", Priority = ThreadPriority.AboveNormal };
            thread.Start();
        }

        public bool Paused
        {
            get { return paused; }
            set
            {
                lock (devLock)
                {
                    paused = value;
                    if (handle != IntPtr.Zero)
                    {
                        if (value) waveOutPause(handle); else waveOutRestart(handle);
                    }
                }
            }
        }

        private bool Open()
        {
            var fmt = new WaveFormatEx
            {
                wFormatTag = 1,
                nChannels = 2,
                nSamplesPerSec = (uint)sampleRate,
                wBitsPerSample = 16,
                nBlockAlign = 4,
                nAvgBytesPerSec = (uint)(sampleRate * 4),
                cbSize = 0
            };
            var res = waveOutOpen(out handle, WAVE_MAPPER, ref fmt, bufferDone.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CALLBACK_EVENT);
            if (res != 0) { handle = IntPtr.Zero; return false; }
            var hdrSize = Marshal.SizeOf(typeof(WaveHdr));
            for (var i = 0; i < BufferCount; i++)
            {
                var h = new WaveHdr { lpData = data[i], dwBufferLength = Frames * 4 };
                Marshal.StructureToPtr(h, headers[i], false);
                waveOutPrepareHeader(handle, headers[i], hdrSize);
                queued[i] = false;
            }
            if (paused) waveOutPause(handle);
            return true;
        }

        private void Close()
        {
            if (handle == IntPtr.Zero) return;
            var hdrSize = Marshal.SizeOf(typeof(WaveHdr));
            waveOutReset(handle);
            for (var i = 0; i < BufferCount; i++) waveOutUnprepareHeader(handle, headers[i], hdrSize);
            waveOutClose(handle);
            handle = IntPtr.Zero;
        }

        private void Loop()
        {
            var hdrSize = Marshal.SizeOf(typeof(WaveHdr));
            while (running)
            {
                try
                {
                    var openFailed = false;
                    lock (devLock)
                    {
                        if (handle == IntPtr.Zero && !Open()) openFailed = true;
                    }
                    if (openFailed) { Thread.Sleep(1000); continue; }
                    if (paused) { bufferDone.WaitOne(100); continue; }
                    var wrote = false;
                    for (var i = 0; i < BufferCount && running; i++)
                    {
                        if (queued[i])
                        {
                            var h = (WaveHdr)Marshal.PtrToStructure(headers[i], typeof(WaveHdr))!;
                            if ((h.dwFlags & WHDR_DONE) == 0) continue;
                        }
                        Fill(i);
                        int res;
                        lock (devLock) { res = handle == IntPtr.Zero ? -1 : waveOutWrite(handle, headers[i], hdrSize); }
                        if (res != 0)
                        {
                            // device lost (for example unplugged): reopen
                            lock (devLock) { Close(); }
                            Thread.Sleep(300);
                            break;
                        }
                        queued[i] = true;
                        wrote = true;
                    }
                    if (!wrote) bufferDone.WaitOne(50);
                }
                catch (Exception ex)
                {
                    try { Error?.Invoke(ex); } catch { }
                    Thread.Sleep(200);
                }
            }
            lock (devLock) { Close(); }
        }

        private void Fill(int i)
        {
            render(left, right, Frames);
            for (var k = 0; k < Frames; k++)
            {
                pcm[2 * k] = ToPcm(left[k]);
                pcm[2 * k + 1] = ToPcm(right[k]);
            }
            Marshal.Copy(pcm, 0, data[i], Frames * 2);
            // reset the header flags except "prepared"
            var h = (WaveHdr)Marshal.PtrToStructure(headers[i], typeof(WaveHdr))!;
            h.dwFlags &= ~WHDR_DONE;
            h.dwBufferLength = Frames * 4;
            Marshal.StructureToPtr(h, headers[i], false);
        }

        private short ToPcm(float x)
        {
            // TPDF dither
            dither = dither * 1664525u + 1013904223u;
            var r1 = (dither >> 8) * (1.0f / 16777216f);
            dither = dither * 1664525u + 1013904223u;
            var r2 = (dither >> 8) * (1.0f / 16777216f);
            var v = x * 32767f + (r1 - r2);
            if (v > 32767f) v = 32767f; else if (v < -32768f) v = -32768f;
            return (short)Math.Round(v);
        }

        public void Dispose()
        {
            running = false;
            bufferDone.Set();
            thread.Join(2000);
            for (var i = 0; i < BufferCount; i++)
            {
                Marshal.FreeHGlobal(headers[i]);
                Marshal.FreeHGlobal(data[i]);
            }
        }
    }
}
