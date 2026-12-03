using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Orchestrion.App
{
    internal static class Program
    {
        internal const string ShowEventName = "Orchestrion.Show.v1";

        [STAThread]
        private static void Main(string[] args)
        {
            using (var mutex = new Mutex(true, "Orchestrion.SingleInstance.v1", out var createdNew))
            {
                if (!createdNew)
                {
                    try
                    {
                        using (var ev = EventWaitHandle.OpenExisting(ShowEventName)) ev.Set();
                    }
                    catch { }
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Report(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Report(e.ExceptionObject as Exception);
                var hidden = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                Application.Run(new MainForm(hidden));
                GC.KeepAlive(mutex);
            }
        }

        internal static string DataDir
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Orchestrion");
                try { Directory.CreateDirectory(d); } catch { }
                return d;
            }
        }

        internal static void Report(Exception? ex)
        {
            if (ex == null) return;
            try { File.AppendAllText(Path.Combine(DataDir, "error.log"), DateTime.Now.ToString("s") + "  " + ex + Environment.NewLine + Environment.NewLine); } catch { }
        }
    }
}
