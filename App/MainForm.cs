using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using MeltySynth;
using Orchestrion.Audio;

namespace Orchestrion.App
{
    internal sealed class MainForm : Form
    {
        private static readonly Color Bg = Color.FromArgb(18, 20, 25);
        private static readonly Color Card = Color.FromArgb(29, 32, 39);
        private static readonly Color CardHi = Color.FromArgb(38, 42, 51);
        private static readonly Color Gold = Color.FromArgb(214, 178, 106);
        private static readonly Color Text1 = Color.FromArgb(236, 232, 222);
        private static readonly Color Muted = Color.FromArgb(150, 146, 136);

        private readonly float S;
        private readonly Settings settings = Settings.Load();
        private readonly bool startHidden;
        private bool allowVisible;
        private bool exiting;

        private MusicEngine? engine;
        private WaveOutPlayer? player;

        private readonly Label styleLabel = new Label();
        private readonly Label detailLabel = new Label();
        private readonly Label statusLabel = new Label();
        private readonly Button playButton = new Button();
        private readonly Button nextButton = new Button();
        private readonly TrackBar volume = new TrackBar();
        private readonly ListBox styles = new ListBox();
        private readonly CheckBox fullBox = new CheckBox();
        private readonly CheckBox contBox = new CheckBox();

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
        private readonly CheckBox startBox = new CheckBox();
        private readonly CheckBox trayBox = new CheckBox();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private ToolStripMenuItem? trayPlay;
        private ToolStripMenuItem? trayStyles;
        private readonly EventWaitHandle showEvent;
        private readonly Font titleFont, subFont, capsFont, styleFont, detailFont, itemFont, itemSubFont, buttonFont, optionFont;

        public MainForm(bool hidden)
        {
            startHidden = hidden;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Orchestrion";
            BackColor = Bg;
            ForeColor = Text1;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(P(600), P(910));
            Icon = LoadIcon(32);

            titleFont = new Font("Georgia", 26f, FontStyle.Regular, GraphicsUnit.Point);
            subFont = new Font("Segoe UI", 10f, FontStyle.Regular, GraphicsUnit.Point);
            capsFont = new Font("Segoe UI", 8f, FontStyle.Bold, GraphicsUnit.Point);
            styleFont = new Font("Georgia", 16f, FontStyle.Regular, GraphicsUnit.Point);
            detailFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);
            itemFont = new Font("Segoe UI Semibold", 10.5f, FontStyle.Regular, GraphicsUnit.Point);
            itemSubFont = new Font("Segoe UI", 8.75f, FontStyle.Regular, GraphicsUnit.Point);
            buttonFont = new Font("Segoe UI Semibold", 10f, FontStyle.Regular, GraphicsUnit.Point);
            optionFont = new Font("Segoe UI", 9.5f, FontStyle.Regular, GraphicsUnit.Point);

            BuildUi();
            FitToScreen();
            BuildTray();

            showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, Program.ShowEventName);
            var waiter = new Thread(() =>
            {
                while (true)
                {
                    try { showEvent.WaitOne(); } catch { return; }
                    try { BeginInvoke(new Action(ShowFromTray)); } catch { return; }
                }
            }) { IsBackground = true };
            waiter.Start();

            LoadOrchestraAsync();
        }

        private int P(float v) => (int)Math.Round(v * S);

        private static Icon LoadIcon(int size)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.ico"))
                    if (s != null) return new Icon(s, size, size);
            }
            catch { }
            return SystemIcons.Application;
        }

        // ------------------------------------------------------------------ UI

        private void BuildUi()
        {
            var title = new Label { Text = "Orchestrion", Font = titleFont, ForeColor = Gold, AutoSize = true, Location = new Point(P(26), P(16)), BackColor = Bg };
            var sub = new Label { Text = "Endless classical and jazz, composed and performed live on your PC", Font = subFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(29), P(64)), BackColor = Bg };
            Controls.Add(title); Controls.Add(sub);

            var card = new RoundPanel { Location = new Point(P(24), P(100)), Size = new Size(P(552), P(118)), BackColor = Bg, Fill = Card, Radius = P(12) };
            var caps = new Label { Text = "NOW PLAYING", Font = capsFont, ForeColor = Gold, AutoSize = true, Location = new Point(P(18), P(14)), BackColor = Card };
            styleLabel.Font = styleFont; styleLabel.ForeColor = Text1; styleLabel.AutoSize = false; styleLabel.Size = new Size(P(520), P(32)); styleLabel.Location = new Point(P(16), P(34)); styleLabel.BackColor = Card;
            styleLabel.Text = "Tuning the orchestra...";
            detailLabel.Font = detailFont; detailLabel.ForeColor = Muted; detailLabel.AutoSize = false; detailLabel.Size = new Size(P(520), P(22)); detailLabel.Location = new Point(P(18), P(68)); detailLabel.BackColor = Card;
            detailLabel.Text = "Loading the instruments";
            statusLabel.Font = itemSubFont; statusLabel.ForeColor = Muted; statusLabel.AutoSize = false; statusLabel.Size = new Size(P(520), P(20)); statusLabel.Location = new Point(P(18), P(90)); statusLabel.BackColor = Card;
            card.Controls.Add(caps); card.Controls.Add(styleLabel); card.Controls.Add(detailLabel); card.Controls.Add(statusLabel);
            Controls.Add(card);

            StyleButton(playButton, "Pause", true);
            playButton.Location = new Point(P(24), P(232)); playButton.Size = new Size(P(120), P(40));
            playButton.Click += (s, e) => TogglePause();
            StyleButton(nextButton, "Next piece", false);
            nextButton.Location = new Point(P(154), P(232)); nextButton.Size = new Size(P(130), P(40));
            nextButton.Click += (s, e) => engine?.NextPiece();
            playButton.Enabled = nextButton.Enabled = false;
            Controls.Add(playButton); Controls.Add(nextButton);

            var volLabel = new Label { Text = "Volume", Font = optionFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(304), P(242)), BackColor = Bg };
            Controls.Add(volLabel);
            volume.Minimum = 0; volume.Maximum = 100; volume.TickStyle = TickStyle.None; volume.Value = settings.Volume;
            volume.BackColor = Bg; volume.Location = new Point(P(364), P(236)); volume.Size = new Size(P(212), P(30)); volume.AutoSize = false;
            volume.ValueChanged += (s, e) => { if (engine != null) engine.Volume = volume.Value / 100f; settings.Volume = volume.Value; };
            volume.MouseUp += (s, e) => settings.Save();
            Controls.Add(volume);

            var listCaps = new Label { Text = "CHOOSE A STYLE", Font = capsFont, ForeColor = Gold, AutoSize = true, Location = new Point(P(26), P(290)), BackColor = Bg };
            Controls.Add(listCaps);
            styles.DrawMode = DrawMode.OwnerDrawFixed;
            styles.ItemHeight = P(46);
            styles.BorderStyle = BorderStyle.None;
            styles.BackColor = Card;
            styles.ForeColor = Text1;
            styles.Location = new Point(P(24), P(312));
            styles.Size = new Size(P(552), P(46 * 6 + 20));
            styles.IntegralHeight = false;
            for (var i = 0; i < Specials.Length + MusicEngine.StyleCount; i++) styles.Items.Add(ItemName(i));
            styles.DrawItem += DrawStyleItem;
            styles.SelectedIndex = StyleToIndex(settings.Style);
            styles.SelectedIndexChanged += (s, e) =>
            {
                settings.Style = IndexToStyle(styles.SelectedIndex);
                settings.Save();
                engine?.SelectStyle(settings.Style);
                SyncTrayStyles();
            };
            var listFrame = new RoundPanel { Location = new Point(P(20), P(308)), Size = new Size(P(560), P(46 * 6 + 28)), BackColor = Bg, Fill = Card, Radius = P(12) };
            Controls.Add(styles);
            Controls.Add(listFrame);
            listFrame.SendToBack();

            // ---- music controls (apply from the next piece; reverb is immediate)
            var cy = P(626);
            var spLbl = new Label { Text = "Speed  " + settings.Speed + "%", Font = optionFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(26), cy + P(6)), BackColor = Bg };
            var speed = new TrackBar { Minimum = 70, Maximum = 140, TickStyle = TickStyle.None, Value = settings.Speed, BackColor = Bg, Location = new Point(P(120), cy), Size = new Size(P(170), P(30)), AutoSize = false };
            var rvLbl = new Label { Text = "Reverb  " + settings.Reverb + "%", Font = optionFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(310), cy + P(6)), BackColor = Bg };
            var rev = new TrackBar { Minimum = 0, Maximum = 200, TickStyle = TickStyle.None, Value = settings.Reverb, BackColor = Bg, Location = new Point(P(406), cy), Size = new Size(P(170), P(30)), AutoSize = false };
            speed.ValueChanged += (s2, e2) => { settings.Speed = speed.Value; spLbl.Text = "Speed  " + speed.Value + "%"; };
            speed.MouseUp += (s2, e2) => ApplyOptions();
            speed.KeyUp += (s2, e2) => ApplyOptions();
            rev.ValueChanged += (s2, e2) => { settings.Reverb = rev.Value; rvLbl.Text = "Reverb  " + rev.Value + "%"; if (engine != null) engine.ReverbAmount = rev.Value / 100f; settings.Save(); };
            Controls.Add(spLbl); Controls.Add(speed); Controls.Add(rvLbl); Controls.Add(rev);
            ComboBox Combo(string label, string[] items, int sel, int x, Action<int> set)
            {
                var lb = new Label { Text = label, Font = optionFont, ForeColor = Muted, AutoSize = true, Location = new Point(x, cy + P(48)), BackColor = Bg };
                var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Card, ForeColor = Text1, Font = optionFont, Location = new Point(x + P(58), cy + P(44)), Width = P(112) };
                cb.Items.AddRange(items); cb.SelectedIndex = sel;
                cb.SelectedIndexChanged += (s2, e2) => { set(cb.SelectedIndex); ApplyOptions(); };
                Controls.Add(lb); Controls.Add(cb);
                return cb;
            }
            Combo("Energy", new[] { "Calm", "Normal", "Intense" }, settings.Energy, P(26), v => settings.Energy = v);
            Combo("Key", new[] { "Any", "Major", "Minor" }, settings.KeyMode, P(214), v => settings.KeyMode = v);
            Combo("Length", new[] { "Short", "Normal", "Long" }, settings.Length, P(402), v => settings.Length = v);
            var huLbl = new Label { Text = "Human feel  " + settings.Human + "%", Font = optionFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(26), cy + P(86)), BackColor = Bg };
            var hum = new TrackBar { Minimum = 0, Maximum = 200, TickStyle = TickStyle.None, Value = settings.Human, BackColor = Bg, Location = new Point(P(150), cy + P(80)), Size = new Size(P(426), P(30)), AutoSize = false };
            hum.ValueChanged += (s2, e2) => { settings.Human = hum.Value; huLbl.Text = "Human feel  " + hum.Value + "%"; };
            hum.MouseUp += (s2, e2) => ApplyOptions();
            hum.KeyUp += (s2, e2) => ApplyOptions();
            Controls.Add(huLbl); Controls.Add(hum);
            cy += P(40);
            var hint = new Label { Text = "Human feel, speed, energy, key and length shape the next piece. Press Next piece to hear them now.", Font = itemSubFont, ForeColor = Muted, AutoSize = true, Location = new Point(P(26), cy + P(80)), BackColor = Bg };
            Controls.Add(hint);

            var y = P(772);
            StyleCheck(fullBox, "Full orchestra (solo styles become concertos)", y);
            fullBox.Checked = settings.FullOrchestra;
            fullBox.CheckedChanged += (s, e) => { settings.FullOrchestra = fullBox.Checked; settings.Save(); engine?.SetFullOrchestra(fullBox.Checked); };
            StyleCheck(contBox, "Never stop: each piece flows straight into the next", y + P(28));
            contBox.Checked = settings.Continuous;
            contBox.CheckedChanged += (s, e) => { settings.Continuous = contBox.Checked; settings.Save(); if (engine != null) engine.Continuous = contBox.Checked; };
            Controls.Add(contBox);
            y += P(28);
            StyleCheck(startBox, "Start with Windows (opens quietly in the tray)", y + P(28));
            startBox.Checked = Settings.StartWithWindows;
            startBox.CheckedChanged += (s, e) => Settings.StartWithWindows = startBox.Checked;
            StyleCheck(trayBox, "Keep playing in the tray when the window is closed", y + P(56));
            trayBox.Checked = settings.CloseToTray;
            trayBox.CheckedChanged += (s, e) => { settings.CloseToTray = trayBox.Checked; settings.Save(); };
            Controls.Add(fullBox); Controls.Add(startBox); Controls.Add(trayBox);

            var about = new LinkLabel { Text = "Credits", Font = itemSubFont, AutoSize = true, LinkColor = Muted, ActiveLinkColor = Gold, VisitedLinkColor = Muted, Location = new Point(P(526), P(880)), BackColor = Bg, LinkBehavior = LinkBehavior.HoverUnderline };
            about.LinkClicked += (s, e) => ShowCredits();
            Controls.Add(about);
        }

        // On small or high-DPI screens, shorten the style list so the whole window fits.
        private void FitToScreen()
        {
            var avail = Screen.PrimaryScreen.WorkingArea.Height - P(48);
            var over = ClientSize.Height - avail;
            if (over <= 0) return;
            over = Math.Min(over, styles.Height - P(46 * 2 + 10));
            var listBottom = styles.Bottom;
            foreach (Control ctl in Controls)
            {
                if (ctl == styles || ctl is RoundPanel && ctl.Top < listBottom && ctl.Bottom >= listBottom - P(10)) { ctl.Height -= over; continue; }
                if (ctl.Top >= listBottom) ctl.Top -= over;
            }
            ClientSize = new Size(ClientSize.Width, ClientSize.Height - over);
        }

        private void StyleButton(Button b, string text, bool primary)
        {
            b.Text = text;
            b.Font = buttonFont;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = primary ? 0 : 1;
            b.FlatAppearance.BorderColor = Gold;
            b.BackColor = primary ? Gold : Bg;
            b.ForeColor = primary ? Bg : Gold;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(230, 196, 126) : CardHi;
            b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(190, 156, 90) : Card;
            b.Cursor = Cursors.Hand;
            b.UseVisualStyleBackColor = false;
        }

        private void StyleCheck(CheckBox c, string text, int y)
        {
            c.Text = text; c.Font = optionFont; c.ForeColor = Text1; c.BackColor = Bg; c.AutoSize = true;
            c.FlatStyle = FlatStyle.Flat; c.FlatAppearance.BorderColor = Gold; c.FlatAppearance.CheckedBackColor = Card;
            c.Location = new Point(P(26), y); c.Cursor = Cursors.Hand;
        }

        private void DrawStyleItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            var selected = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(selected ? CardHi : Card)) g.FillRectangle(bg, e.Bounds);
            if (selected)
            {
                using (var bar = new SolidBrush(Gold)) g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + P(8), P(3), e.Bounds.Height - P(16));
            }
            var name = ItemName(e.Index);
            var blurb = ItemBlurb(e.Index);
            var x = e.Bounds.X + P(16);
            TextRenderer.DrawText(g, name, itemFont, new Point(x, e.Bounds.Y + P(5)), selected ? Gold : Text1, TextFormatFlags.NoPadding);
            var st = IndexToStyle(e.Index);
            if (st == MusicEngine.ShuffleJazz || (st >= 0 && MusicEngine.StyleIsJazz(st)))
            {
                var w = TextRenderer.MeasureText(g, name, itemFont, Size.Empty, TextFormatFlags.NoPadding).Width;
                TextRenderer.DrawText(g, "JAZZ", capsFont, new Point(x + w + P(10), e.Bounds.Y + P(8)), Gold, TextFormatFlags.NoPadding);
            }
            TextRenderer.DrawText(g, blurb, itemSubFont, new Rectangle(x, e.Bounds.Y + P(25), e.Bounds.Width - P(28), P(18)), Muted, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }

        private void BuildTray()
        {
            tray.Icon = LoadIcon(16);
            tray.Text = "Orchestrion";
            tray.Visible = true;
            tray.DoubleClick += (s, e) => ShowFromTray();
            trayMenu.Items.Add("Show Orchestrion", null, (s, e) => ShowFromTray());
            trayPlay = new ToolStripMenuItem("Pause", null, (s, e) => TogglePause());
            trayMenu.Items.Add(trayPlay);
            trayMenu.Items.Add("Next piece", null, (s, e) => engine?.NextPiece());
            trayStyles = new ToolStripMenuItem("Style");
            for (var i = 0; i < Specials.Length + MusicEngine.StyleCount; i++)
            {
                var idx = i;
                var item = new ToolStripMenuItem(ItemName(i), null, (s, e) => { styles.SelectedIndex = idx; });
                trayStyles.DropDownItems.Add(item);
            }
            trayMenu.Items.Add(trayStyles);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Exit", null, (s, e) => ExitApp());
            tray.ContextMenuStrip = trayMenu;
            SyncTrayStyles();
        }

        private void SyncTrayStyles()
        {
            if (trayStyles == null) return;
            for (var i = 0; i < trayStyles.DropDownItems.Count; i++)
                if (trayStyles.DropDownItems[i] is ToolStripMenuItem mi) mi.Checked = i == styles.SelectedIndex;
        }

        // ------------------------------------------------------------------ audio

        private void LoadOrchestraAsync()
        {
            Task.Run(() =>
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orchestrion.bank"))
                {
                    if (s == null) throw new FileNotFoundException("The orchestra sound bank is missing from the program.");
                    return BankLoader.Load(s);
                }
            }).ContinueWith(t =>
            {
                if (IsDisposed) return;
                BeginInvoke(new Action(() =>
                {
                    if (t.IsFaulted)
                    {
                        Program.Report(t.Exception);
                        styleLabel.Text = "Could not load the orchestra";
                        detailLabel.Text = t.Exception?.GetBaseException().Message ?? "Unknown error";
                        return;
                    }
                    StartAudio(t.Result);
                }));
            });
        }

        private void StartAudio(SoundFont sf)
        {
            engine = new MusicEngine(sf) { Volume = settings.Volume / 100f, ReverbAmount = settings.Reverb / 100f, Continuous = settings.Continuous };
            engine.SetOptions(settings.ToOptions());
            engine.NowPlayingChanged += title =>
            {
                try { BeginInvoke(new Action(() => ShowNowPlaying(title))); } catch { }
            };
            if (!settings.FullOrchestra) engine.SetFullOrchestra(false);
            engine.SelectStyle(settings.Style);
            player = new WaveOutPlayer(MusicEngine.SampleRate, engine.Render);
            player.Error += ex => Program.Report(ex);
            playButton.Enabled = nextButton.Enabled = true;
            ShowNowPlaying("Composing...");
        }

        private void ShowNowPlaying(string title)
        {
            if (engine == null) return;
            var dash = title.IndexOf("  -  ", StringComparison.Ordinal);
            if (dash > 0)
            {
                styleLabel.Text = title.Substring(0, dash);
                detailLabel.Text = title.Substring(dash + 5);
                statusLabel.Text = "Piece " + engine.PieceNumber + ModeText();
                var t = "Orchestrion - " + title.Substring(0, dash);
                tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            }
            else
            {
                styleLabel.Text = ItemName(StyleToIndex(settings.Style));
                detailLabel.Text = title;
                statusLabel.Text = "";
            }
        }

        private string ModeText()
        {
            var m = settings.Style == MusicEngine.ShuffleJazz ? "  -  jazz auto play" : settings.Style == MusicEngine.ShuffleAll ? "  -  shuffling everything" : settings.Style < 0 ? "  -  shuffling classical styles" : "";
            return m + (settings.Continuous ? "  -  never stops" : "");
        }

        private void ApplyOptions()
        {
            settings.Save();
            engine?.SetOptions(settings.ToOptions());
        }

        private void TogglePause()
        {
            if (player == null) return;
            player.Paused = !player.Paused;
            playButton.Text = player.Paused ? "Play" : "Pause";
            if (trayPlay != null) trayPlay.Text = player.Paused ? "Play" : "Pause";
        }

        private void ShowCredits()
        {
            var text =
                "Orchestrion composes every piece from scratch while it plays: melody, harmony, form and orchestration are generated live, then performed on sampled instruments.\n\n" +
                "Instrument sounds (each a single recorded note, never recorded music):\n" +
                " - Grand piano and ensemble strings from MuseScore General HQ by S. Christian Collins (MIT). Strings use samples from Versilian Studios Chamber Orchestra 2 Community Edition (CC0); piano samples are public domain.\n" +
                " - Winds, brass, harp, timpani, choir, organ, guitar, harpsichord and celesta from GeneralUser GS v2 by S. Christian Collins (free to use in software).\n" +
                " - Parts of MuseScore General derive from Fluid (R3) by Frank Wen (MIT).\n\n" +
                "SoundFont engine based on MeltySynth by Nobuaki Tanaka (MIT).";
            MessageBox.Show(this, text, "Credits", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------------ window / tray behaviour

        protected override void SetVisibleCore(bool value)
        {
            if (startHidden && !allowVisible)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        private void ShowFromTray()
        {
            allowVisible = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && settings.CloseToTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!settings.TrayHintShown)
                {
                    settings.TrayHintShown = true;
                    settings.Save();
                    tray.ShowBalloonTip(4000, "Orchestrion is still playing", "The music continues in the background. Right-click the tray icon for controls or to exit.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        private void ExitApp()
        {
            exiting = true;
            Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            settings.Save();
            try { player?.Dispose(); } catch { }
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
            Application.Exit();
        }

        private sealed class RoundPanel : Panel
        {
            public Color Fill = Color.Black;
            public int Radius = 10;

            public RoundPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(BackColor);
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = new GraphicsPath())
                {
                    var d = Radius * 2;
                    path.AddArc(r.X, r.Y, d, d, 180, 90);
                    path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                    path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                    path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                    path.CloseFigure();
                    using (var b = new SolidBrush(Fill)) g.FillPath(b, path);
                }
            }
        }
    }
}
