using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Gtk;
using Orchestrion.Audio;

namespace Orchestrion.LinuxApp
{
    // Streams the engine's audio to the desktop sound server through pacat / pw-cat / aplay.
    internal sealed class PipePlayer : IDisposable
    {
        private readonly Action<float[], float[], int> render;
        private readonly Thread thread;
        private volatile bool running = true;
        private volatile bool paused;
        private Process? proc;
        private readonly object gate = new object();
        public string Backend { get; private set; } = "";

        public PipePlayer(Action<float[], float[], int> render)
        {
            this.render = render;
            thread = new Thread(Loop) { IsBackground = true, Name = "orchestrion-audio" };
            thread.Start();
        }

        public bool Paused
        {
            get => paused;
            set { paused = value; if (value) Stop(); }
        }

        private static string? Which(string name)
        {
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "/usr/bin:/bin").Split(':'))
            {
                var p = Path.Combine(dir, name);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        private Process? Start()
        {
            var candidates = new List<(string exe, string args)>
            {
                ("pacat", "--playback --raw --format=s16le --rate=48000 --channels=2 --latency-msec=250 --client-name=Orchestrion --stream-name=Music"),
                ("pw-cat", "--playback --format s16 --rate 48000 --channels 2 --latency 250ms -"),
                ("aplay", "-q -t raw -f S16_LE -r 48000 -c 2 -B 250000 -"),
            };
            foreach (var (exe, args) in candidates)
            {
                var path = Which(exe);
                if (path == null) continue;
                try
                {
                    var psi = new ProcessStartInfo(path, args) { RedirectStandardInput = true, UseShellExecute = false, RedirectStandardError = true };
                    var p = Process.Start(psi);
                    if (p == null) continue;
                    p.ErrorDataReceived += (s, e) => { };
                    p.BeginErrorReadLine();
                    Thread.Sleep(100);
                    if (p.HasExited) continue;
                    Backend = exe;
                    return p;
                }
                catch { }
            }
            Backend = "";
            return null;
        }

        private void Stop()
        {
            lock (gate)
            {
                try { if (proc != null && !proc.HasExited) proc.Kill(); } catch { }
                proc = null;
            }
        }

        private void Loop()
        {
            const int frames = 2048;
            var l = new float[frames]; var r = new float[frames];
            var bytes = new byte[frames * 4];
            uint dither = 12345;
            while (running)
            {
                if (paused) { Thread.Sleep(50); continue; }
                Stream? stdin;
                lock (gate)
                {
                    if (proc == null || proc.HasExited) proc = Start();
                    stdin = proc?.StandardInput.BaseStream;
                }
                if (stdin == null) { Thread.Sleep(1000); continue; }
                render(l, r, frames);
                for (var i = 0; i < frames; i++)
                {
                    for (var c = 0; c < 2; c++)
                    {
                        dither = dither * 1664525u + 1013904223u; var d1 = (dither >> 8) / 16777216f;
                        dither = dither * 1664525u + 1013904223u; var d2 = (dither >> 8) / 16777216f;
                        var v = (c == 0 ? l[i] : r[i]) * 32767f + d1 - d2;
                        var s = (short)Math.Max(-32768, Math.Min(32767, (int)Math.Round(v)));
                        bytes[i * 4 + c * 2] = (byte)(s & 0xff);
                        bytes[i * 4 + c * 2 + 1] = (byte)((s >> 8) & 0xff);
                    }
                }
                try { stdin.Write(bytes, 0, bytes.Length); stdin.Flush(); }
                catch { Stop(); Thread.Sleep(300); }
            }
            Stop();
        }

        public void Dispose() { running = false; Stop(); thread.Join(1000); }
    }

    internal sealed class Settings
    {
        public int Style = -1, Volume = 80;
        public bool FullOrchestra = true;
        public bool Continuous = true;
        public int Human = 100, Speed = 100, Reverb = 100, Energy = 1, KeyMode = 0, Length = 1;
        public Orchestrion.Music.PieceOptions ToOptions() => new Orchestrion.Music.PieceOptions
        {
            Humanize = Human / 100.0, TempoScale = Speed / 100.0, Energy = Energy - 1, Mode = KeyMode, LengthScale = Length == 0 ? 0.6 : (Length == 2 ? 1.7 : 1.0),
        };
        public static string Dir => Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"), "orchestrion");
        private static string FilePath => Path.Combine(Dir, "settings.txt");

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var i = line.IndexOf('='); if (i <= 0) continue;
                    var k = line.Substring(0, i).Trim(); var v = line.Substring(i + 1).Trim();
                    if (k == "style" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var st)) s.Style = st;
                    if (k == "volume" && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var vo)) s.Volume = Math.Max(0, Math.Min(100, vo));
                    if (k == "fullOrchestra") s.FullOrchestra = v == "1";
                    if (k == "continuous") s.Continuous = v == "1";
                    int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n);
                    if (k == "human") s.Human = Math.Max(0, Math.Min(200, n));
                    if (k == "speed") s.Speed = Math.Max(70, Math.Min(140, n));
                    if (k == "reverb") s.Reverb = Math.Max(0, Math.Min(200, n));
                    if (k == "energy") s.Energy = Math.Max(0, Math.Min(2, n));
                    if (k == "keyMode") s.KeyMode = Math.Max(0, Math.Min(2, n));
                    if (k == "length") s.Length = Math.Max(0, Math.Min(2, n));
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, new[] { "style=" + Style, "volume=" + Volume, "fullOrchestra=" + (FullOrchestra ? "1" : "0"), "continuous=" + (Continuous ? "1" : "0"),
                    "human=" + Human, "speed=" + Speed, "reverb=" + Reverb, "energy=" + Energy, "keyMode=" + KeyMode, "length=" + Length });
            }
            catch { }
        }

        private static string AutostartFile => Path.Combine(Path.GetDirectoryName(Dir)!, "autostart", "orchestrion.desktop");

        public static bool Autostart
        {
            get => File.Exists(AutostartFile);
            set
            {
                try
                {
                    if (value)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(AutostartFile)!);
                        File.WriteAllText(AutostartFile, "[Desktop Entry]\nType=Application\nName=Orchestrion\nExec=orchestrion --minimized\nIcon=orchestrion\nX-GNOME-Autostart-enabled=true\n");
                    }
                    else if (File.Exists(AutostartFile)) File.Delete(AutostartFile);
                }
                catch { }
            }
        }
    }

    internal static class Program
    {
        private const string Css = @"
window { background-color: #121419; }
label { color: #ece8de; }
.title { font-family: Georgia, serif; font-size: 30px; color: #d6b26a; }
.sub { color: #969288; font-size: 13px; }
.caps { color: #d6b26a; font-size: 11px; font-weight: bold; letter-spacing: 1px; }
.card { background-color: #1d2027; border-radius: 12px; padding: 14px; }
.style { font-family: Georgia, serif; font-size: 21px; }
.muted { color: #969288; }
.small { font-size: 12px; }
button.primary { background-image: none; background-color: #d6b26a; color: #121419; border: none; font-weight: bold; padding: 8px 18px; }
button.primary label { color: #121419; }
button.secondary { background-image: none; background-color: #121419; color: #d6b26a; border: 1px solid #d6b26a; font-weight: bold; padding: 8px 18px; }
button.secondary label { color: #d6b26a; }
list { background-color: #1d2027; }
list row { padding: 6px 14px; }
combobox button { background-image: none; background-color: #1d2027; color: #ece8de; }
combobox button label, combobox cellview { color: #ece8de; }
list row:selected { background-color: #2a2e38; }
list row:selected label.name { color: #d6b26a; }
.name { font-weight: bold; font-size: 14px; }
checkbutton label { color: #ece8de; }
scale trough { background-color: #2a2e38; }
scale highlight { background-color: #d6b26a; }
";

        [STAThread]
        private static int Main(string[] args)
        {
            var minimized = args.Contains("--minimized");
            if (args.Contains("--radio"))
                return Radio.Run();
            if (args.Contains("--render-test"))
                return RenderTest(args);
            Application.Init();
            var settings = Settings.Load();
            var css = new CssProvider();
            css.LoadFromData(Css);
            StyleContext.AddProviderForScreen(Gdk.Screen.Default, css, 800);

            var win = new Window("Orchestrion") { DefaultWidth = 620, DefaultHeight = 900, Resizable = true };
            win.WindowPosition = WindowPosition.Center;
            try { win.IconName = "orchestrion"; } catch { }
            var iconPath = "/usr/share/icons/hicolor/256x256/apps/orchestrion.png";
            if (File.Exists(iconPath)) try { win.Icon = new Gdk.Pixbuf(iconPath); } catch { }

            var root = new Box(Orientation.Vertical, 10) { MarginStart = 24, MarginEnd = 24, MarginTop = 18, MarginBottom = 18 };
            win.Add(root);
            var title = new Label("Orchestrion") { Xalign = 0 }; title.StyleContext.AddClass("title");
            var sub = new Label("Endless classical and jazz, composed and performed live on your PC") { Xalign = 0 }; sub.StyleContext.AddClass("sub");
            root.PackStart(title, false, false, 0); root.PackStart(sub, false, false, 0);

            var card = new Box(Orientation.Vertical, 4); card.StyleContext.AddClass("card");
            var caps = new Label("NOW PLAYING") { Xalign = 0 }; caps.StyleContext.AddClass("caps");
            var styleLabel = new Label("Tuning the orchestra...") { Xalign = 0, Ellipsize = Pango.EllipsizeMode.End }; styleLabel.StyleContext.AddClass("style");
            var detailLabel = new Label("Loading the instruments") { Xalign = 0, Ellipsize = Pango.EllipsizeMode.End }; detailLabel.StyleContext.AddClass("muted");
            var statusLabel = new Label("") { Xalign = 0 }; statusLabel.StyleContext.AddClass("muted"); statusLabel.StyleContext.AddClass("small");
            card.PackStart(caps, false, false, 0); card.PackStart(styleLabel, false, false, 0); card.PackStart(detailLabel, false, false, 0); card.PackStart(statusLabel, false, false, 0);
            root.PackStart(card, false, false, 4);

            var controls = new Box(Orientation.Horizontal, 10);
            var play = new Button("Pause") { Sensitive = false }; play.StyleContext.AddClass("primary");
            var next = new Button("Next piece") { Sensitive = false }; next.StyleContext.AddClass("secondary");
            var volLabel = new Label("Volume"); volLabel.StyleContext.AddClass("muted");
            var volume = new Scale(Orientation.Horizontal, 0, 100, 1) { DrawValue = false, Value = settings.Volume };
            controls.PackStart(play, false, false, 0); controls.PackStart(next, false, false, 0);
            controls.PackStart(volLabel, false, false, 8); controls.PackStart(volume, true, true, 0);
            root.PackStart(controls, false, false, 4);

            var listCaps = new Label("CHOOSE A STYLE") { Xalign = 0 }; listCaps.StyleContext.AddClass("caps");
            root.PackStart(listCaps, false, false, 4);
            var list = new ListBox { SelectionMode = SelectionMode.Single };
            for (var i = 0; i < Specials.Length + MusicEngine.StyleCount; i++)
            {
                var rowBox = new Box(Orientation.Vertical, 1);
                var st = IndexToStyle(i);
                var jazz = st == MusicEngine.ShuffleJazz || (st >= 0 && MusicEngine.StyleIsJazz(st));
                var n = new Label(ItemName(i) + (jazz ? "   JAZZ" : "")) { Xalign = 0 }; n.StyleContext.AddClass("name");
                var b = new Label(ItemBlurb(i)) { Xalign = 0, Ellipsize = Pango.EllipsizeMode.End }; b.StyleContext.AddClass("muted"); b.StyleContext.AddClass("small");
                rowBox.PackStart(n, false, false, 0); rowBox.PackStart(b, false, false, 0);
                list.Add(rowBox);
            }
            var scroll = new ScrolledWindow { HscrollbarPolicy = PolicyType.Never };
            scroll.Add(list);
            var frame = new Box(Orientation.Vertical, 0); frame.StyleContext.AddClass("card"); frame.PackStart(scroll, true, true, 0);
            root.PackStart(frame, true, true, 0);

            MusicEngine? engineRef = null;
            var grid = new Grid { RowSpacing = 6, ColumnSpacing = 10 };
            Label Lbl(string t) { var x = new Label(t) { Xalign = 0 }; x.StyleContext.AddClass("muted"); return x; }
            var spL = Lbl("Speed " + settings.Speed + "%");
            var spS = new Scale(Orientation.Horizontal, 70, 140, 1) { DrawValue = false, Value = settings.Speed, Hexpand = true };
            var rvL = Lbl("Reverb " + settings.Reverb + "%");
            var rvS = new Scale(Orientation.Horizontal, 0, 200, 1) { DrawValue = false, Value = settings.Reverb, Hexpand = true };
            grid.Attach(spL, 0, 0, 1, 1); grid.Attach(spS, 1, 0, 2, 1); grid.Attach(rvL, 3, 0, 1, 1); grid.Attach(rvS, 4, 0, 2, 1);
            void Apply() { settings.Save(); engineRef?.SetOptions(settings.ToOptions()); }
            spS.ValueChanged += (s2, e2) => { settings.Speed = (int)spS.Value; spL.Text = "Speed " + settings.Speed + "%"; };
            spS.ButtonReleaseEvent += (s2, e2) => Apply();
            rvS.ValueChanged += (s2, e2) => { settings.Reverb = (int)rvS.Value; rvL.Text = "Reverb " + settings.Reverb + "%"; if (engineRef != null) engineRef.ReverbAmount = settings.Reverb / 100f; settings.Save(); };
            ComboBoxText Combo(string[] items, int sel, Action<int> set)
            {
                var cb = new ComboBoxText();
                foreach (var it in items) cb.AppendText(it);
                cb.Active = sel;
                cb.Changed += (s2, e2) => { set(cb.Active); Apply(); };
                return cb;
            }
            grid.Attach(Lbl("Energy"), 0, 1, 1, 1); grid.Attach(Combo(new[] { "Calm", "Normal", "Intense" }, settings.Energy, v => settings.Energy = v), 1, 1, 1, 1);
            grid.Attach(Lbl("Key"), 2, 1, 1, 1); grid.Attach(Combo(new[] { "Any", "Major", "Minor" }, settings.KeyMode, v => settings.KeyMode = v), 3, 1, 1, 1);
            grid.Attach(Lbl("Length"), 4, 1, 1, 1); grid.Attach(Combo(new[] { "Short", "Normal", "Long" }, settings.Length, v => settings.Length = v), 5, 1, 1, 1);
            var huL = Lbl("Human feel " + settings.Human + "%");
            var huS = new Scale(Orientation.Horizontal, 0, 200, 1) { DrawValue = false, Value = settings.Human, Hexpand = true };
            huS.ValueChanged += (s2, e2) => { settings.Human = (int)huS.Value; huL.Text = "Human feel " + settings.Human + "%"; };
            huS.ButtonReleaseEvent += (s2, e2) => Apply();
            grid.Attach(huL, 0, 2, 1, 1); grid.Attach(huS, 1, 2, 5, 1);
            root.PackStart(grid, false, false, 4);
            var hint = Lbl("Human feel, speed, energy, key and length shape the next piece. Press Next piece to hear them now."); hint.StyleContext.AddClass("small");
            root.PackStart(hint, false, false, 0);

            var full = new CheckButton("Full orchestra (solo styles become concertos)") { Active = settings.FullOrchestra };
            var cont = new CheckButton("Never stop: each piece flows straight into the next") { Active = settings.Continuous };
            var auto = new CheckButton("Start when I log in (opens minimized)") { Active = Settings.Autostart };
            root.PackStart(full, false, false, 0); root.PackStart(cont, false, false, 0); root.PackStart(auto, false, false, 0);

            MusicEngine? engine = null;
            PipePlayer? player = null;
            var ready = false;

            list.SelectRow(list.GetRowAtIndex(StyleToIndex(settings.Style)));
            list.RowSelected += (s, e) =>
            {
                if (e.Row == null) return;
                settings.Style = IndexToStyle(e.Row.Index); settings.Save();
                if (ready) engine?.SelectStyle(settings.Style);
            };
            volume.ValueChanged += (s, e) => { settings.Volume = (int)volume.Value; if (engine != null) engine.Volume = settings.Volume / 100f; settings.Save(); };
            full.Toggled += (s, e) => { settings.FullOrchestra = full.Active; settings.Save(); engine?.SetFullOrchestra(full.Active); };
            cont.Toggled += (s, e) => { settings.Continuous = cont.Active; settings.Save(); if (engine != null) engine.Continuous = cont.Active; };
            auto.Toggled += (s, e) => Settings.Autostart = auto.Active;
            play.Clicked += (s, e) =>
            {
                if (player == null) return;
                player.Paused = !player.Paused;
                play.Label = player.Paused ? "Play" : "Pause";
            };
            next.Clicked += (s, e) => engine?.NextPiece();

            void ShowNow(string t)
            {
                if (engine == null) return;
                var dash = t.IndexOf("  -  ", StringComparison.Ordinal);
                if (dash > 0)
                {
                    styleLabel.Text = t.Substring(0, dash);
                    detailLabel.Text = t.Substring(dash + 5);
                    statusLabel.Text = "Piece " + engine.PieceNumber + ModeText(settings) + (player != null && player.Backend != "" ? "  -  audio via " + player.Backend : "");
                    win.Title = "Orchestrion - " + styleLabel.Text;
                }
                else
                {
                    styleLabel.Text = ItemName(StyleToIndex(settings.Style));
                    detailLabel.Text = t;
                }
            }

            Task.Run(() =>
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank")!;
                return BankLoader.Load(s);
            }).ContinueWith(t =>
            {
                Application.Invoke((o, e) =>
                {
                    if (t.IsFaulted) { styleLabel.Text = "Could not load the orchestra"; detailLabel.Text = t.Exception?.GetBaseException().Message ?? ""; return; }
                    engine = new MusicEngine(t.Result) { Volume = settings.Volume / 100f, ReverbAmount = settings.Reverb / 100f, Continuous = settings.Continuous };
                    engineRef = engine;
                    engine.SetOptions(settings.ToOptions());
                    engine.NowPlayingChanged += title2 => Application.Invoke((o2, e2) => ShowNow(title2));
                    if (!settings.FullOrchestra) engine.SetFullOrchestra(false);
                    engine.SelectStyle(settings.Style);
                    player = new PipePlayer(engine.Render);
                    ready = true;
                    play.Sensitive = next.Sensitive = true;
                    ShowNow("Composing...");
                });
            });

            win.DeleteEvent += (s, e) =>
            {
                settings.Save();
                player?.Dispose();
                Application.Quit();
            };
            win.ShowAll();
            if (minimized) win.Iconify();
            Application.Run();
            return 0;
        }

        // the style list: three shuffle modes, then every style
        private static readonly (int code, string name, string blurb)[] Specials =
        {
            (MusicEngine.ShuffleClassical, "Classical Shuffle", "A different classical style for every piece"),
            (MusicEngine.ShuffleJazz, "Jazz Auto Play", "Endless jazz: a different jazz style for every piece"),
            (MusicEngine.ShuffleAll, "Shuffle Everything", "Classical and jazz, a new style every piece"),
        };
        private static int IndexToStyle(int i) => i < Specials.Length ? Specials[i].code : i - Specials.Length;
        private static int StyleToIndex(int s)
        {
            for (var i = 0; i < Specials.Length; i++) if (Specials[i].code == s) return i;
            return s >= 0 && s < MusicEngine.StyleCount ? s + Specials.Length : 0;
        }
        private static string ItemName(int i) => i < Specials.Length ? Specials[i].name : MusicEngine.StyleName(i - Specials.Length);
        private static string ItemBlurb(int i) => i < Specials.Length ? Specials[i].blurb : MusicEngine.StyleBlurb(i - Specials.Length);
        private static string ModeText(Settings settings)
        {
            var m = settings.Style == MusicEngine.ShuffleJazz ? "  -  jazz auto play" : settings.Style == MusicEngine.ShuffleAll ? "  -  shuffling everything" : settings.Style < 0 ? "  -  shuffling classical styles" : "";
            return m + (settings.Continuous ? "  -  never stops" : "");
        }

        // Headless check used during packaging: renders a few seconds to a raw file.
        private static int RenderTest(string[] args)
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank")!;
            var eng = new MusicEngine(BankLoader.Load(s));
            var style = args.Length > 1 && int.TryParse(args[args.Length - 1], out var st0) ? st0 : 0;
            eng.Continuous = true;
            eng.SelectStyle(style);
            var l = new float[2048]; var r = new float[2048];
            double peak = 0;
            // wait (like a live player) until the first piece has been composed
            for (var w = 0; w < 600 && eng.PieceNumber == 0; w++) { eng.Render(l, r, 256); System.Threading.Thread.Sleep(50); }
            for (var i = 0; i < 48000 * 20 / 2048; i++)
            {
                eng.Render(l, r, 2048);
                foreach (var v in l) peak = Math.Max(peak, Math.Abs(v));
            }
            Console.WriteLine("now playing: " + eng.NowPlaying + "  peak " + peak.ToString("0.000"));
            return peak > 0.01 ? 0 : 1;
        }
    }

    /// <summary>
    /// Radio mode: no window. Composes and plays forever, in real time, and streams the music to an
    /// Icecast server (an AzuraCast DJ account) through ffmpeg. Settings: ~/.config/orchestrion/radio.txt
    /// </summary>
    internal static class Radio
    {
        private static string Log(string m) { var line = DateTime.Now.ToString("s") + "  " + m; Console.WriteLine(line); return line; }

        public static int Run()
        {
            var cfgPath = Path.Combine(Settings.Dir, "radio.txt");
            var cfg = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["host"] = "127.0.0.1", ["port"] = "8005", ["mount"] = "/", ["user"] = "orchestrion", ["password"] = "",
                ["style"] = "jazz", ["bitrate"] = "192", ["continuous"] = "1", ["full"] = "1",
            };
            try
            {
                foreach (var line in File.ReadAllLines(cfgPath))
                {
                    var i = line.IndexOf('='); if (i <= 0 || line.TrimStart().StartsWith("#")) continue;
                    cfg[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
                }
            }
            catch (Exception ex) { Log("Could not read " + cfgPath + ": " + ex.Message); return 1; }
            if (cfg["password"] == "") { Log("No DJ password in " + cfgPath); return 1; }

            int style;
            switch (cfg["style"].ToLowerInvariant())
            {
                case "classical": style = MusicEngine.ShuffleClassical; break;
                case "everything": case "all": style = MusicEngine.ShuffleAll; break;
                case "jazz": style = MusicEngine.ShuffleJazz; break;
                default:
                    style = int.TryParse(cfg["style"], out var n) ? n : MusicEngine.ShuffleJazz;
                    if (style >= MusicEngine.StyleCount) style = MusicEngine.ShuffleJazz;
                    break;
            }

            Log("Loading the instruments...");
            MusicEngine engine;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank")!)
                engine = new MusicEngine(BankLoader.Load(s));
            var settings = Settings.Load();
            engine.SetOptions(settings.ToOptions());
            engine.Volume = 0.8f;
            engine.Continuous = cfg["continuous"] != "0";
            if (cfg["full"] == "0") engine.SetFullOrchestra(false);
            engine.NowPlayingChanged += t => Log("Now playing: " + t);
            engine.SelectStyle(style);

            var mount = cfg["mount"].StartsWith("/") ? cfg["mount"] : "/" + cfg["mount"];
            var url = "icecast://" + Uri.EscapeDataString(cfg["user"]) + ":" + Uri.EscapeDataString(cfg["password"]) + "@" + cfg["host"] + ":" + cfg["port"] + mount;
            var safeUrl = "icecast://" + cfg["user"] + ":****@" + cfg["host"] + ":" + cfg["port"] + mount;

            const int rate = MusicEngine.SampleRate, block = 2400; // 50 ms
            var l = new float[block]; var r = new float[block]; var pcm = new byte[block * 4];
            while (true)
            {
                Process? ff = null;
                try
                {
                    var psi = new ProcessStartInfo("ffmpeg",
                        $"-hide_banner -loglevel error -f s16le -ar {rate} -ac 2 -i - -c:a libmp3lame -b:a {cfg["bitrate"]}k -ar 44100 -content_type audio/mpeg -ice_name \"Orchestrion Radio\" -f mp3 {url}")
                    { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true };
                    ff = Process.Start(psi)!;
                    var errTask = ff.StandardError.ReadToEndAsync();
                    var output = ff.StandardInput.BaseStream;
                    Log("Streaming to " + safeUrl);
                    var clock = Stopwatch.StartNew();
                    long sent = 0;
                    while (!ff.HasExited)
                    {
                        engine.Render(l, r, block);
                        for (var i = 0; i < block; i++)
                        {
                            var a = (short)Math.Round(Math.Max(-1f, Math.Min(1f, l[i])) * 32767);
                            var b = (short)Math.Round(Math.Max(-1f, Math.Min(1f, r[i])) * 32767);
                            pcm[i * 4] = (byte)a; pcm[i * 4 + 1] = (byte)(a >> 8);
                            pcm[i * 4 + 2] = (byte)b; pcm[i * 4 + 3] = (byte)(b >> 8);
                        }
                        output.Write(pcm, 0, pcm.Length);
                        sent += block;
                        // keep to real time, at most half a second ahead
                        var ahead = sent / (double)rate - clock.Elapsed.TotalSeconds;
                        if (ahead > 0.5) Thread.Sleep((int)((ahead - 0.4) * 1000));
                        if (ahead < -2) { clock.Restart(); sent = 0; } // fell behind: do not try to catch up in a burst
                    }
                    Log("ffmpeg stopped: " + errTask.Result.Trim());
                }
                catch (Exception ex) { Log("Stream error: " + ex.Message); }
                finally { try { if (ff != null && !ff.HasExited) ff.Kill(); } catch { } }
                Log("Reconnecting in 10 seconds...");
                Thread.Sleep(10000);
            }
        }
    }
}
