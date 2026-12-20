using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Ps2NativeHub
{
    internal sealed class HubGameManifest
    {
        public string title { get; set; }
        public string serial { get; set; }
        public string gameDir { get; set; }
        public string memcard { get; set; }
        public string quickDir { get; set; }
    }

    internal sealed class GameEntry
    {
        public string FolderPath;
        public string LauncherExe;
        public string Title;
        public string Serial;
        public int CheatCount;
        public int StateCount;
        public bool HasMemcard;
        public Image IconImg;
        public Image BannerImg;
        public Color AccentA;
        public Color AccentB;
    }

    internal sealed class HubButton : Control
    {
        public Color ColorA { get; set; }
        public Color ColorB { get; set; }
        public Color TextCol { get; set; }
        public bool IsGradient { get; set; }
        public int Radius { get; set; }
        private bool _hover;

        public HubButton(string text, int x, int y, int w, int h)
        {
            Text = text;
            Location = new Point(x, y);
            Size = new Size(w, h);
            Radius = 9;
            ColorA = Color.FromArgb(40, 48, 66);
            ColorB = ColorA;
            TextCol = Color.White;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        private static Color Shift(Color c, int d)
        {
            return Color.FromArgb(c.A, Math.Max(0, Math.Min(255, c.R + d)),
                Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(1, 1, Width - 3, Height - 3);
            int d = _hover ? 20 : 0;
            using (var p = HubForm.RoundPath(r, Radius))
            {
                if (IsGradient)
                {
                    using (var br = new LinearGradientBrush(r, Shift(ColorA, d), Shift(ColorB, d), 10f))
                        g.FillPath(br, p);
                }
                else
                {
                    using (var br = new SolidBrush(Shift(ColorA, d)))
                        g.FillPath(br, p);
                    using (var pen = new Pen(Color.FromArgb(90, 120, 140, 180), 1f))
                        g.DrawPath(pen, p);
                }
            }
            TextRenderer.DrawText(g, Text, Font, r, TextCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class GameCard : Panel
    {
        public GameEntry Entry { get; private set; }
        private bool _hover;

        public GameCard(GameEntry entry)
        {
            Entry = entry;
            Size = new Size(304, 240);
            Margin = new Padding(10);
            BackColor = Color.FromArgb(14, 17, 26);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);

            var playBtn = new HubButton("PLAY", 16, 186, 178, 38)
            {
                IsGradient = true,
                ColorA = entry.AccentA,
                ColorB = entry.AccentB,
                TextCol = Color.White,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                Radius = 9
            };
            playBtn.Click += (s, e) => Launch(entry);

            var dirBtn = new HubButton("Folder", 202, 186, 86, 38)
            {
                ColorA = Color.FromArgb(32, 38, 54),
                TextCol = Color.FromArgb(224, 232, 246),
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Radius = 9
            };
            dirBtn.Click += (s, e) => OpenDir(entry.FolderPath);

            Controls.Add(playBtn);
            Controls.Add(dirBtn);
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            DoubleClick += (s, e) => Launch(entry);
        }

        private static void Launch(GameEntry e)
        {
            if (string.IsNullOrEmpty(e.LauncherExe) || !File.Exists(e.LauncherExe)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.LauncherExe,
                    WorkingDirectory = e.FolderPath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Launch failed"); }
        }

        private static void OpenDir(string path)
        {
            try { if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var cardPath = HubForm.RoundPath(rect, 14))
            {
                using (var bg = new SolidBrush(Color.FromArgb(24, 29, 44)))
                    g.FillPath(bg, cardPath);

                // Top banner strip (112px tall) clipped inside card
                var st = g.Save();
                g.SetClip(cardPath);
                var bannerRect = new Rectangle(0, 0, Width, 112);
                using (var grad = new LinearGradientBrush(bannerRect, Color.FromArgb(30, 36, 56), Entry.AccentA, 15f))
                    g.FillRectangle(grad, bannerRect);
                if (Entry.BannerImg != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float sc = Math.Max((float)bannerRect.Width / Entry.BannerImg.Width, (float)bannerRect.Height / Entry.BannerImg.Height);
                    int dw = (int)(Entry.BannerImg.Width * sc), dh = (int)(Entry.BannerImg.Height * sc);
                    g.DrawImage(Entry.BannerImg, (bannerRect.Width - dw) / 2, (bannerRect.Height - dh) / 2, dw, dh);
                }
                else if (Entry.IconImg != null)
                {
                    var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.35f };
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetColorMatrix(cm);
                        g.DrawImage(Entry.IconImg, new Rectangle(Width - 150, -30, 170, 170), 0, 0, Entry.IconImg.Width, Entry.IconImg.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                using (var fade = new LinearGradientBrush(new Rectangle(0, 50, Width, 64), Color.FromArgb(0, 24, 29, 44), Color.FromArgb(24, 29, 44), 90f))
                    g.FillRectangle(fade, 0, 50, Width, 64);
                using (var topBar = new LinearGradientBrush(new Rectangle(0, 0, Width, 4), Entry.AccentA, Entry.AccentB, 0f))
                    g.FillRectangle(topBar, 0, 0, Width, 4);
                g.Restore(st);

                using (var pen = new Pen(_hover ? Entry.AccentB : Color.FromArgb(52, 64, 92), _hover ? 2f : 1.1f))
                    g.DrawPath(pen, cardPath);
            }

            // Floating icon badge
            var iconBox = new Rectangle(16, 62, 54, 54);
            if (Entry.IconImg != null)
            {
                using (var ip = HubForm.RoundPath(iconBox, 12))
                {
                    var st = g.Save();
                    g.SetClip(ip);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(Entry.IconImg, iconBox);
                    g.Restore(st);
                    using (var rim = new Pen(Entry.AccentB, 1.8f))
                        g.DrawPath(rim, ip);
                }
            }

            // Title & Serial pill
            TextRenderer.DrawText(g, Entry.Title, new Font("Segoe UI", 12.2f, FontStyle.Bold),
                new Rectangle(16, 124, Width - 32, 26), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string meta = string.Format("{0}   •   {1} cheats   •   {2} states",
                string.IsNullOrEmpty(Entry.Serial) ? "PS2" : Entry.Serial,
                Entry.CheatCount, Entry.StateCount);
            TextRenderer.DrawText(g, meta, new Font("Segoe UI", 8.2f),
                new Rectangle(16, 152, Width - 32, 20), Color.FromArgb(164, 178, 204), TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class HubForm : Form
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();

        private readonly string _rootDir;
        private readonly string _gamesDir;
        private readonly List<GameEntry> _allGames = new List<GameEntry>();
        private FlowLayoutPanel _grid;
        private TextBox _searchBox;
        private Label _countLbl;
        private Image _creatorLogo;

        public HubForm(string rootDir)
        {
            _rootDir = rootDir;
            _gamesDir = Path.Combine(rootDir, "Games");

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                string logoPath = Path.Combine(rootDir, "creator_logo.png");
                if (File.Exists(logoPath)) using (var tmp = Image.FromFile(logoPath)) _creatorLogo = new Bitmap(tmp);
            }
            catch { }

            Text = "PS2 Native PC Hub - Ricky_Dzm";
            ClientSize = new Size(1010, 646);
            MinimumSize = new Size(760, 500);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(14, 17, 26);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            ScanGames();
            RenderGrid();
        }

        public static GraphicsPath RoundPath(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private void BuildUi()
        {
            var header = new Panel { Dock = DockStyle.Top, Width = 1010, Height = 88, BackColor = Color.FromArgb(20, 24, 38) };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var top = new LinearGradientBrush(new Rectangle(0, 0, header.Width, 4),
                    Color.FromArgb(245, 176, 36), Color.FromArgb(236, 72, 153), 0f))
                    g.FillRectangle(top, 0, 0, header.Width, 4);
                if (_creatorLogo != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(_creatorLogo, new Rectangle(22, 16, 56, 56));
                }
                using (var pen = new Pen(Color.FromArgb(46, 56, 82)))
                    g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var title = new Label
            {
                Text = "PS2 Native PC Hub",
                Font = new Font("Segoe UI", 19f, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(90, 17),
                BackColor = Color.Transparent
            };
            _countLbl = new Label
            {
                Text = "0 games ready",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(245, 198, 92),
                AutoSize = true,
                Location = new Point(92, 53),
                BackColor = Color.Transparent
            };

            _searchBox = new TextBox
            {
                Location = new Point(620, 29), Width = 220,
                BackColor = Color.FromArgb(30, 36, 54), ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.8f),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _searchBox.TextChanged += (s, e) => RenderGrid();

            var refreshBtn = new HubButton("Refresh", 852, 26, 76, 32)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            refreshBtn.Click += (s, e) => { ScanGames(); RenderGrid(); };

            var openBtn = new HubButton("Games", 936, 26, 62, 32)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            openBtn.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + _gamesDir + "\""); } catch { } };

            header.Controls.AddRange(new Control[] { title, _countLbl, _searchBox, refreshBtn, openBtn });
            Controls.Add(header);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(18, 22, 34) };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(42, 52, 76)))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };
            var wm = new Label
            {
                Text = "Built by Ricky_Dzm  •  The Chill Builder  •  Ngulik • Build • Repeat",
                Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(245, 198, 92),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            footer.Controls.Add(wm);
            Controls.Add(footer);

            _grid = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true,
                Padding = new Padding(18, 18, 18, 18),
                BackColor = Color.FromArgb(14, 17, 26)
            };
            Controls.Add(_grid);
            _grid.BringToFront();
        }

        private static Image LoadBestIcon(string icoPath)
        {
            if (!File.Exists(icoPath)) return null;
            try
            {
                byte[] data = File.ReadAllBytes(icoPath);
                if (data.Length > 22 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0)
                {
                    int count = BitConverter.ToUInt16(data, 4);
                    int best = -1, bo = 0, bl = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int e = 6 + i * 16;
                        if (e + 16 > data.Length) break;
                        int w = data[e] == 0 ? 256 : data[e];
                        int len = BitConverter.ToInt32(data, e + 8);
                        int off = BitConverter.ToInt32(data, e + 12);
                        if (off > 0 && len >= 8 && off + len <= data.Length &&
                            data[off] == 0x89 && data[off + 1] == 0x50 && data[off + 2] == 0x4E && data[off + 3] == 0x47 && w > best)
                        { best = w; bo = off; bl = len; }
                    }
                    if (bl > 0)
                        using (var ms = new MemoryStream(data, bo, bl))
                        using (var tmp = Image.FromStream(ms)) return new Bitmap(tmp);
                }
            }
            catch { }
            try { using (var ico = new Icon(icoPath, 48, 48)) return ico.ToBitmap(); } catch { return null; }
        }

        private void ScanGames()
        {
            _allGames.Clear();
            if (!Directory.Exists(_gamesDir)) return;
            var js = new JavaScriptSerializer();
            foreach (var dir in Directory.GetDirectories(_gamesDir))
            {
                string mj = Path.Combine(dir, "game.json");
                if (!File.Exists(mj)) continue;
                HubGameManifest m = null;
                try { m = js.Deserialize<HubGameManifest>(File.ReadAllText(mj, Encoding.UTF8)); } catch { }
                if (m == null) continue;

                string gd = Path.Combine(dir, m.gameDir ?? "game");
                string sd = Path.Combine(dir, m.quickDir ?? "saves\\states");
                string[] exes = Directory.GetFiles(dir, "*Launcher.exe");
                int cheats = 0;
                string cp = Path.Combine(gd, "cheats.pnach");
                if (File.Exists(cp))
                {
                    foreach (var line in File.ReadAllLines(cp))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("[") && t.EndsWith("]") && t.Length > 2) cheats++;
                    }
                }
                int states = Directory.Exists(sd) ? Directory.GetFiles(sd, "*.state").Length : 0;

                Color a = Color.FromArgb(59, 130, 246), b = Color.FromArgb(6, 182, 212);
                string ser = (m.serial ?? "").ToUpperInvariant();
                if (ser.Contains("SLPM-66848")) { a = Color.FromArgb(230, 57, 70); b = Color.FromArgb(245, 158, 11); }
                else if (ser.Contains("SLUS-21269")) { a = Color.FromArgb(59, 130, 246); b = Color.FromArgb(245, 176, 36); }
                else if (ser.Contains("SLUS-21665")) { a = Color.FromArgb(236, 72, 153); b = Color.FromArgb(14, 165, 233); }
                else if (ser.Contains("SLUS-21215")) { a = Color.FromArgb(225, 29, 72); b = Color.FromArgb(245, 158, 11); }

                Image banner = null;
                foreach (var bn in new[] { "banner.jpg", "banner.png" })
                {
                    string bp = Path.Combine(gd, bn);
                    if (File.Exists(bp)) { try { using (var tmp = Image.FromFile(bp)) banner = new Bitmap(tmp); } catch { } break; }
                }

                _allGames.Add(new GameEntry
                {
                    FolderPath = dir,
                    LauncherExe = exes.Length > 0 ? exes[0] : "",
                    Title = string.IsNullOrWhiteSpace(m.title) ? Path.GetFileName(dir) : m.title,
                    Serial = m.serial ?? "",
                    CheatCount = cheats,
                    StateCount = states,
                    HasMemcard = File.Exists(Path.Combine(dir, m.memcard ?? "saves\\memcard.ps2")),
                    IconImg = LoadBestIcon(Path.Combine(gd, "icon.ico")),
                    BannerImg = banner,
                    AccentA = a,
                    AccentB = b
                });
            }
            _allGames.Sort((x, y) => string.Compare(x.Title, y.Title, StringComparison.OrdinalIgnoreCase));
        }

        private void RenderGrid()
        {
            _grid.SuspendLayout();
            _grid.Controls.Clear();
            string q = (_searchBox.Text ?? "").Trim().ToLowerInvariant();
            int shown = 0;
            foreach (var g in _allGames)
            {
                if (!string.IsNullOrEmpty(q) && !g.Title.ToLowerInvariant().Contains(q) && !g.Serial.ToLowerInvariant().Contains(q))
                    continue;
                _grid.Controls.Add(new GameCard(g));
                shown++;
            }
            _countLbl.Text = "Ricky_Dzm  •  " + shown + (shown == 1 ? " game ready" : " games ready");
            _grid.ResumeLayout();
        }

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new HubForm(AppDomain.CurrentDomain.BaseDirectory));
        }
    }
}
