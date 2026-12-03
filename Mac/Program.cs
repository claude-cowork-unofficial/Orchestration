using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Orchestrion.Audio;
using Orchestrion.Music;

namespace Orchestrion.MacApp
{
    internal interface IPlayer : IDisposable { bool Paused { get; set; } string Backend { get; } }

    /// <summary>macOS output through Core Audio's AudioQueue (float32 stereo, 48 kHz).</summary>
    internal sealed class AudioQueuePlayer : IPlayer
    {
        private const string AT = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";

        [StructLayout(LayoutKind.Sequential)]
        private struct ASBD
        {
            public double SampleRate; public uint FormatID, FormatFlags, BytesPerPacket, FramesPerPacket, BytesPerFrame, ChannelsPerFrame, BitsPerChannel, Reserved;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void OutputCallback(IntPtr userData, IntPtr queue, IntPtr buffer);

        [DllImport(AT)] private static extern int AudioQueueNewOutput(ref ASBD format, OutputCallback cb, IntPtr userData, IntPtr runLoop, IntPtr runLoopMode, uint flags, out IntPtr queue);
        [DllImport(AT)] private static extern int AudioQueueAllocateBuffer(IntPtr queue, uint size, out IntPtr buffer);
        [DllImport(AT)] private static extern int AudioQueueEnqueueBuffer(IntPtr queue, IntPtr buffer, uint numPackets, IntPtr packetDescs);
        [DllImport(AT)] private static extern int AudioQueueStart(IntPtr queue, IntPtr startTime);
        [DllImport(AT)] private static extern int AudioQueuePause(IntPtr queue);
        [DllImport(AT)] private static extern int AudioQueueStop(IntPtr queue, bool immediate);
        [DllImport(AT)] private static extern int AudioQueueDispose(IntPtr queue, bool immediate);

        private const int Frames = 2048, BufferCount = 6;
        private readonly Action<float[], float[], int> render;
        private readonly OutputCallback callback;   // kept alive for the native side
        private readonly IntPtr queue;
        private readonly float[] l = new float[Frames], r = new float[Frames], inter = new float[Frames * 2];
        private volatile bool paused, disposed;
        public string Backend => "Core Audio";

        public AudioQueuePlayer(Action<float[], float[], int> render)
        {
            this.render = render;
            callback = OnBuffer;
            var f = new ASBD
            {
                SampleRate = MusicEngine.SampleRate, FormatID = 0x6C70636D /* 'lpcm' */, FormatFlags = 1 | 8 /* float, packed */,
                BytesPerPacket = 8, FramesPerPacket = 1, BytesPerFrame = 8, ChannelsPerFrame = 2, BitsPerChannel = 32,
            };
            var err = AudioQueueNewOutput(ref f, callback, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out queue);
            if (err != 0) throw new InvalidOperationException("Core Audio error " + err);
            for (var i = 0; i < BufferCount; i++)
            {
                AudioQueueAllocateBuffer(queue, Frames * 8, out var buf);
                Fill(buf);
                AudioQueueEnqueueBuffer(queue, buf, 0, IntPtr.Zero);
            }
            AudioQueueStart(queue, IntPtr.Zero);
        }

        private void Fill(IntPtr buf)
        {
            if (paused || disposed) Array.Clear(inter, 0, inter.Length);
            else
            {
                render(l, r, Frames);
                for (var i = 0; i < Frames; i++) { inter[2 * i] = l[i]; inter[2 * i + 1] = r[i]; }
            }
            // AudioQueueBuffer: UInt32 capacity; void* data; UInt32 byteSize; ...
            var data = Marshal.ReadIntPtr(buf, 8);
            Marshal.Copy(inter, 0, data, Frames * 2);
            Marshal.WriteInt32(buf, 16, Frames * 8);
        }

        private void OnBuffer(IntPtr user, IntPtr q, IntPtr buf)
        {
            if (disposed) return;
            try { Fill(buf); AudioQueueEnqueueBuffer(q, buf, 0, IntPtr.Zero); } catch { }
        }

        public bool Paused
        {
            get => paused;
            set { paused = value; if (value) AudioQueuePause(queue); else AudioQueueStart(queue, IntPtr.Zero); }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            AudioQueueStop(queue, true);
            AudioQueueDispose(queue, true);
        }
    }

    /// <summary>Linux fallback (used for testing): pipes PCM to pacat / pw-cat / aplay.</summary>
    internal sealed class PipePlayer : IPlayer
    {
        private readonly Action<float[], float[], int> render;
        private volatile bool running = true, paused;
        private Process? proc;
        public string Backend { get; private set; } = "";
        public PipePlayer(Action<float[], float[], int> render) { this.render = render; new Thread(Loop) { IsBackground = true }.Start(); }
        public bool Paused { get => paused; set { paused = value; if (value) Kill(); } }
        private void Kill() { try { proc?.Kill(); } catch { } proc = null; }
        private void Loop()
        {
            var l = new float[2048]; var r = new float[2048]; var b = new byte[2048 * 4];
            while (running)
            {
                if (paused) { Thread.Sleep(50); continue; }
                if (proc == null || proc.HasExited)
                {
                    foreach (var (exe, a) in new[] { ("pacat", "--playback --raw --format=s16le --rate=48000 --channels=2 --latency-msec=250"), ("pw-cat", "--playback --format s16 --rate 48000 --channels 2 -"), ("aplay", "-q -t raw -f S16_LE -r 48000 -c 2 -") })
                    {
                        try { proc = Process.Start(new ProcessStartInfo(exe, a) { RedirectStandardInput = true, UseShellExecute = false }); Backend = exe; break; } catch { proc = null; }
                    }
                    if (proc == null) { Thread.Sleep(1000); continue; }
                }
                render(l, r, 2048);
                for (var i = 0; i < 2048; i++)
                {
                    var sl = (short)Math.Max(-32768, Math.Min(32767, (int)(l[i] * 32767))); var sr = (short)Math.Max(-32768, Math.Min(32767, (int)(r[i] * 32767)));
                    b[4 * i] = (byte)sl; b[4 * i + 1] = (byte)(sl >> 8); b[4 * i + 2] = (byte)sr; b[4 * i + 3] = (byte)(sr >> 8);
                }
                try { proc.StandardInput.BaseStream.Write(b, 0, b.Length); } catch { Kill(); Thread.Sleep(300); }
            }
        }
        public void Dispose() { running = false; Kill(); }
    }

    internal sealed class Settings
    {
        public int Style = -1, Volume = 80, Human = 100, Speed = 100, Reverb = 100, Energy = 1, KeyMode = 0, Length = 1;
        public bool FullOrchestra = true;

        public static string Dir => OperatingSystem.IsMacOS()
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support", "Orchestrion")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "orchestrion-avalonia");
        private static string FilePath => Path.Combine(Dir, "settings.txt");

        public PieceOptions ToOptions() => new PieceOptions
        {
            Humanize = Human / 100.0, TempoScale = Speed / 100.0, Energy = Energy - 1, Mode = KeyMode, LengthScale = Length == 0 ? 0.6 : (Length == 2 ? 1.7 : 1.0),
        };

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var i = line.IndexOf('='); if (i <= 0) continue;
                    var k = line.Substring(0, i).Trim(); var v = line.Substring(i + 1).Trim();
                    int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n);
                    switch (k)
                    {
                        case "style": s.Style = n; break;
                        case "volume": s.Volume = Math.Clamp(n, 0, 100); break;
                        case "human": s.Human = Math.Clamp(n, 0, 200); break;
                        case "speed": s.Speed = Math.Clamp(n, 70, 140); break;
                        case "reverb": s.Reverb = Math.Clamp(n, 0, 200); break;
                        case "energy": s.Energy = Math.Clamp(n, 0, 2); break;
                        case "keyMode": s.KeyMode = Math.Clamp(n, 0, 2); break;
                        case "length": s.Length = Math.Clamp(n, 0, 2); break;
                        case "fullOrchestra": s.FullOrchestra = v == "1"; break;
                    }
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
                File.WriteAllLines(FilePath, new[] { "style=" + Style, "volume=" + Volume, "human=" + Human, "speed=" + Speed, "reverb=" + Reverb, "energy=" + Energy, "keyMode=" + KeyMode, "length=" + Length, "fullOrchestra=" + (FullOrchestra ? "1" : "0") });
            }
            catch { }
        }

        private static string AgentFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents", "com.orchestrion.app.plist");

        public static bool StartAtLogin
        {
            get => OperatingSystem.IsMacOS() && File.Exists(AgentFile);
            set
            {
                if (!OperatingSystem.IsMacOS()) return;
                try
                {
                    if (value)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(AgentFile)!);
                        var exe = Environment.ProcessPath ?? "";
                        File.WriteAllText(AgentFile,
                            "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                            "<plist version=\"1.0\"><dict><key>Label</key><string>com.orchestrion.app</string><key>ProgramArguments</key><array><string>" +
                            System.Security.SecurityElement.Escape(exe) + "</string><string>--minimized</string></array><key>RunAtLoad</key><true/></dict></plist>\n");
                    }
                    else if (File.Exists(AgentFile)) File.Delete(AgentFile);
                }
                catch { }
            }
        }
    }

    internal sealed class App : Application
    {
        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
            RequestedThemeVariant = ThemeVariant.Dark;
            Resources["SystemAccentColor"] = Color.FromRgb(214, 178, 106);
            Resources["SystemAccentColorDark1"] = Color.FromRgb(190, 156, 90);
            Resources["SystemAccentColorLight1"] = Color.FromRgb(230, 196, 126);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
                d.MainWindow = new MainWindow(d.Args != null && d.Args.Contains("--minimized"));
            base.OnFrameworkInitializationCompleted();
        }
    }

    internal sealed class MainWindow : Window
    {
        private static readonly IBrush Bg = new SolidColorBrush(Color.FromRgb(18, 20, 25));
        private static readonly IBrush CardB = new SolidColorBrush(Color.FromRgb(29, 32, 39));
        private static readonly IBrush Gold = new SolidColorBrush(Color.FromRgb(214, 178, 106));
        private static readonly IBrush TextB = new SolidColorBrush(Color.FromRgb(236, 232, 222));
        private static readonly IBrush Muted = new SolidColorBrush(Color.FromRgb(150, 146, 136));
        private static readonly FontFamily Serif = new FontFamily("Georgia, Times New Roman, serif");

        private readonly Settings settings = Settings.Load();
        private MusicEngine? engine;
        private IPlayer? player;
        private readonly TextBlock styleLabel, detailLabel, statusLabel;
        private readonly Button playBtn, nextBtn;

        private static TextBlock T(string s, double size, IBrush color, FontWeight w = FontWeight.Normal, FontFamily? ff = null)
        {
            var t = new TextBlock { Text = s, FontSize = size, Foreground = color, FontWeight = w };
            if (ff != null) t.FontFamily = ff;
            return t;
        }

        public MainWindow(bool minimized)
        {
            Title = "Orchestrion";
            Width = 620; Height = 900; MinWidth = 520; MinHeight = 600;
            Background = Bg;
            if (minimized) WindowState = WindowState.Minimized;

            var root = new StackPanel { Margin = new Thickness(24, 18), Spacing = 10 };
            root.Children.Add(T("Orchestrion", 32, Gold, ff: Serif));
            root.Children.Add(T("Endless classical music, composed and performed live on your Mac", 13, Muted));

            styleLabel = T("Tuning the orchestra...", 22, TextB, ff: Serif);
            detailLabel = T("Loading the instruments", 13, Muted);
            statusLabel = T("", 12, Muted);
            var card = new Border { Background = CardB, CornerRadius = new CornerRadius(12), Padding = new Thickness(16, 12) };
            var cardStack = new StackPanel { Spacing = 4 };
            cardStack.Children.Add(T("NOW PLAYING", 11, Gold, FontWeight.Bold));
            cardStack.Children.Add(styleLabel); cardStack.Children.Add(detailLabel); cardStack.Children.Add(statusLabel);
            card.Child = cardStack;
            root.Children.Add(card);

            playBtn = new Button { Content = "Pause", Background = Gold, Foreground = Bg, FontWeight = FontWeight.Bold, Padding = new Thickness(20, 8), IsEnabled = false };
            nextBtn = new Button { Content = "Next piece", Background = Bg, Foreground = Gold, BorderBrush = Gold, BorderThickness = new Thickness(1), FontWeight = FontWeight.Bold, Padding = new Thickness(18, 8), IsEnabled = false };
            playBtn.Click += (s, e) => { if (player == null) return; player.Paused = !player.Paused; playBtn.Content = player.Paused ? "Play" : "Pause"; };
            nextBtn.Click += (s, e) => engine?.NextPiece();
            var vol = new Slider { Minimum = 0, Maximum = 100, Value = settings.Volume, Width = 230, VerticalAlignment = VerticalAlignment.Center };
            vol.PropertyChanged += (s, e) => { if (e.Property == Slider.ValueProperty) { settings.Volume = (int)vol.Value; if (engine != null) engine.Volume = settings.Volume / 100f; settings.Save(); } };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            row.Children.Add(playBtn); row.Children.Add(nextBtn);
            var vl = T("Volume", 13, Muted); vl.VerticalAlignment = VerticalAlignment.Center; vl.Margin = new Thickness(14, 0, 0, 0);
            row.Children.Add(vl); row.Children.Add(vol);
            root.Children.Add(row);

            root.Children.Add(T("CHOOSE A STYLE", 11, Gold, FontWeight.Bold));
            var list = new ListBox { Height = 300, Background = CardB };
            for (var i = -1; i < MusicEngine.StyleCount; i++)
            {
                var sp = new StackPanel { Spacing = 1 };
                sp.Children.Add(T(i < 0 ? "Shuffle" : MusicEngine.StyleName(i), 14, TextB, FontWeight.Bold));
                var b = T(i < 0 ? "A different style for every piece" : MusicEngine.StyleBlurb(i), 12, Muted); b.TextTrimming = TextTrimming.CharacterEllipsis;
                sp.Children.Add(b);
                list.Items.Add(new ListBoxItem { Content = sp });
            }
            list.SelectedIndex = Math.Clamp(settings.Style + 1, 0, MusicEngine.StyleCount);
            list.SelectionChanged += (s, e) =>
            {
                if (list.SelectedIndex < 0) return;
                settings.Style = list.SelectedIndex - 1; settings.Save();
                engine?.SelectStyle(settings.Style);
            };
            root.Children.Add(new Border { CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = list });

            void Apply() { settings.Save(); engine?.SetOptions(settings.ToOptions()); }
            Grid SliderRow(string name, int min, int max, int val, Action<int> set, bool live)
            {
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("130,*") };
                var lbl = T(name + "  " + val + "%", 13, Muted); lbl.VerticalAlignment = VerticalAlignment.Center;
                var sl = new Slider { Minimum = min, Maximum = max, Value = val };
                sl.PropertyChanged += (s, e) =>
                {
                    if (e.Property != Slider.ValueProperty) return;
                    var v = (int)sl.Value; set(v); lbl.Text = name + "  " + v + "%";
                    if (live) settings.Save();
                };
                sl.PointerCaptureLost += (s, e) => { if (!live) Apply(); };
                Grid.SetColumn(sl, 1);
                g.Children.Add(lbl); g.Children.Add(sl);
                return g;
            }
            root.Children.Add(SliderRow("Speed", 70, 140, settings.Speed, v => settings.Speed = v, false));
            root.Children.Add(SliderRow("Reverb", 0, 200, settings.Reverb, v => { settings.Reverb = v; if (engine != null) engine.ReverbAmount = v / 100f; }, true));
            root.Children.Add(SliderRow("Human feel", 0, 200, settings.Human, v => settings.Human = v, false));
            var combos = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
            void Combo(string name, string[] items, int sel, Action<int> set)
            {
                var l = T(name, 13, Muted); l.VerticalAlignment = VerticalAlignment.Center;
                var cb = new ComboBox { ItemsSource = items, SelectedIndex = sel, Width = 110 };
                cb.SelectionChanged += (s, e) => { if (cb.SelectedIndex >= 0) { set(cb.SelectedIndex); Apply(); } };
                combos.Children.Add(l); combos.Children.Add(cb);
            }
            Combo("Energy", new[] { "Calm", "Normal", "Intense" }, settings.Energy, v => settings.Energy = v);
            Combo("Key", new[] { "Any", "Major", "Minor" }, settings.KeyMode, v => settings.KeyMode = v);
            Combo("Length", new[] { "Short", "Normal", "Long" }, settings.Length, v => settings.Length = v);
            root.Children.Add(combos);
            root.Children.Add(T("Human feel, speed, energy, key and length shape the next piece. Press Next piece to hear them now.", 12, Muted));

            var full = new CheckBox { Content = "Full orchestra (solo styles become concertos)", IsChecked = settings.FullOrchestra, Foreground = TextB };
            full.IsCheckedChanged += (s, e) => { settings.FullOrchestra = full.IsChecked == true; settings.Save(); engine?.SetFullOrchestra(settings.FullOrchestra); };
            root.Children.Add(full);
            if (OperatingSystem.IsMacOS())
            {
                var login = new CheckBox { Content = "Start when I log in (opens minimized)", IsChecked = Settings.StartAtLogin, Foreground = TextB };
                login.IsCheckedChanged += (s, e) => Settings.StartAtLogin = login.IsChecked == true;
                root.Children.Add(login);
            }
            Content = new ScrollViewer { Content = root };

            Closed += (s, e) => { settings.Save(); player?.Dispose(); };
            LoadOrchestra();
        }

        private void LoadOrchestra()
        {
            Task.Run(() =>
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank")!;
                return BankLoader.Load(s);
            }).ContinueWith(t => Dispatcher.UIThread.Post(() =>
            {
                if (t.IsFaulted) { styleLabel.Text = "Could not load the orchestra"; detailLabel.Text = t.Exception?.GetBaseException().Message ?? ""; return; }
                engine = new MusicEngine(t.Result) { Volume = settings.Volume / 100f, ReverbAmount = settings.Reverb / 100f };
                engine.SetOptions(settings.ToOptions());
                engine.NowPlayingChanged += title => Dispatcher.UIThread.Post(() => ShowNow(title));
                if (!settings.FullOrchestra) engine.SetFullOrchestra(false);
                engine.SelectStyle(settings.Style);
                try { player = OperatingSystem.IsMacOS() ? new AudioQueuePlayer(engine.Render) : new PipePlayer(engine.Render); }
                catch (Exception ex) { detailLabel.Text = "Sound output failed: " + ex.Message; return; }
                playBtn.IsEnabled = nextBtn.IsEnabled = true;
                ShowNow("Composing...");
            }));
        }

        private void ShowNow(string t)
        {
            if (engine == null) return;
            var dash = t.IndexOf("  -  ", StringComparison.Ordinal);
            if (dash > 0)
            {
                styleLabel.Text = t.Substring(0, dash);
                detailLabel.Text = t.Substring(dash + 5);
                statusLabel.Text = "Piece " + engine.PieceNumber + (settings.Style < 0 ? "  -  shuffling styles" : "");
                Title = "Orchestrion - " + styleLabel.Text;
            }
            else
            {
                styleLabel.Text = settings.Style < 0 ? "Shuffle" : MusicEngine.StyleName(settings.Style);
                detailLabel.Text = t;
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Contains("--render-test"))
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank")!;
                var eng = new MusicEngine(BankLoader.Load(s));
                eng.SelectStyle(0);
                var l = new float[2048]; var r = new float[2048]; double peak = 0;
                for (var i = 0; i < 48000 * 15 / 2048; i++) { eng.Render(l, r, 2048); foreach (var v in l) peak = Math.Max(peak, Math.Abs(v)); }
                Console.WriteLine(eng.NowPlaying + " peak " + peak.ToString("0.000"));
                return 0;
            }
            AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
            return 0;
        }
    }
}
