using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Win32;

namespace Orchestrion.App
{
    internal sealed class Settings
    {
        public int Style = -1;              // -1 = shuffle
        public int Volume = 80;             // 0..100
        public bool FullOrchestra = true;
        public bool Continuous = true;      // each piece flows into the next
        public bool CloseToTray = true;
        public bool TrayHintShown;
        public int Human = 100, Speed = 100, Reverb = 100, Energy = 1, KeyMode = 0, Length = 1;

        public Orchestrion.Music.PieceOptions ToOptions() => new Orchestrion.Music.PieceOptions
        {
            Humanize = Human / 100.0, TempoScale = Speed / 100.0, Energy = Energy - 1, Mode = KeyMode, LengthScale = Length == 0 ? 0.6 : (Length == 2 ? 1.7 : 1.0),
        };

        private static string FilePath => Path.Combine(Program.DataDir, "settings.txt");

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var i = line.IndexOf('=');
                    if (i > 0) d[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
                if (d.TryGetValue("style", out var v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var st)) s.Style = st;
                if (d.TryGetValue("volume", out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var vol)) s.Volume = Math.Max(0, Math.Min(100, vol));
                if (d.TryGetValue("fullOrchestra", out v)) s.FullOrchestra = v == "1";
                if (d.TryGetValue("continuous", out v)) s.Continuous = v == "1";
                if (s.Style < -3) s.Style = -1;
                if (d.TryGetValue("closeToTray", out v)) s.CloseToTray = v == "1";
                if (d.TryGetValue("trayHintShown", out v)) s.TrayHintShown = v == "1";
                int I(string k, int def, int lo, int hi) => d.TryGetValue(k, out var x) && int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Max(lo, Math.Min(hi, n)) : def;
                s.Human = I("human", 100, 0, 200); s.Speed = I("speed", 100, 70, 140); s.Reverb = I("reverb", 100, 0, 200); s.Energy = I("energy", 1, 0, 2); s.KeyMode = I("keyMode", 0, 0, 2); s.Length = I("length", 1, 0, 2);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                File.WriteAllLines(FilePath, new[]
                {
                    "style=" + Style.ToString(CultureInfo.InvariantCulture),
                    "volume=" + Volume.ToString(CultureInfo.InvariantCulture),
                    "fullOrchestra=" + (FullOrchestra ? "1" : "0"),
                    "continuous=" + (Continuous ? "1" : "0"),
                    "closeToTray=" + (CloseToTray ? "1" : "0"),
                    "trayHintShown=" + (TrayHintShown ? "1" : "0"),
                    "human=" + Human, "speed=" + Speed, "reverb=" + Reverb, "energy=" + Energy, "keyMode=" + KeyMode, "length=" + Length,
                });
            }
            catch { }
        }

        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "Orchestrion";

        public static bool StartWithWindows
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                        return k?.GetValue(RunName) is string;
                }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true) ?? Registry.CurrentUser.CreateSubKey(RunKey))
                    {
                        if (k == null) return;
                        if (value) k.SetValue(RunName, "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --tray");
                        else if (k.GetValue(RunName) != null) k.DeleteValue(RunName, false);
                    }
                }
                catch { }
            }
        }
    }
}
