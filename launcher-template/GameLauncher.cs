using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Ps2NativeLauncher
{
    internal sealed class GameManifest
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

    internal sealed class UserSettings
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
    }

    internal enum DeviceKind { Keyboard, Mouse, Stick }

    internal sealed class DeviceBadge : Panel
    {
        public DeviceKind Kind { get; private set; }
        private bool _active;
        private string _title;
        private string _statusText;

        private static readonly Color GreenMain = Color.FromArgb(34, 197, 94);
        private static readonly Color GreenBg = Color.FromArgb(20, 44, 34);
        private static readonly Color IdleBg = Color.FromArgb(28, 33, 46);
        private static readonly Color IdleBorder = Color.FromArgb(56, 65, 86);
        private static readonly Color IdleFg = Color.FromArgb(148, 160, 180);

        public DeviceBadge(DeviceKind kind, string title)
        {
            Kind = kind;
            _title = title;
            _statusText = "Checking...";
            DoubleBuffered = true;
            Size = new Size(190, 48);
            Cursor = Cursors.Hand;
        }

        public void SetState(bool active, string statusText)
        {
            if (_active == active && _statusText == statusText) return;
            _active = active;
            _statusText = statusText;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Color.FromArgb(22, 26, 36));

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = RoundedRect(rect, 8))
            using (var bg = new SolidBrush(_active ? GreenBg : IdleBg))
            using (var border = new Pen(_active ? GreenMain : IdleBorder, _active ? 1.5f : 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            Color iconColor = _active ? GreenMain : IdleFg;
            DrawDeviceIcon(g, Kind, new Rectangle(11, 11, 26, 26), iconColor);

            // LED indicator dot (glowing green when active, dim gray when inactive)
            if (_active)
            {
                using (var glow = new SolidBrush(Color.FromArgb(70, 34, 197, 94)))
                    g.FillEllipse(glow, Width - 22, 8, 14, 14);
                using (var led = new SolidBrush(GreenMain))
                    g.FillEllipse(led, Width - 19, 11, 8, 8);
            }
            else
            {
                using (var led = new SolidBrush(Color.FromArgb(88, 96, 115)))
                    g.FillEllipse(led, Width - 19, 11, 8, 8);
            }

            using (var titleFont = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (var subFont = new Font("Segoe UI", 7.8f))
            using (var titleBr = new SolidBrush(Color.FromArgb(240, 244, 250)))
            using (var subBr = new SolidBrush(_active ? Color.FromArgb(134, 239, 172) : IdleFg))
            {
                g.DrawString(_title, titleFont, titleBr, 44, 7);
                g.DrawString(_statusText, subFont, subBr, 44, 25);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawDeviceIcon(Graphics g, DeviceKind kind, Rectangle box, Color c)
        {
            using (var pen = new Pen(c, 1.7f))
            using (var brush = new SolidBrush(c))
            {
                if (kind == DeviceKind.Keyboard)
                {
                    var body = new Rectangle(box.X + 1, box.Y + 5, box.Width - 2, box.Height - 10);
                    g.DrawRectangle(pen, body);
                    for (int row = 0; row < 2; row++)
                        for (int col = 0; col < 5; col++)
                            g.FillRectangle(brush, body.X + 3 + col * 4, body.Y + 4 + row * 4, 2, 2);
                    g.FillRectangle(brush, body.X + 5, body.Y + 12, body.Width - 10, 2);
                }
                else if (kind == DeviceKind.Mouse)
                {
                    var body = new Rectangle(box.X + 5, box.Y + 2, box.Width - 10, box.Height - 4);
                    using (var p = RoundedRect(body, 7)) g.DrawPath(pen, p);
                    g.DrawLine(pen, body.X + body.Width / 2, body.Y + 1, body.X + body.Width / 2, body.Y + 9);
                    g.DrawLine(pen, body.X + 1, body.Y + 9, body.Right - 1, body.Y + 9);
                    g.FillRectangle(brush, body.X + body.Width / 2 - 1, body.Y + 3, 2, 4);
                }
                else
                {
                    // Gamepad / Stick silhouette
                    g.DrawEllipse(pen, box.X + 1, box.Y + 7, 10, 12);
                    g.DrawEllipse(pen, box.Right - 11, box.Y + 7, 10, 12);
                    using (var fill = new SolidBrush(Color.FromArgb(30, c)))
                    {
                        g.FillRectangle(fill, box.X + 6, box.Y + 7, box.Width - 12, 10);
                    }
                    g.DrawLine(pen, box.X + 6, box.Y + 7, box.Right - 6, box.Y + 7);
                    g.DrawLine(pen, box.X + 7, box.Y + 16, box.Right - 7, box.Y + 16);
                    // D-pad & action dots
                    g.DrawLine(pen, box.X + 4, box.Y + 12, box.X + 8, box.Y + 12);
                    g.DrawLine(pen, box.X + 6, box.Y + 10, box.X + 6, box.Y + 14);
                    g.FillEllipse(brush, box.Right - 8, box.Y + 10, 2.5f, 2.5f);
                    g.FillEllipse(brush, box.Right - 5, box.Y + 12, 2.5f, 2.5f);
                }
            }
        }
    }

    internal static class NativeGamepad
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct XInputGamepad
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct XInputState
        {
            public uint dwPacketNumber;
            public XInputGamepad Gamepad;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JoyInfoEx
        {
            public int dwSize;
            public int dwFlags;
            public int dwXpos;
            public int dwYpos;
            public int dwZpos;
            public int dwRpos;
            public int dwUpos;
            public int dwVpos;
            public int dwButtons;
            public int dwButtonNumber;
            public int dwPOV;
            public int dwReserved1;
            public int dwReserved2;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState14(int dwUserIndex, out XInputState pState);

        [DllImport("xinput9_1_1.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState911(int dwUserIndex, out XInputState pState);

        [DllImport("winmm.dll")]
        private static extern int joyGetNumDevs();

        [DllImport("winmm.dll")]
        private static extern int joyGetPosEx(int uJoyID, ref JoyInfoEx pji);

        private static bool TryXInput(int index, out XInputState state)
        {
            try { return XInputGetState14(index, out state) == 0; }
            catch
            {
                try { return XInputGetState911(index, out state) == 0; }
                catch { state = default(XInputState); return false; }
            }
        }

        public static void Probe(out int connectedCount, out string summary, out bool inputPressed)
        {
            connectedCount = 0;
            inputPressed = false;
            var ports = new List<string>();

            for (int i = 0; i < 4; i++)
            {
                XInputState st;
                if (TryXInput(i, out st))
                {
                    connectedCount++;
                    ports.Add("P" + (i + 1));
                    var gp = st.Gamepad;
                    if (gp.wButtons != 0 || gp.bLeftTrigger > 30 || gp.bRightTrigger > 30 ||
                        Math.Abs((int)gp.sThumbLX) > 7000 || Math.Abs((int)gp.sThumbLY) > 7000 ||
                        Math.Abs((int)gp.sThumbRX) > 7000 || Math.Abs((int)gp.sThumbRY) > 7000)
                    {
                        inputPressed = true;
                    }
                }
            }

            if (connectedCount == 0)
            {
                try
                {
                    int max = Math.Min(4, joyGetNumDevs());
                    for (int id = 0; id < max; id++)
                    {
                        var info = new JoyInfoEx { dwSize = Marshal.SizeOf(typeof(JoyInfoEx)), dwFlags = 0xFF };
                        if (joyGetPosEx(id, ref info) == 0)
                        {
                            connectedCount++;
                            ports.Add("USB" + (id + 1));
                            if (info.dwButtons != 0 || (info.dwPOV != 65535 && info.dwPOV >= 0))
                                inputPressed = true;
                        }
                    }
                }
                catch { }
            }

            if (connectedCount > 0)
                summary = inputPressed ? "Input Active (" + string.Join(",", ports) + ")" : "Connected (" + string.Join(",", ports) + ")";
            else
                summary = "Not Connected";
        }
    }

    internal sealed class KeyActionDef
    {
        public string Key;
        public string Label;
        public string Group;
        public string DefaultVal;
        public KeyActionDef(string key, string label, string group, string defVal)
        { Key = key; Label = label; Group = group; DefaultVal = defVal; }
    }

    internal sealed class LauncherForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static readonly Color BgDark = Color.FromArgb(16, 19, 27);
        private static readonly Color HeaderBg = Color.FromArgb(22, 26, 36);
        private static readonly Color CardBg = Color.FromArgb(27, 32, 44);
        private static readonly Color CardBorder = Color.FromArgb(46, 54, 74);
        private static readonly Color InputBg = Color.FromArgb(37, 43, 59);
        private static readonly Color Accent = Color.FromArgb(47, 128, 237);
        private static readonly Color AccentHover = Color.FromArgb(70, 148, 252);
        private static readonly Color TextMain = Color.FromArgb(242, 246, 252);
        private static readonly Color TextMuted = Color.FromArgb(156, 168, 190);
        private static readonly Color OkGreen = Color.FromArgb(72, 199, 142);
        private static readonly Color WarnOrange = Color.FromArgb(245, 166, 35);

        private static readonly KeyActionDef[] KeyActions =
        {
            new KeyActionDef("cross", "Cross (X) - Jump / Confirm", "Face Buttons", "Space, Enter, Keypad Enter"),
            new KeyActionDef("circle", "Circle (O) - Heavy / Confirm JP", "Face Buttons", "E, Middle Mouse"),
            new KeyActionDef("square", "Square ([]) - Light Attack", "Face Buttons", "Left Mouse"),
            new KeyActionDef("triangle", "Triangle (/\\) - Special / Back", "Face Buttons", "Right Mouse"),
            new KeyActionDef("left_up", "Left Stick Up (Move)", "Movement (Left Stick)", "W"),
            new KeyActionDef("left_down", "Left Stick Down (Move)", "Movement (Left Stick)", "S"),
            new KeyActionDef("left_left", "Left Stick Left (Move)", "Movement (Left Stick)", "A"),
            new KeyActionDef("left_right", "Left Stick Right (Move)", "Movement (Left Stick)", "D"),
            new KeyActionDef("right_up", "Right Stick Up (Camera)", "Camera (Right Stick)", "I"),
            new KeyActionDef("right_down", "Right Stick Down (Camera)", "Camera (Right Stick)", "K"),
            new KeyActionDef("right_left", "Right Stick Left (Camera)", "Camera (Right Stick)", "J"),
            new KeyActionDef("right_right", "Right Stick Right (Camera)", "Camera (Right Stick)", "L"),
            new KeyActionDef("dpad_up", "D-Pad Up", "D-Pad", "Up"),
            new KeyActionDef("dpad_down", "D-Pad Down", "D-Pad", "Down"),
            new KeyActionDef("dpad_left", "D-Pad Left", "D-Pad", "Left"),
            new KeyActionDef("dpad_right", "D-Pad Right", "D-Pad", "Right"),
            new KeyActionDef("l1", "L1 (Block / Guard)", "Shoulders & Sticks", "Left Shift, Mouse X2"),
            new KeyActionDef("r1", "R1 (Lock / Action)", "Shoulders & Sticks", "F"),
            new KeyActionDef("l2", "L2 (Skill / Item)", "Shoulders & Sticks", "Q"),
            new KeyActionDef("r2", "R2 (Sub-Action)", "Shoulders & Sticks", "R"),
            new KeyActionDef("l3", "L3 (Left Stick Click)", "Shoulders & Sticks", "X"),
            new KeyActionDef("r3", "R3 (Right Stick Click)", "Shoulders & Sticks", "C"),
            new KeyActionDef("start", "Start (Pause)", "System", "Esc"),
            new KeyActionDef("select", "Select (Map / Menu)", "System", "Tab, Backspace"),
            new KeyActionDef("roll", "Roll Modifier", "Special Combos", "Left Ctrl, Mouse X1"),
            new KeyActionDef("rage", "Rage (L3 + R3)", "Special Combos", "V")
        };

        private readonly string _baseDir;
        private readonly string _settingsPath;
        private readonly GameManifest _manifest;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private DeviceBadge _kbBadge;
        private DeviceBadge _mouseBadge;
        private DeviceBadge _stickBadge;
        private Timer _pollTimer;
        private DateTime _lastKeyTime = DateTime.MinValue;
        private DateTime _lastMouseTime = DateTime.MinValue;

        private Button _tabPlayBtn;
        private Button _tabControlsBtn;
        private Button _tabCheatsBtn;
        private Panel _playPage;
        private Panel _controlsPage;
        private Panel _cheatsPage;

        // Play & Graphics tab controls
        private TextBox _isoBox;
        private Label _isoStatus;
        private CheckBox _wideChk;
        private CheckBox _fullChk;
        private ComboBox _videoBox;
        private ComboBox _backendBox;
        private ComboBox _scaleBox;
        private ComboBox _sharpBox;
        private ComboBox _lookBox;
        private CheckBox _mipChk;
        private CheckBox _deintChk;
        private CheckBox _hwChk;
        private ComboBox _speedBox;
        private ComboBox _paceBox;
        private CheckBox _patchChk;
        private CheckBox _multitapChk;
        private Button _playBtn;
        private Label _statusLbl;

        // Controls & Keymap tab controls
        private ListView _keyList;
        private Label _remapPromptLbl;
        private ComboBox _mouseStickBox;
        private ComboBox _mouseInvertBox;
        private NumericUpDown _mouseSpeedNum;
        private NumericUpDown _mouseDeadNum;
        private Label _stickLiveLbl;
        private Button _captureBtn;
        private Button _clearKeyBtn;
        private bool _capturing;
        private int _captureRow = -1;
        private readonly Dictionary<string, string> _keyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Cheats tab controls (game\cheats.pnach + game\cheats_disabled.txt)
        private sealed class CheatSection
        {
            public string Name;
            public bool Enabled;
            public List<string> Lines = new List<string>();
        }
        private CheckedListBox _cheatList;
        private TextBox _cheatNameBox;
        private TextBox _cheatCodeBox;
        private Label _cheatInfoLbl;
        private readonly List<CheatSection> _cheats = new List<CheatSection>();
        private bool _loadingCheats;

        private LauncherForm(string baseDir, GameManifest manifest)
        {
            _baseDir = baseDir;
            _manifest = manifest;
            _settingsPath = Path.Combine(_baseDir, "launcher_settings.json");

            Text = string.IsNullOrWhiteSpace(manifest.title) ? "PS2 Native Game Launcher" : manifest.title + " - Launcher";
            try
            {
                string gameIcon = Path.Combine(_baseDir, manifest.gameDir ?? "game", "icon.ico");
                if (File.Exists(gameIcon)) Icon = new Icon(gameIcon);
                else Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch { }
            ClientSize = new Size(860, 720);
            MinimumSize = new Size(840, 700);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;

            BuildUi();
            LoadSettings();
            LoadKeysIni();
            LoadCheats();
            RefreshIsoStatus();
            StartDevicePolling();
        }

        private void BuildUi()
        {
            // Header with Title + Live Device Indicators
            var header = new Panel { Dock = DockStyle.Top, Height = 114, BackColor = HeaderBg };
            var titleLbl = new Label
            {
                Text = string.IsNullOrWhiteSpace(_manifest.title) ? "PS2 Native PC Port" : _manifest.title,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 16.5f, FontStyle.Bold),
                ForeColor = TextMain,
                AutoSize = true,
                Location = new Point(22, 10)
            };
            var subText = "Native PS2-to-PC Port  |  Bring Your Own Disc";
            if (!string.IsNullOrWhiteSpace(_manifest.serial)) subText += "  |  " + _manifest.serial;
            var subLbl = new Label
            {
                Text = subText,
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(24, 42)
            };
            header.Controls.Add(titleLbl);
            header.Controls.Add(subLbl);

            // Navigation Tabs
            _tabPlayBtn = CreateTabButton("Play & Graphics", 22, 66, 116);
            _tabControlsBtn = CreateTabButton("Controls & Keymap", 144, 66, 132);
            _tabCheatsBtn = CreateTabButton("Cheats", 282, 66, 84);
            _tabPlayBtn.Click += (s, e) => SwitchTab(0);
            _tabControlsBtn.Click += (s, e) => SwitchTab(1);
            _tabCheatsBtn.Click += (s, e) => SwitchTab(2);
            header.Controls.Add(_tabPlayBtn);
            header.Controls.Add(_tabControlsBtn);
            header.Controls.Add(_tabCheatsBtn);

            // Live Input Device Indicators (Keyboard, Mouse, Stick)
            _kbBadge = new DeviceBadge(DeviceKind.Keyboard, "Keyboard") { Location = new Point(376, 56), Size = new Size(150, 48) };
            _mouseBadge = new DeviceBadge(DeviceKind.Mouse, "Mouse") { Location = new Point(534, 56), Size = new Size(150, 48) };
            _stickBadge = new DeviceBadge(DeviceKind.Stick, "Stick / Pad") { Location = new Point(692, 56), Size = new Size(150, 48) };
            _kbBadge.Click += (s, e) => SwitchTab(1);
            _mouseBadge.Click += (s, e) => SwitchTab(1);
            _stickBadge.Click += (s, e) => SwitchTab(1);
            header.Controls.Add(_kbBadge);
            header.Controls.Add(_mouseBadge);
            header.Controls.Add(_stickBadge);

            var sep = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = CardBorder };
            header.Controls.Add(sep);
            Controls.Add(header);

            // Footer Bar (always visible)
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 82, BackColor = HeaderBg };
            var fSep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = CardBorder };
            footer.Controls.Add(fSep);

            var hotkeyLbl = new Label
            {
                Text = "In-Game Hotkeys:   F1 Quick Menu   |   F2 Picture Style   |   F5 Quick Save   |   F8 Quick Load   |   F11 Fullscreen",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                Location = new Point(22, 10)
            };
            footer.Controls.Add(hotkeyLbl);

            var openBtn = CreateSecondaryButton("Open Saves", 22, 34, 118, 36);
            openBtn.Click += (s, e) => OpenSavesFolder();
            footer.Controls.Add(openBtn);

            var folderBtn = CreateSecondaryButton("Game Folder", 148, 34, 118, 36);
            folderBtn.Click += (s, e) => OpenFolder(_baseDir);
            footer.Controls.Add(folderBtn);

            _statusLbl = new Label
            {
                Text = "Ready",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.8f),
                AutoSize = true,
                Location = new Point(280, 44)
            };
            footer.Controls.Add(_statusLbl);

            _playBtn = new Button
            {
                Text = "PLAY GAME",
                Location = new Point(628, 30),
                Size = new Size(210, 42),
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _playBtn.FlatAppearance.BorderSize = 0;
            _playBtn.MouseEnter += (s, e) => _playBtn.BackColor = AccentHover;
            _playBtn.MouseLeave += (s, e) => _playBtn.BackColor = Accent;
            _playBtn.Click += (s, e) => LaunchGame();
            footer.Controls.Add(_playBtn);
            Controls.Add(footer);

            // Content Host
            var body = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            Controls.Add(body);
            body.BringToFront();

            BuildPlayPage(body);
            BuildControlsPage(body);
            BuildCheatsPage(body);
            SwitchTab(0);
        }

        private void BuildPlayPage(Control parent)
        {
            _playPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };

            // Card 1: Disc Image
            var discCard = CreateCard(22, 16, 816, 104, "PS2 Game Disc Image (.iso / .bin / .chd)");
            _isoBox = new TextBox
            {
                Location = new Point(16, 36), Width = 674, Height = 28,
                BackColor = InputBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true,
                Font = new Font("Segoe UI", 9.5f)
            };
            var browseBtn = CreateSecondaryButton("Browse ISO...", 700, 34, 100, 29);
            browseBtn.Click += (s, e) => BrowseIso();
            _isoStatus = new Label { Location = new Point(16, 72), AutoSize = true, Font = new Font("Segoe UI", 8.8f), UseMnemonic = false };
            discCard.Controls.Add(_isoBox);
            discCard.Controls.Add(browseBtn);
            discCard.Controls.Add(_isoStatus);
            _playPage.Controls.Add(discCard);

            // Card 2: Display & Graphics
            var gfxCard = CreateCard(22, 134, 816, 234, "Display & Graphics Quality");
            AddLabel(gfxCard, "GPU Renderer:", 16, 42);
            _backendBox = AddCombo(gfxCard, 165, 38, 215, new[] { "Auto (DX12 -> Vulkan)", "Direct3D 12", "Vulkan" });
            AddLabel(gfxCard, "Internal Resolution:", 420, 42);
            _scaleBox = AddCombo(gfxCard, 578, 38, 222, new[] { "1x (Native PS2)", "2x (HD - Fastest)", "3x (Full HD+ - Smooth)", "4x (4K - Heavy GPU)" });

            AddLabel(gfxCard, "2D / UI Sharpness:", 16, 84);
            _sharpBox = AddCombo(gfxCard, 165, 80, 215, new[] { "Soft", "Sharp (Default)", "Sharpest" });
            AddLabel(gfxCard, "Picture Style (F2):", 420, 84);
            _lookBox = AddCombo(gfxCard, 578, 80, 222, new[] { "(Keep keys.ini)", "sharp_edges", "sharp", "crisp", "crisp_edges", "soft", "soft_edges" });

            AddLabel(gfxCard, "Video Region:", 16, 126);
            _videoBox = AddCombo(gfxCard, 165, 122, 215, new[] { "Auto", "NTSC (60 Hz)", "PAL (50 Hz)" });

            _wideChk = AddCheck(gfxCard, "Widescreen (16:9)", 420, 124, true);
            _fullChk = AddCheck(gfxCard, "Fullscreen (F11)", 620, 124, false);

            _mipChk = AddCheck(gfxCard, "Mipmapping", 16, 172, true);
            _deintChk = AddCheck(gfxCard, "Deinterlacing", 165, 172, true);
            _hwChk = AddCheck(gfxCard, "Experimental HW Draw", 330, 172, false);
            _patchChk = AddCheck(gfxCard, "Apply Patches (patches.txt)", 578, 172, true);

            AddHint(gfxCard, "Tip: 2x-3x stays locked 60 FPS with clean audio; 4x (4K) needs heavy GPU and may slow down during intense FX.", 16, 204);
            _playPage.Controls.Add(gfxCard);

            // Card 3: Performance & Players
            var perfCard = CreateCard(22, 382, 816, 124, "Performance, FPS & Multiplayer");
            AddLabel(perfCard, "EE CPU Speed:", 16, 42);
            _speedBox = AddCombo(perfCard, 165, 38, 215, new[] { "100% (Console)", "150%", "200% (60fps Boost)", "300%", "400%" });
            AddLabel(perfCard, "Frame Pace:", 420, 42);
            _paceBox = AddCombo(perfCard, 578, 38, 222, new[] { "Default (60 Hz Synced)", "30 FPS (Console)", "60 FPS / Off", "120 FPS (Turbo 2x)", "240 FPS (Turbo 4x)", "Unlimited (Turbo)", "Audio Paced" });
            _multitapChk = AddCheck(perfCard, "Enable Multitap (up to 4 Sticks on Port 1)", 16, 86, false);
            AddHint(perfCard, "Tip: Default/60Hz + NVIDIA Smooth Motion = 120Hz+ synced.", 420, 88);
            _playPage.Controls.Add(perfCard);

            parent.Controls.Add(_playPage);
        }

        private void BuildControlsPage(Control parent)
        {
            _controlsPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };

            // Left: Keyboard & Mouse Keymap (edits game\keys.ini)
            var kmCard = CreateCard(22, 16, 510, 490, "Keyboard & Mouse Keymap (game\\keys.ini)");

            _keyList = new ListView
            {
                Location = new Point(14, 38),
                Size = new Size(482, 316),
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 8.8f)
            };
            _keyList.Columns.Add("PS2 Action", 220);
            _keyList.Columns.Add("Assigned Key / Mouse", 238);
            _keyList.DoubleClick += (s, e) => BeginKeyCapture();
            _keyList.SelectedIndexChanged += (s, e) => UpdateCaptureButtons();
            kmCard.Controls.Add(_keyList);

            _remapPromptLbl = new Label
            {
                Text = "Select an action and click 'Remap Key/Mouse' (or double-click a row).",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                Location = new Point(14, 362)
            };
            kmCard.Controls.Add(_remapPromptLbl);

            _captureBtn = CreateSecondaryButton("Remap Key / Mouse", 14, 388, 152, 32);
            _captureBtn.Click += (s, e) => BeginKeyCapture();
            kmCard.Controls.Add(_captureBtn);

            _clearKeyBtn = CreateSecondaryButton("Set None", 174, 388, 92, 32);
            _clearKeyBtn.Click += (s, e) => ClearSelectedKey();
            kmCard.Controls.Add(_clearKeyBtn);

            var resetBtn = CreateSecondaryButton("Reset Defaults", 274, 388, 114, 32);
            resetBtn.Click += (s, e) => ResetDefaultKeys();
            kmCard.Controls.Add(resetBtn);

            var saveKmBtn = CreateSecondaryButton("Save keys.ini", 396, 388, 100, 32);
            saveKmBtn.Click += (s, e) => { SaveKeysIni(); _statusLbl.Text = "Saved game\\keys.ini"; };
            kmCard.Controls.Add(saveKmBtn);

            // Mouse-as-Stick settings row
            AddLabel(kmCard, "Mouse Stick:", 14, 436);
            _mouseStickBox = AddCombo(kmCard, 96, 432, 74, new[] { "off", "left", "right" });
            AddLabel(kmCard, "Speed:", 178, 436);
            _mouseSpeedNum = new NumericUpDown
            {
                Location = new Point(226, 432), Width = 54, DecimalPlaces = 1, Increment = 0.2m, Minimum = 0.1m, Maximum = 10.0m, Value = 1.0m,
                BackColor = InputBg, ForeColor = TextMain
            };
            kmCard.Controls.Add(_mouseSpeedNum);
            AddLabel(kmCard, "Invert:", 288, 436);
            _mouseInvertBox = AddCombo(kmCard, 332, 432, 64, new[] { "off", "x", "y", "both" });
            AddLabel(kmCard, "DZ%:", 404, 436);
            _mouseDeadNum = new NumericUpDown
            {
                Location = new Point(442, 432), Width = 54, Minimum = 0, Maximum = 90, Value = 0,
                BackColor = InputBg, ForeColor = TextMain
            };
            kmCard.Controls.Add(_mouseDeadNum);
            _mouseStickBox.SelectedIndexChanged += (s, e) => SaveKeysIni();
            _mouseInvertBox.SelectedIndexChanged += (s, e) => SaveKeysIni();
            _mouseSpeedNum.ValueChanged += (s, e) => SaveKeysIni();
            _mouseDeadNum.ValueChanged += (s, e) => SaveKeysIni();

            AddHint(kmCard, "Reserved in-game keys (cannot bind): F1, F2, F5, F8, F9, F11.", 14, 464);
            _controlsPage.Controls.Add(kmCard);

            // Right: Stick / Gamepad Layout & Live Status
            var stickCard = CreateCard(544, 16, 294, 490, "Stick / Gamepad Mapping");
            _stickLiveLbl = new Label
            {
                Text = "Status: Checking...",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(266, 36),
                Location = new Point(14, 38)
            };
            stickCard.Controls.Add(_stickLiveLbl);

            var padMap = new TextBox
            {
                Location = new Point(14, 80),
                Size = new Size(266, 354),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.8f),
                Text =
                    "Stick auto-detected via SDL2!\r\n" +
                    "(XInput / DualShock / USB Pad)\r\n\r\n" +
                    "PS2 Button   <->  Controller\r\n" +
                    "----------------------------\r\n" +
                    "Cross  (X)   <->  A / Cross\r\n" +
                    "Circle (O)   <->  B / Circle\r\n" +
                    "Square ([])  <->  X / Square\r\n" +
                    "Triangle(/\\) <->  Y / Triangle\r\n" +
                    "L1 / R1      <->  LB / RB\r\n" +
                    "L2 / R2      <->  LT / RT\r\n" +
                    "L3 / R3      <->  LS / RS Click\r\n" +
                    "Left Stick   <->  Move\r\n" +
                    "Right Stick  <->  Camera\r\n" +
                    "D-Pad        <->  D-Pad\r\n" +
                    "Select/Start <->  Back / Start\r\n\r\n" +
                    "Quick Menu on Stick:\r\n" +
                    "  Hold Select + Start\r\n" +
                    "  or press Guide / PS button\r\n\r\n" +
                    "Player 1 uses Keyboard + Stick 1.\r\n" +
                    "Stick 2 automatically maps P2."
            };
            stickCard.Controls.Add(padMap);

            AddHint(stickCard, "Plug in a controller: Stick LED turns GREEN.", 14, 444);
            _controlsPage.Controls.Add(stickCard);

            parent.Controls.Add(_controlsPage);
        }

        private void BuildCheatsPage(Control parent)
        {
            _cheatsPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };

            var listCard = CreateCard(22, 16, 404, 490, "Active Cheats (game\\cheats.pnach)");
            _cheatList = new CheckedListBox
            {
                Location = new Point(14, 40),
                Size = new Size(376, 360),
                CheckOnClick = true,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f)
            };
            _cheatList.ItemCheck += (s, e) =>
            {
                if (_loadingCheats) return;
                BeginInvoke((Action)(() =>
                {
                    if (e.Index >= 0 && e.Index < _cheats.Count)
                    {
                        _cheats[e.Index].Enabled = _cheatList.GetItemChecked(e.Index);
                        SaveCheats();
                    }
                }));
            };
            _cheatList.SelectedIndexChanged += (s, e) => ShowSelectedCheat();
            listCard.Controls.Add(_cheatList);

            var enAllBtn = CreateSecondaryButton("Enable All", 14, 412, 92, 32);
            enAllBtn.Click += (s, e) => SetAllCheats(true);
            var disAllBtn = CreateSecondaryButton("Disable All", 112, 412, 92, 32);
            disAllBtn.Click += (s, e) => SetAllCheats(false);
            var impBtn = CreateSecondaryButton("Import .pnach", 210, 412, 102, 32);
            impBtn.Click += (s, e) => ImportPnachFile();
            var delBtn = CreateSecondaryButton("Delete", 318, 412, 72, 32);
            delBtn.Click += (s, e) => DeleteSelectedCheat();
            listCard.Controls.Add(enAllBtn);
            listCard.Controls.Add(disAllBtn);
            listCard.Controls.Add(impBtn);
            listCard.Controls.Add(delBtn);

            AddHint(listCard, "Cheats can also be toggled live in-game via F1 -> Cheats.", 14, 456);
            _cheatsPage.Controls.Add(listCard);

            var addCard = CreateCard(438, 16, 400, 490, "Add / Edit Cheat (PNACH or Raw PS2 Hex)");
            AddLabel(addCard, "Cheat Name:", 14, 42);
            _cheatNameBox = new TextBox
            {
                Location = new Point(14, 66), Width = 372, Height = 26,
                BackColor = InputBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle
            };
            addCard.Controls.Add(_cheatNameBox);

            AddLabel(addCard, "Cheat Code Lines (patch=1,EE,... OR XXXXXXXX YYYYYYYY):", 14, 102);
            _cheatCodeBox = new TextBox
            {
                Location = new Point(14, 126),
                Size = new Size(372, 232),
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };
            addCard.Controls.Add(_cheatCodeBox);

            _cheatInfoLbl = new Label
            {
                Text = "Supports 0/1/2 RAM writes, 4-type serial unlocks, and D/E conditionals.",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.3f),
                AutoSize = true,
                Location = new Point(14, 368)
            };
            addCard.Controls.Add(_cheatInfoLbl);

            var addBtn = new Button
            {
                Text = "Save / Add Cheat",
                Location = new Point(14, 402),
                Size = new Size(180, 36),
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            addBtn.FlatAppearance.BorderSize = 0;
            addBtn.Click += (s, e) => AddOrUpdateCheat();
            addCard.Controls.Add(addBtn);

            var clearBtn = CreateSecondaryButton("Clear Form", 204, 402, 110, 36);
            clearBtn.Click += (s, e) => { _cheatNameBox.Text = ""; _cheatCodeBox.Text = ""; };
            addCard.Controls.Add(clearBtn);

            AddHint(addCard, "Note: RAM cheats apply live; code hooks need static build.", 14, 456);
            _cheatsPage.Controls.Add(addCard);

            parent.Controls.Add(_cheatsPage);
        }

        private Button CreateTabButton(string text, int x, int y, int w)
        {
            var b = new Button
            {
                Text = text, UseMnemonic = false, Location = new Point(x, y), Size = new Size(w, 34),
                FlatStyle = FlatStyle.Flat, BackColor = CardBg, ForeColor = TextMain,
                Font = new Font("Segoe UI", 8.6f, FontStyle.Bold), Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = CardBorder;
            return b;
        }

        private void SwitchTab(int idx)
        {
            CancelKeyCapture();
            _playPage.Visible = idx == 0;
            _controlsPage.Visible = idx == 1;
            _cheatsPage.Visible = idx == 2;
            _tabPlayBtn.BackColor = idx == 0 ? Accent : CardBg;
            _tabControlsBtn.BackColor = idx == 1 ? Accent : CardBg;
            _tabCheatsBtn.BackColor = idx == 2 ? Accent : CardBg;
            if (idx == 2) LoadCheats();
        }

        private Panel CreateCard(int x, int y, int w, int h, string heading)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = CardBg };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder))
                    e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            var lbl = new Label { Text = heading, UseMnemonic = false, ForeColor = Color.FromArgb(130, 184, 255), Font = new Font("Segoe UI", 9.8f, FontStyle.Bold), AutoSize = true, Location = new Point(14, 10) };
            p.Controls.Add(lbl);
            return p;
        }

        private static void AddLabel(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label { Text = text, UseMnemonic = false, ForeColor = TextMain, AutoSize = true, Location = new Point(x, y) });
        }

        private static void AddHint(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label { Text = text, UseMnemonic = false, ForeColor = TextMuted, Font = new Font("Segoe UI", 8.3f), AutoSize = true, Location = new Point(x, y) });
        }

        private static ComboBox AddCombo(Control parent, int x, int y, int w, string[] items)
        {
            var cb = new ComboBox
            {
                Location = new Point(x, y), Width = w, DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = InputBg, ForeColor = TextMain, FlatStyle = FlatStyle.Flat
            };
            cb.Items.AddRange(items);
            cb.SelectedIndex = 0;
            parent.Controls.Add(cb);
            return cb;
        }

        private static CheckBox AddCheck(Control parent, string text, int x, int y, bool checkedVal)
        {
            var chk = new CheckBox { Text = text, UseMnemonic = false, Location = new Point(x, y), AutoSize = true, ForeColor = TextMain, Checked = checkedVal };
            parent.Controls.Add(chk);
            return chk;
        }

        private static Button CreateSecondaryButton(string text, int x, int y, int w, int h)
        {
            var b = new Button
            {
                Text = text, Location = new Point(x, y), Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat, BackColor = InputBg, ForeColor = TextMain, Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(68, 78, 104);
            return b;
        }

        private void StartDevicePolling()
        {
            UpdateDeviceIndicators();
            _pollTimer = new Timer { Interval = 450 };
            _pollTimer.Tick += (s, e) => UpdateDeviceIndicators();
            _pollTimer.Start();
        }

        private void UpdateDeviceIndicators()
        {
            int stickCount;
            string stickSummary;
            bool stickActive;
            NativeGamepad.Probe(out stickCount, out stickSummary, out stickActive);

            bool kbFresh = (DateTime.UtcNow - _lastKeyTime).TotalSeconds < 3.0;
            bool mouseFresh = (DateTime.UtcNow - _lastMouseTime).TotalSeconds < 3.0;
            bool mousePresent = SystemInformation.MousePresent;

            _kbBadge.SetState(true, kbFresh ? "Active" : "Ready");
            _mouseBadge.SetState(mousePresent, mousePresent ? (mouseFresh ? "Active" : "Ready") : "Missing");
            _stickBadge.SetState(stickCount > 0, stickSummary);

            if (_stickLiveLbl != null)
            {
                _stickLiveLbl.Text = stickCount > 0 ? "Stick Status: " + stickSummary : "Stick Status: Not Connected (Using Keyboard/Mouse)";
                _stickLiveLbl.ForeColor = stickCount > 0 ? OkGreen : TextMuted;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            _lastKeyTime = DateTime.UtcNow;
            if (_capturing && _controlsPage.Visible)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape && (ModifierKeys & Keys.Shift) == 0)
                {
                    // Esc can be bound if not cancelled? Wait: let Right-Click or Esc+Shift cancel, or allow Esc via dedicated button?
                    // Better: Shift+Esc cancels capture so Esc itself can still be bound to Start!
                }
                string name = ToKeymapName(e);
                if (!string.IsNullOrEmpty(name)) AssignCapturedInput(name);
                return;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            _lastMouseTime = DateTime.UtcNow;
            if (_capturing && _controlsPage.Visible)
            {
                string name = ToMouseName(e.Button);
                if (!string.IsNullOrEmpty(name))
                {
                    AssignCapturedInput(name);
                    return;
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _lastMouseTime = DateTime.UtcNow;
            if (_capturing && _controlsPage.Visible)
            {
                AssignCapturedInput(e.Delta > 0 ? "Wheel Up" : "Wheel Down");
                return;
            }
            base.OnMouseWheel(e);
        }

        private void BeginKeyCapture()
        {
            if (_keyList.SelectedIndices.Count == 0) return;
            _captureRow = _keyList.SelectedIndices[0];
            _capturing = true;
            _remapPromptLbl.Text = "PRESS ANY KEY OR MOUSE BUTTON (Left/Right/Middle/Side/Wheel) for: " + KeyActions[_captureRow].Label;
            _remapPromptLbl.ForeColor = WarnOrange;
            _captureBtn.Text = "Waiting input...";
            Focus();
        }

        private void CancelKeyCapture()
        {
            if (!_capturing) return;
            _capturing = false;
            _captureRow = -1;
            _remapPromptLbl.Text = "Select an action and click 'Remap Key/Mouse' (or double-click a row).";
            _remapPromptLbl.ForeColor = TextMuted;
            _captureBtn.Text = "Remap Key / Mouse";
        }

        private void AssignCapturedInput(string inputName)
        {
            if (IsReservedHotkey(inputName))
            {
                _remapPromptLbl.Text = inputName + " is reserved for the runtime (F1/F2/F5/F8/F9/F11). Pick another key.";
                _remapPromptLbl.ForeColor = WarnOrange;
                return;
            }
            if (_captureRow >= 0 && _captureRow < KeyActions.Length)
            {
                var act = KeyActions[_captureRow];
                _keyMap[act.Key] = inputName;
                RefreshKeyList(_captureRow);
                SaveKeysIni();
                _remapPromptLbl.Text = "Bound [" + act.Label + "] -> " + inputName + " (saved to keys.ini)";
                _remapPromptLbl.ForeColor = OkGreen;
            }
            _capturing = false;
            _captureRow = -1;
            _captureBtn.Text = "Remap Key / Mouse";
        }

        private void ClearSelectedKey()
        {
            CancelKeyCapture();
            if (_keyList.SelectedIndices.Count == 0) return;
            int idx = _keyList.SelectedIndices[0];
            _keyMap[KeyActions[idx].Key] = "none";
            RefreshKeyList(idx);
            SaveKeysIni();
            _remapPromptLbl.Text = "Cleared [" + KeyActions[idx].Label + "] -> none";
            _remapPromptLbl.ForeColor = TextMuted;
        }

        private void ResetDefaultKeys()
        {
            CancelKeyCapture();
            foreach (var a in KeyActions) _keyMap[a.Key] = a.DefaultVal;
            SelectText(_mouseStickBox, "off");
            SelectText(_mouseInvertBox, "off");
            _mouseSpeedNum.Value = 1.0m;
            _mouseDeadNum.Value = 0;
            RefreshKeyList(0);
            SaveKeysIni();
            _remapPromptLbl.Text = "Restored default Keyboard & Mouse keymap.";
            _remapPromptLbl.ForeColor = OkGreen;
        }

        private void UpdateCaptureButtons()
        {
            bool hasSel = _keyList.SelectedIndices.Count > 0;
            _captureBtn.Enabled = hasSel;
            _clearKeyBtn.Enabled = hasSel;
        }

        private static bool IsReservedHotkey(string name)
        {
            return name == "F1" || name == "F2" || name == "F5" || name == "F8" || name == "F9" || name == "F11";
        }

        private static string ToMouseName(MouseButtons btn)
        {
            switch (btn)
            {
                case MouseButtons.Left: return "Left Mouse";
                case MouseButtons.Right: return "Right Mouse";
                case MouseButtons.Middle: return "Middle Mouse";
                case MouseButtons.XButton1: return "Mouse X1";
                case MouseButtons.XButton2: return "Mouse X2";
                default: return string.Empty;
            }
        }

        private static string ToKeymapName(KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            if (k == Keys.LShiftKey || k == Keys.ShiftKey) return "Left Shift";
            if (k == Keys.RShiftKey) return "Right Shift";
            if (k == Keys.LControlKey || k == Keys.ControlKey) return "Left Ctrl";
            if (k == Keys.RControlKey) return "Right Ctrl";
            if (k == Keys.LMenu || k == Keys.Menu) return "Left Alt";
            if (k == Keys.RMenu) return "Right Alt";
            if (k == Keys.Return) return "Enter";
            if (k == Keys.Escape) return "Esc";
            if (k == Keys.Back) return "Backspace";
            if (k == Keys.Space) return "Space";
            if (k == Keys.Tab) return "Tab";
            if (k == Keys.Up) return "Up";
            if (k == Keys.Down) return "Down";
            if (k == Keys.Left) return "Left";
            if (k == Keys.Right) return "Right";
            if (k == Keys.Delete) return "Delete";
            if (k == Keys.Insert) return "Insert";
            if (k == Keys.PageUp) return "PageUp";
            if (k == Keys.PageDown) return "PageDown";
            if (k == Keys.Home) return "Home";
            if (k == Keys.End) return "End";
            if (k == Keys.Oemcomma) return "Comma";
            if (k == Keys.OemPeriod) return "Period";
            if (k == Keys.OemMinus) return "Minus";
            if (k == Keys.Oemplus) return "Equals";
            if (k >= Keys.D0 && k <= Keys.D9) return ((char)('0' + (k - Keys.D0))).ToString();
            if (k >= Keys.A && k <= Keys.Z) return k.ToString();
            if (k >= Keys.F1 && k <= Keys.F12) return k.ToString();
            return string.Empty;
        }

        private void LoadKeysIni()
        {
            foreach (var a in KeyActions) _keyMap[a.Key] = a.DefaultVal;
            string keysPath = Path.Combine(ResolveSafe(_manifest.gameDir ?? "game"), "keys.ini");
            if (File.Exists(keysPath))
            {
                try
                {
                    foreach (string raw in File.ReadAllLines(keysPath, Encoding.UTF8))
                    {
                        string line = raw.Split('#')[0].Trim();
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string v = line.Substring(eq + 1).Trim();
                        if (_keyMap.ContainsKey(k)) _keyMap[k] = v;
                        else if (k == "mouse_stick") SelectText(_mouseStickBox, v);
                        else if (k == "mouse_invert") SelectText(_mouseInvertBox, v);
                        else if (k == "mouse_speed") { decimal d; if (decimal.TryParse(v, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d)) _mouseSpeedNum.Value = Math.Max(0.1m, Math.Min(10.0m, d)); }
                        else if (k == "mouse_deadzone") { decimal d; if (decimal.TryParse(v, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out d)) _mouseDeadNum.Value = Math.Max(0m, Math.Min(90m, d)); }
                    }
                }
                catch { }
            }
            RefreshKeyList(0);
        }

        private void RefreshKeyList(int selectIdx)
        {
            _keyList.BeginUpdate();
            _keyList.Items.Clear();
            foreach (var a in KeyActions)
            {
                var item = new ListViewItem(a.Label);
                item.SubItems.Add(_keyMap.ContainsKey(a.Key) ? _keyMap[a.Key] : a.DefaultVal);
                _keyList.Items.Add(item);
            }
            if (selectIdx >= 0 && selectIdx < _keyList.Items.Count)
            {
                _keyList.Items[selectIdx].Selected = true;
                _keyList.Items[selectIdx].EnsureVisible();
            }
            _keyList.EndUpdate();
            UpdateCaptureButtons();
        }

        private void SaveKeysIni()
        {
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            if (string.IsNullOrEmpty(gameDir)) return;
            Directory.CreateDirectory(gameDir);
            string keysPath = Path.Combine(gameDir, "keys.ini");
            string content = File.Exists(keysPath) ? File.ReadAllText(keysPath, Encoding.UTF8) : "# keys.ini managed by PS2 Native Launcher\n";

            foreach (var a in KeyActions)
                content = SetIniLine(content, a.Key, _keyMap.ContainsKey(a.Key) ? _keyMap[a.Key] : a.DefaultVal);

            content = SetIniLine(content, "mouse_stick", _mouseStickBox.Text);
            content = SetIniLine(content, "mouse_speed", _mouseSpeedNum.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            content = SetIniLine(content, "mouse_invert", _mouseInvertBox.Text);
            content = SetIniLine(content, "mouse_deadzone", ((int)_mouseDeadNum.Value).ToString());
            try { File.WriteAllText(keysPath, content, new UTF8Encoding(false)); } catch { }
        }

        private static string SetIniLine(string text, string key, string value)
        {
            string pattern = @"(?m)^\s*" + Regex.Escape(key) + @"\s*=.*$";
            string line = key.PadRight(12) + "= " + value;
            if (Regex.IsMatch(text, pattern))
                return Regex.Replace(text, pattern, line);
            return text.TrimEnd() + Environment.NewLine + line + Environment.NewLine;
        }

        private void LoadCheats()
        {
            _loadingCheats = true;
            _cheats.Clear();
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            string pnachPath = Path.Combine(gameDir, "cheats.pnach");
            string disPath = Path.Combine(gameDir, "cheats_disabled.txt");

            var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(disPath))
            {
                try { foreach (string l in File.ReadAllLines(disPath, Encoding.UTF8)) if (!string.IsNullOrWhiteSpace(l)) disabled.Add(l.Trim()); }
                catch { }
            }

            if (File.Exists(pnachPath))
            {
                try { ParsePnachLines(File.ReadAllLines(pnachPath, Encoding.UTF8), disabled); } catch { }
            }

            RefreshCheatList();
            _loadingCheats = false;
        }

        private void ParsePnachLines(string[] rawLines, HashSet<string> disabled)
        {
            CheatSection current = null;
            string pendingComment = null;
            foreach (string raw in rawLines)
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line)) continue;
                if (line.StartsWith("[") && line.EndsWith("]") && line.Length > 2)
                {
                    string name = line.Substring(1, line.Length - 2).Trim();
                    current = GetOrCreateCheat(name, disabled == null || !disabled.Contains(name));
                    pendingComment = null;
                    continue;
                }
                if (line.StartsWith("//"))
                {
                    string cmt = line.Substring(2).Trim();
                    if (!string.IsNullOrEmpty(cmt)) pendingComment = cmt;
                    continue;
                }
                string norm = NormalizeCheatLine(line);
                if (string.IsNullOrEmpty(norm)) continue;
                if (current == null)
                {
                    string name = !string.IsNullOrEmpty(pendingComment) ? pendingComment : "Imported Cheat";
                    current = GetOrCreateCheat(name, disabled == null || !disabled.Contains(name));
                }
                current.Lines.Add(norm);
            }
        }

        private CheatSection GetOrCreateCheat(string name, bool enabled)
        {
            foreach (var c in _cheats)
                if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)) return c;
            var sec = new CheatSection { Name = name, Enabled = enabled };
            _cheats.Add(sec);
            return sec;
        }

        private static string NormalizeCheatLine(string line)
        {
            string clean = line.Split(new[] { "//" }, StringSplitOptions.None)[0].Trim();
            if (clean.StartsWith("patch=", StringComparison.OrdinalIgnoreCase)) return clean;
            var m = Regex.Match(clean, @"^([0-9A-Fa-f]{8})\s+([0-9A-Fa-f]{8})$");
            if (m.Success)
                return "patch=1,EE," + m.Groups[1].Value.ToUpperInvariant() + ",extended," + m.Groups[2].Value.ToUpperInvariant();
            return string.Empty;
        }

        private void RefreshCheatList()
        {
            _cheatList.BeginUpdate();
            _cheatList.Items.Clear();
            foreach (var c in _cheats)
                _cheatList.Items.Add(c.Name, c.Enabled);
            _cheatList.EndUpdate();
        }

        private void SaveCheats()
        {
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            if (string.IsNullOrEmpty(gameDir)) return;
            Directory.CreateDirectory(gameDir);

            var pnach = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(_manifest.title))
                pnach.AppendLine("gametitle=" + _manifest.title);
            var dis = new StringBuilder();

            foreach (var c in _cheats)
            {
                if (c.Lines.Count == 0) continue;
                pnach.AppendLine();
                pnach.AppendLine("[" + c.Name + "]");
                foreach (string l in c.Lines) pnach.AppendLine(l);
                if (!c.Enabled) dis.AppendLine(c.Name);
            }

            try
            {
                File.WriteAllText(Path.Combine(gameDir, "cheats.pnach"), pnach.ToString(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(gameDir, "cheats_disabled.txt"), dis.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        private void ShowSelectedCheat()
        {
            int idx = _cheatList.SelectedIndex;
            if (idx < 0 || idx >= _cheats.Count) return;
            _cheatNameBox.Text = _cheats[idx].Name;
            _cheatCodeBox.Text = string.Join(Environment.NewLine, _cheats[idx].Lines);
        }

        private void AddOrUpdateCheat()
        {
            string name = (_cheatNameBox.Text ?? "").Trim().Replace("[", "").Replace("]", "");
            if (string.IsNullOrEmpty(name))
            {
                _cheatInfoLbl.Text = "Enter a cheat name first.";
                _cheatInfoLbl.ForeColor = WarnOrange;
                return;
            }
            var lines = new List<string>();
            foreach (string raw in (_cheatCodeBox.Text ?? "").Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string norm = NormalizeCheatLine(raw);
                if (!string.IsNullOrEmpty(norm)) lines.Add(norm);
            }
            if (lines.Count == 0)
            {
                _cheatInfoLbl.Text = "No valid patch=1,EE,... or XXXXXXXX YYYYYYYY lines found.";
                _cheatInfoLbl.ForeColor = WarnOrange;
                return;
            }

            CheatSection target = null;
            foreach (var c in _cheats)
                if (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)) { target = c; break; }
            if (target == null)
            {
                target = new CheatSection { Name = name, Enabled = true };
                _cheats.Add(target);
            }
            target.Lines = lines;
            target.Enabled = true;

            _loadingCheats = true;
            RefreshCheatList();
            _loadingCheats = false;
            SaveCheats();
            _cheatInfoLbl.Text = "Saved cheat '" + name + "' (" + lines.Count + " line(s)).";
            _cheatInfoLbl.ForeColor = OkGreen;
        }

        private void ImportPnachFile()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Import PCSX2 .pnach Cheat File";
                dlg.Filter = "PCSX2 Patch/Cheat Files (*.pnach;*.txt)|*.pnach;*.txt|All Files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                int before = _cheats.Count;
                try
                {
                    ParsePnachLines(File.ReadAllLines(dlg.FileName, Encoding.UTF8), null);
                    _loadingCheats = true;
                    RefreshCheatList();
                    _loadingCheats = false;
                    SaveCheats();
                    _cheatInfoLbl.Text = "Imported cheats (" + (_cheats.Count - before) + " new section(s)).";
                    _cheatInfoLbl.ForeColor = OkGreen;
                }
                catch (Exception ex)
                {
                    _cheatInfoLbl.Text = "Import failed: " + ex.Message;
                    _cheatInfoLbl.ForeColor = WarnOrange;
                }
            }
        }

        private void DeleteSelectedCheat()
        {
            int idx = _cheatList.SelectedIndex;
            if (idx < 0 || idx >= _cheats.Count) return;
            string removed = _cheats[idx].Name;
            _cheats.RemoveAt(idx);
            _loadingCheats = true;
            RefreshCheatList();
            _loadingCheats = false;
            SaveCheats();
            _cheatNameBox.Text = "";
            _cheatCodeBox.Text = "";
            _cheatInfoLbl.Text = "Deleted '" + removed + "'.";
            _cheatInfoLbl.ForeColor = TextMuted;
        }

        private void SetAllCheats(bool enabled)
        {
            _loadingCheats = true;
            for (int i = 0; i < _cheats.Count; i++)
            {
                _cheats[i].Enabled = enabled;
                _cheatList.SetItemChecked(i, enabled);
            }
            _loadingCheats = false;
            SaveCheats();
            _cheatInfoLbl.Text = enabled ? "All cheats enabled." : "All cheats disabled.";
            _cheatInfoLbl.ForeColor = enabled ? OkGreen : TextMuted;
        }

        private void BrowseIso()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Select your PS2 Game Disc Image";
                dlg.Filter = "PS2 Disc Images (*.iso;*.bin;*.cue;*.chd;*.cso)|*.iso;*.bin;*.cue;*.chd;*.cso|All Files (*.*)|*.*";
                if (!string.IsNullOrWhiteSpace(_isoBox.Text) && Directory.Exists(Path.GetDirectoryName(_isoBox.Text)))
                    dlg.InitialDirectory = Path.GetDirectoryName(_isoBox.Text);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _isoBox.Text = dlg.FileName;
                    RefreshIsoStatus();
                    SaveSettings();
                }
            }
        }

        private void RefreshIsoStatus()
        {
            string iso = ResolveSafe(_isoBox.Text);
            bool hasRunner = File.Exists(ResolveSafe(_manifest.runner ?? "bin\\ps2run.exe"));
            bool hasIso = !string.IsNullOrEmpty(iso) && File.Exists(iso);
            if (!hasRunner)
            {
                _isoStatus.Text = "Missing runtime: " + (_manifest.runner ?? "bin\\ps2run.exe");
                _isoStatus.ForeColor = WarnOrange;
                _playBtn.Enabled = false;
                return;
            }
            if (hasIso)
            {
                _isoStatus.Text = "Disc ready: " + Path.GetFileName(iso);
                _isoStatus.ForeColor = OkGreen;
                _playBtn.Enabled = true;
            }
            else
            {
                _isoStatus.Text = "No disc selected. Click Browse ISO... to pick your PS2 .iso";
                _isoStatus.ForeColor = WarnOrange;
                _playBtn.Enabled = false;
            }
        }

        private string ResolveSafe(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return string.Empty;
            try { return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(_baseDir, path)); }
            catch { return string.Empty; }
        }

        private void LoadSettings()
        {
            UserSettings s = null;
            if (File.Exists(_settingsPath))
            {
                try { s = _json.Deserialize<UserSettings>(File.ReadAllText(_settingsPath, Encoding.UTF8)); } catch { s = null; }
            }
            if (s == null)
            {
                s = new UserSettings
                {
                    isoPath = _manifest.defaultIso ?? string.Empty,
                    widescreen = _manifest.defaultWidescreen,
                    fullscreen = _manifest.defaultFullscreen,
                    videoMode = "Auto",
                    gpuBackend = _manifest.defaultBackend ?? "Auto (DX12 -> Vulkan)",
                    scale = _manifest.defaultScale >= 1 && _manifest.defaultScale <= 4 ? _manifest.defaultScale : 2,
                    sharp2d = _manifest.defaultSharp2d >= 0 && _manifest.defaultSharp2d <= 2 ? _manifest.defaultSharp2d : 1,
                    look = string.IsNullOrWhiteSpace(_manifest.defaultLook) ? "(Keep keys.ini)" : _manifest.defaultLook,
                    mipmap = true,
                    deinterlace = true,
                    hwRenderer = false,
                    eeSpeed = _manifest.defaultEeSpeed >= 100 ? _manifest.defaultEeSpeed : 100,
                    pace = string.IsNullOrWhiteSpace(_manifest.defaultPace) ? "Default (60 Hz Synced)" : _manifest.defaultPace,
                    usePatches = true,
                    multitap = false
                };
            }

            if (string.IsNullOrWhiteSpace(s.isoPath) || !File.Exists(ResolveSafe(s.isoPath)))
            {
                string localIso = Path.Combine(_baseDir, "disc.iso");
                if (File.Exists(localIso)) s.isoPath = localIso;
            }

            _isoBox.Text = s.isoPath ?? string.Empty;
            _wideChk.Checked = s.widescreen;
            _fullChk.Checked = s.fullscreen;
            SelectText(_videoBox, s.videoMode);
            SelectText(_backendBox, s.gpuBackend);
            _scaleBox.SelectedIndex = Math.Max(0, Math.Min(3, s.scale - 1));
            _sharpBox.SelectedIndex = Math.Max(0, Math.Min(2, s.sharp2d));
            SelectText(_lookBox, s.look);
            _mipChk.Checked = s.mipmap;
            _deintChk.Checked = s.deinterlace;
            _hwChk.Checked = s.hwRenderer;
            SelectPrefix(_speedBox, (s.eeSpeed >= 100 ? s.eeSpeed : 100) + "%");
            SelectText(_paceBox, s.pace);
            _multitapChk.Checked = s.multitap;

            string patchFile = Path.Combine(ResolveSafe(_manifest.gameDir ?? "game"), "patches.txt");
            _patchChk.Enabled = File.Exists(patchFile);
            _patchChk.Checked = _patchChk.Enabled && s.usePatches;
        }

        private void SaveSettings()
        {
            var s = new UserSettings
            {
                isoPath = _isoBox.Text ?? string.Empty,
                widescreen = _wideChk.Checked,
                fullscreen = _fullChk.Checked,
                videoMode = _videoBox.Text,
                gpuBackend = _backendBox.Text,
                scale = _scaleBox.SelectedIndex + 1,
                sharp2d = _sharpBox.SelectedIndex,
                look = _lookBox.Text,
                mipmap = _mipChk.Checked,
                deinterlace = _deintChk.Checked,
                hwRenderer = _hwChk.Checked,
                eeSpeed = ParseSpeed(_speedBox.Text),
                pace = _paceBox.Text,
                usePatches = _patchChk.Checked,
                multitap = _multitapChk.Checked
            };
            try { File.WriteAllText(_settingsPath, _json.Serialize(s), new UTF8Encoding(false)); } catch { }
        }

        private static void SelectText(ComboBox box, string value)
        {
            if (string.IsNullOrEmpty(value)) return;
            for (int i = 0; i < box.Items.Count; i++)
                if (string.Equals(box.Items[i].ToString(), value, StringComparison.OrdinalIgnoreCase)) { box.SelectedIndex = i; return; }
        }

        private static void SelectPrefix(ComboBox box, string prefix)
        {
            for (int i = 0; i < box.Items.Count; i++)
                if (box.Items[i].ToString().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { box.SelectedIndex = i; return; }
        }

        private static int ParseSpeed(string text)
        {
            var m = Regex.Match(text ?? "", @"^(\d+)%");
            int val;
            return m.Success && int.TryParse(m.Groups[1].Value, out val) ? val : 100;
        }

        private void UpdateKeysIniLook(string gameDir)
        {
            if (_lookBox.SelectedIndex <= 0) return;
            string keysPath = Path.Combine(gameDir, "keys.ini");
            try
            {
                string content = File.Exists(keysPath) ? File.ReadAllText(keysPath, Encoding.UTF8) : "";
                content = SetIniLine(content, "look", _lookBox.Text);
                File.WriteAllText(keysPath, content, new UTF8Encoding(false));
            }
            catch { }
        }

        private void LaunchGame()
        {
            SaveSettings();
            SaveKeysIni();
            string runner = ResolveSafe(_manifest.runner ?? "bin\\ps2run.exe");
            string iso = ResolveSafe(_isoBox.Text);
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            string memcard = ResolveSafe(_manifest.memcard ?? "saves\\memcard.ps2");
            string quickDir = ResolveSafe(_manifest.quickDir ?? "saves\\states");

            if (!File.Exists(runner) || !File.Exists(iso)) { RefreshIsoStatus(); return; }

            Directory.CreateDirectory(gameDir);
            Directory.CreateDirectory(Path.GetDirectoryName(memcard));
            Directory.CreateDirectory(quickDir);
            UpdateKeysIniLook(gameDir);

            var args = new List<string>();
            string elfPath = Path.Combine(gameDir, "patched_boot.elf");
            if (File.Exists(elfPath)) args.Add(Quote(elfPath));

            args.Add("--disc"); args.Add(Quote(iso));
            args.Add("--game-dir"); args.Add(Quote(gameDir));
            args.Add("--memcard"); args.Add(Quote(memcard));
            args.Add("--quick-dir"); args.Add(Quote(quickDir));
            args.Add(_fullChk.Checked ? "--fullscreen" : "--window");
            if (_wideChk.Checked) args.Add("--widescreen");
            if (_videoBox.SelectedIndex == 1) args.Add("--ntsc");
            else if (_videoBox.SelectedIndex == 2) args.Add("--pal");

            string patchFile = Path.Combine(gameDir, "patches.txt");
            if (_patchChk.Checked && File.Exists(patchFile)) { args.Add("--patches"); args.Add(Quote(patchFile)); }

            var psi = new ProcessStartInfo
            {
                FileName = runner,
                Arguments = string.Join(" ", args),
                WorkingDirectory = gameDir,
                UseShellExecute = false
            };

            if (!string.IsNullOrWhiteSpace(_manifest.title)) psi.EnvironmentVariables["PS2_WINDOW_TITLE"] = _manifest.title;
            psi.EnvironmentVariables["PS2_KEYS"] = Path.Combine(gameDir, "keys.ini");
            psi.EnvironmentVariables["PS2_QOS"] = "1";
            psi.EnvironmentVariables["PS2_SCALE"] = (_scaleBox.SelectedIndex + 1).ToString();
            psi.EnvironmentVariables["PS2_SHARP_2D"] = _sharpBox.SelectedIndex.ToString();
            psi.EnvironmentVariables["PS2_EE_SPEED"] = ParseSpeed(_speedBox.Text).ToString();
            psi.EnvironmentVariables["PS2_MIPMAP"] = _mipChk.Checked ? "1" : "0";

            if (_backendBox.SelectedIndex == 1) psi.EnvironmentVariables["PS2_GPU_BACKEND"] = "dx12";
            else if (_backendBox.SelectedIndex == 2) psi.EnvironmentVariables["PS2_GPU_BACKEND"] = "vulkan";
            else psi.EnvironmentVariables.Remove("PS2_GPU_BACKEND");

            psi.EnvironmentVariables.Remove("PS2_PACE");
            psi.EnvironmentVariables.Remove("PS2_FPS_LIMIT");
            psi.EnvironmentVariables.Remove("PS2_NO_LIMIT");
            psi.EnvironmentVariables.Remove("PS2_PRESENT_MODE");

            string paceChoice = _paceBox.Text;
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

            if (_deintChk.Checked) psi.EnvironmentVariables.Remove("PS2_NO_DEINTERLACE");
            else psi.EnvironmentVariables["PS2_NO_DEINTERLACE"] = "1";

            if (_hwChk.Checked) psi.EnvironmentVariables["PS2_GPU_HW"] = "1";
            else psi.EnvironmentVariables.Remove("PS2_GPU_HW");

            if (_multitapChk.Checked) psi.EnvironmentVariables["PS2_MULTITAP"] = "1";
            else psi.EnvironmentVariables.Remove("PS2_MULTITAP");

            try
            {
                _statusLbl.Text = "Running game...";
                _playBtn.Enabled = false;
                var proc = Process.Start(psi);
                if (proc == null) throw new InvalidOperationException("Failed to start ps2run.exe");
                proc.EnableRaisingEvents = true;
                proc.Exited += (s, e) => BeginInvoke((Action)(() =>
                {
                    int code = proc.ExitCode;
                    proc.Dispose();
                    _playBtn.Enabled = true;
                    _statusLbl.Text = code == 0 ? "Game closed cleanly." : "Game exited with code " + code + " (check log).";
                }));
            }
            catch (Exception ex)
            {
                _playBtn.Enabled = true;
                _statusLbl.Text = "Launch failed: " + ex.Message;
                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string Quote(string val)
        {
            string escaped = Regex.Replace(val, @"(\\*)" + "\"", "$1$1\\\"");
            escaped = Regex.Replace(escaped, @"(\\*)$", "$1$1");
            return "\"" + escaped + "\"";
        }

        private void OpenSavesFolder()
        {
            string memDir = Path.GetDirectoryName(ResolveSafe(_manifest.memcard ?? "saves\\memcard.ps2"));
            Directory.CreateDirectory(memDir);
            OpenFolder(memDir);
        }

        private static void OpenFolder(string path)
        {
            try { Process.Start("explorer.exe", "\"" + path + "\""); } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _pollTimer != null) _pollTimer.Dispose();
            base.Dispose(disposing);
        }

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string manifestPath = Path.Combine(baseDir, "game.json");
            var manifest = new GameManifest { title = "PS2 Native Game", runner = "bin\\ps2run.exe", gameDir = "game", memcard = "saves\\memcard.ps2", quickDir = "saves\\states", defaultScale = 2, defaultSharp2d = 1, defaultEeSpeed = 100, defaultWidescreen = true };
            if (File.Exists(manifestPath))
            {
                try
                {
                    var loaded = new JavaScriptSerializer().Deserialize<GameManifest>(File.ReadAllText(manifestPath, Encoding.UTF8));
                    if (loaded != null) manifest = loaded;
                }
                catch { }
            }

            Application.Run(new LauncherForm(baseDir, manifest));
        }
    }
}
