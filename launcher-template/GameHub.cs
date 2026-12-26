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
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Ps2NativeHub
{
    internal sealed class HubGameManifest
    {
        public string title { get; set; }
        public string serial { get; set; }
        public string runner { get; set; }
        public string gameDir { get; set; }
        public string memcard { get; set; }
        public string quickDir { get; set; }
        public string defaultIso { get; set; }
        public bool defaultWidescreen { get; set; }
        public bool defaultFullscreen { get; set; }
        public int defaultScale { get; set; }
        public int defaultSharp2d { get; set; }
        public int defaultEeSpeed { get; set; }
        public string defaultBackend { get; set; }
        public string defaultPace { get; set; }
        public string defaultLook { get; set; }
    }

    internal sealed class HubLauncherSettings
    {
        public string isoPath { get; set; }
        public bool widescreen { get; set; }
        public bool fullscreen { get; set; }
        public string videoMode { get; set; }
        public string gpuBackend { get; set; }
        public int scale { get; set; }
        public int sharp2d { get; set; }
        public string look { get; set; }
        public bool mipmap { get; set; }
        public bool deinterlace { get; set; }
        public bool hwRenderer { get; set; }
        public int eeSpeed { get; set; }
        public string pace { get; set; }
        public bool usePatches { get; set; }
        public bool multitap { get; set; }
        public string language { get; set; }
    }

    internal sealed class GamePlayStat
    {
        public bool favorite { get; set; }
        public long playSeconds { get; set; }
        public string lastPlayedUtc { get; set; }
    }

    internal sealed class HubUserState
    {
        public string language { get; set; }
        public string sortBy { get; set; }
        public string lastIsoDir { get; set; }
        public Dictionary<string, GamePlayStat> stats { get; set; }
    }

    internal static class Ps2DiscInspector
    {
        public static string NormalizeSerial(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder();
            foreach (char ch in s.ToUpperInvariant())
                if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            return sb.ToString();
        }

        private static string ResolveCueBin(string cuePath)
        {
            try
            {
                string dir = Path.GetDirectoryName(cuePath) ?? "";
                foreach (string line in File.ReadAllLines(cuePath))
                {
                    var m = Regex.Match(line, "FILE\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase);
                    if (m.Success)
                    {
                        string p = Path.Combine(dir, m.Groups[1].Value);
                        if (File.Exists(p)) return p;
                    }
                }
                string sib = Path.ChangeExtension(cuePath, ".bin");
                if (File.Exists(sib)) return sib;
            }
            catch { }
            return cuePath;
        }

        private static byte[] ReadLogicalBytes(FileStream fs, int sectorSize, int dataOffset, int startLba, int byteCount)
        {
            if (startLba < 0 || byteCount <= 0) return new byte[0];
            int clamped = Math.Min(65536, byteCount);
            byte[] result = new byte[clamped];
            int written = 0;
            int lba = startLba;
            byte[] secBuf = new byte[2048];
            while (written < clamped)
            {
                long pos = (long)lba * sectorSize + dataOffset;
                if (pos + 2048 > fs.Length) break;
                fs.Position = pos;
                int got = fs.Read(secBuf, 0, 2048);
                if (got <= 0) break;
                int copy = Math.Min(got, clamped - written);
                Buffer.BlockCopy(secBuf, 0, result, written, copy);
                written += copy;
                if (got < 2048) break;
                lba++;
            }
            if (written < clamped)
            {
                byte[] trimmed = new byte[written];
                Buffer.BlockCopy(result, 0, trimmed, 0, written);
                return trimmed;
            }
            return result;
        }

        public static string TryReadSerial(string discPath)
        {
            if (string.IsNullOrEmpty(discPath) || !File.Exists(discPath)) return null;
            string ext = (Path.GetExtension(discPath) ?? "").ToLowerInvariant();
            if (ext == ".chd" || ext == ".cso" || ext == ".zso") return null;
            if (ext == ".cue") discPath = ResolveCueBin(discPath);
            if (!File.Exists(discPath)) return null;

            try
            {
                using (var fs = new FileStream(discPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Length < 17 * 2048) return null;
                    int[] layouts = new[] { 2048, 0, 2352, 16, 2352, 24 };
                    int sectorSize = 0, dataOffset = 0;
                    byte[] pvd = null;
                    for (int i = 0; i < layouts.Length; i += 2)
                    {
                        byte[] cand = ReadLogicalBytes(fs, layouts[i], layouts[i + 1], 16, 2048);
                        if (cand.Length >= 2048 && cand[0] == 1 &&
                            cand[1] == (byte)'C' && cand[2] == (byte)'D' && cand[3] == (byte)'0' && cand[4] == (byte)'0' && cand[5] == (byte)'1')
                        {
                            sectorSize = layouts[i];
                            dataOffset = layouts[i + 1];
                            pvd = cand;
                            break;
                        }
                    }
                    if (pvd == null) return null;

                    int rootLba = BitConverter.ToInt32(pvd, 158);
                    int rootLen = BitConverter.ToInt32(pvd, 166);
                    if (rootLba <= 0 || rootLen <= 0) return null;
                    byte[] rootDir = ReadLogicalBytes(fs, sectorSize, dataOffset, rootLba, Math.Min(65536, Math.Max(2048, rootLen)));

                    string fallbackEntrySerial = null;
                    int pos = 0;
                    while (pos + 33 <= rootDir.Length)
                    {
                        int recLen = rootDir[pos];
                        if (recLen == 0)
                        {
                            int nextSec = ((pos / 2048) + 1) * 2048;
                            if (nextSec <= pos) break;
                            pos = nextSec;
                            continue;
                        }
                        if (pos + recLen > rootDir.Length) break;
                        int nameLen = rootDir[pos + 32];
                        if (nameLen > 0 && pos + 33 + nameLen <= rootDir.Length)
                        {
                            string name = Encoding.ASCII.GetString(rootDir, pos + 33, nameLen);
                            if (name.Equals("SYSTEM.CNF;1", StringComparison.OrdinalIgnoreCase) ||
                                name.Equals("SYSTEM.CNF", StringComparison.OrdinalIgnoreCase))
                            {
                                int cnfLba = BitConverter.ToInt32(rootDir, pos + 2);
                                int cnfLen = Math.Min(4096, Math.Max(0, BitConverter.ToInt32(rootDir, pos + 10)));
                                if (cnfLba > 0 && cnfLen > 0)
                                {
                                    byte[] cnfBytes = ReadLogicalBytes(fs, sectorSize, dataOffset, cnfLba, cnfLen);
                                    string cnfText = Encoding.ASCII.GetString(cnfBytes);
                                    var m = Regex.Match(cnfText, @"([A-Za-z]{4})[_-](\d{3})\.?(\d{2})");
                                    if (m.Success)
                                        return (m.Groups[1].Value + "-" + m.Groups[2].Value + m.Groups[3].Value).ToUpperInvariant();
                                }
                            }
                            else if (fallbackEntrySerial == null)
                            {
                                var em = Regex.Match(name, @"^([A-Za-z]{4})[_-](\d{3})\.(\d{2})(;1)?$");
                                if (em.Success)
                                    fallbackEntrySerial = (em.Groups[1].Value + "-" + em.Groups[2].Value + em.Groups[3].Value).ToUpperInvariant();
                            }
                        }
                        pos += recLen;
                    }
                    return fallbackEntrySerial;
                }
            }
            catch { return null; }
        }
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
        public bool HasValidIso;
        public string ConfiguredIsoPath;
        public bool IsFavorite;
        public long PlaySeconds;
        public DateTime LastPlayedUtc;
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
        private readonly HubForm _owner;
        private readonly string _gamesDir;
        private readonly Action _onInstalled;
        private readonly HubButton _primaryBtn;
        private readonly HubButton _cfgBtn;
        private readonly HubButton _secBtn;
        private bool _hover;
        private bool _starHover;
        private bool _busy;
        private bool _runningGame;
        private string _statusOverride;
        private static readonly Rectangle StarRect = new Rectangle(14, 13, 30, 24);

        public GameCard(HubForm owner, GameEntry entry, string gamesDir, Action onInstalled)
        {
            _owner = owner;
            Entry = entry;
            _gamesDir = gamesDir;
            _onInstalled = onInstalled;
            Size = new Size(340, 248);
            Margin = new Padding(0);
            BackColor = Color.FromArgb(14, 17, 26);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            bool id = _owner != null && _owner.IsIndonesian;
            _primaryBtn = new HubButton(entry.IsInstalled ? (id ? "MAIN" : "PLAY") : (id ? "Unduh" : "Download"), 16, 194, 180, 38)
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
                if (Entry.IsInstalled) DirectPlayOrLauncher();
                else StartDownload();
            };

            _cfgBtn = new HubButton("⚙", 204, 194, 38, 38)
            {
                IsGradient = false,
                ColorA = Color.FromArgb(32, 38, 54),
                ColorB = Color.FromArgb(32, 38, 54),
                TextCol = Color.FromArgb(224, 232, 246),
                Font = new Font("Segoe UI Symbol", 11f, FontStyle.Bold),
                Radius = 9,
                Visible = entry.IsInstalled
            };
            _cfgBtn.Click += (s, e) => OpenLauncher(Entry);

            bool showUpdate = entry.IsInstalled && entry.HasUpdate;
            _secBtn = new HubButton(showUpdate ? "Update" : (entry.IsInstalled ? "Folder" : "GitHub"), 250, 194, 74, 38)
            {
                IsGradient = showUpdate,
                ColorA = showUpdate ? Color.FromArgb(245, 158, 11) : Color.FromArgb(32, 38, 54),
                ColorB = showUpdate ? Color.FromArgb(234, 88, 12) : Color.FromArgb(32, 38, 54),
                TextCol = showUpdate ? Color.White : Color.FromArgb(224, 232, 246),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Bold),
                Radius = 9
            };
            _secBtn.Click += (s, e) =>
            {
                if (Entry.IsInstalled && Entry.HasUpdate) StartDownload();
                else if (Entry.IsInstalled) OpenDir(Entry.FolderPath);
                else OpenUrl(Entry.ReleaseUrl);
            };

            Controls.Add(_primaryBtn);
            Controls.Add(_cfgBtn);
            Controls.Add(_secBtn);
            LayoutButtons();
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; _starHover = false; Invalidate(); };
            MouseMove += (s, e) =>
            {
                bool sh = StarRect.Contains(e.Location);
                if (sh != _starHover) { _starHover = sh; Invalidate(StarRect); }
            };
            MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left && StarRect.Contains(e.Location) && _owner != null)
                {
                    _owner.ToggleFavorite(Entry);
                }
            };
            DoubleClick += (s, e) =>
            {
                if (StarRect.Contains(PointToClient(Cursor.Position))) return;
                if (Entry.IsInstalled) DirectPlayOrLauncher();
            };
        }

        private void LayoutButtons()
        {
            if (_primaryBtn == null || _secBtn == null || _cfgBtn == null) return;
            int pad = 16;
            int gap = 8;
            int btnY = Height - 52;
            if (Entry.IsInstalled)
            {
                int cfgW = 38;
                int secW = Width >= 360 ? 82 : 72;
                int priW = Math.Max(96, Width - pad * 2 - gap * 2 - cfgW - secW);
                _primaryBtn.SetBounds(pad, btnY, priW, 38);
                _cfgBtn.Visible = true;
                _cfgBtn.SetBounds(pad + priW + gap, btnY, cfgW, 38);
                _secBtn.SetBounds(pad + priW + gap + cfgW + gap, btnY, secW, 38);
            }
            else
            {
                _cfgBtn.Visible = false;
                int secW = Width >= 360 ? 96 : 86;
                int priW = Math.Max(110, Width - pad * 2 - gap - secW);
                _primaryBtn.SetBounds(pad, btnY, priW, 38);
                _secBtn.SetBounds(pad + priW + gap, btnY, secW, 38);
            }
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
            _cfgBtn.Enabled = false;
            _secBtn.Enabled = false;
            bool idStart = _owner != null && _owner.IsIndonesian;
            _primaryBtn.Text = isUpdate ? "Updating..." : (idStart ? "Memulai..." : "Starting...");
            _statusOverride = idStart ? "Menghubungkan ke GitHub..." : "Connecting to GitHub...";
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
                            bool idErr = _owner != null && _owner.IsIndonesian;
                            _primaryBtn.Enabled = true;
                            _cfgBtn.Enabled = true;
                            _secBtn.Enabled = true;
                            _primaryBtn.Text = isUpdate ? (idErr ? "MAIN" : "PLAY") : (idErr ? "Unduh" : "Download");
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
                                bool idEx = _owner != null && _owner.IsIndonesian;
                                _primaryBtn.Enabled = true;
                                _cfgBtn.Enabled = true;
                                _secBtn.Enabled = true;
                                _primaryBtn.Text = isUpdate ? (idEx ? "MAIN" : "PLAY") : (idEx ? "Unduh" : "Download");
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

        private void DirectPlayOrLauncher()
        {
            if (_runningGame || _busy) return;
            if (_owner != null)
            {
                _owner.LaunchGameAsync(Entry, this);
                return;
            }
            OpenLauncher(Entry);
        }

        public void SetLaunchingState()
        {
            _runningGame = true;
            bool id = _owner != null && _owner.IsIndonesian;
            _primaryBtn.Enabled = false;
            _primaryBtn.Text = id ? "Membuka..." : "Launching...";
            Invalidate();
        }

        public void SetRunningState(bool running)
        {
            _runningGame = running;
            bool id = _owner != null && _owner.IsIndonesian;
            _primaryBtn.Enabled = !running;
            _primaryBtn.Text = running ? (id ? "Main..." : "Running...") : (id ? "MAIN" : "PLAY");
            Invalidate();
        }

        private static void OpenLauncher(GameEntry e)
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

            // Top-left Favorite Star pill
            {
                bool fav = Entry.IsFavorite;
                Color sFill = fav ? Color.FromArgb(228, 120, 53, 15) : Color.FromArgb(_starHover ? 220 : 175, 16, 20, 32);
                Color sRim = fav ? Color.FromArgb(250, 204, 21) : (_starHover ? Color.FromArgb(200, 224, 232, 246) : Color.FromArgb(110, 120, 140, 180));
                Color sTxt = fav ? Color.FromArgb(253, 224, 71) : (_starHover ? Color.White : Color.FromArgb(190, 202, 224));
                using (var sp = HubForm.RoundPath(StarRect, 11))
                {
                    using (var br = new SolidBrush(sFill))
                        g.FillPath(br, sp);
                    using (var pen = new Pen(sRim, 1.1f))
                        g.DrawPath(pen, sp);
                }
                using (var sf = new Font("Segoe UI Symbol", 9.4f, FontStyle.Bold))
                    TextRenderer.DrawText(g, fav ? "★" : "☆", sf, StarRect, sTxt,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }

            // Status / Version pill on top-right of card
            {
                bool id = _owner != null && _owner.IsIndonesian;
                string pillText;
                Color rim = Entry.AccentB;
                Color bgFill = Color.FromArgb(195, 16, 20, 32);
                if (_runningGame)
                {
                    pillText = id ? "Sedang Main" : "Playing";
                    rim = Color.FromArgb(52, 211, 153);
                    bgFill = Color.FromArgb(225, 14, 64, 46);
                }
                else if (_busy)
                {
                    pillText = Entry.HasUpdate ? "Updating" : (id ? "Mengunduh" : "Downloading");
                }
                else if (Entry.HasUpdate)
                {
                    pillText = "Update";
                    rim = Color.FromArgb(245, 158, 11);
                    bgFill = Color.FromArgb(225, 120, 53, 15);
                }
                else if (!Entry.IsInstalled)
                {
                    pillText = string.IsNullOrEmpty(Entry.VersionLabel) ? (id ? "Tersedia" : "Available") : Entry.VersionLabel;
                }
                else
                {
                    string ver = string.IsNullOrEmpty(Entry.VersionLabel) ? (id ? "Terpasang" : "Installed") : Entry.VersionLabel;
                    if (Entry.HasValidIso)
                    {
                        pillText = ver + " • ISO ✓";
                        rim = Color.FromArgb(52, 211, 153);
                    }
                    else
                    {
                        pillText = ver + (id ? " • Pilih ISO" : " • No ISO");
                        rim = Color.FromArgb(245, 158, 11);
                    }
                }
                int pw = pillText.Length > 11 ? 104 : (pillText.Length > 7 ? 88 : 62);
                var pillRect = new Rectangle(Width - pw - 14, 14, pw, 22);
                using (var pp = HubForm.RoundPath(pillRect, 11))
                {
                    using (var br = new SolidBrush(bgFill))
                        g.FillPath(br, pp);
                    using (var pen = new Pen(rim, 1.1f))
                        g.DrawPath(pen, pp);
                }
                using (var pf = new Font("Segoe UI", 7.5f, FontStyle.Bold))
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

            bool isId = _owner != null && _owner.IsIndonesian;
            string meta;
            if (!string.IsNullOrEmpty(_statusOverride))
                meta = _statusOverride;
            else if (Entry.IsInstalled)
            {
                string cheatPart;
                if (Entry.CheatCount > 0 && !string.IsNullOrEmpty(Entry.BonusLabel))
                    cheatPart = Entry.CheatCount + " cheat + " + Entry.BonusLabel;
                else if (Entry.CheatCount > 0)
                    cheatPart = Entry.CheatCount + (isId ? " cheat" : " cheats");
                else if (!string.IsNullOrEmpty(Entry.BonusLabel))
                    cheatPart = Entry.BonusLabel;
                else
                    cheatPart = isId ? "0 cheat" : "0 cheats";

                string tailPart;
                if (Entry.PlaySeconds > 0)
                {
                    string dur = HubForm.FormatDuration(Entry.PlaySeconds, isId);
                    string ago = HubForm.FormatLastPlayed(Entry.LastPlayedUtc, isId);
                    tailPart = string.IsNullOrEmpty(ago) ? dur : (dur + "  •  " + ago);
                }
                else
                {
                    tailPart = Entry.StateCount + (isId ? " state" : " states");
                }
                meta = string.Format("{0}  •  {1}  •  {2}",
                    string.IsNullOrEmpty(Entry.Serial) ? "PS2" : Entry.Serial,
                    cheatPart, tailPart);
            }
            else
                meta = string.Format("{0}  •  {1}  •  {2}",
                    string.IsNullOrEmpty(Entry.Serial) ? "PS2" : Entry.Serial,
                    string.IsNullOrEmpty(Entry.SizeLabel) ? "Release ZIP" : Entry.SizeLabel,
                    isId ? "Belum terpasang" : "Not installed");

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
        private HubButton _fltAll, _fltFav, _fltInstalled, _fltUpdates, _sortBtn;

        private const string AppVersion = "v1.3.1";
        private const string ReleasesApiUrl = "https://api.github.com/repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50";
        private readonly string _rootDir;
        private readonly string _gamesDir;
        private readonly string _cachePath;
        private readonly string _selfVerPath;
        private readonly string _userStatePath;
        private HubUserState _userState = new HubUserState { language = "id", sortBy = "az", stats = new Dictionary<string, GamePlayStat>(StringComparer.OrdinalIgnoreCase) };
        private readonly List<GameEntry> _allGames = new List<GameEntry>();
        private List<RemoteRelease> _remoteReleases = new List<RemoteRelease>();
        private string _hubUpdateUrl;
        private RemoteRelease _hubUpdateRelease;
        private bool _hubUpdating;
        private FlowLayoutPanel _grid;
        private TextBox _searchBox;
        private Label _countLbl;
        private HubButton _hubUpdateBtn;
        private HubButton _scanIsoBtn;
        private HubButton _savesBtn;
        private HubButton _refreshBtn;
        private HubButton _openBtn;
        private HubButton _langBtn;
        private Image _creatorLogo;

        public bool IsIndonesian
        {
            get { return !string.Equals(_userState.language, "en", StringComparison.OrdinalIgnoreCase); }
        }

        public HubForm(string rootDir)
        {
            _rootDir = rootDir;
            _gamesDir = Path.Combine(rootDir, "Games");
            _cachePath = Path.Combine(rootDir, ".hub_catalog_cache.json");
            _selfVerPath = Path.Combine(rootDir, ".hub_self_version.json");
            _userStatePath = Path.Combine(rootDir, ".hub_user_state.json");

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                string logoPath = Path.Combine(rootDir, "creator_logo.png");
                if (File.Exists(logoPath)) using (var tmp = Image.FromFile(logoPath)) _creatorLogo = new Bitmap(tmp);
            }
            catch { }

            LoadUserState();

            Text = "PS2 Native PC Hub " + AppVersion + " - Ricky_Dzm";
            ClientSize = new Size(1120, 720);
            MinimumSize = new Size(980, 560);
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

            _hubUpdateBtn = new HubButton("Hub Update", 406, 27, 100, 34)
            {
                IsGradient = true,
                ColorA = Color.FromArgb(245, 158, 11),
                ColorB = Color.FromArgb(234, 88, 12),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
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
                Location = new Point(514, 27), Size = new Size(198, 34),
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
                Location = new Point(12, 7), Width = 174,
                BackColor = Color.FromArgb(30, 36, 54), ForeColor = Color.White,
                BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5f)
            };
            _searchBox.HandleCreated += (s, e) => UpdateSearchCue();
            _searchBox.TextChanged += (s, e) => RenderGrid();
            searchWrap.Controls.Add(_searchBox);

            _scanIsoBtn = new HubButton("Scan ISO", 720, 27, 86, 34)
            {
                IsGradient = true,
                ColorA = Color.FromArgb(14, 116, 144),
                ColorB = Color.FromArgb(2, 132, 199),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _scanIsoBtn.Click += (s, e) => ScanIsoFolderInteractive();

            _savesBtn = new HubButton("Saves", 812, 27, 68, 34)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _savesBtn.Click += (s, e) => ShowSavesDialog();

            _refreshBtn = new HubButton("Refresh", 886, 27, 70, 34)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _refreshBtn.Click += (s, e) => { LoadUserState(); ScanGames(); RenderGrid(); CheckGitHubUpdatesAsync(true); };

            _openBtn = new HubButton("Games", 962, 27, 68, 34)
            { ColorA = Color.FromArgb(36, 44, 66), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _openBtn.Click += (s, e) => { try { Directory.CreateDirectory(_gamesDir); Process.Start("explorer.exe", "\"" + _gamesDir + "\""); } catch { } };

            _langBtn = new HubButton(IsIndonesian ? "BHS: ID" : "LANG: EN", 1036, 27, 66, 34)
            { ColorA = Color.FromArgb(44, 54, 82), Font = new Font("Segoe UI", 8.0f, FontStyle.Bold), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            _langBtn.Click += (s, e) => ToggleLanguage();

            header.Controls.AddRange(new Control[] { title, _countLbl, _hubUpdateBtn, searchWrap, _scanIsoBtn, _savesBtn, _refreshBtn, _openBtn, _langBtn });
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

            var filterBar = new Panel { Dock = DockStyle.Top, Width = 1120, Height = 40, BackColor = Color.FromArgb(16, 20, 31) };
            filterBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(38, 46, 68)))
                    e.Graphics.DrawLine(pen, 0, filterBar.Height - 1, filterBar.Width, filterBar.Height - 1);
            };
            _fltAll = MakeFilterPill("Semua", "all", 26, 98);
            _fltFav = MakeFilterPill("★ Favorit", "favorites", 132, 116);
            _fltInstalled = MakeFilterPill("Terpasang", "installed", 256, 120);
            _fltUpdates = MakeFilterPill("Update", "updates", 384, 104);

            _sortBtn = new HubButton(GetSortButtonLabel(), 928, 7, 174, 26)
            {
                Radius = 13,
                Font = new Font("Segoe UI", 8.1f, FontStyle.Bold),
                ColorA = Color.FromArgb(30, 38, 58),
                ColorB = Color.FromArgb(30, 38, 58),
                TextCol = Color.FromArgb(224, 232, 246),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _sortBtn.Click += (s, e) => CycleSortMode();

            filterBar.Controls.AddRange(new Control[] { _fltAll, _fltFav, _fltInstalled, _fltUpdates, _sortBtn });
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
            UpdateHeaderLabels();
            UpdateFilterStyles();
        }

        private void UpdateSearchCue()
        {
            if (_searchBox == null || !_searchBox.IsHandleCreated) return;
            try { SendMessage(_searchBox.Handle, EM_SETCUEBANNER, 0, IsIndonesian ? "Cari judul game atau serial..." : "Search games or serial..."); } catch { }
        }

        private void ToggleLanguage()
        {
            _userState.language = IsIndonesian ? "en" : "id";
            SaveUserState();
            UpdateHeaderLabels();
            RenderGrid();
        }

        private void UpdateHeaderLabels()
        {
            bool id = IsIndonesian;
            if (_langBtn != null) _langBtn.Text = id ? "BHS: ID" : "LANG: EN";
            if (_savesBtn != null) _savesBtn.Text = "Saves";
            if (_refreshBtn != null) _refreshBtn.Text = "Refresh";
            if (_openBtn != null) _openBtn.Text = id ? "Folder" : "Games";
            if (_sortBtn != null) _sortBtn.Text = GetSortButtonLabel();
            UpdateSearchCue();
        }

        private string GetSortButtonLabel()
        {
            bool id = IsIndonesian;
            string mode = (_userState.sortBy ?? "az").ToLowerInvariant();
            if (mode == "recent") return id ? "Urut: Terakhir Main" : "Sort: Last Played";
            if (mode == "playtime") return id ? "Urut: Jam Main" : "Sort: Playtime";
            return id ? "Urut: ★ & A–Z" : "Sort: ★ & A–Z";
        }

        private void CycleSortMode()
        {
            string cur = (_userState.sortBy ?? "az").ToLowerInvariant();
            if (cur == "az") _userState.sortBy = "recent";
            else if (cur == "recent") _userState.sortBy = "playtime";
            else _userState.sortBy = "az";
            SaveUserState();
            if (_sortBtn != null) _sortBtn.Text = GetSortButtonLabel();
            SortGames();
            RenderGrid();
        }

        private HubButton MakeFilterPill(string label, string key, int x, int w)
        {
            var b = new HubButton(label, x, 7, w, 26)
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
            var pairs = new[]
            {
                Tuple.Create(_fltAll, "all"),
                Tuple.Create(_fltFav, "favorites"),
                Tuple.Create(_fltInstalled, "installed"),
                Tuple.Create(_fltUpdates, "updates")
            };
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
                ReleaseTag = "black-v1.3.1",
                SizeLabel = "46.5 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/black-v1.3.1/Black.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/black-v1.3.1",
                AccentA = Color.FromArgb(234, 88, 12),
                AccentB = Color.FromArgb(100, 116, 139)
            },
            new CatalogGame
            {
                Title = "Bully (USA)",
                Serial = "SLUS-21269",
                Tag = "BLY",
                ReleaseTag = "bully-v1.3.1",
                SizeLabel = "36.1 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/bully-v1.3.1/Bully.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/bully-v1.3.1",
                AccentA = Color.FromArgb(59, 130, 246),
                AccentB = Color.FromArgb(245, 176, 36)
            },
            new CatalogGame
            {
                Title = "Sengoku Basara 2 Heroes",
                Serial = "SLPM-66848",
                Tag = "SB2",
                ReleaseTag = "sengoku-basara-2-heroes-v1.3.1",
                SizeLabel = "42.9 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/sengoku-basara-2-heroes-v1.3.1/Sengoku.Basara.2.Heroes.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/sengoku-basara-2-heroes-v1.3.1",
                AccentA = Color.FromArgb(230, 57, 70),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "The Simpsons Game",
                Serial = "SLUS-21665",
                Tag = "TSG",
                ReleaseTag = "the-simpsons-game-v1.3.1",
                SizeLabel = "39.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-simpsons-game-v1.3.1/The.Simpsons.Game.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-simpsons-game-v1.3.1",
                AccentA = Color.FromArgb(236, 72, 153),
                AccentB = Color.FromArgb(14, 165, 233)
            },
            new CatalogGame
            {
                Title = "Captain Tsubasa",
                Serial = "SLPS-25691",
                Tag = "CTB",
                ReleaseTag = "captain-tsubasa-v1.3.1",
                SizeLabel = "23.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/captain-tsubasa-v1.3.1/Captain.Tsubasa.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/captain-tsubasa-v1.3.1",
                AccentA = Color.FromArgb(14, 165, 233),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Crash Tag Team Racing",
                Serial = "SLUS-21191",
                Tag = "CTR",
                ReleaseTag = "crash-tag-team-racing-v1.3.1",
                SizeLabel = "34.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/crash-tag-team-racing-v1.3.1/Crash.Tag.Team.Racing.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/crash-tag-team-racing-v1.3.1",
                AccentA = Color.FromArgb(255, 138, 0),
                AccentB = Color.FromArgb(0, 212, 255)
            },
            new CatalogGame
            {
                Title = "Digimon Rumble Arena 2",
                Serial = "SLUS-21067",
                Tag = "DRA",
                BonusLabel = "3 codes",
                ReleaseTag = "digimon-rumble-arena-2-v1.3.1",
                SizeLabel = "30.4 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/digimon-rumble-arena-2-v1.3.1/Digimon.Rumble.Arena.2.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/digimon-rumble-arena-2-v1.3.1",
                AccentA = Color.FromArgb(0, 212, 255),
                AccentB = Color.FromArgb(255, 115, 20)
            },
            new CatalogGame
            {
                Title = "Cars: Race-O-Rama",
                Serial = "SLUS-21883",
                Tag = "COR",
                BonusLabel = "6 codes",
                ReleaseTag = "cars-race-o-rama-v1.3.1",
                SizeLabel = "29.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/cars-race-o-rama-v1.3.1/Cars.Race.O.Rama.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/cars-race-o-rama-v1.3.1",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "The Incredibles",
                Serial = "SLUS-20905",
                Tag = "INC",
                BonusLabel = "32 codes",
                ReleaseTag = "the-incredibles-v1.3.1",
                SizeLabel = "33.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-incredibles-v1.3.1/The.Incredibles.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-incredibles-v1.3.1",
                AccentA = Color.FromArgb(185, 28, 28),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Ben 10: Ultimate Alien",
                Serial = "SLUS-21938",
                Tag = "B10",
                BonusLabel = "5 codes",
                ReleaseTag = "ben-10-cosmic-destruction-v1.3.1",
                SizeLabel = "34.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ben-10-cosmic-destruction-v1.3.1/Ben.10.Ultimate.Alien.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ben-10-cosmic-destruction-v1.3.1",
                AccentA = Color.FromArgb(16, 185, 129),
                AccentB = Color.FromArgb(132, 204, 22)
            },
            new CatalogGame
            {
                Title = "Conflict: Global Storm",
                Serial = "SLES-52573",
                Tag = "CGS",
                BonusLabel = "cheat menu",
                ReleaseTag = "conflict-global-storm-v1.3.1",
                SizeLabel = "75.4 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/conflict-global-storm-v1.3.1/Conflict.Global.Storm.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/conflict-global-storm-v1.3.1",
                AccentA = Color.FromArgb(245, 158, 11),
                AccentB = Color.FromArgb(100, 116, 139)
            },
            new CatalogGame
            {
                Title = "Ratatouille",
                Serial = "SLUS-21541",
                Tag = "RAT",
                BonusLabel = "19 codes",
                ReleaseTag = "ratatouille-v1.3.1",
                SizeLabel = "33.3 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/ratatouille-v1.3.1/Ratatouille.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/ratatouille-v1.3.1",
                AccentA = Color.FromArgb(217, 119, 6),
                AccentB = Color.FromArgb(56, 189, 248)
            },
            new CatalogGame
            {
                Title = "Toy Story 3",
                Serial = "SLUS-21931",
                Tag = "TS3",
                BonusLabel = "4 codes",
                ReleaseTag = "toy-story-3-v1.3.1",
                SizeLabel = "34.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/toy-story-3-v1.3.1/Toy.Story.3.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/toy-story-3-v1.3.1",
                AccentA = Color.FromArgb(14, 165, 233),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Up",
                Serial = "SLUS-21864",
                Tag = "UP",
                BonusLabel = "4 codes",
                ReleaseTag = "up-v1.3.1",
                SizeLabel = "35.6 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/up-v1.3.1/Up.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/up-v1.3.1",
                AccentA = Color.FromArgb(56, 189, 248),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "WALL-E",
                Serial = "SLUS-21736",
                Tag = "WLE",
                BonusLabel = "12 codes",
                ReleaseTag = "wall-e-v1.3.1",
                SizeLabel = "32.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/wall-e-v1.3.1/WALL-E.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/wall-e-v1.3.1",
                AccentA = Color.FromArgb(234, 179, 8),
                AccentB = Color.FromArgb(220, 38, 38)
            },
            new CatalogGame
            {
                Title = "Madagascar: Escape 2 Africa",
                Serial = "SLUS-21840",
                Tag = "MD2",
                BonusLabel = "9 codes",
                ReleaseTag = "madagascar-2-v1.3.1",
                SizeLabel = "33.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-2-v1.3.1/Madagascar.2.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-2-v1.3.1",
                AccentA = Color.FromArgb(249, 115, 22),
                AccentB = Color.FromArgb(34, 197, 94)
            },
            new CatalogGame
            {
                Title = "Madagascar",
                Serial = "SLUS-21015",
                Tag = "MD1",
                BonusLabel = "3 codes",
                ReleaseTag = "madagascar-v1.3.1",
                SizeLabel = "31.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/madagascar-v1.3.1/Madagascar.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/madagascar-v1.3.1",
                AccentA = Color.FromArgb(245, 158, 11),
                AccentB = Color.FromArgb(14, 165, 233)
            },
            new CatalogGame
            {
                Title = "Family Guy",
                Serial = "SLUS-21560",
                Tag = "FGY",
                ReleaseTag = "family-guy-v1.3.1",
                SizeLabel = "24.9 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/family-guy-v1.3.1/Family.Guy.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/family-guy-v1.3.1",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(56, 189, 248)
            },
            new CatalogGame
            {
                Title = "Jackass: The Game",
                Serial = "SLUS-21627",
                Tag = "JKS",
                BonusLabel = "2 codes",
                ReleaseTag = "jackass-v1.3.1",
                SizeLabel = "32.6 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jackass-v1.3.1/Jackass.The.Game.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jackass-v1.3.1",
                AccentA = Color.FromArgb(250, 204, 21),
                AccentB = Color.FromArgb(239, 68, 68)
            },
            new CatalogGame
            {
                Title = "Looney Tunes: Back in Action",
                Serial = "SLUS-20853",
                Tag = "LTB",
                BonusLabel = "8 codes",
                ReleaseTag = "looney-tunes-v1.3.1",
                SizeLabel = "27.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/looney-tunes-v1.3.1/Looney.Tunes.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/looney-tunes-v1.3.1",
                AccentA = Color.FromArgb(239, 68, 68),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Mortal Kombat: Shaolin Monks",
                Serial = "SLUS-21087",
                Tag = "MKM",
                BonusLabel = "3 codes",
                ReleaseTag = "shaolin-monks-v1.3.1",
                SizeLabel = "30.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/shaolin-monks-v1.3.1/Shaolin.Monks.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/shaolin-monks-v1.3.1",
                AccentA = Color.FromArgb(220, 38, 38),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "Jimmy Neutron: Boy Genius",
                Serial = "SLUS-20537",
                Tag = "JNB",
                BonusLabel = "1 pass",
                ReleaseTag = "jimmy-neutron-boy-genius-v1.3.1",
                SizeLabel = "25.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/jimmy-neutron-boy-genius-v1.3.1/Jimmy.Neutron.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/jimmy-neutron-boy-genius-v1.3.1",
                AccentA = Color.FromArgb(56, 189, 248),
                AccentB = Color.FromArgb(249, 115, 22)
            },
            new CatalogGame
            {
                Title = "SpongeBob SquarePants: The Movie",
                Serial = "SLUS-20904",
                Tag = "SBM",
                BonusLabel = "9 codes",
                ReleaseTag = "spongebob-the-movie-v1.3.1",
                SizeLabel = "32.8 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/spongebob-the-movie-v1.3.1/SpongeBob.SquarePants.-.The.Movie.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/spongebob-the-movie-v1.3.1",
                AccentA = Color.FromArgb(20, 184, 166),
                AccentB = Color.FromArgb(250, 204, 21)
            },
            new CatalogGame
            {
                Title = "Scooby-Doo! and the Spooky Swamp",
                Serial = "SLUS-21928",
                Tag = "SDS",
                BonusLabel = "7 codes",
                ReleaseTag = "scooby-doo-spooky-swamp-v1.3.1",
                SizeLabel = "25.7 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/scooby-doo-spooky-swamp-v1.3.1/Scooby-Doo.Spooky.Swamp.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/scooby-doo-spooky-swamp-v1.3.1",
                AccentA = Color.FromArgb(16, 185, 129),
                AccentB = Color.FromArgb(245, 158, 11)
            },
            new CatalogGame
            {
                Title = "Crash Bandicoot: The Wrath of Cortex",
                Serial = "SLUS-20238",
                Tag = "CBW",
                ReleaseTag = "crash-wrath-of-cortex-v1.3.1",
                SizeLabel = "26.2 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/crash-wrath-of-cortex-v1.3.1/Crash.Bandicoot.-.The.Wrath.of.Cortex.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/crash-wrath-of-cortex-v1.3.1",
                AccentA = Color.FromArgb(249, 115, 22),
                AccentB = Color.FromArgb(6, 182, 212)
            },
            new CatalogGame
            {
                Title = "The Warriors",
                Serial = "SLUS-21215",
                Tag = "TWR",
                ReleaseTag = "the-warriors-v1.3.1",
                SizeLabel = "53.0 MB",
                DownloadUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/download/the-warriors-v1.3.1/The.Warriors.v1.3.1.zip",
                ReleaseUrl = "https://github.com/RickyDzm/PS-2-NATIVE-PC/releases/tag/the-warriors-v1.3.1",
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

        private void LoadUserState()
        {
            try
            {
                if (File.Exists(_userStatePath))
                {
                    var loaded = new JavaScriptSerializer().Deserialize<HubUserState>(File.ReadAllText(_userStatePath, Encoding.UTF8));
                    if (loaded != null)
                    {
                        _userState = loaded;
                        if (string.IsNullOrEmpty(_userState.language)) _userState.language = "id";
                        if (string.IsNullOrEmpty(_userState.sortBy)) _userState.sortBy = "az";
                        if (_userState.stats == null)
                            _userState.stats = new Dictionary<string, GamePlayStat>(StringComparer.OrdinalIgnoreCase);
                        else
                        {
                            var ci = new Dictionary<string, GamePlayStat>(StringComparer.OrdinalIgnoreCase);
                            foreach (var kv in _userState.stats)
                                if (!string.IsNullOrEmpty(kv.Key) && kv.Value != null) ci[kv.Key] = kv.Value;
                            _userState.stats = ci;
                        }
                        return;
                    }
                }
            }
            catch { }
            _userState = new HubUserState
            {
                language = "id",
                sortBy = "az",
                stats = new Dictionary<string, GamePlayStat>(StringComparer.OrdinalIgnoreCase)
            };
        }

        private void SaveUserState()
        {
            try
            {
                var js = new JavaScriptSerializer();
                File.WriteAllText(_userStatePath, js.Serialize(_userState), new UTF8Encoding(false));
            }
            catch { }
        }

        private static string GetStatKey(string serial, string title)
        {
            if (!string.IsNullOrEmpty(serial) && !string.Equals(serial, "PS2", StringComparison.OrdinalIgnoreCase))
                return serial.Trim().ToUpperInvariant();
            return NormalizeKey(title);
        }

        private GamePlayStat GetOrCreateStat(string serial, string title)
        {
            string key = GetStatKey(serial, title);
            if (string.IsNullOrEmpty(key)) key = "UNKNOWN";
            GamePlayStat st;
            if (!_userState.stats.TryGetValue(key, out st) || st == null)
            {
                st = new GamePlayStat();
                _userState.stats[key] = st;
            }
            return st;
        }

        public void ToggleFavorite(GameEntry entry)
        {
            if (entry == null) return;
            var st = GetOrCreateStat(entry.Serial, entry.Title);
            st.favorite = !st.favorite;
            entry.IsFavorite = st.favorite;
            SaveUserState();
            SortGames();
            RenderGrid();
        }

        public static string FormatDuration(long sec, bool isId)
        {
            if (sec < 60) return sec + (isId ? "dtk" : "s");
            if (sec < 3600) return (sec / 60) + "m";
            return string.Format("{0:0.0}{1}", sec / 3600.0, isId ? "j" : "h");
        }

        public static string FormatLastPlayed(DateTime utc, bool isId)
        {
            if (utc == DateTime.MinValue) return "";
            DateTime local = utc.ToLocalTime();
            int days = (DateTime.Now.Date - local.Date).Days;
            if (days <= 0) return isId ? "Hari ini" : "Today";
            if (days == 1) return isId ? "Kemarin" : "Yesterday";
            if (days < 30) return days + (isId ? "h lalu" : "d ago");
            return local.ToString("dd/MM");
        }

        private static string ResolveGamePath(string baseDir, string relOrAbs)
        {
            if (string.IsNullOrWhiteSpace(relOrAbs)) return "";
            try { return Path.GetFullPath(Path.IsPathRooted(relOrAbs) ? relOrAbs : Path.Combine(baseDir, relOrAbs)); }
            catch { return ""; }
        }

        private static string FindConfiguredOrFallbackIso(string gameFolder, HubGameManifest m, JavaScriptSerializer js)
        {
            string settingsPath = Path.Combine(gameFolder, "launcher_settings.json");
            if (File.Exists(settingsPath))
            {
                try
                {
                    var s = js.Deserialize<HubLauncherSettings>(File.ReadAllText(settingsPath, Encoding.UTF8));
                    if (s != null && !string.IsNullOrWhiteSpace(s.isoPath))
                    {
                        string p = ResolveGamePath(gameFolder, s.isoPath);
                        if (File.Exists(p)) return p;
                    }
                }
                catch { }
            }
            if (m != null && !string.IsNullOrWhiteSpace(m.defaultIso))
            {
                string p = ResolveGamePath(gameFolder, m.defaultIso);
                if (File.Exists(p)) return p;
            }
            string[] cands = new[]
            {
                Path.Combine(gameFolder, "disc.iso"),
                Path.Combine(gameFolder, (m != null && !string.IsNullOrEmpty(m.gameDir)) ? m.gameDir : "game", "disc.iso")
            };
            foreach (string c in cands)
                if (File.Exists(c)) return c;
            return "";
        }

        public static int MatchIsoFolderToGames(string isoRootFolder, string gamesDir, out int scannedDiscs, out List<string> unmatchedGames)
        {
            scannedDiscs = 0;
            unmatchedGames = new List<string>();
            if (string.IsNullOrEmpty(isoRootFolder) || !Directory.Exists(isoRootFolder) || !Directory.Exists(gamesDir))
                return 0;

            var discFiles = new List<string>();
            string[] exts = new[] { "*.iso", "*.bin", "*.cue" };
            foreach (string pat in exts)
            {
                try { discFiles.AddRange(Directory.GetFiles(isoRootFolder, pat, SearchOption.TopDirectoryOnly)); } catch { }
            }
            try
            {
                foreach (string sub in Directory.GetDirectories(isoRootFolder))
                {
                    foreach (string pat in exts)
                    {
                        try { discFiles.AddRange(Directory.GetFiles(sub, pat, SearchOption.TopDirectoryOnly)); } catch { }
                    }
                }
            }
            catch { }

            var serialToIso = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string df in discFiles)
            {
                scannedDiscs++;
                string ser = Ps2DiscInspector.TryReadSerial(df);
                string norm = Ps2DiscInspector.NormalizeSerial(ser);
                if (!string.IsNullOrEmpty(norm) && !serialToIso.ContainsKey(norm))
                    serialToIso[norm] = Path.GetFullPath(df);
            }

            var js = new JavaScriptSerializer();
            int matchedCount = 0;
            foreach (string gDir in Directory.GetDirectories(gamesDir))
            {
                string mj = Path.Combine(gDir, "game.json");
                if (!File.Exists(mj)) continue;
                HubGameManifest m = null;
                try { m = js.Deserialize<HubGameManifest>(File.ReadAllText(mj, Encoding.UTF8)); } catch { }
                if (m == null || string.IsNullOrEmpty(m.serial)) continue;

                string norm = Ps2DiscInspector.NormalizeSerial(m.serial);
                string isoPath;
                if (serialToIso.TryGetValue(norm, out isoPath))
                {
                    WriteGameIsoSetting(gDir, m, isoPath, js);
                    matchedCount++;
                }
                else
                {
                    unmatchedGames.Add((string.IsNullOrEmpty(m.title) ? Path.GetFileName(gDir) : m.title) + " (" + m.serial + ")");
                }
            }
            return matchedCount;
        }

        private static void WriteGameIsoSetting(string gameFolder, HubGameManifest m, string isoFullPath, JavaScriptSerializer js)
        {
            string sp = Path.Combine(gameFolder, "launcher_settings.json");
            Dictionary<string, object> dict = null;
            if (File.Exists(sp))
            {
                try { dict = js.DeserializeObject(File.ReadAllText(sp, Encoding.UTF8)) as Dictionary<string, object>; } catch { dict = null; }
            }
            if (dict == null)
            {
                dict = new Dictionary<string, object>
                {
                    { "isoPath", isoFullPath },
                    { "widescreen", m.defaultWidescreen },
                    { "fullscreen", m.defaultFullscreen },
                    { "videoMode", "Auto" },
                    { "gpuBackend", string.IsNullOrWhiteSpace(m.defaultBackend) ? "Auto (DX12 -> Vulkan)" : m.defaultBackend },
                    { "scale", (m.defaultScale >= 1 && m.defaultScale <= 4) ? m.defaultScale : 2 },
                    { "sharp2d", (m.defaultSharp2d >= 0 && m.defaultSharp2d <= 2) ? m.defaultSharp2d : 1 },
                    { "look", string.IsNullOrWhiteSpace(m.defaultLook) ? "(Keep keys.ini)" : m.defaultLook },
                    { "mipmap", true },
                    { "deinterlace", true },
                    { "hwRenderer", false },
                    { "eeSpeed", m.defaultEeSpeed >= 100 ? m.defaultEeSpeed : 100 },
                    { "pace", string.IsNullOrWhiteSpace(m.defaultPace) ? "Default (60 Hz Synced)" : m.defaultPace },
                    { "usePatches", true },
                    { "multitap", false }
                };
            }
            else
            {
                dict["isoPath"] = isoFullPath;
            }
            File.WriteAllText(sp, js.Serialize(dict), new UTF8Encoding(false));
        }

        private void ScanIsoFolderInteractive()
        {
            bool id = IsIndonesian;
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = id
                    ? "Pilih folder tempat menyimpan file ISO / BIN game PS2 (Hub akan mendeteksi serial tiap disc otomatis):"
                    : "Select your PS2 ISO / BIN folder (Hub will auto-detect every disc by PS2 serial):";
                if (!string.IsNullOrEmpty(_userState.lastIsoDir) && Directory.Exists(_userState.lastIsoDir))
                    dlg.SelectedPath = _userState.lastIsoDir;
                if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrEmpty(dlg.SelectedPath))
                    return;

                _userState.lastIsoDir = dlg.SelectedPath;
                SaveUserState();

                Cursor = Cursors.WaitCursor;
                int scanned;
                List<string> unmatched;
                int matched;
                try
                {
                    matched = MatchIsoFolderToGames(dlg.SelectedPath, _gamesDir, out scanned, out unmatched);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }

                ScanGames();
                RenderGrid();

                var msg = new StringBuilder();
                if (id)
                {
                    msg.AppendFormat("Berhasil memasangkan {0} game dari {1} file disc yang dipindai.", matched, scanned);
                    if (unmatched.Count > 0)
                    {
                        msg.AppendLine().AppendLine().AppendLine("Belum ditemukan ISO yang cocok untuk:");
                        int show = Math.Min(8, unmatched.Count);
                        for (int i = 0; i < show; i++) msg.AppendLine("• " + unmatched[i]);
                        if (unmatched.Count > show) msg.AppendFormat("...dan {0} lainnya.", unmatched.Count - show);
                    }
                }
                else
                {
                    msg.AppendFormat("Matched {0} installed game(s) across {1} scanned disc file(s).", matched, scanned);
                    if (unmatched.Count > 0)
                    {
                        msg.AppendLine().AppendLine().AppendLine("No matching disc found yet for:");
                        int show = Math.Min(8, unmatched.Count);
                        for (int i = 0; i < show; i++) msg.AppendLine("• " + unmatched[i]);
                        if (unmatched.Count > show) msg.AppendFormat("...and {0} more.", unmatched.Count - show);
                    }
                }
                MessageBox.Show(this, msg.ToString(), id ? "Auto-Scan Folder ISO" : "ISO Folder Auto-Scan", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        public static int ExportAllSavesToZip(string gamesDir, string outZipPath, out int gameCount)
        {
            gameCount = 0;
            if (!Directory.Exists(gamesDir)) return 0;
            var filesToPack = new List<Tuple<string, string>>();
            var gamesWithSaves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string gDir in Directory.GetDirectories(gamesDir))
            {
                string gName = Path.GetFileName(gDir);
                string savesDir = Path.Combine(gDir, "saves");
                if (!Directory.Exists(savesDir)) continue;
                foreach (string f in Directory.GetFiles(savesDir, "*", SearchOption.AllDirectories))
                {
                    string relInsideSaves = f.Substring(savesDir.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (string.IsNullOrEmpty(relInsideSaves)) continue;
                    filesToPack.Add(Tuple.Create(f, gName + "/saves/" + relInsideSaves));
                    gamesWithSaves.Add(gName);
                }
            }
            gameCount = gamesWithSaves.Count;
            if (filesToPack.Count == 0) return 0;

            if (File.Exists(outZipPath)) File.Delete(outZipPath);
            using (var zf = ZipFile.Open(outZipPath, ZipArchiveMode.Create))
            {
                foreach (var item in filesToPack)
                    zf.CreateEntryFromFile(item.Item1, item.Item2, CompressionLevel.Optimal);
            }
            return filesToPack.Count;
        }

        private static bool IsBlockedRestoreExtension(string fileName)
        {
            string ext = (Path.GetExtension(fileName) ?? "").ToLowerInvariant();
            return ext == ".exe" || ext == ".dll" || ext == ".bat" || ext == ".cmd" || ext == ".ps1" || ext == ".vbs" || ext == ".js" || ext == ".msi";
        }

        public static int ImportSavesFromZip(string gamesDir, string zipPath, out int gameCount)
        {
            gameCount = 0;
            if (!File.Exists(zipPath)) return 0;
            Directory.CreateDirectory(gamesDir);
            string baseFull = Path.GetFullPath(gamesDir);
            if (!baseFull.EndsWith(Path.DirectorySeparatorChar.ToString()))
                baseFull += Path.DirectorySeparatorChar;

            int restored = 0;
            var gamesTouched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    if (IsBlockedRestoreExtension(entry.Name)) continue;
                    string norm = entry.FullName.Replace('\\', '/').TrimStart('/');
                    string[] parts = norm.Split('/');
                    if (parts.Length < 3) continue;
                    if (!string.Equals(parts[1], "saves", StringComparison.OrdinalIgnoreCase)) continue;
                    bool badSeg = false;
                    foreach (string seg in parts)
                    {
                        if (string.IsNullOrWhiteSpace(seg) || seg == "." || seg == ".." || seg.IndexOf(':') >= 0)
                        { badSeg = true; break; }
                    }
                    if (badSeg) continue;

                    string gameFolder = parts[0];
                    string expectedSavesRoot = Path.GetFullPath(Path.Combine(baseFull, gameFolder, "saves"));
                    if (!expectedSavesRoot.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!expectedSavesRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))
                        expectedSavesRoot += Path.DirectorySeparatorChar;

                    string fullDest = Path.GetFullPath(Path.Combine(baseFull, norm.Replace('/', Path.DirectorySeparatorChar)));
                    if (!fullDest.StartsWith(expectedSavesRoot, StringComparison.OrdinalIgnoreCase)) continue;

                    string parent = Path.GetDirectoryName(fullDest);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(fullDest, true);
                    restored++;
                    gamesTouched.Add(gameFolder);
                }
            }
            gameCount = gamesTouched.Count;
            return restored;
        }

        private void ShowSavesDialog()
        {
            bool id = IsIndonesian;
            int mcCount = 0, stCount = 0;
            if (Directory.Exists(_gamesDir))
            {
                foreach (string gDir in Directory.GetDirectories(_gamesDir))
                {
                    string sd = Path.Combine(gDir, "saves");
                    if (!Directory.Exists(sd)) continue;
                    if (File.Exists(Path.Combine(sd, "memcard.ps2"))) mcCount++;
                    string qd = Path.Combine(sd, "states");
                    if (Directory.Exists(qd)) stCount += Directory.GetFiles(qd, "*.state").Length;
                }
            }

            using (var dlg = new Form())
            {
                dlg.Text = id ? "Backup & Restore Semua Save Game" : "Backup & Restore All Game Saves";
                dlg.ClientSize = new Size(440, 214);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = Color.FromArgb(18, 22, 34);
                dlg.ForeColor = Color.White;
                dlg.Font = new Font("Segoe UI", 9.2f);

                var hLbl = new Label
                {
                    Text = id ? "Kelola Memory Card & Save State (26 Game)" : "Manage Memory Cards & Save States",
                    Font = new Font("Segoe UI", 11.2f, FontStyle.Bold),
                    ForeColor = Color.White,
                    AutoSize = true,
                    Location = new Point(22, 18)
                };
                var subLbl = new Label
                {
                    Text = id
                        ? string.Format("Terdeteksi saat ini: {0} Memory Card (memcard.ps2) dan {1} Save State.", mcCount, stCount)
                        : string.Format("Currently detected: {0} Memory Card(s) and {1} Save State(s).", mcCount, stCount),
                    Font = new Font("Segoe UI", 8.8f),
                    ForeColor = Color.FromArgb(245, 198, 92),
                    AutoSize = true,
                    Location = new Point(22, 46)
                };
                var noteLbl = new Label
                {
                    Text = id
                        ? "Semua file di Games\\*\\saves\\ akan dibungkus aman ke 1 file .zip."
                        : "Packs all Games\\*\\saves\\ files into a single portable .zip archive.",
                    Font = new Font("Segoe UI", 8.3f),
                    ForeColor = Color.FromArgb(164, 178, 204),
                    AutoSize = true,
                    Location = new Point(22, 70)
                };

                var bkpBtn = new HubButton(id ? "Backup Semua Save (.zip)" : "Backup All Saves (.zip)", 22, 108, 192, 40)
                {
                    IsGradient = true,
                    ColorA = Color.FromArgb(245, 158, 11),
                    ColorB = Color.FromArgb(234, 88, 12),
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
                };
                bkpBtn.Click += (s, e) =>
                {
                    using (var sfd = new SaveFileDialog())
                    {
                        sfd.Title = id ? "Simpan Backup Semua Save PS2" : "Save PS2 Saves Backup ZIP";
                        sfd.Filter = "ZIP Archive (*.zip)|*.zip";
                        sfd.FileName = "PS2-Native-Saves-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".zip";
                        if (sfd.ShowDialog(dlg) != DialogResult.OK) return;
                        try
                        {
                            int gCnt;
                            int fCnt = ExportAllSavesToZip(_gamesDir, sfd.FileName, out gCnt);
                            if (fCnt == 0)
                            {
                                MessageBox.Show(dlg,
                                    id ? "Belum ada file save (memcard.ps2 atau .state) untuk di-backup." : "No save files found yet to back up.",
                                    dlg.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }
                            else
                            {
                                MessageBox.Show(dlg,
                                    id ? string.Format("Backup berhasil!\n{0} file save dari {1} game disimpan ke:\n{2}", fCnt, gCnt, sfd.FileName)
                                       : string.Format("Backup complete!\nSaved {0} file(s) across {1} game(s) to:\n{2}", fCnt, gCnt, sfd.FileName),
                                    dlg.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                            }
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(dlg, ex.Message, dlg.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                };

                var rstBtn = new HubButton(id ? "Restore dari .zip..." : "Restore from .zip...", 226, 108, 192, 40)
                {
                    ColorA = Color.FromArgb(36, 44, 66),
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
                };
                rstBtn.Click += (s, e) =>
                {
                    using (var ofd = new OpenFileDialog())
                    {
                        ofd.Title = id ? "Pilih File Backup Save (.zip)" : "Select Saves Backup (.zip)";
                        ofd.Filter = "ZIP Archive (*.zip)|*.zip";
                        if (ofd.ShowDialog(dlg) != DialogResult.OK) return;
                        var confirm = MessageBox.Show(dlg,
                            id ? "Pulihkan file save dari arsip ini? Save dengan nama sama akan ditimpa."
                               : "Restore saves from this archive? Existing save files with the same name will be overwritten.",
                            dlg.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (confirm != DialogResult.Yes) return;
                        try
                        {
                            int gCnt;
                            int fCnt = ImportSavesFromZip(_gamesDir, ofd.FileName, out gCnt);
                            ScanGames();
                            RenderGrid();
                            MessageBox.Show(dlg,
                                fCnt > 0
                                    ? (id ? string.Format("Berhasil memulihkan {0} file save ke {1} game.", fCnt, gCnt)
                                          : string.Format("Restored {0} save file(s) across {1} game(s).", fCnt, gCnt))
                                    : (id ? "Tidak ditemukan struktur <Game>/saves/ di dalam file ZIP tersebut."
                                          : "No valid <Game>/saves/ entries found in the selected ZIP."),
                                dlg.Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                            dlg.Close();
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show(dlg, ex.Message, dlg.Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                };

                var closeBtn = new HubButton(id ? "Tutup" : "Close", 334, 162, 84, 32)
                {
                    ColorA = Color.FromArgb(30, 36, 54),
                    Font = new Font("Segoe UI", 8.4f, FontStyle.Bold)
                };
                closeBtn.Click += (s, e) => dlg.Close();

                dlg.Controls.AddRange(new Control[] { hLbl, subLbl, noteLbl, bkpBtn, rstBtn, closeBtn });
                dlg.ShowDialog(this);
            }
        }

        private static string QuoteArg(string val)
        {
            string escaped = Regex.Replace(val ?? "", @"(\\*)" + "\"", "$1$1\\\"");
            escaped = Regex.Replace(escaped, @"(\\*)$", "$1$1");
            return "\"" + escaped + "\"";
        }

        private static string SetIniKeyLine(string text, string key, string value)
        {
            string pattern = @"(?m)^\s*" + Regex.Escape(key) + @"\s*=.*$";
            string line = key.PadRight(12) + "= " + value;
            if (Regex.IsMatch(text, pattern))
                return Regex.Replace(text, pattern, line);
            return text.TrimEnd() + Environment.NewLine + line + Environment.NewLine;
        }

        public void LaunchGameAsync(GameEntry entry, GameCard card)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FolderPath) || !Directory.Exists(entry.FolderPath))
            {
                if (entry != null) OpenLauncherStatic(entry);
                return;
            }
            if (card != null && !card.IsDisposed) card.SetLaunchingState();

            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                bool launched = false;
                try
                {
                    launched = TryDirectLaunchCore(entry, card);
                }
                catch { launched = false; }

                if (!launched && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (card != null && !card.IsDisposed) card.SetRunningState(false);
                            OpenLauncherStatic(entry);
                        }));
                    }
                    catch { }
                }
            });
        }

        private static void OpenLauncherStatic(GameEntry e)
        {
            if (e == null || string.IsNullOrEmpty(e.LauncherExe) || !File.Exists(e.LauncherExe)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.LauncherExe,
                    WorkingDirectory = e.FolderPath,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private bool TryDirectLaunchCore(GameEntry entry, GameCard card)
        {
            if (entry == null || string.IsNullOrEmpty(entry.FolderPath) || !Directory.Exists(entry.FolderPath))
                return false;
            string mjPath = Path.Combine(entry.FolderPath, "game.json");
            if (!File.Exists(mjPath)) return false;

            var js = new JavaScriptSerializer();
            HubGameManifest m = null;
            try { m = js.Deserialize<HubGameManifest>(File.ReadAllText(mjPath, Encoding.UTF8)); } catch { }
            if (m == null) return false;

            string runner = ResolveGamePath(entry.FolderPath, string.IsNullOrWhiteSpace(m.runner) ? "bin\\ps2run.exe" : m.runner);
            if (string.IsNullOrEmpty(runner) || !File.Exists(runner)) return false;

            string iso = FindConfiguredOrFallbackIso(entry.FolderPath, m, js);
            if (string.IsNullOrEmpty(iso) || !File.Exists(iso)) return false;

            string detected = Ps2DiscInspector.TryReadSerial(iso);
            if (!string.IsNullOrEmpty(detected) && !string.IsNullOrEmpty(m.serial) &&
                !string.Equals(Ps2DiscInspector.NormalizeSerial(detected), Ps2DiscInspector.NormalizeSerial(m.serial), StringComparison.OrdinalIgnoreCase))
            {
                DialogResult ans = DialogResult.No;
                if (!IsDisposed)
                {
                    try
                    {
                        ans = (DialogResult)Invoke((Func<DialogResult>)(() =>
                        {
                            bool id = IsIndonesian;
                            return MessageBox.Show(this,
                                id ? string.Format("Serial disc ({0}) tidak cocok dengan {1} ({2}).\n\nPilih 'Yes' untuk tetap menjalankan, atau 'No' untuk membuka Launcher dan mengganti ISO.", detected, entry.Title, m.serial)
                                   : string.Format("Disc serial ({0}) does not match {1} ({2}).\n\nClick 'Yes' to launch anyway, or 'No' to open Launcher and pick the right ISO.", detected, entry.Title, m.serial),
                                entry.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                        }));
                    }
                    catch { ans = DialogResult.No; }
                }
                if (ans != DialogResult.Yes) return false;
            }

            HubLauncherSettings s = null;
            string sp = Path.Combine(entry.FolderPath, "launcher_settings.json");
            if (File.Exists(sp))
            {
                try { s = js.Deserialize<HubLauncherSettings>(File.ReadAllText(sp, Encoding.UTF8)); } catch { s = null; }
            }
            if (s == null)
            {
                s = new HubLauncherSettings
                {
                    isoPath = iso,
                    widescreen = m.defaultWidescreen,
                    fullscreen = m.defaultFullscreen,
                    videoMode = "Auto",
                    gpuBackend = m.defaultBackend ?? "Auto (DX12 -> Vulkan)",
                    scale = (m.defaultScale >= 1 && m.defaultScale <= 4) ? m.defaultScale : 2,
                    sharp2d = (m.defaultSharp2d >= 0 && m.defaultSharp2d <= 2) ? m.defaultSharp2d : 1,
                    look = string.IsNullOrWhiteSpace(m.defaultLook) ? "(Keep keys.ini)" : m.defaultLook,
                    mipmap = true,
                    deinterlace = true,
                    hwRenderer = false,
                    eeSpeed = m.defaultEeSpeed >= 100 ? m.defaultEeSpeed : 100,
                    pace = string.IsNullOrWhiteSpace(m.defaultPace) ? "Default (60 Hz Synced)" : m.defaultPace,
                    usePatches = true,
                    multitap = false
                };
            }

            string gameDir = ResolveGamePath(entry.FolderPath, m.gameDir ?? "game");
            string memcard = ResolveGamePath(entry.FolderPath, m.memcard ?? "saves\\memcard.ps2");
            string quickDir = ResolveGamePath(entry.FolderPath, m.quickDir ?? "saves\\states");
            Directory.CreateDirectory(gameDir);
            string memParent = Path.GetDirectoryName(memcard);
            if (!string.IsNullOrEmpty(memParent)) Directory.CreateDirectory(memParent);
            Directory.CreateDirectory(quickDir);

            if (!string.IsNullOrWhiteSpace(s.look) && !string.Equals(s.look, "(Keep keys.ini)", StringComparison.OrdinalIgnoreCase))
            {
                string keysPath = Path.Combine(gameDir, "keys.ini");
                try
                {
                    string kc = File.Exists(keysPath) ? File.ReadAllText(keysPath, Encoding.UTF8) : "";
                    kc = SetIniKeyLine(kc, "look", s.look);
                    File.WriteAllText(keysPath, kc, new UTF8Encoding(false));
                }
                catch { }
            }

            var args = new List<string>();
            string elfPath = Path.Combine(gameDir, "patched_boot.elf");
            if (File.Exists(elfPath)) args.Add(QuoteArg(elfPath));
            args.Add("--disc"); args.Add(QuoteArg(iso));
            args.Add("--game-dir"); args.Add(QuoteArg(gameDir));
            args.Add("--memcard"); args.Add(QuoteArg(memcard));
            args.Add("--quick-dir"); args.Add(QuoteArg(quickDir));
            args.Add(s.fullscreen ? "--fullscreen" : "--window");
            if (s.widescreen) args.Add("--widescreen");
            string vm = s.videoMode ?? "";
            if (vm.StartsWith("NTSC", StringComparison.OrdinalIgnoreCase)) args.Add("--ntsc");
            else if (vm.StartsWith("PAL", StringComparison.OrdinalIgnoreCase)) args.Add("--pal");

            string patchFile = Path.Combine(gameDir, "patches.txt");
            if (s.usePatches && File.Exists(patchFile)) { args.Add("--patches"); args.Add(QuoteArg(patchFile)); }

            var psi = new ProcessStartInfo
            {
                FileName = runner,
                Arguments = string.Join(" ", args),
                WorkingDirectory = gameDir,
                UseShellExecute = false
            };

            if (!string.IsNullOrWhiteSpace(m.title)) psi.EnvironmentVariables["PS2_WINDOW_TITLE"] = m.title;
            psi.EnvironmentVariables["PS2_KEYS"] = Path.Combine(gameDir, "keys.ini");
            psi.EnvironmentVariables["PS2_QOS"] = "1";
            psi.EnvironmentVariables["PS2_SCALE"] = Math.Max(1, Math.Min(4, s.scale >= 1 ? s.scale : 2)).ToString();
            psi.EnvironmentVariables["PS2_SHARP_2D"] = Math.Max(0, Math.Min(2, s.sharp2d)).ToString();
            psi.EnvironmentVariables["PS2_EE_SPEED"] = (s.eeSpeed >= 100 ? s.eeSpeed : 100).ToString();
            psi.EnvironmentVariables["PS2_MIPMAP"] = s.mipmap ? "1" : "0";

            string backend = s.gpuBackend ?? "";
            if (backend.IndexOf("Direct3D", StringComparison.OrdinalIgnoreCase) >= 0) psi.EnvironmentVariables["PS2_GPU_BACKEND"] = "dx12";
            else if (backend.IndexOf("Vulkan", StringComparison.OrdinalIgnoreCase) >= 0 && backend.IndexOf("Auto", StringComparison.OrdinalIgnoreCase) < 0)
                psi.EnvironmentVariables["PS2_GPU_BACKEND"] = "vulkan";
            else psi.EnvironmentVariables.Remove("PS2_GPU_BACKEND");

            psi.EnvironmentVariables.Remove("PS2_PACE");
            psi.EnvironmentVariables.Remove("PS2_FPS_LIMIT");
            psi.EnvironmentVariables.Remove("PS2_NO_LIMIT");
            psi.EnvironmentVariables.Remove("PS2_PRESENT_MODE");

            string paceChoice = s.pace ?? "";
            if (paceChoice == "30 FPS (Console)") psi.EnvironmentVariables["PS2_PACE"] = "30";
            else if (paceChoice == "60 FPS / Off") psi.EnvironmentVariables["PS2_PACE"] = "60";
            else if (paceChoice.StartsWith("120 FPS", StringComparison.Ordinal))
            {
                psi.EnvironmentVariables["PS2_PACE"] = "60";
                psi.EnvironmentVariables["PS2_FPS_LIMIT"] = "120";
                psi.EnvironmentVariables["PS2_PRESENT_MODE"] = "immediate";
            }
            else if (paceChoice.StartsWith("240 FPS", StringComparison.Ordinal))
            {
                psi.EnvironmentVariables["PS2_PACE"] = "60";
                psi.EnvironmentVariables["PS2_FPS_LIMIT"] = "240";
                psi.EnvironmentVariables["PS2_PRESENT_MODE"] = "immediate";
            }
            else if (paceChoice.StartsWith("Unlimited", StringComparison.Ordinal))
            {
                psi.EnvironmentVariables["PS2_NO_LIMIT"] = "1";
                psi.EnvironmentVariables["PS2_PRESENT_MODE"] = "immediate";
            }
            else if (paceChoice == "Audio Paced") psi.EnvironmentVariables["PS2_PACE"] = "audio";

            if (s.deinterlace) psi.EnvironmentVariables.Remove("PS2_NO_DEINTERLACE");
            else psi.EnvironmentVariables["PS2_NO_DEINTERLACE"] = "1";

            if (s.hwRenderer) psi.EnvironmentVariables["PS2_GPU_HW"] = "1";
            else psi.EnvironmentVariables.Remove("PS2_GPU_HW");

            if (s.multitap) psi.EnvironmentVariables["PS2_MULTITAP"] = "1";
            else psi.EnvironmentVariables.Remove("PS2_MULTITAP");

            try
            {
                DateTime startUtc = DateTime.UtcNow;
                var proc = Process.Start(psi);
                if (proc == null) return false;

                var stNow = GetOrCreateStat(entry.Serial, entry.Title);
                stNow.lastPlayedUtc = startUtc.ToString("yyyy-MM-ddTHH:mm:ssZ");
                entry.LastPlayedUtc = startUtc;
                SaveUserState();

                if (!IsDisposed)
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (card != null && !card.IsDisposed) card.SetRunningState(true);
                        }));
                    }
                    catch { }
                }

                proc.EnableRaisingEvents = true;
                proc.Exited += (sender, ev) =>
                {
                    try { proc.Dispose(); } catch { }
                    long elapsed = Math.Max(1L, (long)(DateTime.UtcNow - startUtc).TotalSeconds);
                    if (!IsDisposed)
                    {
                        try
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (IsDisposed) return;
                                var st = GetOrCreateStat(entry.Serial, entry.Title);
                                st.playSeconds += elapsed;
                                st.lastPlayedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                                entry.PlaySeconds = st.playSeconds;
                                entry.LastPlayedUtc = DateTime.UtcNow;
                                SaveUserState();
                                if (card != null && !card.IsDisposed) card.SetRunningState(false);
                            }));
                        }
                        catch { }
                    }
                };
                return true;
            }
            catch
            {
                if (!IsDisposed)
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (card != null && !card.IsDisposed) card.SetRunningState(false);
                        }));
                    }
                    catch { }
                }
                return false;
            }
        }

        private void ApplyUserStatsToEntry(GameEntry ge)
        {
            if (ge == null) return;
            string key = GetStatKey(ge.Serial, ge.Title);
            GamePlayStat st;
            if (!string.IsNullOrEmpty(key) && _userState.stats != null && _userState.stats.TryGetValue(key, out st) && st != null)
            {
                ge.IsFavorite = st.favorite;
                ge.PlaySeconds = st.playSeconds;
                DateTime dt;
                if (!string.IsNullOrEmpty(st.lastPlayedUtc) &&
                    DateTime.TryParse(st.lastPlayedUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out dt))
                    ge.LastPlayedUtc = dt;
                else
                    ge.LastPlayedUtc = DateTime.MinValue;
            }
            else
            {
                ge.IsFavorite = false;
                ge.PlaySeconds = 0;
                ge.LastPlayedUtc = DateTime.MinValue;
            }
        }

        private void SortGames()
        {
            string mode = (_userState.sortBy ?? "az").ToLowerInvariant();
            _allGames.Sort((x, y) =>
            {
                if (mode == "recent")
                {
                    int cmpDt = y.LastPlayedUtc.CompareTo(x.LastPlayedUtc);
                    if (cmpDt != 0) return cmpDt;
                }
                else if (mode == "playtime")
                {
                    int cmpPt = y.PlaySeconds.CompareTo(x.PlaySeconds);
                    if (cmpPt != 0) return cmpPt;
                }
                if (x.IsFavorite != y.IsFavorite) return x.IsFavorite ? -1 : 1;
                if (x.IsInstalled != y.IsInstalled) return x.IsInstalled ? -1 : 1;
                return string.Compare(x.Title, y.Title, StringComparison.OrdinalIgnoreCase);
            });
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
                    if (rem != null && lv != null)
                    {
                        bool tagDiff = !string.IsNullOrEmpty(rem.Tag) && !string.IsNullOrEmpty(lv.tag) &&
                                       !string.Equals(rem.Tag, lv.tag, StringComparison.OrdinalIgnoreCase);
                        bool sizeDiff = (rem.Size > 0 && lv.size > 0 && rem.Size != lv.size);
                        bool timeDiff = false;
                        if (!string.IsNullOrEmpty(rem.UpdatedAt) && !string.IsNullOrEmpty(lv.updatedAt))
                        {
                            DateTime dtRem, dtLoc;
                            if (DateTime.TryParse(rem.UpdatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out dtRem) &&
                                DateTime.TryParse(lv.updatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out dtLoc))
                                timeDiff = (dtRem - dtLoc).TotalSeconds > 5;
                            else
                                timeDiff = !string.Equals(rem.UpdatedAt, lv.updatedAt, StringComparison.OrdinalIgnoreCase);
                        }
                        hasUpdate = tagDiff || sizeDiff || timeDiff;
                    }

                    Image banner = null;
                    foreach (var bn in new[] { "banner.jpg", "banner.png" })
                    {
                        string bp = Path.Combine(gd, bn);
                        if (File.Exists(bp)) { try { using (var tmp = Image.FromFile(bp)) banner = new Bitmap(tmp); } catch { } break; }
                    }

                    string foundIso = FindConfiguredOrFallbackIso(dir, m, js);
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
                        HasValidIso = !string.IsNullOrEmpty(foundIso) && File.Exists(foundIso),
                        ConfiguredIsoPath = foundIso,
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
                    ApplyUserStatsToEntry(ge);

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
                var availEntry = new GameEntry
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
                };
                ApplyUserStatsToEntry(availEntry);
                _allGames.Add(availEntry);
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
                var dynEntry = new GameEntry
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
                };
                ApplyUserStatsToEntry(dynEntry);
                _allGames.Add(dynEntry);
            }

            SortGames();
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
            int installed = 0, available = 0, updates = 0, favorites = 0, isoReady = 0;
            foreach (var g in _allGames)
            {
                if (g.IsFavorite) favorites++;
                if (g.IsInstalled)
                {
                    installed++;
                    if (g.HasValidIso) isoReady++;
                    if (g.HasUpdate) updates++;
                }
                else available++;

                if (_activeFilter == "favorites" && !g.IsFavorite) continue;
                if (_activeFilter == "installed" && !g.IsInstalled) continue;
                if (_activeFilter == "updates" && !(g.IsInstalled && g.HasUpdate)) continue;
                if (!string.IsNullOrEmpty(q) && !g.Title.ToLowerInvariant().Contains(q) && !g.Serial.ToLowerInvariant().Contains(q))
                    continue;
                _grid.Controls.Add(new GameCard(this, g, _gamesDir, () => { ScanGames(); RenderGrid(); }));
            }
            bool id = IsIndonesian;
            if (_fltAll != null) _fltAll.Text = (id ? "Semua (" : "All (") + _allGames.Count + ")";
            if (_fltFav != null) _fltFav.Text = (id ? "★ Favorit (" : "★ Favorites (") + favorites + ")";
            if (_fltInstalled != null) _fltInstalled.Text = (id ? "Terpasang (" : "Installed (") + installed + ")";
            if (_fltUpdates != null) _fltUpdates.Text = "Update (" + updates + ")";
            if (_sortBtn != null) _sortBtn.Text = GetSortButtonLabel();

            string summary = "Ricky_Dzm  •  " + AppVersion + "  •  " + installed + " game";
            if (!id && installed != 1) summary += "s";
            if (installed > 0) summary += " (" + isoReady + " ISO ✓)";
            if (available > 0) summary += "  •  " + available + (id ? " tersedia" : " available");
            if (updates > 0) summary += "  •  " + updates + (id || updates == 1 ? " update!" : " updates!");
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
