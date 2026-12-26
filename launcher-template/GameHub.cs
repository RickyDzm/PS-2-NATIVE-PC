using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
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

    internal sealed class LocalVersionInfo
    {
        public string tag { get; set; }
        public string updatedAt { get; set; }
        public long size { get; set; }
    }

    internal sealed class RemoteRelease
    {
        public string Tag;
        public string Name;
        public string HtmlUrl;
        public string DownloadUrl;
        public string UpdatedAt;
        public long Size;
    }

    internal sealed class CatalogGame
    {
        public string Title;
        public string Serial;
        public string Tag;
        public string BonusLabel;
        public string ReleaseTag;
        public string SizeLabel;
        public string DownloadUrl;
        public string ReleaseUrl;
        public Color AccentA;
        public Color AccentB;
    }

    internal sealed class GameEntry
    {
        public string FolderPath;
        public string LauncherExe;
        public string Title;
        public string Serial;
        public int CheatCount;
        public string BonusLabel;
        public int StateCount;
        public bool HasMemcard;
        public bool IsInstalled;
        public bool HasUpdate;
        public string Tag;
        public string ReleaseTag;
        public string VersionLabel;
        public string SizeLabel;
        public string DownloadUrl;
        public string ReleaseUrl;
        public string RemoteUpdatedAt;
        public long RemoteSize;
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
            int d = _hover && Enabled ? 20 : 0;
            using (var p = HubForm.RoundPath(r, Radius))
            {
                if (IsGradient)
                {
                    Color ca = Enabled ? Shift(ColorA, d) : Color.FromArgb(46, 54, 74);
                    Color cb = Enabled ? Shift(ColorB, d) : Color.FromArgb(46, 54, 74);
                    using (var br = new LinearGradientBrush(r, ca, cb, 10f))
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
            if (IsGradient && Enabled)
                TextRenderer.DrawText(g, Text, Font, new Rectangle(r.X + 1, r.Y + 1, r.Width, r.Height),
                    Color.FromArgb(140, 10, 14, 24),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? TextCol : Color.FromArgb(180, 192, 214),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class GameCard : Panel
    {
        public GameEntry Entry { get; private set; }
        private readonly string _gamesDir;
        private readonly Action _onInstalled;
        private readonly HubButton _primaryBtn;
        private readonly HubButton _secBtn;
        private bool _hover;
        private bool _busy;
        private string _statusOverride;

        public GameCard(GameEntry entry, string gamesDir, Action onInstalled)
        {
            Entry = entry;
            _gamesDir = gamesDir;
            _onInstalled = onInstalled;
            Size = new Size(340, 248);
            Margin = new Padding(0);
            BackColor = Color.FromArgb(14, 17, 26);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _primaryBtn = new HubButton(entry.IsInstalled ? "PLAY" : "Download", 16, 194, 212, 38)
            {
                IsGradient = true,
                ColorA = entry.AccentA,
                ColorB = entry.AccentB,
                TextCol = Color.White,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                Radius = 9
            };
            _primaryBtn.Click += (s, e) =>
            {
                if (Entry.IsInstalled) Launch(Entry);
                else StartDownload();
            };

            bool showUpdate = entry.IsInstalled && entry.HasUpdate;
            _secBtn = new HubButton(showUpdate ? "Update" : (entry.IsInstalled ? "Folder" : "GitHub"), 202, 186, 86, 38)
            {
                IsGradient = showUpdate,
                ColorA = showUpdate ? Color.FromArgb(245, 158, 11) : Color.FromArgb(32, 38, 54),
                ColorB = showUpdate ? Color.FromArgb(234, 88, 12) : Color.FromArgb(32, 38, 54),
                TextCol = showUpdate ? Color.White : Color.FromArgb(224, 232, 246),
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                Radius = 9
            };
            _secBtn.Click += (s, e) =>
            {
                if (Entry.IsInstalled && Entry.HasUpdate) StartDownload();
                else if (Entry.IsInstalled) OpenDir(Entry.FolderPath);
                else OpenUrl(Entry.ReleaseUrl);
            };

            Controls.Add(_primaryBtn);
            Controls.Add(_secBtn);
            LayoutButtons();
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            DoubleClick += (s, e) => { if (Entry.IsInstalled) Launch(Entry); };
        }

        private void LayoutButtons()
        {
            if (_primaryBtn == null || _secBtn == null) return;
            int pad = 16;
            int gap = 10;
            int secW = Width >= 360 ? 96 : 86;
            int priW = Math.Max(110, Width - pad * 2 - gap - secW);
            int btnY = Height - 52;
            _primaryBtn.SetBounds(pad, btnY, priW, 38);
            _secBtn.SetBounds(pad + priW + gap, btnY, secW, 38);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutButtons();
            Invalidate();
        }

        private static void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
        }

        private void StartDownload()
        {
            if (_busy || string.IsNullOrEmpty(Entry.DownloadUrl)) return;
            _busy = true;
            bool isUpdate = Entry.IsInstalled && Entry.HasUpdate;
            _primaryBtn.Enabled = false;
            _secBtn.Enabled = false;
            _primaryBtn.Text = isUpdate ? "Updating..." : "Starting...";
            _statusOverride = "Connecting to GitHub...";
            Invalidate();

            string safeName = ((Entry.Serial ?? Entry.ReleaseTag ?? "game").Replace(" ", "_").Replace("/", "_")) + ".zip";
            string tempZip = Path.Combine(Path.GetTempPath(), "ps2hub_" + safeName);
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls; } catch { }

            var wc = new WebClient();
            wc.Headers.Add("User-Agent", "PS2NativeHub-RickyDzm/1.0");
            wc.DownloadProgressChanged += (s, ev) =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    if (IsDisposed) return;
                    _primaryBtn.Text = (isUpdate ? "Updating " : "Downloading ") + ev.ProgressPercentage + "%";
                    double mbDone = ev.BytesReceived / 1048576.0;
                    double mbTotal = ev.TotalBytesToReceive > 0 ? ev.TotalBytesToReceive / 1048576.0 : 0;
                    _statusOverride = mbTotal > 0
                        ? string.Format("{0:0.0} / {1:0.0} MB", mbDone, mbTotal)
                        : string.Format("{0:0.0} MB downloaded", mbDone);
                    Invalidate();
                }));
            };
            wc.DownloadFileCompleted += (s, ev) =>
            {
                wc.Dispose();
                if (ev.Error != null || ev.Cancelled)
                {
                    try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _busy = false;
                            _primaryBtn.Enabled = true;
                            _secBtn.Enabled = true;
                            _primaryBtn.Text = isUpdate ? "PLAY" : "Download";
                            _statusOverride = null;
                            Invalidate();
                            if (ev.Error != null)
                                MessageBox.Show("Download gagal: " + ev.Error.Message + "\n\nCoba klik tombol GitHub untuk download manual.",
                                    Entry.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }));
                    }
                    return;
                }

                if (!IsDisposed)
                {
                    BeginInvoke((Action)(() =>
                    {
                        _primaryBtn.Text = "Extracting...";
                        _statusOverride = "Extracting files...";
                        Invalidate();
                    }));
                }

                Task.Run(() =>
                {
                    string extractErr = null;
                    try
                    {
                        Directory.CreateDirectory(_gamesDir);
                        string targetFolder;
                        if (isUpdate && !string.IsNullOrEmpty(Entry.FolderPath) && Directory.Exists(Entry.FolderPath))
                        {
                            ExtractZipSafe(tempZip, Entry.FolderPath, true, true);
                            targetFolder = Entry.FolderPath;
                        }
                        else
                        {
                            string topDir = ExtractZipSafe(tempZip, _gamesDir, false, false);
                            targetFolder = !string.IsNullOrEmpty(topDir) ? Path.Combine(_gamesDir, topDir) : null;
                        }
                        if (!string.IsNullOrEmpty(targetFolder) && Directory.Exists(targetFolder))
                        {
                            var info = new LocalVersionInfo
                            {
                                tag = Entry.ReleaseTag ?? "",
                                updatedAt = Entry.RemoteUpdatedAt ?? "",
                                size = Entry.RemoteSize
                            };
                            var js = new JavaScriptSerializer();
                            File.WriteAllText(Path.Combine(targetFolder, ".hub_version.json"), js.Serialize(info), new UTF8Encoding(false));
                        }
                    }
                    catch (Exception ex) { extractErr = ex.Message; }
                    finally
                    {
                        try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    }

                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _busy = false;
                            if (extractErr != null)
                            {
                                _primaryBtn.Enabled = true;
                                _secBtn.Enabled = true;
                                _primaryBtn.Text = isUpdate ? "PLAY" : "Download";
                                _statusOverride = null;
                                Invalidate();
                                MessageBox.Show("Extract gagal: " + extractErr, Entry.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }
                            else if (_onInstalled != null)
                            {
                                _onInstalled();
                            }
                        }));
                    }
                });
            };
            wc.DownloadFileAsync(new Uri(Entry.DownloadUrl), tempZip);
        }

        private static bool IsUserConfigPath(string relPath)
        {
            string norm = (relPath ?? "").Replace('\\', '/').TrimStart('/').ToLowerInvariant();
            return norm == "launcher_settings.json" || norm == "game/keys.ini" || norm == "game/cheats_disabled.txt";
        }

        private static string ExtractZipSafe(string zipPath, string destDir, bool stripTopDir, bool preserveUserConfigs)
        {
            string baseFull = Path.GetFullPath(destDir);
            if (!baseFull.EndsWith(Path.DirectorySeparatorChar.ToString()))
                baseFull += Path.DirectorySeparatorChar;
            string topDir = null;
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string relName = entry.FullName;
                    int slash = relName.IndexOfAny(new[] { '/', '\\' });
                    if (topDir == null && slash > 0) topDir = relName.Substring(0, slash);
                    if (stripTopDir && slash > 0) relName = relName.Substring(slash + 1);
                    if (string.IsNullOrEmpty(relName)) continue;
                    string checkRel = (!stripTopDir && slash > 0) ? relName.Substring(slash + 1) : relName;
                    string fullDest = Path.GetFullPath(Path.Combine(baseFull, relName));
                    if (!fullDest.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase)) continue;
                    if (preserveUserConfigs && IsUserConfigPath(checkRel) && File.Exists(fullDest)) continue;
                    string parent = Path.GetDirectoryName(fullDest);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(fullDest, true);
                }
            }
            return topDir;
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
                g.SetClip(bannerRect, CombineMode.Intersect);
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
                else if (!Entry.IsInstalled && !string.IsNullOrEmpty(Entry.Tag))
                {
                    using (var f = new Font("Segoe UI", 40f, FontStyle.Bold))
                    using (var br = new SolidBrush(Color.FromArgb(42, 255, 255, 255)))
                        g.DrawString(Entry.Tag, f, br, Width - 138, 40);
                }
                using (var fade = new LinearGradientBrush(new Rectangle(0, 50, Width, 64), Color.FromArgb(0, 24, 29, 44), Color.FromArgb(24, 29, 44), 90f))
                    g.FillRectangle(fade, 0, 50, Width, 64);
                using (var topBar = new LinearGradientBrush(new Rectangle(0, 0, Width, 4), Entry.AccentA, Entry.AccentB, 0f))
                    g.FillRectangle(topBar, 0, 0, Width, 4);
                g.Restore(st);

                using (var pen = new Pen(_hover ? Entry.AccentB : Color.FromArgb(52, 64, 92), _hover ? 2f : 1.1f))
                    g.DrawPath(pen, cardPath);
            }

            // Status / Version pill on top-right of card
            {
                string pillText;
                Color rim = Entry.AccentB;
                Color bgFill = Color.FromArgb(195, 16, 20, 32);
                if (_busy)
                {
                    pillText = Entry.HasUpdate ? "Updating" : "Downloading";
                }
                else if (Entry.HasUpdate)
                {
                    pillText = "Update";
                    rim = Color.FromArgb(245, 158, 11);
                    bgFill = Color.FromArgb(225, 120, 53, 15);
                }
                else if (!Entry.IsInstalled)
                {
                    pillText = string.IsNullOrEmpty(Entry.VersionLabel) ? "Available" : Entry.VersionLabel;
                }
                else
                {
                    pillText = string.IsNullOrEmpty(Entry.VersionLabel) ? "Installed" : Entry.VersionLabel;
                }
                int pw = pillText.Length > 7 ? 86 : 62;
                var pillRect = new Rectangle(Width - pw - 16, 14, pw, 22);
                using (var pp = HubForm.RoundPath(pillRect, 11))
                {
                    using (var br = new SolidBrush(bgFill))
                        g.FillPath(br, pp);
                    using (var pen = new Pen(rim, 1.1f))
                        g.DrawPath(pen, pp);
                }
                using (var pf = new Font("Segoe UI", 7.6f, FontStyle.Bold))
                    TextRenderer.DrawText(g, pillText, pf, pillRect,
                        Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Floating icon badge
            var iconBox = new Rectangle(16, 68, 54, 54);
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
            else if (!Entry.IsInstalled)
            {
                using (var ip = HubForm.RoundPath(iconBox, 12))
                {
                    using (var br = new LinearGradientBrush(iconBox, Entry.AccentA, Entry.AccentB, 45f))
                        g.FillPath(br, ip);
                    using (var rim = new Pen(Color.FromArgb(180, 255, 255, 255), 1.4f))
                        g.DrawPath(rim, ip);
                }
                using (var af = new Font("Segoe UI", 20f, FontStyle.Bold))
                    TextRenderer.DrawText(g, "↓", af, iconBox,
                        Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Title & meta line
            float titlePt = Width < 340 ? 10.5f : 12.2f;
            using (var tf = new Font("Segoe UI", titlePt, FontStyle.Bold))
                TextRenderer.DrawText(g, Entry.Title, tf,
                    new Rectangle(16, 130, Width - 32, 26), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string meta;
            if (!string.IsNullOrEmpty(_statusOverride))
                meta = _statusOverride;
            else if (Entry.IsInstalled)
            {
                string cheatPart;
                if (Entry.CheatCount > 0 && !string.IsNullOrEmpty(Entry.BonusLabel))
                    cheatPart = Entry.CheatCount + " cheats + " + Entry.BonusLabel;
                else if (Entry.CheatCount > 0)
                    cheatPart = Entry.CheatCount + " cheats";
                else if (!string.IsNullOrEmpty(Entry.BonusLabel))
                    cheatPart = Entry.BonusLabel;
                else
                    cheatPart = "0 cheats";
                meta = string.Format("{0}   •   {1}   •   {2} states",
                    string.IsNullOrEmpty(Entry.Serial) ? "PS2" : Entry.Serial,
                    cheatPart, Entry.StateCount);
            }
            else
                meta = string.Format("{0}   •   {1}   •   Not installed",
                    string.IsNullOrEmpty(Entry.Serial) ? "PS2" : Entry.Serial,
                    string.IsNullOrEmpty(Entry.SizeLabel) ? "Release ZIP" : Entry.SizeLabel);

            using (var mf = new Font("Segoe UI", 8.2f))
                TextRenderer.DrawText(g, meta, mf,
                    new Rectangle(16, 158, Width - 32, 20),
                    Entry.IsInstalled ? Color.FromArgb(164, 178, 204) : Color.FromArgb(245, 198, 92),
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class HubForm : Form
    {
        [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, string lParam);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);
        private const int EM_SETCUEBANNER = 0x1501;
        private string _activeFilter = "all";
        private HubButton _fltAll, _fltInstalled, _fltUpdates;

        private const string AppVersion = "v1.2.2";
        private const string ReleasesApiUrl = "https://api.github.com/repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50";
        private readonly string _rootDir;
        private readonly string _gamesDir;
        private readonly string _cachePath;
        private readonly string _selfVerPath;
        private readonly List<GameEntry> _allGames = new List<GameEntry>();
        private List<RemoteRelease> _remoteReleases = new List<RemoteRelease>();
        private string _hubUpdateUrl;
        private RemoteRelease _hubUpdateRelease;
        private bool _hubUpdating;
        private FlowLayoutPanel _grid;
        private TextBox _searchBox;
        private Label _countLbl;
        private HubButton _hubUpdateBtn;
        private Image _creatorLogo;

        public HubForm(string rootDir)
        {
            _rootDir = rootDir;
            _gamesDir = Path.Combine(rootDir, "Games");
            _cachePath = Path.Combine(rootDir, ".hub_catalog_cache.json");
            _selfVerPath = Path.Combine(rootDir, ".hub_self_version.json");

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                string logoPath = Path.Combine(rootDir, "creator_logo.png");
                if (File.Exists(logoPath)) using (var tmp = Image.FromFile(logoPath)) _creatorLogo = new Bitmap(tmp);
            }
            catch { }

            Text = "PS2 Native PC Hub " + AppVersion + " - Ricky_Dzm";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(760, 520);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(14, 17, 26);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.5f);

            BuildUi();
            LoadCachedReleases();
            ScanGames();
            RenderGrid();
            CheckGitHubUpdatesAsync(false);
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
            var header = new Panel { Dock = DockStyle.Top, Width = 1120, Height = 88, BackColor = Color.FromArgb(20, 24, 38) };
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

            _hubUpdateBtn = new HubButton("Hub Update", 602, 27, 108, 34)
            {
                IsGradient = true,
                ColorA = Color.FromArgb(245, 158, 11),
                ColorB = Color.FromArgb(234, 88, 12),
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Visible = false
            };
            _hubUpdateBtn.Click += (s, e) =>
            {
                if (_hubUpdateRelease != null && !string.IsNullOrEmpty(_hubUpdateRelease.DownloadUrl))
                    StartHubSelfUpdate();
                else if (!string.IsNullOrEmpty(_hubUpdateUrl))
                    try { Process.Start(new ProcessStartInfo { FileName = _hubUpdateUrl, UseShellExecute = true }); } catch { }
            };

            var searchWrap = new Panel
            {
                Location = new Point(722, 27), Size = new Size(228, 34),
                BackColor = Color.FromArgb(20, 24, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            searchWrap.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rr = new Rectangle(1, 1, searchWrap.Width - 3, searchWrap.Height - 3);
                using (var pp = RoundPath(rr, 9))
                {
                    using (var br = new SolidBrush(Color.FromArgb(30, 36, 54)))
                        g.FillPath(br, pp);
                    using (var pen = new Pen(Color.FromArgb(58, 72, 104), 1.1f))
                        g.DrawPath(pen, pp);
                }
            };
            _searchBox = new TextBox
            {
                Location = new Point(12, 7), Width = 204,
                BackColor = Color.FromArgb(30, 36, 54), ForeColor = Color.White,
                BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.8f)
            };
            _searchBox.HandleCreated += (s, e) =>
            {
                try { SendMessage(_searchBox.Handle, EM_SETCUEBANNER, 0, "Search games or serial..."); } catch { }
            };
            _searchBox.TextChanged += (s, e) => RenderGrid();
            searchWrap.Controls.Add(_searchBox);

            var refreshBtn = new HubButton("Refresh", 962, 27, 74, 34)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            refreshBtn.Click += (s, e) => { ScanGames(); RenderGrid(); CheckGitHubUpdatesAsync(true); };

            var openBtn = new HubButton("Games", 1044, 27, 62, 34)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            openBtn.Click += (s, e) => { try { Directory.CreateDirectory(_gamesDir); Process.Start("explorer.exe", "\"" + _gamesDir + "\""); } catch { } };

            header.Controls.AddRange(new Control[] { title, _countLbl, _hubUpdateBtn, searchWrap, refreshBtn, openBtn });
            Controls.Add(header);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.FromArgb(18, 22, 34) };
            footer.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(42, 52, 76)))
                    e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            };
            var wm = new Label
            {
                Text = "Built by Ricky_Dzm  •  " + AppVersion + "  •  The Chill Builder  •  Ngulik • Build • Repeat",
                Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                ForeColor = Color.FromArgb(245, 198, 92),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            footer.Controls.Add(wm);
            Controls.Add(footer);

            var filterBar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.FromArgb(16, 20, 31) };
            filterBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(38, 46, 68)))
                    e.Graphics.DrawLine(pen, 0, filterBar.Height - 1, filterBar.Width, filterBar.Height - 1);
            };
            _fltAll = MakeFilterPill("All", "all", 26);
            _fltInstalled = MakeFilterPill("Installed", "installed", 114);
            _fltUpdates = MakeFilterPill("Updates", "updates", 224);
            filterBar.Controls.AddRange(new Control[] { _fltAll, _fltInstalled, _fltUpdates });
            Controls.Add(filterBar);
            filterBar.BringToFront();

            _grid = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true,
                Padding = new Padding(0),
                BackColor = Color.FromArgb(14, 17, 26),
                WrapContents = true
            };
            _grid.HandleCreated += (s, e) => { try { SetWindowTheme(_grid.Handle, "DarkMode_Explorer", null); } catch { } };
            _grid.Resize += (s, e) => LayoutCards();
            Controls.Add(_grid);
            _grid.BringToFront();
            UpdateFilterStyles();
        }

        private HubButton MakeFilterPill(string label, string key, int x)
        {
            var b = new HubButton(label, x, 7, key == "all" ? 80 : 102, 26)
            {
                Radius = 13,
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                ColorA = Color.FromArgb(32, 39, 58),
                ColorB = Color.FromArgb(32, 39, 58)
            };
            b.Click += (s, e) => { _activeFilter = key; UpdateFilterStyles(); RenderGrid(); };
            return b;
        }

        private void UpdateFilterStyles()
        {
            var pairs = new[] { Tuple.Create(_fltAll, "all"), Tuple.Create(_fltInstalled, "installed"), Tuple.Create(_fltUpdates, "updates") };
            foreach (var p in pairs)
            {
                if (p.Item1 == null) continue;
                bool active = _activeFilter == p.Item2;
                p.Item1.IsGradient = active;
                if (active)
                {
                    p.Item1.ColorA = Color.FromArgb(245, 158, 11);
                    p.Item1.ColorB = Color.FromArgb(234, 88, 12);
                    p.Item1.TextCol = Color.White;
                }
                else
                {
                    p.Item1.ColorA = Color.FromArgb(28, 34, 52);
                    p.Item1.ColorB = Color.FromArgb(28, 34, 52);
                    p.Item1.TextCol = Color.FromArgb(182, 196, 222);
                }
                p.Item1.Invalidate();
            }
        }

        private void LayoutCards()
        {
            if (_grid == null || _grid.Controls.Count == 0) return;
            int sbW = _grid.VerticalScroll.Visible ? SystemInformation.VerticalScrollBarWidth : 0;
            int viewW = Math.Max(360, _grid.ClientSize.Width - sbW);
            int padX = 26;
            int padY = 22;
            int gap = 18;
            int innerW = Math.Max(320, viewW - padX * 2);

            int cols;
            if (innerW >= 1220) cols = 4;      // 12 games -> balanced 4x3 on 1080p/maximized!
            else if (innerW >= 860) cols = 3;  // 12 games -> balanced 3x4 on default windowed!
            else if (innerW >= 560) cols = 2;
            else cols = 1;

            int cardW = (innerW - gap * (cols - 1)) / cols;
            cardW = Math.Max(260, Math.Min(430, cardW));
            int cardH = 248;

            int totalRowW = cols * cardW + (cols - 1) * gap;
            int leftPad = Math.Max(padX, (viewW - totalRowW) / 2);

            _grid.SuspendLayout();
            _grid.Padding = new Padding(leftPad, padY, Math.Max(padX, leftPad - gap), padY);
            for (int i = 0; i < _grid.Controls.Count; i++)
            {
                var ctrl = _grid.Controls[i];
                ctrl.Size = new Size(cardW, cardH);
                int rightMargin = ((i + 1) % cols == 0) ? 0 : gap;
                ctrl.Margin = new Padding(0, 0, rightMargin, gap);
            }
            _grid.ResumeLayout(true);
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

        private static readonly CatalogGame[] OfficialCatalog = new[]
        {
            new CatalogGame
            {
                Title = "Black",
                Serial = "SLUS-21376",
                Tag = "BLK",
                ReleaseTag = "black-v1.2.2",
                SizeLabel = "47.6 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/black-v1.2.2/Black.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/black-v1.2.2",
                AccentA = Color.FromArgb(234, 88, 12),
                AccentB = Color.FromArgb(100, 116, 139)
            },
            new CatalogGame
            {
                Title = "Bully (USA)",
                Serial = "SLUS-21269",
                Tag = "BLY",
                ReleaseTag = "bully-v1.2.2",
                SizeLabel = "36.1 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/bully-v1.2.2/Bully.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/bully-v1.2.2",
                AccentA = Color.FromArgb(59, 130, 246),
                AccentB = Color.FromArgb(245, 176, 36)
            },
            new CatalogGame
            {
                Title = "Sengoku Basara 2 Heroes",
                Serial = "SLPM-66848",
                Tag = "SB2",
                ReleaseTag = "sengoku-basara-2-heroes-v1.2.2",
                SizeLabel = "42.9 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/sengoku-basara-2-heroes-v1.2.2/Sengoku.Basara.2.Heroes.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/sengoku-basara-2-heroes-v1.2.2",
                AccentA = Color.FromArgb(230, 57, 70),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "The Simpsons Game",
                Serial = "SLUS-21665",
                Tag = "TSG",
                ReleaseTag = "the-simpsons-game-v1.2.2",
                SizeLabel = "39.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-simpsons-game-v1.2.2/The.Simpsons.Game.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-simpsons-game-v1.2.2",
                AccentA = Color.FromArgb(236, 72, 153),
                AccentB = Color.FromArgb(14, 165, 233)
            },
            new CatalogGame
            {
                Title = "Captain Tsubasa",
                Serial = "SLPS-25691",
                Tag = "CTB",
                ReleaseTag = "captain-tsubasa-v1.2.2",
                SizeLabel = "24.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/captain-tsubasa-v1.2.2/Captain.Tsubasa.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/captain-tsubasa-v1.2.2",
                AccentA = Color.FromArgb(14, 165, 233),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Crash Tag Team Racing",
                Serial = "SLUS-21191",
                Tag = "CTR",
                ReleaseTag = "crash-tag-team-racing-v1.2.2",
                SizeLabel = "34.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/crash-tag-team-racing-v1.2.2/Crash.Tag.Team.Racing.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/crash-tag-team-racing-v1.2.2",
                AccentA = Color.FromArgb(255, 138, 0),
                AccentB = Color.FromArgb(0, 212, 255)
            },
            new CatalogGame
            {
                Title = "Digimon Rumble Arena 2",
                Serial = "SLUS-21067",
                Tag = "DRA",
                BonusLabel = "3 codes",
                ReleaseTag = "digimon-rumble-arena-2-v1.2.2",
                SizeLabel = "30.4 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/digimon-rumble-arena-2-v1.2.2/Digimon.Rumble.Arena.2.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/digimon-rumble-arena-2-v1.2.2",
                AccentA = Color.FromArgb(0, 212, 255),
                AccentB = Color.FromArgb(255, 115, 20)
            },
            new CatalogGame
            {
                Title = "Cars: Race-O-Rama",
                Serial = "SLUS-21883",
                Tag = "COR",
                BonusLabel = "6 codes",
                ReleaseTag = "cars-race-o-rama-v1.2.2",
                SizeLabel = "29.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/cars-race-o-rama-v1.2.2/Cars.Race.O.Rama.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/cars-race-o-rama-v1.2.2",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "The Incredibles",
                Serial = "SLUS-20905",
                Tag = "INC",
                BonusLabel = "32 codes",
                ReleaseTag = "the-incredibles-v1.2.2",
                SizeLabel = "33.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-incredibles-v1.2.2/The.Incredibles.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-incredibles-v1.2.2",
                AccentA = Color.FromArgb(185, 28, 28),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Ben 10: Ultimate Alien",
                Serial = "SLUS-21938",
                Tag = "B10",
                BonusLabel = "5 codes",
                ReleaseTag = "ben-10-cosmic-destruction-v1.2.2",
                SizeLabel = "34.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ben-10-cosmic-destruction-v1.2.2/Ben.10.Ultimate.Alien.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ben-10-cosmic-destruction-v1.2.2",
                AccentA = Color.FromArgb(16, 185, 129),
                AccentB = Color.FromArgb(132, 204, 22)
            },
            new CatalogGame
            {
                Title = "Conflict: Global Storm",
                Serial = "SLES-52573",
                Tag = "CGS",
                BonusLabel = "cheat menu",
                ReleaseTag = "conflict-global-storm-v1.2.2",
                SizeLabel = "75.4 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/conflict-global-storm-v1.2.2/Conflict.Global.Storm.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/conflict-global-storm-v1.2.2",
                AccentA = Color.FromArgb(245, 158, 11),
                AccentB = Color.FromArgb(100, 116, 139)
            },
            new CatalogGame
            {
                Title = "Ratatouille",
                Serial = "SLUS-21541",
                Tag = "RAT",
                BonusLabel = "19 codes",
                ReleaseTag = "ratatouille-v1.2.2",
                SizeLabel = "33.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ratatouille-v1.2.2/Ratatouille.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ratatouille-v1.2.2",
                AccentA = Color.FromArgb(217, 119, 6),
                AccentB = Color.FromArgb(56, 189, 248)
            },
            new CatalogGame
            {
                Title = "Toy Story 3",
                Serial = "SLUS-21931",
                Tag = "TS3",
                BonusLabel = "4 codes",
                ReleaseTag = "toy-story-3-v1.2.2",
                SizeLabel = "34.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/toy-story-3-v1.2.2/Toy.Story.3.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/toy-story-3-v1.2.2",
                AccentA = Color.FromArgb(14, 165, 233),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Up",
                Serial = "SLUS-21864",
                Tag = "UP",
                BonusLabel = "4 codes",
                ReleaseTag = "up-v1.2.2",
                SizeLabel = "35.6 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/up-v1.2.2/Up.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/up-v1.2.2",
                AccentA = Color.FromArgb(56, 189, 248),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "WALL-E",
                Serial = "SLUS-21736",
                Tag = "WLE",
                BonusLabel = "12 codes",
                ReleaseTag = "wall-e-v1.2.2",
                SizeLabel = "32.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/wall-e-v1.2.2/WALL-E.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/wall-e-v1.2.2",
                AccentA = Color.FromArgb(234, 179, 8),
                AccentB = Color.FromArgb(220, 38, 38)
            },
            new CatalogGame
            {
                Title = "Madagascar: Escape 2 Africa",
                Serial = "SLUS-21840",
                Tag = "MD2",
                BonusLabel = "9 codes",
                ReleaseTag = "madagascar-2-v1.2.2",
                SizeLabel = "33.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-2-v1.2.2/Madagascar.2.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-2-v1.2.2",
                AccentA = Color.FromArgb(249, 115, 22),
                AccentB = Color.FromArgb(34, 197, 94)
            },
            new CatalogGame
            {
                Title = "Madagascar",
                Serial = "SLUS-21015",
                Tag = "MD1",
                BonusLabel = "3 codes",
                ReleaseTag = "madagascar-v1.2.2",
                SizeLabel = "31.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-v1.2.2/Madagascar.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-v1.2.2",
                AccentA = Color.FromArgb(245, 158, 11),
                AccentB = Color.FromArgb(14, 165, 233)
            },
            new CatalogGame
            {
                Title = "Family Guy",
                Serial = "SLUS-21560",
                Tag = "FGY",
                ReleaseTag = "family-guy-v1.2.2",
                SizeLabel = "24.9 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/family-guy-v1.2.2/Family.Guy.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/family-guy-v1.2.2",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(56, 189, 248)
            },
            new CatalogGame
            {
                Title = "Jackass: The Game",
                Serial = "SLUS-21627",
                Tag = "JKS",
                BonusLabel = "2 codes",
                ReleaseTag = "jackass-v1.2.2",
                SizeLabel = "32.6 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jackass-v1.2.2/Jackass.The.Game.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jackass-v1.2.2",
                AccentA = Color.FromArgb(250, 204, 21),
                AccentB = Color.FromArgb(239, 68, 68)
            },
            new CatalogGame
            {
                Title = "Looney Tunes: Back in Action",
                Serial = "SLUS-20853",
                Tag = "LTB",
                BonusLabel = "8 codes",
                ReleaseTag = "looney-tunes-v1.2.2",
                SizeLabel = "27.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/looney-tunes-v1.2.2/Looney.Tunes.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/looney-tunes-v1.2.2",
                AccentA = Color.FromArgb(239, 68, 68),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Mortal Kombat: Shaolin Monks",
                Serial = "SLUS-21087",
                Tag = "MKM",
                BonusLabel = "3 codes",
                ReleaseTag = "shaolin-monks-v1.2.2",
                SizeLabel = "30.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/shaolin-monks-v1.2.2/Shaolin.Monks.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/shaolin-monks-v1.2.2",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "Jimmy Neutron: Boy Genius",
                Serial = "SLUS-20537",
                Tag = "JNB",
                BonusLabel = "1 pass",
                ReleaseTag = "jimmy-neutron-boy-genius-v1.2.2",
                SizeLabel = "25.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jimmy-neutron-boy-genius-v1.2.2/Jimmy.Neutron.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jimmy-neutron-boy-genius-v1.2.2",
                AccentA = Color.FromArgb(56, 189, 248),
                AccentB = Color.FromArgb(249, 115, 22)
            },
            new CatalogGame
            {
                Title = "SpongeBob SquarePants: The Movie",
                Serial = "SLUS-20904",
                Tag = "SBM",
                BonusLabel = "9 codes",
                ReleaseTag = "spongebob-the-movie-v1.2.2",
                SizeLabel = "32.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/spongebob-the-movie-v1.2.2/SpongeBob.SquarePants.-.The.Movie.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/spongebob-the-movie-v1.2.2",
                AccentA = Color.FromArgb(20, 184, 166),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Scooby-Doo! and the Spooky Swamp",
                Serial = "SLUS-21928",
                Tag = "SDS",
                BonusLabel = "7 codes",
                ReleaseTag = "scooby-doo-spooky-swamp-v1.2.2",
                SizeLabel = "25.7 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/scooby-doo-spooky-swamp-v1.2.2/Scooby-Doo.Spooky.Swamp.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/scooby-doo-spooky-swamp-v1.2.2",
                AccentA = Color.FromArgb(16, 185, 129),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "Crash Bandicoot: The Wrath of Cortex",
                Serial = "SLUS-20238",
                Tag = "CBW",
                ReleaseTag = "crash-wrath-of-cortex-v1.2.2",
                SizeLabel = "27.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/crash-wrath-of-cortex-v1.2.2/Crash.Bandicoot.-.The.Wrath.of.Cortex.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/crash-wrath-of-cortex-v1.2.2",
                AccentA = Color.FromArgb(249, 115, 22),
                AccentB = Color.FromArgb(6, 182, 212)
            },
            new CatalogGame
            {
                Title = "The Warriors",
                Serial = "SLUS-21215",
                Tag = "TWR",
                ReleaseTag = "the-warriors-v1.2.2",
                SizeLabel = "53.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-warriors-v1.2.2/The.Warriors.v1.2.2.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-warriors-v1.2.2",
                AccentA = Color.FromArgb(225, 29, 72),
                AccentB = Color.FromArgb(245, 158, 11)
            }
        };

        private static string NormalizeKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char ch in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        private static string ExtractVersionLabel(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "";
            int vIdx = tag.LastIndexOf("-v", StringComparison.OrdinalIgnoreCase);
            if (vIdx >= 0 && vIdx + 2 < tag.Length && char.IsDigit(tag[vIdx + 2]))
                return tag.Substring(vIdx + 1);
            return "";
        }

        private static string StripVersionKey(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string lower = s.Trim().ToLowerInvariant();
            int vIdx = lower.LastIndexOf("-v");
            if (vIdx > 0 && vIdx + 2 < lower.Length && char.IsDigit(lower[vIdx + 2]))
                lower = lower.Substring(0, vIdx);
            return NormalizeKey(lower);
        }

        private static List<RemoteRelease> ParseReleasesJson(string json)
        {
            var latestByBase = new Dictionary<string, RemoteRelease>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(json)) return new List<RemoteRelease>();
            try
            {
                var js = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
                var arr = js.DeserializeObject(json) as object[];
                if (arr == null) return new List<RemoteRelease>();
                foreach (var item in arr)
                {
                    var d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    string tag = d.ContainsKey("tag_name") ? Convert.ToString(d["tag_name"]) : "";
                    string name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : tag;
                    string html = d.ContainsKey("html_url") ? Convert.ToString(d["html_url"]) : "";
                    string dl = "", updated = "";
                    long sz = 0;
                    if (d.ContainsKey("assets"))
                    {
                        var assets = d["assets"] as object[];
                        if (assets != null)
                        {
                            foreach (var aObj in assets)
                            {
                                var ad = aObj as Dictionary<string, object>;
                                if (ad == null) continue;
                                string aname = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                                if (aname.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                {
                                    dl = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                                    updated = ad.ContainsKey("updated_at") ? Convert.ToString(ad["updated_at"]) : "";
                                    if (ad.ContainsKey("size")) sz = Convert.ToInt64(ad["size"]);
                                    break;
                                }
                            }
                        }
                    }
                    if (string.IsNullOrEmpty(tag) || string.IsNullOrEmpty(dl)) continue;
                    string baseKey = StripVersionKey(tag);
                    if (string.IsNullOrEmpty(baseKey)) continue;
                    var rr = new RemoteRelease { Tag = tag, Name = name, HtmlUrl = html, DownloadUrl = dl, UpdatedAt = updated, Size = sz };
                    RemoteRelease prev;
                    if (!latestByBase.TryGetValue(baseKey, out prev))
                    {
                        latestByBase[baseKey] = rr;
                    }
                    else
                    {
                        DateTime dtNew, dtOld;
                        bool okNew = DateTime.TryParse(rr.UpdatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out dtNew);
                        bool okOld = DateTime.TryParse(prev.UpdatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out dtOld);
                        if ((okNew && okOld && dtNew > dtOld) || (okNew && !okOld))
                            latestByBase[baseKey] = rr;
                    }
                }
            }
            catch { }
            return new List<RemoteRelease>(latestByBase.Values);
        }

        private void LoadCachedReleases()
        {
            try
            {
                if (File.Exists(_cachePath))
                    _remoteReleases = ParseReleasesJson(File.ReadAllText(_cachePath, Encoding.UTF8));
            }
            catch { }
        }

        private void CheckGitHubUpdatesAsync(bool force)
        {
            try
            {
                if (!force && File.Exists(_cachePath) &&
                    (DateTime.UtcNow - File.GetLastWriteTimeUtc(_cachePath)).TotalMinutes < 30)
                {
                    ApplyHubUpdateBadge();
                    return;
                }
            }
            catch { }

            Task.Run(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                    using (var wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "PS2NativeHub-RickyDzm/1.0");
                        string json = wc.DownloadString(ReleasesApiUrl);
                        var parsed = ParseReleasesJson(json);
                        if (parsed.Count > 0)
                        {
                            try { File.WriteAllText(_cachePath, json, new UTF8Encoding(false)); } catch { }
                            if (!IsDisposed)
                            {
                                BeginInvoke((Action)(() =>
                                {
                                    if (IsDisposed) return;
                                    _remoteReleases = parsed;
                                    ApplyHubUpdateBadge();
                                    ScanGames();
                                    RenderGrid();
                                }));
                            }
                        }
                    }
                }
                catch { }
            });
        }

        private void ApplyHubUpdateBadge()
        {
            _hubUpdateUrl = null;
            _hubUpdateRelease = null;
            LocalVersionInfo selfVer = null;
            try
            {
                if (File.Exists(_selfVerPath))
                    selfVer = new JavaScriptSerializer().Deserialize<LocalVersionInfo>(File.ReadAllText(_selfVerPath, Encoding.UTF8));
            }
            catch { }
            DateTime localUtc = DateTime.MinValue;
            try { localUtc = File.GetLastWriteTimeUtc(Application.ExecutablePath); } catch { }
            foreach (var r in _remoteReleases)
            {
                if (!r.Tag.StartsWith("ps2-native-hub", StringComparison.OrdinalIgnoreCase)) continue;
                bool isNewer = false;
                if (selfVer != null && !string.IsNullOrEmpty(selfVer.tag))
                {
                    bool tagDiff = !string.Equals(r.Tag, selfVer.tag, StringComparison.OrdinalIgnoreCase);
                    bool sizeDiff = (r.Size > 0 && selfVer.size > 0 && r.Size != selfVer.size);
                    bool timeDiff = (!string.IsNullOrEmpty(selfVer.updatedAt) && !string.IsNullOrEmpty(r.UpdatedAt) &&
                                     !string.Equals(r.UpdatedAt, selfVer.updatedAt, StringComparison.OrdinalIgnoreCase));
                    isNewer = tagDiff || sizeDiff || timeDiff;
                }
                else
                {
                    DateTime remoteUtc;
                    if (DateTime.TryParse(r.UpdatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out remoteUtc) &&
                        localUtc != DateTime.MinValue)
                    {
                        if (remoteUtc > localUtc.AddMinutes(10))
                            isNewer = true;
                        else
                        {
                            try
                            {
                                var js = new JavaScriptSerializer();
                                File.WriteAllText(_selfVerPath, js.Serialize(new LocalVersionInfo { tag = r.Tag, updatedAt = r.UpdatedAt, size = r.Size }), new UTF8Encoding(false));
                            }
                            catch { }
                        }
                    }
                }
                if (isNewer)
                {
                    _hubUpdateUrl = r.HtmlUrl;
                    _hubUpdateRelease = r;
                }
                break;
            }
            if (_hubUpdateBtn != null) _hubUpdateBtn.Visible = !string.IsNullOrEmpty(_hubUpdateUrl);
        }

        private void StartHubSelfUpdate()
        {
            if (_hubUpdating || _hubUpdateRelease == null || string.IsNullOrEmpty(_hubUpdateRelease.DownloadUrl)) return;
            _hubUpdating = true;
            _hubUpdateBtn.Enabled = false;
            _hubUpdateBtn.Text = "Updating...";

            string tempZip = Path.Combine(Path.GetTempPath(), "ps2hub_self_update.zip");
            string tempDir = Path.Combine(Path.GetTempPath(), "ps2hub_self_update_dir");
            string exePath = Application.ExecutablePath;
            string exeDir = Path.GetDirectoryName(exePath) ?? _rootDir;
            RemoteRelease targetRel = _hubUpdateRelease;
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls; } catch { }

            var wc = new WebClient();
            wc.Headers.Add("User-Agent", "PS2NativeHub-RickyDzm/1.0");
            wc.DownloadProgressChanged += (s, ev) =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    if (IsDisposed) return;
                    _hubUpdateBtn.Text = "Hub " + ev.ProgressPercentage + "%";
                }));
            };
            wc.DownloadFileCompleted += (s, ev) =>
            {
                wc.Dispose();
                if (ev.Error != null || ev.Cancelled)
                {
                    try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                    if (!IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _hubUpdating = false;
                            _hubUpdateBtn.Enabled = true;
                            _hubUpdateBtn.Text = "Hub Update";
                            if (ev.Error != null)
                                MessageBox.Show("Update Hub gagal: " + ev.Error.Message + "\n\nMembuka halaman release di browser.",
                                    "PS2 Native PC Hub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            if (!string.IsNullOrEmpty(_hubUpdateUrl))
                                try { Process.Start(new ProcessStartInfo { FileName = _hubUpdateUrl, UseShellExecute = true }); } catch { }
                        }));
                    }
                    return;
                }

                Task.Run(() =>
                {
                    try
                    {
                        if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                        Directory.CreateDirectory(tempDir);
                        ZipFile.ExtractToDirectory(tempZip, tempDir);
                        string newExe = Path.Combine(tempDir, "PS2 Native Hub.exe");
                        if (!File.Exists(newExe))
                        {
                            var found = Directory.GetFiles(tempDir, "PS2 Native Hub.exe", SearchOption.AllDirectories);
                            if (found.Length > 0) newExe = found[0];
                        }
                        if (!File.Exists(newExe) || new FileInfo(newExe).Length < 50000)
                            throw new Exception("File PS2 Native Hub.exe tidak ditemukan di dalam ZIP.");

                        try { File.SetLastWriteTimeUtc(newExe, DateTime.UtcNow); } catch { }
                        try
                        {
                            var js = new JavaScriptSerializer();
                            File.WriteAllText(_selfVerPath, js.Serialize(new LocalVersionInfo
                            {
                                tag = targetRel.Tag ?? "",
                                updatedAt = targetRel.UpdatedAt ?? "",
                                size = targetRel.Size
                            }), new UTF8Encoding(false));
                        }
                        catch { }

                        string newLogo = Path.Combine(Path.GetDirectoryName(newExe) ?? tempDir, "creator_logo.png");
                        string dstLogo = Path.Combine(exeDir, "creator_logo.png");

                        BeginInvoke((Action)(() =>
                        {
                            try
                            {
                                var psi = new ProcessStartInfo
                                {
                                    FileName = "powershell.exe",
                                    Arguments = "-NoProfile -WindowStyle Hidden -Command \"" +
                                        "Start-Sleep -Milliseconds 900; " +
                                        "for ($i = 0; $i -lt 15; $i++) { " +
                                        "  try { Copy-Item -Force -LiteralPath $env:HUB_SRC -Destination $env:HUB_DST -ErrorAction Stop; break } " +
                                        "  catch { Start-Sleep -Milliseconds 600 } " +
                                        "} " +
                                        "if ($env:HUB_LOGO_SRC -and (Test-Path -LiteralPath $env:HUB_LOGO_SRC)) { " +
                                        "  Copy-Item -Force -LiteralPath $env:HUB_LOGO_SRC -Destination $env:HUB_LOGO_DST -ErrorAction SilentlyContinue " +
                                        "} " +
                                        "Start-Process -FilePath $env:HUB_DST; " +
                                        "Remove-Item -Force -LiteralPath $env:HUB_ZIP -ErrorAction SilentlyContinue; " +
                                        "Remove-Item -Recurse -Force -LiteralPath $env:HUB_DIR -ErrorAction SilentlyContinue\"",
                                    CreateNoWindow = true,
                                    UseShellExecute = false
                                };
                                psi.EnvironmentVariables["HUB_SRC"] = newExe;
                                psi.EnvironmentVariables["HUB_DST"] = exePath;
                                psi.EnvironmentVariables["HUB_LOGO_SRC"] = File.Exists(newLogo) ? newLogo : "";
                                psi.EnvironmentVariables["HUB_LOGO_DST"] = dstLogo;
                                psi.EnvironmentVariables["HUB_ZIP"] = tempZip;
                                psi.EnvironmentVariables["HUB_DIR"] = tempDir;
                                Process.Start(psi);
                                Application.Exit();
                            }
                            catch (Exception ex)
                            {
                                _hubUpdating = false;
                                _hubUpdateBtn.Enabled = true;
                                _hubUpdateBtn.Text = "Hub Update";
                                MessageBox.Show("Gagal menjalankan updater: " + ex.Message, "PS2 Native PC Hub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                        }));
                    }
                    catch (Exception ex)
                    {
                        try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                        if (!IsDisposed)
                        {
                            BeginInvoke((Action)(() =>
                            {
                                _hubUpdating = false;
                                _hubUpdateBtn.Enabled = true;
                                _hubUpdateBtn.Text = "Hub Update";
                                MessageBox.Show("Update Hub gagal: " + ex.Message, "PS2 Native PC Hub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }));
                        }
                    }
                });
            };
            wc.DownloadFileAsync(new Uri(_hubUpdateRelease.DownloadUrl), tempZip);
        }

        private RemoteRelease FindRemoteFor(string serial, string title, string releaseTag)
        {
            string baseFromTag = StripVersionKey(releaseTag);
            string baseFromTitle = NormalizeKey(title);
            // Pass 1: exact release tag match (prevents "madagascar" colliding with "madagascar-2")
            if (!string.IsNullOrEmpty(baseFromTag))
            {
                foreach (var r in _remoteReleases)
                {
                    if (r.Tag.StartsWith("ps2-native-hub", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(StripVersionKey(r.Tag), baseFromTag, StringComparison.OrdinalIgnoreCase))
                        return r;
                }
            }
            // Pass 2: exact normalized title match fallback
            if (!string.IsNullOrEmpty(baseFromTitle))
            {
                foreach (var r in _remoteReleases)
                {
                    if (r.Tag.StartsWith("ps2-native-hub", StringComparison.OrdinalIgnoreCase)) continue;
                    if (string.Equals(StripVersionKey(r.Tag), baseFromTitle, StringComparison.OrdinalIgnoreCase))
                        return r;
                }
            }
            return null;
        }

        private static void DisposeEntryImages(GameEntry g)
        {
            if (g == null) return;
            if (g.IconImg != null) { try { g.IconImg.Dispose(); } catch { } g.IconImg = null; }
            if (g.BannerImg != null) { try { g.BannerImg.Dispose(); } catch { } g.BannerImg = null; }
        }

        private void ClearAllGameEntries()
        {
            foreach (var g in _allGames) DisposeEntryImages(g);
            _allGames.Clear();
        }

        private void ScanGames()
        {
            ClearAllGameEntries();
            var installedBySerial = new Dictionary<string, GameEntry>(StringComparer.OrdinalIgnoreCase);
            var matchedBaseKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var js = new JavaScriptSerializer();

            if (Directory.Exists(_gamesDir))
            {
                foreach (var dir in Directory.GetDirectories(_gamesDir))
                {
                    string mj = Path.Combine(dir, "game.json");
                    if (!File.Exists(mj)) continue;
                    HubGameManifest m = null;
                    try { m = js.Deserialize<HubGameManifest>(File.ReadAllText(mj, Encoding.UTF8)); } catch { }
                    if (m == null) continue;

                    LocalVersionInfo lv = null;
                    string vf = Path.Combine(dir, ".hub_version.json");
                    if (File.Exists(vf)) { try { lv = js.Deserialize<LocalVersionInfo>(File.ReadAllText(vf, Encoding.UTF8)); } catch { } }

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
                    string titleText = string.IsNullOrWhiteSpace(m.title) ? Path.GetFileName(dir) : m.title;
                    string knownTag = lv != null ? lv.tag : "";
                    string bonusLbl = null;
                    foreach (var c in OfficialCatalog)
                    {
                        if (string.Equals(c.Serial, ser, StringComparison.OrdinalIgnoreCase))
                        {
                            a = c.AccentA;
                            b = c.AccentB;
                            bonusLbl = c.BonusLabel;
                            if (string.IsNullOrEmpty(knownTag)) knownTag = c.ReleaseTag;
                            break;
                        }
                    }
                    RemoteRelease rem = FindRemoteFor(ser, titleText, knownTag);
                    if (rem != null) matchedBaseKeys.Add(StripVersionKey(rem.Tag));

                    bool hasUpdate = false;
                    if (rem != null && lv != null && !string.IsNullOrEmpty(lv.updatedAt))
                        hasUpdate = !string.Equals(rem.UpdatedAt, lv.updatedAt, StringComparison.OrdinalIgnoreCase) || (rem.Size > 0 && lv.size > 0 && rem.Size != lv.size);

                    Image banner = null;
                    foreach (var bn in new[] { "banner.jpg", "banner.png" })
                    {
                        string bp = Path.Combine(gd, bn);
                        if (File.Exists(bp)) { try { using (var tmp = Image.FromFile(bp)) banner = new Bitmap(tmp); } catch { } break; }
                    }

                    var ge = new GameEntry
                    {
                        FolderPath = dir,
                        LauncherExe = exes.Length > 0 ? exes[0] : "",
                        Title = titleText,
                        Serial = m.serial ?? "",
                        CheatCount = cheats,
                        BonusLabel = bonusLbl,
                        StateCount = states,
                        HasMemcard = File.Exists(Path.Combine(dir, m.memcard ?? "saves\\memcard.ps2")),
                        IsInstalled = true,
                        HasUpdate = hasUpdate,
                        ReleaseTag = rem != null ? rem.Tag : knownTag,
                        VersionLabel = ExtractVersionLabel(lv != null && !string.IsNullOrEmpty(lv.tag) ? lv.tag : (rem != null ? rem.Tag : knownTag)),
                        DownloadUrl = rem != null ? rem.DownloadUrl : "",
                        ReleaseUrl = rem != null ? rem.HtmlUrl : "",
                        RemoteUpdatedAt = rem != null ? rem.UpdatedAt : "",
                        RemoteSize = rem != null ? rem.Size : 0,
                        IconImg = LoadBestIcon(Path.Combine(gd, "icon.ico")),
                        BannerImg = banner,
                        AccentA = a,
                        AccentB = b
                    };

                    string dedupeKey = !string.IsNullOrEmpty(ser) ? ser : NormalizeKey(titleText);
                    GameEntry existing;
                    if (!installedBySerial.TryGetValue(dedupeKey, out existing))
                    {
                        installedBySerial[dedupeKey] = ge;
                    }
                    else
                    {
                        bool newHasVer = File.Exists(vf);
                        bool oldHasVer = File.Exists(Path.Combine(existing.FolderPath, ".hub_version.json"));
                        if ((newHasVer && !oldHasVer) ||
                            (newHasVer == oldHasVer && Directory.GetLastWriteTimeUtc(dir) > Directory.GetLastWriteTimeUtc(existing.FolderPath)))
                        {
                            DisposeEntryImages(existing);
                            installedBySerial[dedupeKey] = ge;
                        }
                        else
                        {
                            DisposeEntryImages(ge);
                        }
                    }
                }
            }

            foreach (var ge in installedBySerial.Values)
                _allGames.Add(ge);

            foreach (var c in OfficialCatalog)
            {
                if (installedBySerial.ContainsKey(c.Serial)) continue;
                RemoteRelease rem = FindRemoteFor(c.Serial, c.Title, c.ReleaseTag);
                if (rem != null) matchedBaseKeys.Add(StripVersionKey(rem.Tag));
                string szLabel = rem != null && rem.Size > 0 ? string.Format("{0:0.0} MB", rem.Size / 1048576.0) : c.SizeLabel;
                _allGames.Add(new GameEntry
                {
                    Title = c.Title,
                    Serial = c.Serial,
                    Tag = c.Tag,
                    ReleaseTag = rem != null ? rem.Tag : c.ReleaseTag,
                    VersionLabel = ExtractVersionLabel(rem != null ? rem.Tag : c.ReleaseTag),
                    SizeLabel = szLabel,
                    DownloadUrl = rem != null ? rem.DownloadUrl : c.DownloadUrl,
                    ReleaseUrl = rem != null ? rem.HtmlUrl : c.ReleaseUrl,
                    RemoteUpdatedAt = rem != null ? rem.UpdatedAt : "",
                    RemoteSize = rem != null ? rem.Size : 0,
                    IsInstalled = false,
                    AccentA = c.AccentA,
                    AccentB = c.AccentB
                });
            }

            // Dynamic future releases discovered from GitHub API
            foreach (var r in _remoteReleases)
            {
                if (r.Tag.StartsWith("ps2-native-hub", StringComparison.OrdinalIgnoreCase)) continue;
                if (matchedBaseKeys.Contains(StripVersionKey(r.Tag))) continue;
                string cleanTitle = r.Name;
                int dash = cleanTitle.IndexOf(" - Native", StringComparison.OrdinalIgnoreCase);
                if (dash > 0) cleanTitle = cleanTitle.Substring(0, dash).Trim();
                string tagLetters = cleanTitle.Length >= 3 ? cleanTitle.Substring(0, 3).ToUpperInvariant() : "PS2";
                _allGames.Add(new GameEntry
                {
                    Title = cleanTitle,
                    Serial = "PS2",
                    Tag = tagLetters,
                    ReleaseTag = r.Tag,
                    VersionLabel = ExtractVersionLabel(r.Tag),
                    SizeLabel = r.Size > 0 ? string.Format("{0:0.0} MB", r.Size / 1048576.0) : "Release ZIP",
                    DownloadUrl = r.DownloadUrl,
                    ReleaseUrl = r.HtmlUrl,
                    RemoteUpdatedAt = r.UpdatedAt,
                    RemoteSize = r.Size,
                    IsInstalled = false,
                    AccentA = Color.FromArgb(99, 102, 241),
                    AccentB = Color.FromArgb(14, 165, 233)
                });
            }

            _allGames.Sort((x, y) =>
            {
                if (x.IsInstalled != y.IsInstalled) return x.IsInstalled ? -1 : 1;
                return string.Compare(x.Title, y.Title, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void RenderGrid()
        {
            _grid.SuspendLayout();
            while (_grid.Controls.Count > 0)
            {
                var old = _grid.Controls[_grid.Controls.Count - 1];
                _grid.Controls.RemoveAt(_grid.Controls.Count - 1);
                old.Dispose();
            }
            string q = (_searchBox.Text ?? "").Trim().ToLowerInvariant();
            int installed = 0, available = 0, updates = 0;
            foreach (var g in _allGames)
            {
                if (g.IsInstalled)
                {
                    installed++;
                    if (g.HasUpdate) updates++;
                }
                else available++;

                if (_activeFilter == "installed" && !g.IsInstalled) continue;
                if (_activeFilter == "updates" && !(g.IsInstalled && g.HasUpdate)) continue;
                if (!string.IsNullOrEmpty(q) && !g.Title.ToLowerInvariant().Contains(q) && !g.Serial.ToLowerInvariant().Contains(q))
                    continue;
                _grid.Controls.Add(new GameCard(g, _gamesDir, () => { ScanGames(); RenderGrid(); }));
            }
            if (_fltAll != null) _fltAll.Text = "All (" + _allGames.Count + ")";
            if (_fltInstalled != null) _fltInstalled.Text = "Installed (" + installed + ")";
            if (_fltUpdates != null) _fltUpdates.Text = "Updates (" + updates + ")";
            string summary = "Ricky_Dzm  •  " + AppVersion + "  •  " + installed + (installed == 1 ? " game" : " games");
            if (available > 0) summary += "  •  " + available + " available";
            if (updates > 0) summary += "  •  " + updates + (updates == 1 ? " update!" : " updates!");
            if (!string.IsNullOrEmpty(_hubUpdateUrl)) summary += "  •  Hub update!";
            _countLbl.Text = summary;
            _grid.ResumeLayout();
            LayoutCards();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearAllGameEntries();
                if (_creatorLogo != null) { try { _creatorLogo.Dispose(); } catch { } _creatorLogo = null; }
            }
            base.Dispose(disposing);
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
