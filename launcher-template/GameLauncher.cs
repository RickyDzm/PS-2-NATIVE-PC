using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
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
        public string language { get; set; }
        public int padStyle { get; set; }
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

    internal enum DeviceKind { Keyboard, Mouse, Stick }

    internal sealed class ThemedCombo : ComboBox
    {
        public Color BoxBg { get; set; }
        public Color BoxBorder { get; set; }
        public Color BoxHover { get; set; }
        public Color BoxText { get; set; }
        public Color BoxAccent { get; set; }
        private bool _hover;

        public ThemedCombo()
        {
            DropDownStyle = ComboBoxStyle.DropDownList;
            DrawMode = DrawMode.OwnerDrawFixed;
            FlatStyle = FlatStyle.Flat;
            ItemHeight = 22;
            BoxBg = Color.FromArgb(30, 36, 54);
            BoxBorder = Color.FromArgb(72, 86, 114);
            BoxHover = Color.FromArgb(120, 150, 200);
            BoxText = Color.White;
            BoxAccent = Color.FromArgb(59, 130, 246);
            Font = new Font("Segoe UI", 9.2f);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (var br = new SolidBrush(sel ? BoxAccent : BoxBg))
                e.Graphics.FillRectangle(br, e.Bounds);
            var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(1, e.Bounds.Width - 14), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font, textRect,
                sel ? Color.White : BoxText, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x000F) // WM_PAINT
            {
                using (var g = Graphics.FromHwnd(Handle))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var rc = new Rectangle(0, 0, Width - 1, Height - 1);
                    using (var bg = new SolidBrush(BoxBg))
                        g.FillRectangle(bg, 0, 0, Width, Height);
                    using (var pen = new Pen(_hover || Focused ? BoxHover : BoxBorder, 1.2f))
                        g.DrawRectangle(pen, rc);

                    // Subtle arrow divider and crisp vector chevron
                    int btnW = 24;
                    using (var sep = new Pen(Color.FromArgb(90, BoxBorder.R, BoxBorder.G, BoxBorder.B), 1f))
                        g.DrawLine(sep, Width - btnW, 5, Width - btnW, Height - 6);
                    int cx = Width - btnW / 2;
                    int cy = Height / 2;
                    using (var ap = new Pen(BoxText, 1.6f))
                    {
                        ap.StartCap = LineCap.Round;
                        ap.EndCap = LineCap.Round;
                        g.DrawLines(ap, new[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
                    }

                    if (SelectedIndex >= 0 && SelectedIndex < Items.Count)
                    {
                        var tr = new Rectangle(9, 1, Math.Max(1, Width - btnW - 12), Height - 2);
                        TextRenderer.DrawText(g, Items[SelectedIndex].ToString(), Font, tr, BoxText,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    }
                }
            }
        }
    }

    internal sealed class RoundButton : Control
    {
        public Color ColorA { get; set; }
        public Color ColorB { get; set; }
        public Color BorderCol { get; set; }
        public Color TextCol { get; set; }
        public int CornerRadius { get; set; }
        public bool IsGradient { get; set; }
        private bool _hover;
        private bool _down;

        public RoundButton(string text, int x, int y, int w, int h)
        {
            Text = text;
            Location = new Point(x, y);
            Size = new Size(w, h);
            CornerRadius = 9;
            ColorA = Color.FromArgb(40, 48, 66);
            ColorB = ColorA;
            BorderCol = Color.FromArgb(72, 86, 114);
            TextCol = Color.FromArgb(245, 247, 252);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled) { _hover = false; _down = false; }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnMouseEnter(EventArgs e) { if (!Enabled) return; _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (!Enabled) return; if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        private static Color Shift(Color c, int d)
        {
            return Color.FromArgb(c.A,
                Math.Max(0, Math.Min(255, c.R + d)),
                Math.Max(0, Math.Min(255, c.G + d)),
                Math.Max(0, Math.Min(255, c.B + d)));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = 1;
            var rect = new Rectangle(pad, pad, Width - pad * 2 - 1, Height - pad * 2 - 1);
            int delta = !Enabled ? 0 : (_down ? -18 : (_hover ? 20 : 0));
            Color a = Shift(ColorA, delta);
            Color b = Shift(ColorB, delta);

            using (var path = DeviceBadge.RoundedRect(rect, CornerRadius))
            {
                if (!Enabled)
                {
                    using (var br = new SolidBrush(Color.FromArgb(38, 45, 62)))
                        g.FillPath(br, path);
                    using (var pen = new Pen(Color.FromArgb(62, 74, 98), 1f))
                        g.DrawPath(pen, path);
                }
                else if (IsGradient)
                {
                    using (var br = new LinearGradientBrush(rect, a, b, 12f))
                        g.FillPath(br, path);
                    using (var shine = new LinearGradientBrush(
                        new Rectangle(rect.X, rect.Y, rect.Width, Math.Max(4, rect.Height / 2)),
                        Color.FromArgb(_hover ? 60 : 40, 255, 255, 255),
                        Color.FromArgb(0, 255, 255, 255), 90f))
                    {
                        var st = g.Save();
                        g.SetClip(path);
                        g.FillRectangle(shine, rect.X, rect.Y, rect.Width, rect.Height / 2);
                        g.Restore(st);
                    }
                    if (BorderCol.A > 0)
                        using (var pen = new Pen(BorderCol, 1f))
                            g.DrawPath(pen, path);
                }
                else
                {
                    using (var br = new SolidBrush(a))
                        g.FillPath(br, path);
                    using (var pen = new Pen(_hover ? Shift(BorderCol, 35) : BorderCol, 1f))
                        g.DrawPath(pen, path);
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, (_down && Enabled) ? 1 : 0, Width, Height),
                Enabled ? TextCol : Color.FromArgb(142, 156, 180),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class DeviceBadge : Panel
    {
        public DeviceKind Kind { get; private set; }
        public Color AccentA { get; set; }
        public Color AccentB { get; set; }
        private bool _active;
        private string _title;
        private string _statusText;

        private static readonly Color GreenMain = Color.FromArgb(52, 211, 153);
        private static readonly Color GreenDeep = Color.FromArgb(14, 52, 38);
        private static readonly Color GreenGlow = Color.FromArgb(22, 92, 62);
        private static readonly Color IdleBg = Color.FromArgb(210, 22, 26, 38);
        private static readonly Color IdleBorder = Color.FromArgb(110, 120, 145, 180);
        private static readonly Color IdleFg = Color.FromArgb(170, 184, 206);

        public DeviceBadge(DeviceKind kind, string title)
        {
            Kind = kind;
            _title = title;
            _statusText = "Checking...";
            AccentA = Color.FromArgb(99, 102, 241);
            AccentB = Color.FromArgb(236, 72, 153);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(156, 56);
        }

        public void SetTitle(string title)
        {
            if (_title == title) return;
            _title = title;
            Invalidate();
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

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = RoundedRect(rect, 11))
            {
                if (_active)
                {
                    using (var bg = new LinearGradientBrush(rect, GreenDeep, GreenGlow, 25f))
                        g.FillPath(bg, path);
                    using (var border = new Pen(GreenMain, 1.8f))
                        g.DrawPath(border, path);
                }
                else
                {
                    using (var bg = new SolidBrush(IdleBg))
                        g.FillPath(bg, path);
                    using (var border = new Pen(IdleBorder, 1.1f))
                        g.DrawPath(border, path);
                }
            }

            // Large, colorful, easy-to-recognize device illustration
            DrawDeviceArt(g, Kind, new Rectangle(9, 7, 50, 40), _active, AccentA, AccentB);

            // Glowing LED dot (top-right)
            if (_active)
            {
                using (var halo = new SolidBrush(Color.FromArgb(85, 52, 211, 153)))
                    g.FillEllipse(halo, Width - 22, 8, 14, 14);
                using (var led = new SolidBrush(Color.FromArgb(74, 222, 128)))
                    g.FillEllipse(led, Width - 19, 11, 8, 8);
            }
            else
            {
                using (var led = new SolidBrush(Color.FromArgb(95, 106, 126)))
                    g.FillEllipse(led, Width - 19, 11, 8, 8);
            }

            using (var titleFont = new Font("Segoe UI", 9.0f, FontStyle.Bold))
            using (var subFont = new Font("Segoe UI", 7.6f, FontStyle.Bold))
            using (var titleBr = new SolidBrush(Color.White))
            using (var subBr = new SolidBrush(_active ? Color.FromArgb(134, 239, 172) : IdleFg))
            {
                g.DrawString(_title, titleFont, titleBr, 64, 10);
                g.DrawString(_statusText, subFont, subBr, 64, 29);
            }
        }

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawDeviceArt(Graphics g, DeviceKind kind, Rectangle b, bool active, Color accA, Color accB)
        {
            Color stroke = active ? Color.FromArgb(167, 243, 208) : Color.FromArgb(170, 184, 208);
            Color bodyFill = active ? Color.FromArgb(20, 48, 38) : Color.FromArgb(30, 36, 52);
            Color hiKey = active ? Color.FromArgb(52, 211, 153) : accA;

            if (kind == DeviceKind.Keyboard)
            {
                var body = new Rectangle(b.X + 2, b.Y + 8, b.Width - 4, b.Height - 15);
                using (var p = RoundedRect(body, 5))
                using (var fb = new SolidBrush(bodyFill))
                using (var pen = new Pen(stroke, 1.6f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(pen, p);
                }
                // Keycaps (3 rows, WASD highlighted!)
                using (var kb = new SolidBrush(Color.FromArgb(active ? 190 : 140, stroke)))
                using (var hb = new SolidBrush(hiKey))
                {
                    for (int row = 0; row < 2; row++)
                    {
                        for (int col = 0; col < 7; col++)
                        {
                            bool isWasd = (row == 0 && col == 1) || (row == 1 && col >= 0 && col <= 2);
                            g.FillRectangle(isWasd ? hb : kb, body.X + 4 + col * 5, body.Y + 4 + row * 5, 4, 3);
                        }
                    }
                    // Spacebar + modifiers
                    g.FillRectangle(kb, body.X + 4, body.Y + 15, 7, 3);
                    g.FillRectangle(active ? hb : kb, body.X + 13, body.Y + 15, 18, 3);
                    g.FillRectangle(kb, body.X + 33, body.Y + 15, 6, 3);
                }
            }
            else if (kind == DeviceKind.Mouse)
            {
                // Subtle curved cable
                using (var cable = new Pen(Color.FromArgb(150, stroke), 1.4f))
                    g.DrawBezier(cable, b.X + b.Width / 2, b.Y + 5, b.X + b.Width / 2, b.Y, b.X + b.Width / 2 + 8, b.Y + 1, b.X + b.Width / 2 + 12, b.Y + 4);

                var body = new Rectangle(b.X + 13, b.Y + 5, b.Width - 26, b.Height - 7);
                using (var p = RoundedRect(body, 11))
                using (var fb = new SolidBrush(bodyFill))
                using (var pen = new Pen(stroke, 1.6f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(pen, p);
                }
                // Left/right click button glow tint
                using (var lb = new SolidBrush(Color.FromArgb(110, hiKey)))
                {
                    var st = g.Save();
                    using (var p = RoundedRect(body, 11))
                    {
                        g.SetClip(p);
                        g.FillRectangle(lb, body.X, body.Y, body.Width / 2, 13);
                    }
                    g.Restore(st);
                }
                using (var div = new Pen(stroke, 1.3f))
                {
                    g.DrawLine(div, body.X + body.Width / 2, body.Y + 1, body.X + body.Width / 2, body.Y + 13);
                    g.DrawLine(div, body.X + 1, body.Y + 13, body.Right - 1, body.Y + 13);
                }
                // Glowing scroll wheel
                using (var wb = new SolidBrush(active ? Color.FromArgb(110, 231, 183) : accB))
                    g.FillRectangle(wb, body.X + body.Width / 2 - 2, body.Y + 4, 4, 7);
            }
            else
            {
                // Full PlayStation-style dual-analog gamepad illustration
                var leftGrip = new Rectangle(b.X + 3, b.Y + 13, 15, 22);
                var rightGrip = new Rectangle(b.Right - 18, b.Y + 13, 15, 22);
                var center = new Rectangle(b.X + 10, b.Y + 10, b.Width - 20, 18);
                using (var fb = new SolidBrush(bodyFill))
                using (var pen = new Pen(stroke, 1.6f))
                {
                    g.FillEllipse(fb, leftGrip);
                    g.FillEllipse(fb, rightGrip);
                    using (var cp = RoundedRect(center, 7)) g.FillPath(fb, cp);

                    g.DrawEllipse(pen, leftGrip);
                    g.DrawEllipse(pen, rightGrip);
                    using (var cp = RoundedRect(center, 7)) g.DrawPath(pen, cp);
                    // Cover inner seam lines
                    g.FillRectangle(fb, b.X + 11, b.Y + 12, b.Width - 22, 14);
                }
                // D-pad (left)
                using (var dbr = new SolidBrush(active ? Color.FromArgb(167, 243, 208) : Color.FromArgb(210, 220, 236)))
                {
                    g.FillRectangle(dbr, b.X + 9, b.Y + 15, 9, 3);
                    g.FillRectangle(dbr, b.X + 12, b.Y + 12, 3, 9);
                }
                // Dual analog sticks
                using (var sb = new SolidBrush(Color.FromArgb(18, 22, 30)))
                using (var sp = new Pen(stroke, 1.2f))
                {
                    g.FillEllipse(sb, b.X + 17, b.Y + 21, 7, 7); g.DrawEllipse(sp, b.X + 17, b.Y + 21, 7, 7);
                    g.FillEllipse(sb, b.X + 27, b.Y + 21, 7, 7); g.DrawEllipse(sp, b.X + 27, b.Y + 21, 7, 7);
                }
                // Classic colored PS2 face buttons (Triangle green, Circle red, Cross blue, Square pink)
                using (var tri = new SolidBrush(Color.FromArgb(52, 211, 153))) g.FillEllipse(tri, b.Right - 14, b.Y + 12, 3.6f, 3.6f);
                using (var cir = new SolidBrush(Color.FromArgb(248, 113, 113))) g.FillEllipse(cir, b.Right - 10, b.Y + 16, 3.6f, 3.6f);
                using (var crs = new SolidBrush(Color.FromArgb(96, 165, 250))) g.FillEllipse(crs, b.Right - 14, b.Y + 20, 3.6f, 3.6f);
                using (var sqr = new SolidBrush(Color.FromArgb(244, 114, 182))) g.FillEllipse(sqr, b.Right - 18, b.Y + 16, 3.6f, 3.6f);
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

        public static int MapXInputToPadRows(XInputGamepad gp)
        {
            int mask = 0;
            ushort b = gp.wButtons;
            if ((b & 0x1000) != 0) mask |= (1 << 0); // Cross (A)
            if ((b & 0x2000) != 0) mask |= (1 << 1); // Circle (B)
            if ((b & 0x4000) != 0) mask |= (1 << 2); // Square (X)
            if ((b & 0x8000) != 0) mask |= (1 << 3); // Triangle (Y)
            if ((b & 0x0300) != 0) mask |= (1 << 4); // L1 / R1
            if (gp.bLeftTrigger > 30 || gp.bRightTrigger > 30) mask |= (1 << 5); // L2 / R2
            if ((b & 0x00C0) != 0) mask |= (1 << 6); // L3 / R3
            if (Math.Abs((int)gp.sThumbLX) > 7500 || Math.Abs((int)gp.sThumbLY) > 7500) mask |= (1 << 7); // Left Stick
            if (Math.Abs((int)gp.sThumbRX) > 7500 || Math.Abs((int)gp.sThumbRY) > 7500) mask |= (1 << 8); // Right Stick
            if ((b & 0x000F) != 0) mask |= (1 << 9); // D-Pad
            if ((b & 0x0030) != 0) mask |= (1 << 10); // Select / Start
            return mask;
        }

        public static void Probe(bool isId, out int connectedCount, out string summary, out bool inputPressed, out int activeRowMask)
        {
            connectedCount = 0;
            inputPressed = false;
            activeRowMask = 0;
            var ports = new List<string>();

            for (int i = 0; i < 4; i++)
            {
                XInputState st;
                if (TryXInput(i, out st))
                {
                    connectedCount++;
                    ports.Add("P" + (i + 1));
                    var gp = st.Gamepad;
                    int m = MapXInputToPadRows(gp);
                    if (m != 0)
                    {
                        activeRowMask |= m;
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
                            int jb = info.dwButtons;
                            if ((jb & 0x01) != 0) activeRowMask |= (1 << 0);
                            if ((jb & 0x02) != 0) activeRowMask |= (1 << 1);
                            if ((jb & 0x04) != 0) activeRowMask |= (1 << 2);
                            if ((jb & 0x08) != 0) activeRowMask |= (1 << 3);
                            if ((jb & 0x30) != 0) activeRowMask |= (1 << 4);
                            if ((jb & 0xC0) != 0) activeRowMask |= (1 << 5);
                            if ((jb & 0xC00) != 0) activeRowMask |= (1 << 6);
                            if (Math.Abs(info.dwXpos - 32767) > 9500 || Math.Abs(info.dwYpos - 32767) > 9500) activeRowMask |= (1 << 7);
                            if (Math.Abs(info.dwZpos - 32767) > 9500 || Math.Abs(info.dwRpos - 32767) > 9500) activeRowMask |= (1 << 8);
                            if (info.dwPOV != 65535 && info.dwPOV >= 0 && info.dwPOV <= 36000) activeRowMask |= (1 << 9);
                            if ((jb & 0x300) != 0) activeRowMask |= (1 << 10);
                            if (activeRowMask != 0 || jb != 0) inputPressed = true;
                        }
                    }
                }
                catch { }
            }

            if (connectedCount > 0)
                summary = inputPressed
                    ? (isId ? "Aktif (" : "Input Active (") + string.Join(",", ports) + ")"
                    : (isId ? "Terhubung (" : "Connected (") + string.Join(",", ports) + ")";
            else
                summary = isId ? "Belum Colok" : "Not Connected";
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

    internal sealed class LauncherForm : Form, IMessageFilter
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        private static Color BgDark = Color.FromArgb(14, 17, 22);
        private static Color HeaderBg = Color.FromArgb(20, 25, 34);
        private static Color CardBg = Color.FromArgb(26, 32, 43);
        private static Color CardBorder = Color.FromArgb(42, 51, 68);
        private static Color InputBg = Color.FromArgb(34, 41, 56);
        private static readonly Color TextMain = Color.FromArgb(245, 247, 252);
        private static readonly Color TextMuted = Color.FromArgb(164, 176, 198);
        private static readonly Color OkGreen = Color.FromArgb(52, 211, 153);
        private static readonly Color WarnOrange = Color.FromArgb(251, 191, 36);

        private Color Accent = Color.FromArgb(59, 130, 246);
        private Color AccentB = Color.FromArgb(6, 182, 212);
        private Color AccentHover = Color.FromArgb(96, 165, 250);
        private Color AccentSoft = Color.FromArgb(147, 197, 253);
        private Color AccentText = Color.White;
        private Image _heroIcon;
        private Image _bannerArt;
        private Image _creatorLogo;

        private static readonly KeyActionDef[] KeyActions =
        {
            new KeyActionDef("cross", "Cross (X) · Jump / Confirm", "Face Buttons", "Space, Enter, Keypad Enter"),
            new KeyActionDef("circle", "Circle (O) · Heavy / Confirm JP", "Face Buttons", "E, Middle Mouse"),
            new KeyActionDef("square", "Square (□) · Light Attack", "Face Buttons", "Left Mouse"),
            new KeyActionDef("triangle", "Triangle (△) · Special / Back", "Face Buttons", "Right Mouse"),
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

        private const string AppVersion = "v1.3.1";
        private readonly string _baseDir;
        private readonly string _settingsPath;
        private readonly GameManifest _manifest;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private string _lang = "id";
        private string _detectedIsoSerial;
        private bool _isoSerialMismatch;
        private int _activePadMask;

        private bool IsId
        {
            get { return !string.Equals(_lang, "en", StringComparison.OrdinalIgnoreCase); }
        }

        private Label _subLbl;
        private RoundButton _langBtn;
        private Label _hotkeyLbl;
        private RoundButton _openSavesBtn;
        private RoundButton _saveStatesBtn;
        private RoundButton _gameFolderBtn;

        private DeviceBadge _kbBadge;
        private DeviceBadge _mouseBadge;
        private DeviceBadge _stickBadge;
        private Timer _pollTimer;
        private DateTime _lastKeyTime = DateTime.MinValue;
        private DateTime _lastMouseTime = DateTime.MinValue;

        private RoundButton _tabPlayBtn;
        private RoundButton _tabControlsBtn;
        private RoundButton _tabCheatsBtn;
        private Panel _playPage;
        private Panel _controlsPage;
        private Panel _ctrlTablePanel;
        private Panel _ctrlVisualPanel;
        private Panel _visualCanvas;
        private int _padStyle;
        private Panel _cheatsPage;

        // Play & Graphics tab controls
        private Label _discCardLbl;
        private RoundButton _browseIsoBtn;
        private TextBox _isoBox;
        private Label _isoStatus;
        private Label _gfxCardLbl;
        private Label _lblGpu;
        private Label _lblScale;
        private Label _lblSharp;
        private Label _lblLook;
        private Label _lblVideo;
        private Label _gfxHintLbl;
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
        private Label _perfCardLbl;
        private Label _lblSpeed;
        private Label _lblPace;
        private Label _lblPreset;
        private Label _perfHintLbl;
        private ComboBox _speedBox;
        private ComboBox _paceBox;
        private CheckBox _patchChk;
        private CheckBox _multitapChk;
        private RoundButton _playBtn;
        private Label _statusLbl;
        private RoundButton _updateBtn;
        private string _updateUrl;
        private string _updateDownloadUrl;
        private string _updateTag;
        private string _updateRemoteTime;
        private long _updateRemoteSize;
        private bool _isGameUpdate;
        private bool _selfUpdating;
        private RoundButton[] _presetBtns;
        private RoundButton _resetGfxBtn;
        private int _activePresetIdx = -1;

        // Controls & Keymap tab controls
        private Label _kmCardLbl;
        private ListView _keyList;
        private ImageList _keyRowImgList;
        private Label _remapPromptLbl;
        private RoundButton _resetKmBtn;
        private RoundButton _saveKmBtn;
        private Panel _mouseBox;
        private Label _lblMouseStick;
        private Label _lblMouseSpeed;
        private Label _lblMouseInvert;
        private Label _lblMouseDz;
        private ComboBox _mouseStickBox;
        private ComboBox _mouseInvertBox;
        private NumericUpDown _mouseSpeedNum;
        private NumericUpDown _mouseDeadNum;
        private Label _stickCardLbl;
        private Label _stickLiveLbl;
        private Panel _padTable;
        private RoundButton _remapPadBtn;
        private RoundButton _visualMapBtn;
        private RoundButton _captureBtn;
        private RoundButton _clearKeyBtn;
        private bool _capturing;
        private int _captureRow = -1;
        private int _swallowMouseUpMsg;
        private readonly Dictionary<string, string> _keyMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // Cheats tab controls (game\cheats.pnach + game\cheats_disabled.txt)
        private sealed class CheatSection
        {
            public string Name;
            public bool Enabled;
            public List<string> MetaLines = new List<string>();
            public List<string> Lines = new List<string>();
        }
        private Label _cheatCardHeadingLbl;
        private CheckedListBox _cheatList;
        private TextBox _inGameCodesBox;
        private RoundButton _enAllCheatsBtn;
        private RoundButton _disAllCheatsBtn;
        private RoundButton _impCheatBtn;
        private RoundButton _delCheatBtn;
        private Label _cheatHintLeftLbl;
        private RoundButton _viewCodesBtn;
        private Label _addCheatCardLbl;
        private Label _lblCheatName;
        private Label _lblCheatCode;
        private TextBox _cheatNameBox;
        private TextBox _cheatCodeBox;
        private Label _cheatInfoLbl;
        private RoundButton _addCheatBtn;
        private RoundButton _clearCheatBtn;
        private Label _cheatHintRightLbl;
        private readonly List<CheatSection> _cheats = new List<CheatSection>();
        private readonly List<string> _cheatHeaderLines = new List<string>();
        private string _inGameCodesText = "";
        private bool _loadingCheats;

        private static Image LoadBestIconImage(string icoPath)
        {
            if (string.IsNullOrEmpty(icoPath) || !File.Exists(icoPath)) return null;
            try
            {
                byte[] data = File.ReadAllBytes(icoPath);
                if (data.Length > 22 && data[0] == 0 && data[1] == 0 && data[2] == 1 && data[3] == 0)
                {
                    int count = BitConverter.ToUInt16(data, 4);
                    int bestSize = -1, bestOff = 0, bestLen = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int e = 6 + i * 16;
                        if (e + 16 > data.Length) break;
                        int w = data[e] == 0 ? 256 : data[e];
                        int len = BitConverter.ToInt32(data, e + 8);
                        int off = BitConverter.ToInt32(data, e + 12);
                        if (off > 0 && len >= 8 && off + len <= data.Length &&
                            data[off] == 0x89 && data[off + 1] == 0x50 && data[off + 2] == 0x4E && data[off + 3] == 0x47)
                        {
                            if (w > bestSize) { bestSize = w; bestOff = off; bestLen = len; }
                        }
                    }
                    if (bestLen > 0)
                    {
                        using (var ms = new MemoryStream(data, bestOff, bestLen))
                        using (var tmp = Image.FromStream(ms))
                            return new Bitmap(tmp);
                    }
                }
            }
            catch { }
            try
            {
                using (var ico = new Icon(icoPath, new Size(48, 48)))
                    return ico.ToBitmap();
            }
            catch { return null; }
        }

        private LauncherForm(string baseDir, GameManifest manifest)
        {
            _baseDir = baseDir;
            _manifest = manifest;
            _settingsPath = Path.Combine(_baseDir, "launcher_settings.json");

            Text = (string.IsNullOrWhiteSpace(manifest.title) ? "PS2 Native Game Launcher" : manifest.title + " - Launcher") + " " + AppVersion;
            try
            {
                string gameDir = Path.Combine(_baseDir, manifest.gameDir ?? "game");
                string gameIcon = Path.Combine(gameDir, "icon.ico");
                if (File.Exists(gameIcon))
                {
                    Icon = new Icon(gameIcon);
                    _heroIcon = LoadBestIconImage(gameIcon);
                }
                else
                {
                    Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                    if (Icon != null) _heroIcon = Icon.ToBitmap();
                }
                foreach (var bn in new[] { "banner.jpg", "banner.png" })
                {
                    string bp = Path.Combine(gameDir, bn);
                    if (File.Exists(bp)) { using (var tmp = Image.FromFile(bp)) _bannerArt = new Bitmap(tmp); break; }
                }
                foreach (var cl in new[] { Path.Combine(gameDir, "creator_logo.png"), Path.Combine(_baseDir, "creator_logo.png") })
                {
                    if (File.Exists(cl)) { using (var tmp = Image.FromFile(cl)) _creatorLogo = new Bitmap(tmp); break; }
                }
            }
            catch { }
            ApplyGameTheme(manifest, _heroIcon);
            ClientSize = new Size(860, 770);
            MinimumSize = new Size(840, 750);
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
            Application.AddMessageFilter(this);
            CheckForUpdatesAsync();
        }

        private void ApplyGameTheme(GameManifest manifest, Image iconImg)
        {
            string serial = (manifest.serial ?? "").ToUpperInvariant();
            string title = (manifest.title ?? "").ToLowerInvariant();
            if (serial.Contains("SLPM-66848") || title.Contains("basara"))
            {
                // Sengoku Basara 2 Heroes: Fiery Crimson -> Imperial Gold on deep lacquer
                BgDark = Color.FromArgb(20, 12, 16);
                HeaderBg = Color.FromArgb(28, 16, 22);
                CardBg = Color.FromArgb(34, 21, 27);
                CardBorder = Color.FromArgb(74, 42, 52);
                InputBg = Color.FromArgb(46, 29, 36);
                Accent = Color.FromArgb(230, 57, 70);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(252, 165, 108);
            }
            else if (serial.Contains("SLUS-21269") || title.Contains("bully"))
            {
                // Bully: Bullworth Royal Blue -> Varsity Gold on midnight navy
                BgDark = Color.FromArgb(13, 19, 34);
                HeaderBg = Color.FromArgb(17, 25, 44);
                CardBg = Color.FromArgb(22, 32, 54);
                CardBorder = Color.FromArgb(48, 68, 104);
                InputBg = Color.FromArgb(30, 42, 70);
                Accent = Color.FromArgb(59, 130, 246);
                AccentB = Color.FromArgb(245, 176, 36);
                AccentSoft = Color.FromArgb(250, 204, 107);
            }
            else if (serial.Contains("SLUS-21665") || title.Contains("simpsons"))
            {
                // The Simpsons Game: Donut Pink -> Springfield Cyan on twilight indigo
                BgDark = Color.FromArgb(18, 15, 34);
                HeaderBg = Color.FromArgb(26, 21, 48);
                CardBg = Color.FromArgb(32, 26, 58);
                CardBorder = Color.FromArgb(68, 54, 112);
                InputBg = Color.FromArgb(44, 36, 76);
                Accent = Color.FromArgb(236, 72, 153);
                AccentB = Color.FromArgb(14, 165, 233);
                AccentSoft = Color.FromArgb(249, 168, 212);
            }
            else if (serial.Contains("SLUS-21215") || title.Contains("warriors"))
            {
                // The Warriors: Neon Crimson -> Subway Amber Gold on gritty night obsidian
                BgDark = Color.FromArgb(16, 12, 18);
                HeaderBg = Color.FromArgb(24, 16, 24);
                CardBg = Color.FromArgb(30, 21, 30);
                CardBorder = Color.FromArgb(72, 42, 54);
                InputBg = Color.FromArgb(42, 28, 40);
                Accent = Color.FromArgb(225, 29, 72);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(253, 164, 175);
            }
            else if (serial.Contains("SLUS-20238") || title.Contains("crash"))
            {
                // Crash Bandicoot: The Wrath of Cortex: Wumpa Orange -> Elemental Cyan on deep jungle obsidian
                BgDark = Color.FromArgb(12, 16, 24);
                HeaderBg = Color.FromArgb(18, 24, 36);
                CardBg = Color.FromArgb(23, 30, 46);
                CardBorder = Color.FromArgb(52, 74, 108);
                InputBg = Color.FromArgb(31, 40, 60);
                Accent = Color.FromArgb(249, 115, 22);
                AccentB = Color.FromArgb(6, 182, 212);
                AccentSoft = Color.FromArgb(253, 186, 116);
            }
            else if (serial.Contains("SLUS-21376") || title == "black" || title.StartsWith("black "))
            {
                // BLACK: Gunmetal Steel Blue -> Tactical Amber Spark on matte carbon obsidian
                BgDark = Color.FromArgb(12, 14, 18);
                HeaderBg = Color.FromArgb(18, 21, 27);
                CardBg = Color.FromArgb(23, 27, 35);
                CardBorder = Color.FromArgb(58, 68, 86);
                InputBg = Color.FromArgb(31, 36, 46);
                Accent = Color.FromArgb(234, 88, 12);
                AccentB = Color.FromArgb(148, 163, 184);
                AccentSoft = Color.FromArgb(251, 146, 60);
            }
            else if (serial.Contains("SLES-52573") || title.Contains("conflict"))
            {
                // Conflict: Global Storm: Storm Olive-Gunmetal -> Tactical Amber Spark
                BgDark = Color.FromArgb(13, 16, 18);
                HeaderBg = Color.FromArgb(19, 24, 26);
                CardBg = Color.FromArgb(25, 31, 34);
                CardBorder = Color.FromArgb(63, 76, 82);
                InputBg = Color.FromArgb(33, 41, 45);
                Accent = Color.FromArgb(245, 158, 11);
                AccentB = Color.FromArgb(100, 116, 139);
                AccentSoft = Color.FromArgb(252, 211, 77);
            }
            else if (serial.Contains("SLUS-21541") || title.Contains("ratatouille"))
            {
                // Ratatouille: Parisian Midnight Blue -> Warm Bistro Copper-Gold
                BgDark = Color.FromArgb(11, 15, 28);
                HeaderBg = Color.FromArgb(16, 22, 42);
                CardBg = Color.FromArgb(21, 29, 52);
                CardBorder = Color.FromArgb(52, 68, 108);
                InputBg = Color.FromArgb(28, 38, 66);
                Accent = Color.FromArgb(217, 119, 6);
                AccentB = Color.FromArgb(56, 189, 248);
                AccentSoft = Color.FromArgb(252, 211, 77);
            }
            else if (serial.Contains("SLUS-21931") || title.Contains("toy story"))
            {
                // Toy Story 3: Andy's Sky Royal Blue -> Sheriff Gold & Space Ranger Green
                BgDark = Color.FromArgb(10, 18, 36);
                HeaderBg = Color.FromArgb(14, 26, 52);
                CardBg = Color.FromArgb(19, 34, 66);
                CardBorder = Color.FromArgb(48, 86, 146);
                InputBg = Color.FromArgb(26, 45, 84);
                Accent = Color.FromArgb(14, 165, 233);
                AccentB = Color.FromArgb(250, 204, 21);
                AccentSoft = Color.FromArgb(125, 211, 252);
            }
            else if (serial.Contains("SLUS-21864") || title == "up" || title.StartsWith("up "))
            {
                // Up: Paradise Falls Cerulean Sky -> Golden Balloon Sunrise
                BgDark = Color.FromArgb(10, 17, 32);
                HeaderBg = Color.FromArgb(15, 26, 48);
                CardBg = Color.FromArgb(20, 34, 62);
                CardBorder = Color.FromArgb(52, 90, 142);
                InputBg = Color.FromArgb(27, 45, 80);
                Accent = Color.FromArgb(56, 189, 248);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(186, 230, 253);
            }
            else if (serial.Contains("SLUS-21736") || title.Contains("wall-e") || title.Contains("wall e"))
            {
                // WALL-E: Cosmic Blueprint Navy -> Solar Yellow & Red-Badge Accent
                BgDark = Color.FromArgb(10, 13, 22);
                HeaderBg = Color.FromArgb(14, 19, 34);
                CardBg = Color.FromArgb(19, 25, 44);
                CardBorder = Color.FromArgb(56, 68, 98);
                InputBg = Color.FromArgb(26, 34, 58);
                Accent = Color.FromArgb(234, 179, 8);
                AccentB = Color.FromArgb(220, 38, 38);
                AccentSoft = Color.FromArgb(254, 240, 138);
            }
            else if (serial.Contains("SLUS-21015"))
            {
                // Madagascar (1): Moonlight Jungle Cyan -> Bamboo Gold
                BgDark = Color.FromArgb(9, 15, 24);
                HeaderBg = Color.FromArgb(13, 22, 36);
                CardBg = Color.FromArgb(18, 29, 46);
                CardBorder = Color.FromArgb(46, 76, 108);
                InputBg = Color.FromArgb(24, 38, 60);
                Accent = Color.FromArgb(245, 158, 11);
                AccentB = Color.FromArgb(14, 165, 233);
                AccentSoft = Color.FromArgb(252, 211, 77);
            }
            else if (serial.Contains("SLUS-21560") || title.Contains("family guy"))
            {
                // Family Guy: Classic Sitcom Crimson -> Quahog Sky Blue
                BgDark = Color.FromArgb(12, 13, 22);
                HeaderBg = Color.FromArgb(18, 20, 34);
                CardBg = Color.FromArgb(24, 27, 44);
                CardBorder = Color.FromArgb(62, 68, 104);
                InputBg = Color.FromArgb(32, 36, 58);
                Accent = Color.FromArgb(220, 38, 38);
                AccentB = Color.FromArgb(56, 189, 248);
                AccentSoft = Color.FromArgb(252, 165, 165);
            }
            else if (serial.Contains("SLUS-21627") || title.Contains("jackass"))
            {
                // Jackass: Stunt Hazard Yellow -> Warning Red on Matte Black
                BgDark = Color.FromArgb(12, 12, 12);
                HeaderBg = Color.FromArgb(20, 19, 16);
                CardBg = Color.FromArgb(24, 24, 22);
                CardBorder = Color.FromArgb(72, 68, 48);
                InputBg = Color.FromArgb(34, 33, 28);
                Accent = Color.FromArgb(250, 204, 21);
                AccentB = Color.FromArgb(239, 68, 68);
                AccentSoft = Color.FromArgb(254, 240, 138);
            }
            else if (serial.Contains("SLUS-20853") || title.Contains("looney"))
            {
                // Looney Tunes: Classic Concentric Red Bullseye -> ACME Gold
                BgDark = Color.FromArgb(15, 11, 14);
                HeaderBg = Color.FromArgb(24, 15, 20);
                CardBg = Color.FromArgb(29, 20, 26);
                CardBorder = Color.FromArgb(88, 48, 56);
                InputBg = Color.FromArgb(38, 27, 34);
                Accent = Color.FromArgb(239, 68, 68);
                AccentB = Color.FromArgb(250, 204, 21);
                AccentSoft = Color.FromArgb(254, 202, 202);
            }
            else if (serial.Contains("SLUS-21087") || title.Contains("shaolin") || title.Contains("mortal kombat"))
            {
                // Mortal Kombat: Shaolin Monks: Dragon Blood Crimson -> Shaolin Ember Gold
                BgDark = Color.FromArgb(14, 9, 9);
                HeaderBg = Color.FromArgb(24, 12, 12);
                CardBg = Color.FromArgb(28, 16, 16);
                CardBorder = Color.FromArgb(96, 40, 32);
                InputBg = Color.FromArgb(38, 22, 20);
                Accent = Color.FromArgb(220, 38, 38);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(253, 224, 71);
            }
            else if (serial.Contains("SLUS-20537") || title.Contains("jimmy neutron"))
            {
                // Jimmy Neutron: Boy Genius: RetroLab Atomic Blue -> Rocket Flame Orange
                BgDark = Color.FromArgb(9, 13, 24);
                HeaderBg = Color.FromArgb(12, 20, 38);
                CardBg = Color.FromArgb(16, 25, 46);
                CardBorder = Color.FromArgb(38, 72, 118);
                InputBg = Color.FromArgb(22, 34, 62);
                Accent = Color.FromArgb(56, 189, 248);
                AccentB = Color.FromArgb(249, 115, 22);
                AccentSoft = Color.FromArgb(186, 230, 253);
            }
            else if (serial.Contains("SLUS-21938") || title.Contains("ben 10"))
            {
                // Ben 10: Ultimate Alien: Ultimatrix Neon Green -> Cosmic Emerald
                BgDark = Color.FromArgb(8, 16, 12);
                HeaderBg = Color.FromArgb(11, 24, 18);
                CardBg = Color.FromArgb(14, 30, 22);
                CardBorder = Color.FromArgb(34, 88, 56);
                InputBg = Color.FromArgb(20, 42, 30);
                Accent = Color.FromArgb(34, 197, 94);
                AccentB = Color.FromArgb(132, 204, 22);
                AccentSoft = Color.FromArgb(187, 247, 208);
            }
            else if (serial.Contains("SLUS-21883") || title.Contains("race-o-rama") || title.Contains("cars"))
            {
                // Cars: Race-O-Rama: Radiator Springs Racing Red -> Canyon Amber
                BgDark = Color.FromArgb(18, 10, 10);
                HeaderBg = Color.FromArgb(28, 14, 14);
                CardBg = Color.FromArgb(34, 18, 18);
                CardBorder = Color.FromArgb(104, 42, 38);
                InputBg = Color.FromArgb(44, 24, 22);
                Accent = Color.FromArgb(239, 68, 68);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(254, 202, 202);
            }
            else if (serial.Contains("SLUS-21191") || title.Contains("tag team"))
            {
                // Crash Tag Team Racing: Turbo Orange -> Electric Cyan
                BgDark = Color.FromArgb(16, 11, 9);
                HeaderBg = Color.FromArgb(26, 18, 14);
                CardBg = Color.FromArgb(30, 22, 18);
                CardBorder = Color.FromArgb(98, 58, 34);
                InputBg = Color.FromArgb(40, 28, 22);
                Accent = Color.FromArgb(249, 115, 22);
                AccentB = Color.FromArgb(6, 182, 212);
                AccentSoft = Color.FromArgb(254, 215, 170);
            }
            else if (serial.Contains("SLUS-21067") || title.Contains("digimon"))
            {
                // Digimon Rumble Arena 2: Digital Grid Cyan -> Plasma Blue
                BgDark = Color.FromArgb(9, 14, 24);
                HeaderBg = Color.FromArgb(12, 22, 36);
                CardBg = Color.FromArgb(16, 28, 44);
                CardBorder = Color.FromArgb(36, 80, 116);
                InputBg = Color.FromArgb(22, 38, 58);
                Accent = Color.FromArgb(6, 182, 212);
                AccentB = Color.FromArgb(59, 130, 246);
                AccentSoft = Color.FromArgb(165, 243, 252);
            }
            else if (serial.Contains("SLUS-20905") || title.Contains("incredibles"))
            {
                // The Incredibles: Supersuit Crimson -> Art-Deco Sunset Gold
                BgDark = Color.FromArgb(17, 9, 10);
                HeaderBg = Color.FromArgb(27, 13, 14);
                CardBg = Color.FromArgb(32, 17, 18);
                CardBorder = Color.FromArgb(100, 38, 38);
                InputBg = Color.FromArgb(42, 23, 24);
                Accent = Color.FromArgb(220, 38, 38);
                AccentB = Color.FromArgb(251, 191, 36);
                AccentSoft = Color.FromArgb(254, 215, 170);
            }
            else if (serial.Contains("SLUS-21840") || title.Contains("madagascar"))
            {
                // Madagascar 2: Savanna Sunset Orange -> Lush Safari Jungle Green
                BgDark = Color.FromArgb(14, 16, 12);
                HeaderBg = Color.FromArgb(22, 26, 18);
                CardBg = Color.FromArgb(28, 32, 22);
                CardBorder = Color.FromArgb(72, 84, 52);
                InputBg = Color.FromArgb(36, 42, 29);
                Accent = Color.FromArgb(249, 115, 22);
                AccentB = Color.FromArgb(34, 197, 94);
                AccentSoft = Color.FromArgb(253, 186, 116);
            }
            else if (serial.Contains("SLPS-25691") || title.Contains("tsubasa"))
            {
                // Captain Tsubasa: Samurai Royal Blue -> Blazing Drive Gold on midnight stadium navy
                BgDark = Color.FromArgb(11, 17, 32);
                HeaderBg = Color.FromArgb(15, 24, 46);
                CardBg = Color.FromArgb(20, 31, 56);
                CardBorder = Color.FromArgb(46, 74, 122);
                InputBg = Color.FromArgb(28, 42, 74);
                Accent = Color.FromArgb(14, 165, 233);
                AccentB = Color.FromArgb(250, 204, 21);
                AccentSoft = Color.FromArgb(125, 211, 252);
            }
            else if (serial.Contains("SLUS-20904") || title.Contains("spongebob"))
            {
                // SpongeBob SquarePants: The Movie (SLUS-20904): Bikini Bottom Teal -> Sponge Sandy Gold on deep ocean navy
                BgDark = Color.FromArgb(9, 20, 34);
                HeaderBg = Color.FromArgb(13, 28, 46);
                CardBg = Color.FromArgb(17, 36, 58);
                CardBorder = Color.FromArgb(46, 88, 124);
                InputBg = Color.FromArgb(25, 48, 76);
                Accent = Color.FromArgb(20, 184, 166);
                AccentB = Color.FromArgb(250, 204, 21);
                AccentSoft = Color.FromArgb(153, 246, 228);
            }
            else if (serial.Contains("SLUS-21928") || title.Contains("scooby"))
            {
                // Scooby-Doo! and the Spooky Swamp (SLUS-21928): Spooky Emerald Mist -> Lantern Amber on haunted indigo
                BgDark = Color.FromArgb(11, 16, 26);
                HeaderBg = Color.FromArgb(15, 24, 34);
                CardBg = Color.FromArgb(19, 30, 42);
                CardBorder = Color.FromArgb(44, 86, 82);
                InputBg = Color.FromArgb(25, 40, 54);
                Accent = Color.FromArgb(16, 185, 129);
                AccentB = Color.FromArgb(245, 158, 11);
                AccentSoft = Color.FromArgb(110, 231, 183);
            }
            else if (iconImg != null)
            {
                Color sampled = SampleAccentFromIcon(iconImg);
                if (sampled != Color.Empty)
                {
                    Accent = sampled;
                    AccentB = Lighten(sampled, 0.28f);
                    AccentSoft = Lighten(sampled, 0.42f);
                }
            }
            AccentHover = Lighten(Accent, 0.14f);
            double lum = (0.299 * (Accent.R + AccentB.R) / 2.0 + 0.587 * (Accent.G + AccentB.G) / 2.0 + 0.114 * (Accent.B + AccentB.B) / 2.0) / 255.0;
            AccentText = lum > 0.66 ? Color.FromArgb(18, 16, 22) : Color.White;
        }

        private static Color Lighten(Color c, float amount)
        {
            int r = Math.Min(255, (int)(c.R + (255 - c.R) * amount));
            int g = Math.Min(255, (int)(c.G + (255 - c.G) * amount));
            int b = Math.Min(255, (int)(c.B + (255 - c.B) * amount));
            return Color.FromArgb(r, g, b);
        }

        private static Color SampleAccentFromIcon(Image img)
        {
            try
            {
                using (var bmp = new Bitmap(img, new Size(24, 24)))
                {
                    long sr = 0, sg = 0, sb = 0, count = 0;
                    for (int y = 2; y < 22; y++)
                        for (int x = 2; x < 22; x++)
                        {
                            Color p = bmp.GetPixel(x, y);
                            if (p.A < 180) continue;
                            float sat = p.GetSaturation();
                            float bri = p.GetBrightness();
                            if (sat > 0.35f && bri > 0.25f && bri < 0.78f)
                            {
                                sr += p.R; sg += p.G; sb += p.B; count++;
                            }
                        }
                    if (count > 8) return Color.FromArgb((int)(sr / count), (int)(sg / count), (int)(sb / count));
                }
            }
            catch { }
            return Color.Empty;
        }

        private void BuildUi()
        {
            // Vibrant Hero Banner Header with layered game art, glow orbs, floating icon, big device pills & pill tabs
            var header = new Panel { Dock = DockStyle.Top, Height = 166, BackColor = HeaderBg };
            header.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var full = new Rectangle(0, 0, header.Width, header.Height);

                // Base rich diagonal gradient
                using (var bg = new LinearGradientBrush(full, HeaderBg, Color.FromArgb(
                    Math.Min(255, HeaderBg.R + Accent.R / 7),
                    Math.Min(255, HeaderBg.G + Accent.G / 7),
                    Math.Min(255, HeaderBg.B + Accent.B / 7)), 18f))
                    g.FillRectangle(bg, full);

                // Banner art (custom banner.jpg/png if present, else lush zoomed-in artwork bleed from icon)
                if (_bannerArt != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float scale = Math.Max((float)header.Width / _bannerArt.Width, (float)header.Height / _bannerArt.Height);
                    int dw = (int)(_bannerArt.Width * scale);
                    int dh = (int)(_bannerArt.Height * scale);
                    g.DrawImage(_bannerArt, (header.Width - dw) / 2, (header.Height - dh) / 2, dw, dh);
                }
                else if (_heroIcon != null)
                {
                    // Lush enlarged translucent bleed on right side of hero banner
                    var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.28f };
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetColorMatrix(cm);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(_heroIcon, new Rectangle(header.Width - 360, -90, 390, 390),
                            0, 0, _heroIcon.Width, _heroIcon.Height, GraphicsUnit.Pixel, ia);
                    }
                    // Soft decorative energy orbs & diagonal light ribbons
                    using (var orb1 = new SolidBrush(Color.FromArgb(46, Accent)))
                        g.FillEllipse(orb1, header.Width - 260, -70, 260, 260);
                    using (var orb2 = new SolidBrush(Color.FromArgb(40, AccentB)))
                        g.FillEllipse(orb2, 40, -90, 280, 220);
                    using (var ribbon = new Pen(Color.FromArgb(30, 255, 255, 255), 18f))
                    {
                        g.DrawLine(ribbon, 360, -20, 250, 190);
                        g.DrawLine(ribbon, 420, -20, 310, 190);
                    }
                }

                // Smooth layered readability scrim + bottom fade into canvas (keeps busy banners crisp)
                using (var leftFade = new LinearGradientBrush(new Rectangle(0, 0, header.Width, header.Height),
                    Color.FromArgb(242, BgDark), Color.FromArgb(115, HeaderBg), 0f))
                    g.FillRectangle(leftFade, full);
                using (var botFade = new LinearGradientBrush(new Rectangle(0, header.Height - 78, header.Width, 78),
                    Color.FromArgb(0, BgDark), BgDark, 90f))
                    g.FillRectangle(botFade, 0, header.Height - 78, header.Width, 78);

                // Vibrant top gradient accent strip (4px)
                using (var topBar = new LinearGradientBrush(new Rectangle(0, 0, header.Width, 4), Accent, AccentB, 0f))
                    g.FillRectangle(topBar, 0, 0, header.Width, 4);

                // Floating rounded hero icon with soft outer glow
                var iconBox = new Rectangle(24, 22, 74, 74);
                var glowBox = new Rectangle(20, 18, 82, 82);
                using (var gp = CreateRoundPath(glowBox, 18))
                using (var gbr = new SolidBrush(Color.FromArgb(65, Accent)))
                    g.FillPath(gbr, gp);
                if (_heroIcon != null)
                {
                    using (var clip = CreateRoundPath(iconBox, 15))
                    {
                        var st = g.Save();
                        g.SetClip(clip);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(_heroIcon, iconBox);
                        g.Restore(st);
                        using (var rim = new Pen(Color.FromArgb(210, AccentB), 2f))
                            g.DrawPath(rim, clip);
                    }
                }

                // Colorful serial pill badge
                if (!string.IsNullOrWhiteSpace(_manifest.serial))
                {
                    var badgeRect = new Rectangle(114, 67, 94, 22);
                    using (var bp = CreateRoundPath(badgeRect, 11))
                    using (var bbr = new LinearGradientBrush(badgeRect, Accent, AccentB, 0f))
                        g.FillPath(bbr, bp);
                    using (var bf = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                        TextRenderer.DrawText(g, _manifest.serial, bf,
                            badgeRect, AccentText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }

                // Creator signature pill badge (top-right of hero banner)
                {
                    var pill = new Rectangle(header.Width - 208, 22, 184, 52);
                    using (var pp = CreateRoundPath(pill, 26))
                    using (var pbg = new SolidBrush(Color.FromArgb(215, BgDark.R, BgDark.G, BgDark.B)))
                    using (var prim = new Pen(Color.FromArgb(200, 245, 176, 36), 1.5f))
                    {
                        g.FillPath(pbg, pp);
                        g.DrawPath(prim, pp);
                    }
                    if (_creatorLogo != null)
                    {
                        var lr = new Rectangle(pill.X + 6, pill.Y + 6, 40, 40);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(_creatorLogo, lr);
                    }
                    using (var fName = new Font("Segoe UI", 9.6f, FontStyle.Bold))
                    using (var fSub = new Font("Segoe UI", 7.2f, FontStyle.Bold))
                    using (var brGold = new SolidBrush(Color.FromArgb(252, 211, 77)))
                    using (var brSub = new SolidBrush(Color.FromArgb(200, 212, 232)))
                    {
                        g.DrawString("Ricky_Dzm", fName, Brushes.White, pill.X + 52, pill.Y + 9);
                        g.DrawString("THE CHILL BUILDER", fSub, brGold, pill.X + 53, pill.Y + 28);
                    }
                }

                // Subtle bottom divider line
                using (var div = new Pen(Color.FromArgb(140, CardBorder), 1f))
                    g.DrawLine(div, 22, header.Height - 1, header.Width - 22, header.Height - 1);
            };

            string heroTitle = string.IsNullOrWhiteSpace(_manifest.title) ? "PS2 Native PC Port" : _manifest.title;
            float heroFontPt = heroTitle.Length > 33 ? 16.8f : (heroTitle.Length > 27 ? 18.5f : 21f);
            var titleLbl = new Label
            {
                Text = heroTitle,
                UseMnemonic = false,
                Font = new Font("Segoe UI", heroFontPt, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = false,
                AutoEllipsis = true,
                Size = new Size(528, 38),
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(112, 22),
                BackColor = Color.Transparent
            };
            _subLbl = new Label
            {
                Text = "Native PS2 PC port  -  Bring your own disc",
                UseMnemonic = false,
                Font = new Font("Segoe UI", 9.0f),
                ForeColor = Color.FromArgb(210, 220, 238),
                AutoSize = true,
                Location = new Point(218, 69),
                BackColor = Color.Transparent
            };
            _langBtn = new RoundButton("BHS: ID", 566, 65, 76, 24)
            {
                CornerRadius = 11,
                ColorA = Color.FromArgb(215, CardBg.R, CardBg.G, CardBg.B),
                ColorB = Color.FromArgb(215, CardBg.R, CardBg.G, CardBg.B),
                BorderCol = AccentB,
                TextCol = AccentSoft,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold)
            };
            _langBtn.Click += (s, e) => ToggleLanguage();
            header.Controls.Add(titleLbl);
            header.Controls.Add(_subLbl);
            header.Controls.Add(_langBtn);

            // Big, Colorful Visual Device Indicator Cards (easy to spot at a glance!)
            _kbBadge = new DeviceBadge(DeviceKind.Keyboard, "Keyboard") { Location = new Point(378, 102), Size = new Size(148, 56), AccentA = Accent, AccentB = AccentB };
            _mouseBadge = new DeviceBadge(DeviceKind.Mouse, "Mouse") { Location = new Point(534, 102), Size = new Size(148, 56), AccentA = Accent, AccentB = AccentB };
            _stickBadge = new DeviceBadge(DeviceKind.Stick, "Controller") { Location = new Point(690, 102), Size = new Size(148, 56), AccentA = Accent, AccentB = AccentB };
            _kbBadge.Click += (s, e) => SwitchTab(1);
            _mouseBadge.Click += (s, e) => SwitchTab(1);
            _stickBadge.Click += (s, e) => SwitchTab(1);
            header.Controls.Add(_kbBadge);
            header.Controls.Add(_mouseBadge);
            header.Controls.Add(_stickBadge);

            // Rounded Pill Navigation Tabs
            _tabPlayBtn = CreateTabButton("Play & Graphics", 22, 112, 126);
            _tabControlsBtn = CreateTabButton("Controls", 154, 112, 88);
            _tabCheatsBtn = CreateTabButton("Cheats", 248, 112, 118);
            _tabPlayBtn.Click += (s, e) => SwitchTab(0);
            _tabControlsBtn.Click += (s, e) => SwitchTab(1);
            _tabCheatsBtn.Click += (s, e) => SwitchTab(2);
            header.Controls.Add(_tabPlayBtn);
            header.Controls.Add(_tabControlsBtn);
            header.Controls.Add(_tabCheatsBtn);
            Controls.Add(header);

            // Footer Bar (always visible)
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 82, BackColor = HeaderBg };
            var fSep = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = CardBorder };
            footer.Controls.Add(fSep);

            _hotkeyLbl = new Label
            {
                Text = "In-game:   F1 Quick menu   |   F2 Picture style   |   F5 Quick save   |   F8 Quick load   |   F11 Fullscreen",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.3f),
                AutoSize = true,
                Location = new Point(22, 10)
            };
            footer.Controls.Add(_hotkeyLbl);

            var wmLbl = new Label
            {
                Text = "Port by Ricky_Dzm  •  " + AppVersion,
                UseMnemonic = false,
                ForeColor = Color.FromArgb(245, 198, 92),
                Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(698, 10)
            };
            footer.Controls.Add(wmLbl);

            _openSavesBtn = CreateSecondaryButton("Open saves", 22, 34, 106, 36);
            _openSavesBtn.Click += (s, e) => OpenSavesFolder();
            footer.Controls.Add(_openSavesBtn);

            _saveStatesBtn = CreateSecondaryButton("Save states", 134, 34, 106, 36);
            _saveStatesBtn.Click += (s, e) => ShowSaveStatesDialog();
            footer.Controls.Add(_saveStatesBtn);

            _gameFolderBtn = CreateSecondaryButton("Game folder", 246, 34, 106, 36);
            _gameFolderBtn.Click += (s, e) => OpenFolder(_baseDir);
            footer.Controls.Add(_gameFolderBtn);

            _statusLbl = new Label
            {
                Text = "Ready",
                UseMnemonic = false,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.6f),
                AutoSize = true,
                Location = new Point(366, 44)
            };
            footer.Controls.Add(_statusLbl);

            _updateBtn = new RoundButton("Update Available", 458, 35, 152, 34)
            {
                CornerRadius = 9,
                IsGradient = true,
                ColorA = Color.FromArgb(245, 158, 11),
                ColorB = Color.FromArgb(234, 88, 12),
                BorderCol = Color.FromArgb(255, 253, 224, 71),
                TextCol = Color.White,
                Font = new Font("Segoe UI", 8.4f, FontStyle.Bold),
                Visible = false
            };
            _updateBtn.Click += (s, e) =>
            {
                if (_isGameUpdate && !string.IsNullOrEmpty(_updateDownloadUrl))
                {
                    StartGameSelfUpdate();
                    return;
                }
                if (!_isGameUpdate)
                {
                    string hubExe = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(_baseDir.TrimEnd('\\', '/'))) ?? "", "PS2 Native Hub.exe");
                    if (!File.Exists(hubExe)) hubExe = Path.Combine(_baseDir, "PS2 Native Hub.exe");
                    if (File.Exists(hubExe))
                    {
                        try { Process.Start(new ProcessStartInfo { FileName = hubExe, WorkingDirectory = Path.GetDirectoryName(hubExe), UseShellExecute = true }); return; } catch { }
                    }
                }
                if (!string.IsNullOrEmpty(_updateUrl))
                    try { Process.Start(new ProcessStartInfo { FileName = _updateUrl, UseShellExecute = true }); } catch { }
            };
            footer.Controls.Add(_updateBtn);

            _playBtn = new RoundButton("PLAY GAME", 622, 27, 218, 46)
            {
                CornerRadius = 11,
                IsGradient = true,
                ColorA = Accent,
                ColorB = AccentB,
                BorderCol = Color.FromArgb(90, 255, 255, 255),
                TextCol = AccentText,
                Font = new Font("Segoe UI", 12.0f, FontStyle.Bold)
            };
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
            _playPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, AutoScroll = true, AllowDrop = true };
            DragEventHandler isoDragEnter = (s, e) =>
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (files != null && files.Length > 0)
                    {
                        string ext = (Path.GetExtension(files[0]) ?? "").ToLowerInvariant();
                        if (ext == ".iso" || ext == ".bin" || ext == ".cue" || ext == ".chd" || ext == ".cso" || ext == ".zso")
                        {
                            e.Effect = DragDropEffects.Copy;
                            return;
                        }
                    }
                }
                e.Effect = DragDropEffects.None;
            };
            DragEventHandler isoDragDrop = (s, e) =>
            {
                var files = e.Data != null ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
                if (files == null || files.Length == 0) return;
                string f = files[0];
                string ext = (Path.GetExtension(f) ?? "").ToLowerInvariant();
                if (ext != ".iso" && ext != ".bin" && ext != ".cue" && ext != ".chd" && ext != ".cso" && ext != ".zso") return;
                _isoBox.Text = f;
                SaveSettings();
                RefreshIsoStatus();
            };
            _playPage.DragEnter += isoDragEnter;
            _playPage.DragDrop += isoDragDrop;

            // Card 1: Disc Image
            var discCard = CreateCard(22, 16, 816, 104, "PS2 Game Disc Image (.iso / .bin / .chd)", out _discCardLbl);
            discCard.AllowDrop = true;
            discCard.DragEnter += isoDragEnter;
            discCard.DragDrop += isoDragDrop;
            _isoBox = new TextBox
            {
                Location = new Point(16, 36), Width = 674, Height = 28,
                BackColor = InputBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle, ReadOnly = true,
                Font = new Font("Segoe UI", 9.5f),
                AllowDrop = true
            };
            _isoBox.DragEnter += isoDragEnter;
            _isoBox.DragDrop += isoDragDrop;
            _browseIsoBtn = CreateSecondaryButton("Browse ISO...", 700, 34, 100, 29);
            _browseIsoBtn.Click += (s, e) => BrowseIso();
            _isoStatus = new Label { Location = new Point(16, 72), AutoSize = true, BackColor = CardBg, Font = new Font("Segoe UI", 8.8f), UseMnemonic = false };
            discCard.Controls.Add(_isoBox);
            discCard.Controls.Add(_browseIsoBtn);
            discCard.Controls.Add(_isoStatus);
            _playPage.Controls.Add(discCard);

            // Card 2: Display & Graphics
            var gfxCard = CreateCard(22, 134, 816, 234, "Display & Graphics Quality", out _gfxCardLbl);
            _lblGpu = AddLabel(gfxCard, "GPU Renderer:", 16, 42);
            _backendBox = AddCombo(gfxCard, 165, 38, 215, new[] { "Auto (DX12 -> Vulkan)", "Direct3D 12", "Vulkan" });
            _lblScale = AddLabel(gfxCard, "Internal Resolution:", 420, 42);
            _scaleBox = AddCombo(gfxCard, 578, 38, 222, new[] { "1x (Native PS2)", "2x (HD - Fastest)", "3x (Full HD+ - Smooth)", "4x (4K - Heavy GPU)" });

            _lblSharp = AddLabel(gfxCard, "2D / UI Sharpness:", 16, 84);
            _sharpBox = AddCombo(gfxCard, 165, 80, 215, new[] { "Soft", "Sharp (Default)", "Sharpest" });
            _lblLook = AddLabel(gfxCard, "Picture Style (F2):", 420, 84);
            _lookBox = AddCombo(gfxCard, 578, 80, 222, new[] { "(Keep keys.ini)", "sharp_edges", "sharp", "crisp", "crisp_edges", "soft", "soft_edges" });

            _lblVideo = AddLabel(gfxCard, "Video Region:", 16, 126);
            _videoBox = AddCombo(gfxCard, 165, 122, 215, new[] { "Auto", "NTSC (60 Hz)", "PAL (50 Hz)" });

            _wideChk = AddCheck(gfxCard, "Widescreen (16:9)", 420, 124, true);
            _fullChk = AddCheck(gfxCard, "Fullscreen (F11)", 620, 124, false);

            _mipChk = AddCheck(gfxCard, "Mipmapping", 16, 172, true);
            _deintChk = AddCheck(gfxCard, "Deinterlacing", 165, 172, true);
            _hwChk = AddCheck(gfxCard, "Experimental HW Draw", 330, 172, false);
            _patchChk = AddCheck(gfxCard, "Apply Patches (patches.txt)", 578, 172, true);

            _gfxHintLbl = AddHint(gfxCard, "Tip: 2x-3x stays locked 60 FPS with clean audio; 4x (4K) needs heavy GPU and may slow down during intense FX.", 16, 204);
            _playPage.Controls.Add(gfxCard);

            // Card 3: Performance & Players (with 1-Click Presets)
            var perfCard = CreateCard(22, 382, 816, 134, "Performance, FPS & Presets", out _perfCardLbl);
            _lblSpeed = AddLabel(perfCard, "EE CPU Speed:", 16, 40);
            _speedBox = AddCombo(perfCard, 165, 36, 215, new[] { "100% (Console)", "150%", "200% (60fps Boost)", "300%", "400%" });
            _lblPace = AddLabel(perfCard, "Frame Pace:", 420, 40);
            _paceBox = AddCombo(perfCard, 578, 36, 222, new[] { "Default (60 Hz Synced)", "30 FPS (Console)", "60 FPS / Off", "120 FPS (Turbo 2x)", "240 FPS (Turbo 4x)", "Unlimited (Turbo)", "Audio Paced" });

            _lblPreset = AddLabel(perfCard, "Preset:", 16, 76);
            var p1 = CreateSecondaryButton("Fast 1x", 112, 70, 78, 28);
            var p2 = CreateSecondaryButton("Balanced 2x", 196, 70, 96, 28);
            var p3 = CreateSecondaryButton("HD 3x", 298, 70, 76, 28);
            var p4 = CreateSecondaryButton("4K 4x", 380, 70, 76, 28);
            var p5 = CreateSecondaryButton("60 FPS Boost", 462, 70, 112, 28);
            _presetBtns = new[] { p1, p2, p3, p4, p5 };
            p1.Click += (s, e) => { ApplyPreset(1, 1, 100, 0, IsId ? "Preset Cepat 1x diterapkan" : "Fast 1x preset applied"); SetActivePreset(0); };
            p2.Click += (s, e) => { ApplyPreset(2, 1, 100, 0, IsId ? "Preset Seimbang 2x diterapkan" : "Balanced 2x preset applied"); SetActivePreset(1); };
            p3.Click += (s, e) => { ApplyPreset(3, 1, 100, 0, IsId ? "Preset HD 3x diterapkan" : "HD 3x preset applied"); SetActivePreset(2); };
            p4.Click += (s, e) => { ApplyPreset(4, 2, 100, 0, IsId ? "Preset 4K 4x diterapkan (GPU berat)" : "4K 4x preset applied (heavy GPU)"); SetActivePreset(3); };
            p5.Click += (s, e) => { ApplyPreset(2, 1, 200, 2, IsId ? "Preset 60 FPS Boost diterapkan (2x + EE 200%)" : "60 FPS Boost preset applied (2x + EE 200%)"); SetActivePreset(4); };
            _resetGfxBtn = CreateSecondaryButton(IsId ? "Reset Grafis" : "Reset Defaults", 676, 70, 124, 28);
            _resetGfxBtn.Click += (s, e) =>
            {
                _backendBox.SelectedIndex = 0;
                int defScale = (_manifest.defaultScale >= 1 && _manifest.defaultScale <= 4) ? _manifest.defaultScale : 2;
                _scaleBox.SelectedIndex = defScale - 1;
                int defSharp = (_manifest.defaultSharp2d >= 0 && _manifest.defaultSharp2d <= 2) ? _manifest.defaultSharp2d : 1;
                _sharpBox.SelectedIndex = defSharp;
                string defLook = _manifest.defaultLook ?? "(Keep keys.ini)";
                int lookIdx = _lookBox.FindStringExact(defLook);
                _lookBox.SelectedIndex = lookIdx >= 0 ? lookIdx : 0;
                _videoBox.SelectedIndex = 0;
                _wideChk.Checked = _manifest.defaultWidescreen;
                _fullChk.Checked = _manifest.defaultFullscreen;
                _mipChk.Checked = true;
                _deintChk.Checked = true;
                _hwChk.Checked = false;
                _patchChk.Checked = true;
                _multitapChk.Checked = false;
                int defEe = _manifest.defaultEeSpeed >= 100 ? _manifest.defaultEeSpeed : 100;
                _speedBox.SelectedIndex = 0;
                for (int i = 0; i < _speedBox.Items.Count; i++)
                    if (ParseSpeed(_speedBox.Items[i].ToString()) == defEe) { _speedBox.SelectedIndex = i; break; }
                string defPace = _manifest.defaultPace ?? "Default (60 Hz Synced)";
                int paceIdx = _paceBox.FindStringExact(defPace);
                _paceBox.SelectedIndex = paceIdx >= 0 ? paceIdx : 0;
                SetActivePreset(Math.Max(0, Math.Min(3, defScale - 1)));
                SaveSettings();
                _statusLbl.Text = IsId ? "Pengaturan grafis dikembalikan ke bawaan." : "Graphics settings reset to defaults.";
            };
            perfCard.Controls.AddRange(new Control[] { p1, p2, p3, p4, p5, _resetGfxBtn });

            _multitapChk = AddCheck(perfCard, "Enable Multitap (up to 4 Sticks on Port 1)", 16, 104, false);
            _perfHintLbl = AddHint(perfCard, "Default/60Hz + NVIDIA Smooth Motion = 120Hz+ synced.", 420, 106);
            _playPage.Controls.Add(perfCard);

            parent.Controls.Add(_playPage);
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        private void BuildControlsPage(Control parent)
        {
            _controlsPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };
            _ctrlTablePanel = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, Visible = false };
            _controlsPage.Controls.Add(_ctrlTablePanel);

            // Left: Keyboard & Mouse Keymap (modern dark owner-drawn list + keycap pills)
            var kmCard = CreateCard(22, 14, 512, 492, "Keyboard & Mouse  •  Double-click to remap", out _kmCardLbl);

            var listFrame = new Panel
            {
                Location = new Point(14, 38),
                Size = new Size(484, 304),
                BackColor = InputBg,
                Padding = new Padding(1)
            };
            listFrame.Paint += (s, e) =>
            {
                using (var pen = new Pen(CardBorder, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, listFrame.Width - 1, listFrame.Height - 1);
            };

            _keyList = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                MultiSelect = false,
                OwnerDraw = true,
                HideSelection = false,
                HeaderStyle = ColumnHeaderStyle.Nonclickable,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 8.8f)
            };
            _keyList.Columns.Add("PS2 Action", 232);
            _keyList.Columns.Add("Key / Mouse", 228);

            // Taller rows via dummy ImageList (compatible with .NET 4.x csc.exe)
            _keyRowImgList = new ImageList { ImageSize = new Size(1, 28) };
            _keyList.SmallImageList = _keyRowImgList;

            _keyList.DrawColumnHeader += (s, e) =>
            {
                using (var bg = new SolidBrush(HeaderBg))
                    e.Graphics.FillRectangle(bg, e.Bounds);
                using (var line = new Pen(CardBorder, 1f))
                    e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                using (var hf = new Font("Segoe UI", 8.2f, FontStyle.Bold))
                    TextRenderer.DrawText(
                        e.Graphics, e.Header.Text, hf,
                        new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, e.Bounds.Width - 12, e.Bounds.Height),
                        AccentSoft,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix
                    );
            };

            _keyList.DrawItem += (s, e) => { e.DrawDefault = false; };
            _keyList.DrawSubItem += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool selected = e.Item.Selected;
                Color rowBg = selected
                    ? Color.FromArgb(Math.Min(255, Accent.R / 4 + InputBg.R * 3 / 4), Math.Min(255, Accent.G / 4 + InputBg.G * 3 / 4), Math.Min(255, Accent.B / 4 + InputBg.B * 3 / 4))
                    : (e.ItemIndex % 2 == 0 ? InputBg : Color.FromArgb(Math.Max(0, InputBg.R - 4), Math.Max(0, InputBg.G - 4), Math.Max(0, InputBg.B - 4)));

                using (var b = new SolidBrush(rowBg))
                    g.FillRectangle(b, e.Bounds);
                using (var sep = new Pen(Color.FromArgb(32, 255, 255, 255), 1f))
                    g.DrawLine(sep, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

                if (e.ColumnIndex == 0)
                {
                    if (selected)
                    {
                        using (var bar = new SolidBrush(Accent))
                            g.FillRectangle(bar, e.Bounds.Left, e.Bounds.Top + 3, 3, e.Bounds.Height - 6);
                    }
                    string actionKey = e.ItemIndex < KeyActions.Length ? KeyActions[e.ItemIndex].Key : "";
                    Color dotCol = TextMuted;
                    string glyph = "";
                    if (actionKey == "cross") { dotCol = Color.FromArgb(96, 165, 250); glyph = "✕"; }
                    else if (actionKey == "circle") { dotCol = Color.FromArgb(248, 113, 113); glyph = "○"; }
                    else if (actionKey == "square") { dotCol = Color.FromArgb(244, 114, 182); glyph = "□"; }
                    else if (actionKey == "triangle") { dotCol = Color.FromArgb(52, 211, 153); glyph = "△"; }

                    int textX = e.Bounds.Left + 10;
                    if (glyph.Length > 0)
                    {
                        var pill = new Rectangle(e.Bounds.Left + 8, e.Bounds.Top + 5, 18, e.Bounds.Height - 10);
                        using (var pb = new SolidBrush(Color.FromArgb(36, dotCol)))
                        using (var pp = new Pen(Color.FromArgb(140, dotCol), 1f))
                        using (var path = DeviceBadge.RoundedRect(pill, 5))
                        {
                            g.FillPath(pb, path);
                            g.DrawPath(pp, path);
                        }
                        using (var gf = new Font("Segoe UI Symbol", 8.2f, FontStyle.Bold))
                            TextRenderer.DrawText(g, glyph, gf, pill, dotCol,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        textX = pill.Right + 7;
                    }
                    using (var rf = new Font("Segoe UI", 8.6f, selected ? FontStyle.Bold : FontStyle.Regular))
                        TextRenderer.DrawText(
                            g, e.SubItem.Text, rf,
                            new Rectangle(textX, e.Bounds.Top, e.Bounds.Right - textX - 4, e.Bounds.Height),
                            selected ? Color.White : TextMain,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix
                        );
                }
                else
                {
                    string[] parts = (e.SubItem.Text ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                    int kx = e.Bounds.Left + 6;
                    using (var kf = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                    {
                        foreach (var rawP in parts)
                        {
                            string label = rawP.Trim()
                                .Replace("Left Mouse", "LMB")
                                .Replace("Right Mouse", "RMB")
                                .Replace("Middle Mouse", "MMB")
                                .Replace("Keypad Enter", "NumEnt")
                                .Replace("Left Shift", "LShift")
                                .Replace("Mouse X2", "Mouse5")
                                .Replace("Mouse X1", "Mouse4");
                            if (label.Length == 0) continue;
                            var sz = TextRenderer.MeasureText(g, label, kf, new Size(200, 22), TextFormatFlags.NoPadding);
                            int pw = Math.Max(26, sz.Width + 14);
                            if (kx + pw > e.Bounds.Right - 4) break;
                            var kp = new Rectangle(kx, e.Bounds.Top + 4, pw, e.Bounds.Height - 8);
                            bool isNone = label.Equals("None", StringComparison.OrdinalIgnoreCase);
                            using (var path = DeviceBadge.RoundedRect(kp, 5))
                            using (var kb = new SolidBrush(isNone ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(selected ? 64 : 38, Accent)))
                            using (var kpen = new Pen(isNone ? CardBorder : Color.FromArgb(selected ? 180 : 105, Accent), 1f))
                            {
                                g.FillPath(kb, path);
                                g.DrawPath(kpen, path);
                            }
                            TextRenderer.DrawText(g, label, kf, kp, isNone ? TextMuted : (selected ? Color.White : AccentSoft),
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                            kx += pw + 5;
                        }
                    }
                }
            };

            _keyList.DoubleClick += (s, e) => BeginKeyCapture();
            _keyList.SelectedIndexChanged += (s, e) => UpdateCaptureButtons();
            _keyList.HandleCreated += (s, e) => { try { SetWindowTheme(_keyList.Handle, "DarkMode_Explorer", null); } catch { } };
            listFrame.Controls.Add(_keyList);
            kmCard.Controls.Add(listFrame);

            _remapPromptLbl = new Label
            {
                Text = "Select an action and click Remap Key (or double-click any row).",
                UseMnemonic = false,
                ForeColor = TextMuted,
                BackColor = CardBg,
                Font = new Font("Segoe UI", 8.2f),
                AutoSize = true,
                Location = new Point(14, 349)
            };
            kmCard.Controls.Add(_remapPromptLbl);

            _captureBtn = new RoundButton("Remap Key / Mouse", 14, 371, 162, 34)
            {
                CornerRadius = 8,
                IsGradient = true,
                ColorA = Accent,
                ColorB = AccentB,
                TextCol = AccentText,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            _captureBtn.Click += (s, e) => BeginKeyCapture();
            kmCard.Controls.Add(_captureBtn);

            _clearKeyBtn = CreateSecondaryButton("Clear", 184, 371, 86, 34);
            _clearKeyBtn.Click += (s, e) => ClearSelectedKey();
            kmCard.Controls.Add(_clearKeyBtn);

            _resetKmBtn = CreateSecondaryButton("Reset Defaults", 278, 371, 114, 34);
            _resetKmBtn.Click += (s, e) => ResetDefaultKeys();
            kmCard.Controls.Add(_resetKmBtn);

            _saveKmBtn = CreateSecondaryButton("Save", 400, 371, 98, 34);
            _saveKmBtn.Click += (s, e) => { SaveKeysIni(); _statusLbl.Text = IsId ? "Tersimpan ke game\\keys.ini" : "Saved game\\keys.ini"; };
            kmCard.Controls.Add(_saveKmBtn);

            // Clean Mouse-as-Stick sub-card
            _mouseBox = new Panel
            {
                Location = new Point(14, 415),
                Size = new Size(484, 62),
                BackColor = InputBg
            };
            _mouseBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = DeviceBadge.RoundedRect(new Rectangle(0, 0, _mouseBox.Width - 1, _mouseBox.Height - 1), 8))
                using (var pen = new Pen(CardBorder, 1f))
                    e.Graphics.DrawPath(pen, path);
                using (var mf1 = new Font("Segoe UI", 7.2f, FontStyle.Bold))
                using (var mf2 = new Font("Segoe UI", 7.2f))
                {
                    TextRenderer.DrawText(e.Graphics, IsId ? "MOUSE SEBAGAI STICK" : "MOUSE-AS-STICK", mf1,
                        new Point(12, 7), AccentSoft, TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(e.Graphics, IsId ? "Tombol sistem: F1 · F2 · F5 · F8 · F9 · F11" : "Reserved keys: F1 · F2 · F5 · F8 · F9 · F11",
                        mf2, new Point(256, 7), TextMuted, TextFormatFlags.NoPrefix);
                }
            };
            _lblMouseStick = AddLabel(_mouseBox, "Stick:", 12, 31);
            _mouseStickBox = AddCombo(_mouseBox, 52, 27, 74, new[] { "off", "left", "right" });
            _lblMouseSpeed = AddLabel(_mouseBox, "Speed:", 136, 31);
            _mouseSpeedNum = new NumericUpDown
            {
                Location = new Point(182, 28), Width = 58, DecimalPlaces = 1, Increment = 0.2m, Minimum = 0.1m, Maximum = 10.0m, Value = 1.0m,
                BackColor = HeaderBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle
            };
            _mouseBox.Controls.Add(_mouseSpeedNum);
            _lblMouseInvert = AddLabel(_mouseBox, "Invert:", 252, 31);
            _mouseInvertBox = AddCombo(_mouseBox, 298, 27, 68, new[] { "off", "x", "y", "both" });
            _lblMouseDz = AddLabel(_mouseBox, "DZ%:", 378, 31);
            _mouseDeadNum = new NumericUpDown
            {
                Location = new Point(416, 28), Width = 56, Minimum = 0, Maximum = 90, Value = 0,
                BackColor = HeaderBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle
            };
            _mouseBox.Controls.Add(_mouseDeadNum);
            _mouseStickBox.SelectedIndexChanged += (s, e) => SaveKeysIni();
            _mouseInvertBox.SelectedIndexChanged += (s, e) => SaveKeysIni();
            _mouseSpeedNum.ValueChanged += (s, e) => SaveKeysIni();
            _mouseDeadNum.ValueChanged += (s, e) => SaveKeysIni();
            kmCard.Controls.Add(_mouseBox);

            _ctrlTablePanel.Controls.Add(kmCard);

            // Right: Visual Stick / Gamepad Mapping Card (with Live Button Tester!)
            var stickCard = CreateCard(546, 14, 292, 492, "Controller / Gamepad", out _stickCardLbl);
            _stickLiveLbl = new Label
            {
                Text = "●  Checking controller...",
                UseMnemonic = false,
                ForeColor = TextMuted,
                BackColor = InputBg,
                Font = new Font("Segoe UI", 8.0f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(10, 0, 6, 0),
                AutoSize = false,
                Size = new Size(264, 30),
                Location = new Point(14, 38)
            };
            _stickLiveLbl.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(CardBorder, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, _stickLiveLbl.Width - 1, _stickLiveLbl.Height - 1);
            };
            stickCard.Controls.Add(_stickLiveLbl);

            // Structured modern visual mapping table + live controller button highlighting
            var padRows = new[] {
                new[] { "✕  Cross",     "A / Cross",     "60A5FA" },
                new[] { "○  Circle",    "B / Circle",    "F87171" },
                new[] { "□  Square",    "X / Square",    "F472B6" },
                new[] { "△  Triangle",  "Y / Triangle",  "34D399" },
                new[] { "L1 / R1",      "LB / RB",       "94A3B8" },
                new[] { "L2 / R2",      "LT / RT",       "94A3B8" },
                new[] { "L3 / R3",      "LS / RS Click", "94A3B8" },
                new[] { "Left Stick",   "Move",          "38BDF8" },
                new[] { "Right Stick",  "Camera",        "38BDF8" },
                new[] { "D-Pad",        "D-Pad",         "94A3B8" },
                new[] { "Select / Start","Back / Start", "FBBF24" }
            };
            _padTable = new Panel
            {
                Location = new Point(14, 76),
                Size = new Size(264, 294),
                BackColor = InputBg
            };
            _padTable.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bpen = new Pen(CardBorder, 1f))
                    g.DrawRectangle(bpen, 0, 0, _padTable.Width - 1, _padTable.Height - 1);
                // Header
                using (var hb = new SolidBrush(HeaderBg))
                    g.FillRectangle(hb, 1, 1, _padTable.Width - 2, 24);
                using (var hf = new Font("Segoe UI", 7.6f, FontStyle.Bold))
                using (var lf = new Font("Segoe UI Symbol", 8.2f, FontStyle.Bold))
                using (var rf = new Font("Segoe UI", 8.0f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, IsId ? "TOMBOL PS2" : "PS2 BUTTON", hf, new Rectangle(10, 1, 118, 24), AccentSoft, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, _activePadMask != 0 ? (IsId ? "STICK (LIVE ●)" : "PAD (LIVE ●)") : (IsId ? "TOMBOL STICK" : "CONTROLLER"),
                        hf, new Rectangle(144, 1, 114, 24), _activePadMask != 0 ? OkGreen : AccentSoft, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    int rowY = 26;
                    int rowStep = 24;
                    for (int i = 0; i < padRows.Length; i++)
                    {
                        bool pressed = (_activePadMask & (1 << i)) != 0;
                        if (pressed)
                        {
                            using (var hi = new SolidBrush(Color.FromArgb(48, 52, 211, 153)))
                                g.FillRectangle(hi, 1, rowY, _padTable.Width - 2, rowStep);
                            using (var bar = new SolidBrush(OkGreen))
                                g.FillRectangle(bar, 1, rowY + 2, 3, rowStep - 4);
                        }
                        else if (i % 2 == 1)
                        {
                            using (var alt = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                                g.FillRectangle(alt, 1, rowY, _padTable.Width - 2, rowStep);
                        }
                        Color tint = pressed ? OkGreen : ColorTranslator.FromHtml("#" + padRows[i][2]);
                        TextRenderer.DrawText(g, padRows[i][0], lf, new Rectangle(10, rowY, 118, rowStep), pressed ? Color.White : tint,
                            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, "↔", rf, new Rectangle(124, rowY, 18, rowStep), pressed ? OkGreen : TextMuted,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        var pill = new Rectangle(145, rowY + 3, 108, rowStep - 6);
                        using (var pp = DeviceBadge.RoundedRect(pill, 4))
                        using (var pb = new SolidBrush(pressed ? Color.FromArgb(195, 16, 185, 129) : Color.FromArgb(30, tint)))
                        using (var ppen = new Pen(pressed ? OkGreen : Color.FromArgb(90, tint), pressed ? 1.4f : 1f))
                        {
                            g.FillPath(pb, pp);
                            g.DrawPath(ppen, pp);
                        }
                        TextRenderer.DrawText(g, padRows[i][1], rf, pill, pressed ? Color.White : TextMain,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                        rowY += rowStep;
                    }
                }
            };
            stickCard.Controls.Add(_padTable);

            _visualMapBtn = new RoundButton("Visual Map (KB / Mouse / Pad)...", 14, 378, 264, 42)
            {
                CornerRadius = 9,
                IsGradient = false,
                ColorA = Color.FromArgb(30, 41, 59),
                ColorB = Color.FromArgb(30, 41, 59),
                TextCol = AccentSoft,
                BorderCol = Accent,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            _visualMapBtn.Click += (s, e) =>
            {
                if (_ctrlVisualPanel != null)
                {
                    _ctrlTablePanel.Visible = false;
                    _ctrlVisualPanel.Visible = true;
                    _ctrlVisualPanel.BringToFront();
                    _ctrlVisualPanel.Invalidate(true);
                }
            };
            stickCard.Controls.Add(_visualMapBtn);

            _remapPadBtn = new RoundButton("Remap Controller Buttons...", 14, 430, 264, 38)
            {
                CornerRadius = 9,
                IsGradient = true,
                ColorA = Accent,
                ColorB = AccentB,
                TextCol = AccentText,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _remapPadBtn.Click += (s, e) => ShowPadRemapDialog();
            stickCard.Controls.Add(_remapPadBtn);

            _ctrlTablePanel.Controls.Add(stickCard);

            // Default inline Visual Mapper panel (no popup needed!)
            _ctrlVisualPanel = BuildInlineVisualMapperPanel();
            _controlsPage.Controls.Add(_ctrlVisualPanel);
            _ctrlVisualPanel.BringToFront();

            parent.Controls.Add(_controlsPage);
        }

        private sealed class VisualZone
        {
            public Rectangle Rect;
            public string KeyToken;     // token stored in _keyMap (KB/Mouse) or pad action key (Gamepad)
            public string Display;      // label drawn on key
            public bool IsReserved;
            public string ReservedHint;
            public bool IsPad;
            public string DefaultPadBtn;
            public VisualZone(int x, int y, int w, int h, string token, string display, bool reserved = false, string resHint = "", bool isPad = false, string defPad = "")
            {
                Rect = new Rectangle(x, y, w, h);
                KeyToken = token;
                Display = display;
                IsReserved = reserved;
                ReservedHint = resHint;
                IsPad = isPad;
                DefaultPadBtn = defPad;
            }
        }

        private static string ShortActionLabel(string key)
        {
            switch ((key ?? "").ToLowerInvariant())
            {
                case "cross": return "X Jump";
                case "circle": return "O Heavy";
                case "square": return "□ Atk";
                case "triangle": return "△ Spec";
                case "left_up": return "LS ↑";
                case "left_down": return "LS ↓";
                case "left_left": return "LS ←";
                case "left_right": return "LS →";
                case "right_up": return "RS ↑";
                case "right_down": return "RS ↓";
                case "right_left": return "RS ←";
                case "right_right": return "RS →";
                case "dpad_up": return "DP ↑";
                case "dpad_down": return "DP ↓";
                case "dpad_left": return "DP ←";
                case "dpad_right": return "DP →";
                case "l1": return "L1";
                case "r1": return "R1";
                case "l2": return "L2";
                case "r2": return "R2";
                case "l3": return "L3";
                case "r3": return "R3";
                case "start": return "Start";
                case "select": return "Select";
                case "roll": return "Roll";
                case "rage": return "Rage";
                default: return key;
            }
        }

        private static string PrettyPadButton(string b)
        {
            switch ((b ?? "").ToLowerInvariant())
            {
                case "a": return "A / Cross";
                case "b": return "B / Circle";
                case "x": return "X / Square";
                case "y": return "Y / Triangle";
                case "leftshoulder": return "LB / L1";
                case "rightshoulder": return "RB / R1";
                case "lefttrigger": return "LT / L2 / ZL";
                case "righttrigger": return "RT / R2 / ZR";
                case "leftstick": return "LS Click";
                case "rightstick": return "RS Click";
                case "back": return "Back / Select";
                case "start": return "Start";
                case "dpup": return "D-Pad Up";
                case "dpdown": return "D-Pad Down";
                case "dpleft": return "D-Pad Left";
                case "dpright": return "D-Pad Right";
                default: return b;
            }
        }

        private List<KeyActionDef> FindActionsForToken(string token)
        {
            var list = new List<KeyActionDef>();
            if (string.IsNullOrEmpty(token)) return list;
            foreach (var act in KeyActions)
            {
                string val;
                if (!_keyMap.TryGetValue(act.Key, out val) || string.IsNullOrWhiteSpace(val)) continue;
                foreach (var part in val.Split(','))
                {
                    if (string.Equals(part.Trim(), token, StringComparison.OrdinalIgnoreCase))
                    {
                        list.Add(act);
                        break;
                    }
                }
            }
            return list;
        }

        private Panel BuildInlineVisualMapperPanel()
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = BgDark, Visible = true };
            const float DesignW = 916f, DesignH = 334f;
            bool id = IsId;
            string keysPath = Path.Combine(ResolveSafe(_manifest.gameDir ?? "game"), "keys.ini");

            var padMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "cross", "a" }, { "circle", "b" }, { "square", "x" }, { "triangle", "y" },
                { "l1", "leftshoulder" }, { "r1", "rightshoulder" },
                { "l2", "lefttrigger" }, { "r2", "righttrigger" },
                { "l3", "leftstick" }, { "r3", "rightstick" },
                { "select", "back" }, { "start", "start" },
                { "dpad_up", "dpup" }, { "dpad_down", "dpdown" },
                { "dpad_left", "dpleft" }, { "dpad_right", "dpright" }
            };
            Action loadPadMap = () =>
            {
                if (!File.Exists(keysPath)) return;
                try
                {
                    foreach (var raw in File.ReadAllLines(keysPath, Encoding.UTF8))
                    {
                        string t = raw.Trim();
                        if (string.IsNullOrEmpty(t) || t.StartsWith("#") || t.StartsWith(";")) continue;
                        int eq = t.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = t.Substring(0, eq).Trim();
                        string v = t.Substring(eq + 1).Trim().ToLowerInvariant();
                        if (k.StartsWith("pad_", StringComparison.OrdinalIgnoreCase))
                            padMap[k.Substring(4)] = v;
                    }
                }
                catch { }
            };
            Action savePadMap = () =>
            {
                try
                {
                    var lines = File.Exists(keysPath) ? new List<string>(File.ReadAllLines(keysPath, Encoding.UTF8)) : new List<string>();
                    lines.RemoveAll(l => l.Trim().StartsWith("pad_", StringComparison.OrdinalIgnoreCase));
                    foreach (var kv in padMap)
                        lines.Add(("pad_" + kv.Key).PadRight(18) + "= " + kv.Value);
                    string dir = Path.GetDirectoryName(keysPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllText(keysPath, string.Join(Environment.NewLine, lines) + Environment.NewLine, new UTF8Encoding(false));
                }
                catch { }
            };
            loadPadMap();

            // Build Keyboard zones (design space 916 x 334)
            var kbZones = new List<VisualZone>();
            int kH = 44;
            kbZones.Add(new VisualZone(10, 12, 46, kH, "Esc", "Esc"));
            string[] fKeys = { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" };
            var fRes = new Dictionary<string, string> { { "F1", "Menu" }, { "F2", "Look" }, { "F5", "Save" }, { "F8", "Shot" }, { "F9", "Load" }, { "F11", "Full" } };
            for (int i = 0; i < 12; i++)
            {
                string fk = fKeys[i];
                bool res = fRes.ContainsKey(fk);
                kbZones.Add(new VisualZone(74 + i * 48, 12, 43, kH, fk, fk, res, res ? fRes[fk] : ""));
            }
            string[] numRow = { "`", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "=" };
            for (int i = 0; i < numRow.Length; i++) kbZones.Add(new VisualZone(10 + i * 44, 66, 40, kH, numRow[i], numRow[i]));
            kbZones.Add(new VisualZone(582, 66, 86, kH, "Backspace", "Bksp"));
            kbZones.Add(new VisualZone(10, 118, 62, kH, "Tab", "Tab"));
            string[] qRow = { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "[", "]" };
            for (int i = 0; i < qRow.Length; i++) kbZones.Add(new VisualZone(77 + i * 44, 118, 40, kH, qRow[i], qRow[i]));
            kbZones.Add(new VisualZone(605, 118, 63, kH, "\\", "\\"));
            kbZones.Add(new VisualZone(10, 170, 74, kH, "Caps Lock", "Caps"));
            string[] aRow = { "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "'" };
            for (int i = 0; i < aRow.Length; i++) kbZones.Add(new VisualZone(89 + i * 44, 170, 40, kH, aRow[i], aRow[i]));
            kbZones.Add(new VisualZone(573, 170, 95, kH, "Enter", "Enter"));
            kbZones.Add(new VisualZone(10, 222, 92, kH, "Left Shift", "L-Shift"));
            string[] zRow = { "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/" };
            for (int i = 0; i < zRow.Length; i++) kbZones.Add(new VisualZone(107 + i * 44, 222, 40, kH, zRow[i], zRow[i]));
            kbZones.Add(new VisualZone(547, 222, 74, kH, "Right Shift", "R-Shift"));
            kbZones.Add(new VisualZone(626, 222, 42, kH, "Up", "↑"));
            kbZones.Add(new VisualZone(10, 274, 70, kH, "Left Ctrl", "Ctrl"));
            kbZones.Add(new VisualZone(85, 274, 58, kH, "Left Alt", "Alt"));
            kbZones.Add(new VisualZone(148, 274, 232, kH, "Space", "Space"));
            kbZones.Add(new VisualZone(385, 274, 80, kH, "Keypad Enter", "NumEnt"));
            kbZones.Add(new VisualZone(470, 274, 62, kH, "Right Ctrl", "RCtrl"));
            kbZones.Add(new VisualZone(537, 274, 42, kH, "Left", "←"));
            kbZones.Add(new VisualZone(582, 274, 42, kH, "Down", "↓"));
            kbZones.Add(new VisualZone(627, 274, 42, kH, "Right", "→"));

            var mouseZones = new List<VisualZone>
            {
                new VisualZone(48, 22, 58, 96, "Left Mouse", "LMB"),
                new VisualZone(146, 22, 58, 96, "Right Mouse", "RMB"),
                new VisualZone(112, 34, 28, 56, "Middle Mouse", "MMB"),
                new VisualZone(54, 148, 66, 34, "Wheel Up", "Wheel ↑"),
                new VisualZone(132, 148, 66, 34, "Wheel Down", "Wheel ↓"),
                new VisualZone(14, 102, 28, 52, "Mouse X2", "X2"),
                new VisualZone(14, 162, 28, 52, "Mouse X1", "X1")
            };

            var padZones = new List<VisualZone>();
            int mode = 0; // 0 = KB & Mouse, 1 = Gamepad
            VisualZone hovered = null;

            Action rebuildPadZones = () =>
            {
                padZones.Clear();
                if (_padStyle == 0)
                {
                    padZones.Add(new VisualZone(218, 8, 98, 22, "l2", "L2", false, "", true, "lefttrigger"));
                    padZones.Add(new VisualZone(600, 8, 98, 22, "r2", "R2", false, "", true, "righttrigger"));
                    padZones.Add(new VisualZone(204, 34, 126, 26, "l1", "L1", false, "", true, "leftshoulder"));
                    padZones.Add(new VisualZone(586, 34, 126, 26, "r1", "R1", false, "", true, "rightshoulder"));
                    padZones.Add(new VisualZone(262, 102, 38, 38, "dpad_up", "↑", false, "", true, "dpup"));
                    padZones.Add(new VisualZone(262, 174, 38, 38, "dpad_down", "↓", false, "", true, "dpdown"));
                    padZones.Add(new VisualZone(226, 138, 38, 38, "dpad_left", "←", false, "", true, "dpleft"));
                    padZones.Add(new VisualZone(298, 138, 38, 38, "dpad_right", "→", false, "", true, "dpright"));
                    padZones.Add(new VisualZone(348, 82, 32, 24, "select", "•••", false, "", true, "back"));
                    padZones.Add(new VisualZone(536, 82, 32, 24, "start", "≡", false, "", true, "start"));
                    padZones.Add(new VisualZone(344, 198, 68, 68, "l3", "L3", false, "", true, "leftstick"));
                    padZones.Add(new VisualZone(504, 198, 68, 68, "r3", "R3", false, "", true, "rightstick"));
                    padZones.Add(new VisualZone(616, 98, 44, 44, "triangle", "△", false, "", true, "y"));
                    padZones.Add(new VisualZone(616, 178, 44, 44, "cross", "X", false, "", true, "a"));
                    padZones.Add(new VisualZone(576, 138, 44, 44, "square", "□", false, "", true, "x"));
                    padZones.Add(new VisualZone(656, 138, 44, 44, "circle", "O", false, "", true, "b"));
                }
                else if (_padStyle == 1)
                {
                    padZones.Add(new VisualZone(228, 8, 98, 22, "l2", "LT", false, "", true, "lefttrigger"));
                    padZones.Add(new VisualZone(590, 8, 98, 22, "r2", "RT", false, "", true, "righttrigger"));
                    padZones.Add(new VisualZone(212, 34, 126, 26, "l1", "LB", false, "", true, "leftshoulder"));
                    padZones.Add(new VisualZone(578, 34, 126, 26, "r1", "RB", false, "", true, "rightshoulder"));
                    padZones.Add(new VisualZone(254, 108, 68, 68, "l3", "LS", false, "", true, "leftstick"));
                    padZones.Add(new VisualZone(352, 184, 34, 34, "dpad_up", "↑", false, "", true, "dpup"));
                    padZones.Add(new VisualZone(352, 244, 34, 34, "dpad_down", "↓", false, "", true, "dpdown"));
                    padZones.Add(new VisualZone(322, 214, 34, 34, "dpad_left", "←", false, "", true, "dpleft"));
                    padZones.Add(new VisualZone(382, 214, 34, 34, "dpad_right", "→", false, "", true, "dpright"));
                    padZones.Add(new VisualZone(398, 128, 36, 24, "select", "View", false, "", true, "back"));
                    padZones.Add(new VisualZone(482, 128, 36, 24, "start", "Menu", false, "", true, "start"));
                    padZones.Add(new VisualZone(506, 198, 68, 68, "r3", "RS", false, "", true, "rightstick"));
                    padZones.Add(new VisualZone(616, 98, 44, 44, "triangle", "Y", false, "", true, "y"));
                    padZones.Add(new VisualZone(616, 178, 44, 44, "cross", "A", false, "", true, "a"));
                    padZones.Add(new VisualZone(576, 138, 44, 44, "square", "X", false, "", true, "x"));
                    padZones.Add(new VisualZone(656, 138, 44, 44, "circle", "B", false, "", true, "b"));
                }
                else
                {
                    padZones.Add(new VisualZone(228, 8, 98, 22, "l2", "ZL", false, "", true, "lefttrigger"));
                    padZones.Add(new VisualZone(590, 8, 98, 22, "r2", "ZR", false, "", true, "righttrigger"));
                    padZones.Add(new VisualZone(212, 34, 126, 26, "l1", "L", false, "", true, "leftshoulder"));
                    padZones.Add(new VisualZone(578, 34, 126, 26, "r1", "R", false, "", true, "rightshoulder"));
                    padZones.Add(new VisualZone(254, 108, 68, 68, "l3", "LS", false, "", true, "leftstick"));
                    padZones.Add(new VisualZone(352, 184, 34, 34, "dpad_up", "↑", false, "", true, "dpup"));
                    padZones.Add(new VisualZone(352, 244, 34, 34, "dpad_down", "↓", false, "", true, "dpdown"));
                    padZones.Add(new VisualZone(322, 214, 34, 34, "dpad_left", "←", false, "", true, "dpleft"));
                    padZones.Add(new VisualZone(382, 214, 34, 34, "dpad_right", "→", false, "", true, "dpright"));
                    padZones.Add(new VisualZone(398, 120, 34, 24, "select", "-", false, "", true, "back"));
                    padZones.Add(new VisualZone(484, 120, 34, 24, "start", "+", false, "", true, "start"));
                    padZones.Add(new VisualZone(506, 198, 68, 68, "r3", "RS", false, "", true, "rightstick"));
                    padZones.Add(new VisualZone(616, 98, 44, 44, "triangle", "X", false, "", true, "y"));
                    padZones.Add(new VisualZone(616, 178, 44, 44, "cross", "B", false, "", true, "a"));
                    padZones.Add(new VisualZone(576, 138, 44, 44, "square", "Y", false, "", true, "x"));
                    padZones.Add(new VisualZone(656, 138, 44, 44, "circle", "A", false, "", true, "b"));
                }
            };
            rebuildPadZones();

            // Top bar inside Controls tab (y=12, total width 816)
            var tabKb = new RoundButton("Keyboard & Mouse", 22, 12, 158, 34)
            { CornerRadius = 9, IsGradient = true, ColorA = Accent, ColorB = AccentB, TextCol = AccentText, Font = new Font("Segoe UI", 8.6f, FontStyle.Bold) };
            var tabPad = new RoundButton("Stick / Gamepad", 188, 12, 146, 34)
            { CornerRadius = 9, IsGradient = false, ColorA = CardBg, ColorB = CardBg, BorderCol = CardBorder, TextCol = TextMain, Font = new Font("Segoe UI", 8.6f, FontStyle.Bold) };

            var stylePs5 = new RoundButton("PS5", 348, 13, 66, 32)
            { CornerRadius = 8, IsGradient = true, ColorA = Accent, ColorB = AccentB, TextCol = AccentText, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), Visible = false };
            var styleXbox = new RoundButton("Xbox", 420, 13, 66, 32)
            { CornerRadius = 8, IsGradient = false, ColorA = CardBg, ColorB = CardBg, BorderCol = CardBorder, TextCol = TextMain, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), Visible = false };
            var styleSw = new RoundButton("Switch", 492, 13, 74, 32)
            { CornerRadius = 8, IsGradient = false, ColorA = CardBg, ColorB = CardBg, BorderCol = CardBorder, TextCol = TextMain, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold), Visible = false };

            var resetBtn = CreateSecondaryButton(id ? "Reset Default" : "Reset", 614, 12, 110, 34);
            var tableBtn = CreateSecondaryButton(id ? "Tabel Daftar" : "List View", 732, 12, 106, 34);
            tableBtn.Click += (s, e) =>
            {
                _ctrlVisualPanel.Visible = false;
                _ctrlTablePanel.Visible = true;
                _ctrlTablePanel.BringToFront();
            };

            var canvas = new Panel { Location = new Point(22, 54), Size = new Size(816, 344), BackColor = CardBg, Cursor = Cursors.Hand };
            _visualCanvas = canvas;
            typeof(Panel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, canvas, new object[] { true });

            var infoBar = new Label
            {
                Location = new Point(22, 406), Size = new Size(816, 38),
                BackColor = CardBg, ForeColor = TextMain,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 12, 0),
                Text = id ? "Arahkan kursor ke tombol untuk melihat fungsi. Klik tombol mana saja untuk ubah mapping PS2."
                          : "Hover any button to see its PS2 function. Click any button to remap it directly."
            };
            var legendLbl = new Label
            {
                Location = new Point(22, 450), Size = new Size(816, 48),
                BackColor = HeaderBg, ForeColor = TextMuted,
                Font = new Font("Segoe UI", 7.8f),
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 12, 0),
                Text = id
                    ? "DEFAULT:  WASD = Gerak  •  IJKL = Kamera  •  Space/Enter = X  •  E/MMB = O  •  LMB = □  •  RMB = △  •  Shift = L1  •  F = R1  •  Q = L2  •  R = R2  •  Esc = Start\r\nSISTEM (terkunci):  F1 Menu  •  F2 Look  •  F5 Save  •  F8 Screenshot  •  F9 Load  •  F11 Fullscreen  •  Menu Cepat Stick: Select + Start / Guide"
                    : "DEFAULTS:  WASD = Move  •  IJKL = Camera  •  Space/Enter = X  •  E/MMB = O  •  LMB = □  •  RMB = △  •  Shift = L1  •  F = R1  •  Q = L2  •  R = R2  •  Esc = Start\r\nSYSTEM (locked):  F1 Menu  •  F2 Look  •  F5 Save  •  F8 Screenshot  •  F9 Load  •  F11 Fullscreen  •  Stick Quick Menu: Select + Start / Guide"
            };

            Action updateStylePills = () =>
            {
                stylePs5.Visible = styleXbox.Visible = styleSw.Visible = (mode == 1);
                stylePs5.IsGradient = (_padStyle == 0); stylePs5.ColorA = _padStyle == 0 ? Accent : CardBg; stylePs5.ColorB = _padStyle == 0 ? AccentB : CardBg; stylePs5.TextCol = _padStyle == 0 ? AccentText : TextMain;
                styleXbox.IsGradient = (_padStyle == 1); styleXbox.ColorA = _padStyle == 1 ? Accent : CardBg; styleXbox.ColorB = _padStyle == 1 ? AccentB : CardBg; styleXbox.TextCol = _padStyle == 1 ? AccentText : TextMain;
                styleSw.IsGradient = (_padStyle == 2); styleSw.ColorA = _padStyle == 2 ? Accent : CardBg; styleSw.ColorB = _padStyle == 2 ? AccentB : CardBg; styleSw.TextCol = _padStyle == 2 ? AccentText : TextMain;
                stylePs5.Invalidate(); styleXbox.Invalidate(); styleSw.Invalidate();
            };
            Action updateTabs = () =>
            {
                tabKb.IsGradient = (mode == 0); tabKb.ColorA = mode == 0 ? Accent : CardBg; tabKb.ColorB = mode == 0 ? AccentB : CardBg; tabKb.TextCol = mode == 0 ? AccentText : TextMain;
                tabPad.IsGradient = (mode == 1); tabPad.ColorA = mode == 1 ? Accent : CardBg; tabPad.ColorB = mode == 1 ? AccentB : CardBg; tabPad.TextCol = mode == 1 ? AccentText : TextMain;
                tabKb.Invalidate(); tabPad.Invalidate();
                updateStylePills();
                canvas.Invalidate();
            };

            tabKb.Click += (s, e) => { mode = 0; hovered = null; updateTabs(); };
            tabPad.Click += (s, e) => { mode = 1; hovered = null; loadPadMap(); rebuildPadZones(); updateTabs(); };
            stylePs5.Click += (s, e) => { _padStyle = 0; SaveSettings(); hovered = null; rebuildPadZones(); updateStylePills(); canvas.Invalidate(); };
            styleXbox.Click += (s, e) => { _padStyle = 1; SaveSettings(); hovered = null; rebuildPadZones(); updateStylePills(); canvas.Invalidate(); };
            styleSw.Click += (s, e) => { _padStyle = 2; SaveSettings(); hovered = null; rebuildPadZones(); updateStylePills(); canvas.Invalidate(); };

            resetBtn.Click += (s, e) =>
            {
                if (mode == 0) { ResetDefaultKeys(); infoBar.Text = id ? "Mapping Keyboard & Mouse dikembalikan ke default." : "Keyboard & Mouse mapping reset to defaults."; }
                else
                {
                    padMap["cross"] = "a"; padMap["circle"] = "b"; padMap["square"] = "x"; padMap["triangle"] = "y";
                    padMap["l1"] = "leftshoulder"; padMap["r1"] = "rightshoulder";
                    padMap["l2"] = "lefttrigger"; padMap["r2"] = "righttrigger";
                    padMap["l3"] = "leftstick"; padMap["r3"] = "rightstick";
                    padMap["select"] = "back"; padMap["start"] = "start";
                    padMap["dpad_up"] = "dpup"; padMap["dpad_down"] = "dpdown";
                    padMap["dpad_left"] = "dpleft"; padMap["dpad_right"] = "dpright";
                    savePadMap();
                    infoBar.Text = id ? "Mapping Stick / Gamepad dikembalikan ke default." : "Gamepad mapping reset to defaults.";
                }
                canvas.Invalidate();
            };

            Func<Point, VisualZone> hitTest = rawPt =>
            {
                float sx = canvas.Width / DesignW, sy = canvas.Height / DesignH;
                var pt = new Point((int)(rawPt.X / sx), (int)(rawPt.Y / sy));
                if (mode == 0)
                {
                    foreach (var z in kbZones) if (z.Rect.Contains(pt)) return z;
                    var mPt = new Point(pt.X - 682, pt.Y);
                    foreach (var z in mouseZones) if (z.Rect.Contains(mPt)) return z;
                }
                else
                {
                    foreach (var z in padZones) if (z.Rect.Contains(pt)) return z;
                }
                return null;
            };

            canvas.MouseMove += (s, e) =>
            {
                var z = hitTest(e.Location);
                if (z != hovered)
                {
                    hovered = z;
                    if (z != null)
                    {
                        if (z.IsReserved) infoBar.Text = "[" + z.KeyToken + "]  🔒  " + (id ? "Tombol sistem runtime: " : "System hotkey: ") + z.ReservedHint;
                        else if (z.IsPad)
                        {
                            string cur = padMap.ContainsKey(z.KeyToken) ? padMap[z.KeyToken] : z.DefaultPadBtn;
                            infoBar.Text = "PS2 " + ShortActionLabel(z.KeyToken) + "  ↔  " + PrettyPadButton(cur) +
                                (id ? "   (default: " + PrettyPadButton(z.DefaultPadBtn) + ")  •  Klik untuk ubah"
                                    : "   (default: " + PrettyPadButton(z.DefaultPadBtn) + ")  •  Click to remap");
                        }
                        else
                        {
                            var acts = FindActionsForToken(z.KeyToken);
                            if (acts.Count > 0)
                            {
                                var names = new List<string>();
                                foreach (var a in acts) names.Add(a.Label);
                                infoBar.Text = "[" + z.KeyToken + "]  →  " + string.Join("  +  ", names.ToArray()) + (id ? "   •  Klik untuk ubah" : "   •  Click to remap");
                            }
                            else infoBar.Text = "[" + z.KeyToken + "]  →  " + (id ? "Belum dipakai  •  Klik untuk atur fungsi PS2" : "Unbound  •  Click to assign a PS2 action");
                        }
                    }
                    canvas.Invalidate();
                }
            };

            canvas.MouseClick += (s, e) =>
            {
                var z = hitTest(e.Location);
                if (z == null) return;
                if (z.IsReserved)
                {
                    infoBar.Text = id ? (z.KeyToken + " terkunci untuk sistem runtime (" + z.ReservedHint + ").") : (z.KeyToken + " is locked for runtime system (" + z.ReservedHint + ").");
                    return;
                }
                var menu = new ContextMenuStrip { BackColor = HeaderBg, ForeColor = TextMain, ShowImageMargin = false };
                if (z.IsPad)
                {
                    string[] sdlButtons = { "a", "b", "x", "y", "leftshoulder", "rightshoulder", "lefttrigger", "righttrigger", "leftstick", "rightstick", "back", "start", "dpup", "dpdown", "dpleft", "dpright" };
                    string cur = padMap.ContainsKey(z.KeyToken) ? padMap[z.KeyToken] : z.DefaultPadBtn;
                    menu.Items.Add(new ToolStripMenuItem("PS2 " + ShortActionLabel(z.KeyToken) + " ↔ ...") { Enabled = false });
                    menu.Items.Add(new ToolStripSeparator());
                    foreach (var b in sdlButtons)
                    {
                        string bCap = b;
                        var item = new ToolStripMenuItem((b == cur ? "✓  " : "     ") + PrettyPadButton(b));
                        item.Click += (ms, me) => { padMap[z.KeyToken] = bCap; savePadMap(); infoBar.Text = (id ? "Tersimpan: PS2 " : "Saved: PS2 ") + ShortActionLabel(z.KeyToken) + " ↔ " + PrettyPadButton(bCap); canvas.Invalidate(); };
                        menu.Items.Add(item);
                    }
                }
                else
                {
                    menu.Items.Add(new ToolStripMenuItem((id ? "Atur tombol [" : "Map key [") + z.KeyToken + "] → ...") { Enabled = false });
                    menu.Items.Add(new ToolStripSeparator());
                    var clearItem = new ToolStripMenuItem(id ? "✕  Kosongkan tombol ini (Unbind)" : "✕  Unbind this key");
                    clearItem.Click += (ms, me) =>
                    {
                        foreach (var act in FindActionsForToken(z.KeyToken))
                        {
                            string cur = _keyMap.ContainsKey(act.Key) ? _keyMap[act.Key] : "";
                            var remain = new List<string>();
                            foreach (var p in cur.Split(',')) { string pt = p.Trim(); if (!string.IsNullOrEmpty(pt) && !string.Equals(pt, z.KeyToken, StringComparison.OrdinalIgnoreCase)) remain.Add(pt); }
                            _keyMap[act.Key] = string.Join(", ", remain.ToArray());
                        }
                        RefreshKeyList(_keyList.SelectedIndices.Count > 0 ? _keyList.SelectedIndices[0] : -1);
                        SaveKeysIni();
                        infoBar.Text = "[" + z.KeyToken + "] " + (id ? "dikosongkan." : "unbound.");
                        canvas.Invalidate();
                    };
                    menu.Items.Add(clearItem);
                    menu.Items.Add(new ToolStripSeparator());
                    var existingForKey = FindActionsForToken(z.KeyToken);
                    if (existingForKey.Count > 0)
                    {
                        var warnNames = new List<string>();
                        foreach (var ea in existingForKey) warnNames.Add(ShortActionLabel(ea.Key));
                        menu.Items.Add(new ToolStripMenuItem((id ? "⚠ Sedang dipakai: " : "⚠ Currently bound: ") + string.Join(", ", warnNames.ToArray())) { Enabled = false });
                        menu.Items.Add(new ToolStripSeparator());
                    }
                    foreach (var act in KeyActions)
                    {
                        var aCap = act;
                        var item = new ToolStripMenuItem(aCap.Label + "  (" + ShortActionLabel(aCap.Key) + ")");
                        item.Click += (ms, me) =>
                        {
                            string prevActs = "";
                            var conflicts = FindActionsForToken(z.KeyToken);
                            if (conflicts.Count > 0 && (conflicts.Count > 1 || conflicts[0].Key != aCap.Key))
                            {
                                var cn = new List<string>();
                                foreach (var c in conflicts) if (c.Key != aCap.Key) cn.Add(ShortActionLabel(c.Key));
                                if (cn.Count > 0) prevActs = (id ? "  •  ⚠ juga dipakai: " : "  •  ⚠ also bound to: ") + string.Join(", ", cn.ToArray());
                            }
                            _keyMap[aCap.Key] = z.KeyToken;
                            RefreshKeyList(Array.IndexOf(KeyActions, aCap));
                            SaveKeysIni();
                            infoBar.Text = (id ? "Tersimpan: [" : "Saved: [") + z.KeyToken + "] → " + aCap.Label + prevActs;
                            canvas.Invalidate();
                        };
                        menu.Items.Add(item);
                    }
                    menu.Items.Add(new ToolStripSeparator());
                    var altMenu = new ToolStripMenuItem(id ? "+ Tambah sebagai tombol cadangan (Alt Key)" : "+ Add as alternate key");
                    foreach (var act in KeyActions)
                    {
                        var aCap = act;
                        var altItem = new ToolStripMenuItem(aCap.Label + "  (" + ShortActionLabel(aCap.Key) + ")");
                        altItem.Click += (ms, me) =>
                        {
                            string cur = _keyMap.ContainsKey(aCap.Key) ? _keyMap[aCap.Key] : "";
                            var parts = new List<string>();
                            bool found = false;
                            foreach (var p in cur.Split(',')) { string pt = p.Trim(); if (!string.IsNullOrEmpty(pt)) { parts.Add(pt); if (string.Equals(pt, z.KeyToken, StringComparison.OrdinalIgnoreCase)) found = true; } }
                            if (!found) parts.Add(z.KeyToken);
                            _keyMap[aCap.Key] = string.Join(", ", parts.ToArray());
                            RefreshKeyList(Array.IndexOf(KeyActions, aCap));
                            SaveKeysIni();
                            infoBar.Text = (id ? "Ditambahkan: [" : "Added alt: [") + z.KeyToken + "] → " + aCap.Label + " (" + _keyMap[aCap.Key] + ")";
                            canvas.Invalidate();
                        };
                        altMenu.DropDownItems.Add(altItem);
                    }
                    menu.Items.Add(altMenu);
                }
                menu.Show(canvas, e.Location);
            };

            Func<string, Color> groupTint = actKey =>
            {
                switch ((actKey ?? "").ToLowerInvariant())
                {
                    case "left_up": case "left_down": case "left_left": case "left_right": return Color.FromArgb(56, 189, 248);
                    case "right_up": case "right_down": case "right_left": case "right_right": return Color.FromArgb(52, 211, 153);
                    case "dpad_up": case "dpad_down": case "dpad_left": case "dpad_right": return Color.FromArgb(148, 163, 184);
                    case "l1": case "r1": case "l2": case "r2": case "l3": case "r3": return Color.FromArgb(167, 139, 250);
                    case "start": case "select": return Color.FromArgb(251, 191, 36);
                    case "roll": case "rage": return Color.FromArgb(251, 146, 60);
                    default: return Accent;
                }
            };

            Action<Graphics, string, Font, Rectangle, Color> drawCentered = (gg, txt, fnt, rc, col) =>
            {
                if (string.IsNullOrEmpty(txt)) return;
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var br = new SolidBrush(col))
                    gg.DrawString(txt, fnt, br, new RectangleF(rc.X, rc.Y, rc.Width, rc.Height), sf);
            };

            canvas.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var bgGrad = new LinearGradientBrush(new Rectangle(0, 0, canvas.Width, canvas.Height), Color.FromArgb(20, 24, 34), Color.FromArgb(14, 17, 25), 90f))
                    g.FillRectangle(bgGrad, 0, 0, canvas.Width, canvas.Height);
                using (var border = new Pen(CardBorder, 1f))
                    g.DrawRectangle(border, 0, 0, canvas.Width - 1, canvas.Height - 1);

                var stScale = g.Save();
                g.ScaleTransform(canvas.Width / DesignW, canvas.Height / DesignH);
                using (var fKey = new Font("Segoe UI", 7.8f, FontStyle.Bold))
                using (var fSub = new Font("Segoe UI", 6.2f, FontStyle.Bold))
                using (var fTiny = new Font("Segoe UI", 6.0f, FontStyle.Bold))
                using (var fBig = new Font("Segoe UI", 12.0f, FontStyle.Bold))
                {
                    if (mode == 0)
                    {
                        foreach (var z in kbZones)
                        {
                            var acts = FindActionsForToken(z.KeyToken);
                            bool mapped = acts.Count > 0, isHov = (z == hovered);
                            Color gt = mapped ? groupTint(acts[0].Key) : Accent;
                            Color baseCol = z.IsReserved ? Color.FromArgb(66, 50, 18) : (mapped ? Color.FromArgb(isHov ? 235 : 185, gt.R / 2 + 24, gt.G / 2 + 24, gt.B / 2 + 30) : (isHov ? Color.FromArgb(50, 60, 82) : Color.FromArgb(30, 36, 50)));
                            Color lipCol = z.IsReserved ? Color.FromArgb(42, 30, 10) : (mapped ? Color.FromArgb(200, gt.R / 3, gt.G / 3, gt.B / 3) : Color.FromArgb(18, 22, 32));
                            Color rim = z.IsReserved ? WarnOrange : (isHov ? Color.White : (mapped ? gt : Color.FromArgb(52, 62, 82)));
                            var lipRect = new Rectangle(z.Rect.X, z.Rect.Y + 3, z.Rect.Width, z.Rect.Height - 1);
                            var topRect = new Rectangle(z.Rect.X, z.Rect.Y, z.Rect.Width, z.Rect.Height - 3);
                            using (var lp = DeviceBadge.RoundedRect(lipRect, 6)) using (var lbr = new SolidBrush(lipCol)) g.FillPath(lbr, lp);
                            using (var p = DeviceBadge.RoundedRect(topRect, 6)) using (var br = new SolidBrush(baseCol)) using (var pn = new Pen(rim, isHov ? 1.8f : (mapped || z.IsReserved ? 1.3f : 1f))) { g.FillPath(br, p); g.DrawPath(pn, p); }
                            drawCentered(g, z.Display, fKey, new Rectangle(topRect.X, topRect.Y + (mapped || z.IsReserved ? 2 : 0), topRect.Width, mapped || z.IsReserved ? 20 : topRect.Height), Color.White);
                            if (z.IsReserved) drawCentered(g, z.ReservedHint, fSub, new Rectangle(topRect.X, topRect.Y + 21, topRect.Width, 16), WarnOrange);
                            else if (mapped) drawCentered(g, ShortActionLabel(acts[0].Key), fSub, new Rectangle(topRect.X, topRect.Y + 21, topRect.Width, 16), Color.FromArgb(245, 250, 255));
                        }
                        using (var sep = new Pen(CardBorder, 1f)) g.DrawLine(sep, 680, 16, 680, (int)DesignH - 16);
                        int mx = 682;
                        var mBody = new Rectangle(mx + 42, 14, 168, 254);
                        using (var bp = DeviceBadge.RoundedRect(mBody, 70)) using (var bbr = new LinearGradientBrush(mBody, Color.FromArgb(30, 36, 52), Color.FromArgb(18, 22, 32), 90f)) using (var bpen = new Pen(Color.FromArgb(72, 86, 112), 1.8f)) { g.FillPath(bbr, bp); g.DrawPath(bpen, bp); }
                        using (var pLine = new Pen(Color.FromArgb(52, 64, 86), 1.2f)) g.DrawArc(pLine, mx + 44, 96, 164, 48, 180, 180);
                        foreach (var z in mouseZones)
                        {
                            var r = new Rectangle(z.Rect.X + mx, z.Rect.Y, z.Rect.Width, z.Rect.Height);
                            var acts = FindActionsForToken(z.KeyToken);
                            bool mapped = acts.Count > 0, isHov = (z == hovered);
                            Color gt = mapped ? groupTint(acts[0].Key) : Accent;
                            Color fill = mapped ? Color.FromArgb(isHov ? 235 : 185, gt.R / 2 + 24, gt.G / 2 + 24, gt.B / 2 + 30) : (isHov ? Color.FromArgb(52, 63, 84) : Color.FromArgb(32, 39, 54));
                            Color rim = isHov ? Color.White : (mapped ? gt : Color.FromArgb(62, 74, 96));
                            int rad = (z.KeyToken == "Middle Mouse") ? 12 : ((z.KeyToken == "Left Mouse" || z.KeyToken == "Right Mouse") ? 18 : 7);
                            using (var p = DeviceBadge.RoundedRect(r, rad)) using (var br = new SolidBrush(fill)) using (var pn = new Pen(rim, isHov ? 1.8f : (mapped ? 1.3f : 1f))) { g.FillPath(br, p); g.DrawPath(pn, p); }
                            if (z.KeyToken == "Middle Mouse")
                            {
                                drawCentered(g, "MMB", fTiny, new Rectangle(r.X, r.Y + 4, r.Width, 16), Color.White);
                                if (mapped) drawCentered(g, ShortActionLabel(acts[0].Key).Replace(" ", "\n"), fTiny, new Rectangle(r.X - 2, r.Y + 20, r.Width + 4, 32), Color.White);
                            }
                            else if (z.KeyToken == "Mouse X1" || z.KeyToken == "Mouse X2")
                            {
                                drawCentered(g, z.Display, fTiny, new Rectangle(r.X, r.Y + 4, r.Width, 18), Color.White);
                                if (mapped) drawCentered(g, ShortActionLabel(acts[0].Key), fTiny, new Rectangle(r.X - 2, r.Y + 22, r.Width + 4, 24), Color.FromArgb(245, 250, 255));
                            }
                            else
                            {
                                drawCentered(g, z.Display, fKey, new Rectangle(r.X, r.Y + (mapped ? 3 : 0), r.Width, mapped ? r.Height / 2 : r.Height), Color.White);
                                if (mapped) drawCentered(g, ShortActionLabel(acts[0].Key), fSub, new Rectangle(r.X, r.Y + r.Height / 2 - 2, r.Width, r.Height / 2), Color.FromArgb(245, 250, 255));
                            }
                        }
                        drawCentered(g, "MOUSE", fTiny, new Rectangle(mx + 14, 280, 212, 22), TextMuted);
                    }
                    else
                    {
                        Color shellTop = _padStyle == 0 ? Color.FromArgb(Math.Min(255, 195 + Accent.R / 4), Math.Min(255, 195 + Accent.G / 4), Math.Min(255, 200 + Accent.B / 4)) : Color.FromArgb(28 + Accent.R / 7, 30 + Accent.G / 7, 38 + Accent.B / 7);
                        Color shellBot = _padStyle == 0 ? Color.FromArgb(Math.Min(255, 120 + AccentB.R / 3), Math.Min(255, 120 + AccentB.G / 3), Math.Min(255, 128 + AccentB.B / 3)) : Color.FromArgb(16 + AccentB.R / 9, 18 + AccentB.G / 9, 24 + AccentB.B / 9);
                        using (var gp = new GraphicsPath())
                        {
                            if (_padStyle == 0)
                            {
                                gp.AddBezier(268, 60, 208, 60, 178, 92, 152, 174); gp.AddBezier(152, 174, 126, 256, 126, 302, 164, 308);
                                gp.AddBezier(164, 308, 198, 314, 226, 286, 254, 244); gp.AddBezier(254, 244, 276, 216, 304, 232, 336, 244);
                                gp.AddLine(336, 244, 580, 244); gp.AddBezier(580, 244, 612, 232, 640, 216, 662, 244);
                                gp.AddBezier(662, 244, 690, 286, 718, 314, 752, 308); gp.AddBezier(752, 308, 790, 302, 790, 256, 764, 174);
                                gp.AddBezier(764, 174, 738, 92, 708, 60, 648, 60); gp.AddLine(648, 60, 268, 60);
                            }
                            else if (_padStyle == 1)
                            {
                                gp.AddBezier(256, 58, 200, 62, 172, 108, 160, 194); gp.AddBezier(160, 194, 152, 254, 164, 300, 204, 304);
                                gp.AddBezier(204, 304, 238, 308, 268, 268, 308, 236); gp.AddBezier(308, 236, 332, 226, 360, 236, 396, 236);
                                gp.AddLine(396, 236, 520, 236); gp.AddBezier(520, 236, 556, 236, 584, 226, 608, 236);
                                gp.AddBezier(608, 236, 648, 268, 678, 308, 712, 304); gp.AddBezier(712, 304, 752, 300, 764, 254, 756, 194);
                                gp.AddBezier(756, 194, 744, 108, 716, 62, 660, 58); gp.AddBezier(660, 58, 560, 48, 356, 48, 256, 58);
                            }
                            else
                            {
                                gp.AddBezier(252, 60, 202, 64, 174, 108, 166, 192); gp.AddBezier(166, 192, 160, 252, 176, 300, 214, 302);
                                gp.AddBezier(214, 302, 246, 304, 276, 262, 314, 234); gp.AddLine(314, 234, 602, 234);
                                gp.AddBezier(602, 234, 640, 262, 670, 304, 702, 302); gp.AddBezier(702, 302, 740, 300, 756, 252, 750, 192);
                                gp.AddBezier(750, 192, 742, 108, 714, 64, 664, 60); gp.AddLine(664, 60, 252, 60);
                            }
                            gp.CloseFigure();
                            using (var gPen = new Pen(Color.FromArgb(72, Accent), 10f)) g.DrawPath(gPen, gp);
                            using (var sbr = new LinearGradientBrush(new Rectangle(120, 48, 676, 270), shellTop, shellBot, 90f)) g.FillPath(sbr, gp);
                            var oldClip = g.Save(); g.SetClip(gp);
                            if (_padStyle == 0)
                            {
                                using (var collar = DeviceBadge.RoundedRect(new Rectangle(294, 146, 328, 152), 54)) using (var cBr = new SolidBrush(Color.FromArgb(24, 28, 36))) g.FillPath(cBr, collar);
                                using (var tp = new GraphicsPath()) { tp.AddLine(388, 60, 528, 60); tp.AddLine(528, 60, 514, 134); tp.AddLine(514, 134, 402, 134); tp.CloseFigure(); using (var tpBr = new SolidBrush(Color.FromArgb(26, 30, 40))) g.FillPath(tpBr, tp); using (var lbL = new Pen(Accent, 3.2f)) using (var lbR = new Pen(AccentB, 3.2f)) { g.DrawLine(lbL, 388, 62, 402, 132); g.DrawLine(lbR, 528, 62, 514, 132); } }
                                drawCentered(g, "PS5", fTiny, new Rectangle(402, 86, 112, 20), AccentSoft);
                            }
                            else if (_padStyle == 1)
                            {
                                using (var xbBg = new SolidBrush(Color.FromArgb(18, 22, 28))) using (var xbPen = new Pen(AccentB, 2.6f)) { g.FillEllipse(xbBg, 434, 68, 48, 48); g.DrawEllipse(xbPen, 434, 68, 48, 48); }
                                drawCentered(g, "X", fBig, new Rectangle(434, 68, 48, 48), AccentSoft);
                            }
                            else
                            {
                                using (var jl = new SolidBrush(Color.FromArgb(205, Accent))) g.FillRectangle(jl, 140, 52, 92, 260);
                                using (var jr = new SolidBrush(Color.FromArgb(205, AccentB))) g.FillRectangle(jr, 684, 52, 92, 260);
                                using (var swHome = new SolidBrush(Color.FromArgb(24, 28, 36))) using (var swPen = new Pen(AccentSoft, 1.6f)) { g.FillEllipse(swHome, 442, 152, 32, 32); g.DrawEllipse(swPen, 442, 152, 32, 32); }
                                drawCentered(g, "SW", fTiny, new Rectangle(434, 152, 48, 32), TextMain);
                            }
                            g.Restore(oldClip);
                            using (var spen = new Pen(Color.FromArgb(215, AccentB), 2.2f)) g.DrawPath(spen, gp);
                        }
                        int dpX = _padStyle == 0 ? 220 : 316, dpY = _padStyle == 0 ? 96 : 178, dpSz = _padStyle == 0 ? 122 : 106;
                        using (var dpBg = new SolidBrush(Color.FromArgb(20, 24, 34))) using (var dpPen = new Pen(Color.FromArgb(62, 74, 98), 1.4f)) { g.FillEllipse(dpBg, dpX, dpY, dpSz, dpSz); g.DrawEllipse(dpPen, dpX, dpY, dpSz, dpSz); }
                        using (var fbBg = new SolidBrush(Color.FromArgb(20, 24, 34))) using (var fbPen = new Pen(Color.FromArgb(62, 74, 98), 1.4f)) { g.FillEllipse(fbBg, 570, 92, 136, 136); g.DrawEllipse(fbPen, 570, 92, 136, 136); }
                        int lsWX = _padStyle == 0 ? 336 : 246, lsWY = _padStyle == 0 ? 190 : 100;
                        foreach (var ptWell in new[] { new Point(lsWX, lsWY), new Point(498, 190) }) using (var wbr = new SolidBrush(Color.FromArgb(14, 18, 26))) using (var wpn = new Pen(Color.FromArgb(68, 82, 108), 2f)) { g.FillEllipse(wbr, ptWell.X, ptWell.Y, 84, 84); g.DrawEllipse(wpn, ptWell.X, ptWell.Y, 84, 84); }
                        foreach (var z in padZones)
                        {
                            bool isHov = (z == hovered);
                            bool isLive = false;
                            if (_activePadMask != 0)
                            {
                                string tk = z.KeyToken;
                                if (tk == "cross") isLive = (_activePadMask & (1 << 0)) != 0;
                                else if (tk == "circle") isLive = (_activePadMask & (1 << 1)) != 0;
                                else if (tk == "square") isLive = (_activePadMask & (1 << 2)) != 0;
                                else if (tk == "triangle") isLive = (_activePadMask & (1 << 3)) != 0;
                                else if (tk == "l1" || tk == "r1") isLive = (_activePadMask & (1 << 4)) != 0;
                                else if (tk == "l2" || tk == "r2") isLive = (_activePadMask & (1 << 5)) != 0;
                                else if (tk == "l3") isLive = (_activePadMask & ((1 << 6) | (1 << 7))) != 0;
                                else if (tk == "r3") isLive = (_activePadMask & ((1 << 6) | (1 << 8))) != 0;
                                else if (tk.StartsWith("dpad_")) isLive = (_activePadMask & (1 << 9)) != 0;
                                else if (tk == "select" || tk == "start") isLive = (_activePadMask & (1 << 10)) != 0;
                            }
                            bool isFace = (z.KeyToken == "cross" || z.KeyToken == "circle" || z.KeyToken == "square" || z.KeyToken == "triangle");
                            bool isStick = (z.KeyToken == "l3" || z.KeyToken == "r3");
                            Color btnCol = Color.FromArgb(72, 84, 110);
                            if (_padStyle == 1) { if (z.KeyToken == "cross") btnCol = Color.FromArgb(16, 185, 129); else if (z.KeyToken == "circle") btnCol = Color.FromArgb(239, 68, 68); else if (z.KeyToken == "square") btnCol = Color.FromArgb(59, 130, 246); else if (z.KeyToken == "triangle") btnCol = Color.FromArgb(245, 158, 11); }
                            else if (_padStyle == 2) { if (isFace) btnCol = Color.FromArgb(148, 163, 184); }
                            else { if (z.KeyToken == "cross") btnCol = Color.FromArgb(59, 130, 246); else if (z.KeyToken == "circle") btnCol = Color.FromArgb(244, 63, 94); else if (z.KeyToken == "square") btnCol = Color.FromArgb(217, 70, 239); else if (z.KeyToken == "triangle") btnCol = Color.FromArgb(16, 185, 129); }
                            if (z.KeyToken == "l1" || z.KeyToken == "l2") btnCol = Accent;
                            else if (z.KeyToken == "r1" || z.KeyToken == "r2") btnCol = AccentB;
                            if (isLive) btnCol = OkGreen;
                            Color fill = isLive ? Color.FromArgb(240, OkGreen) : (isHov ? Color.FromArgb(235, btnCol) : Color.FromArgb(isFace ? 185 : (isStick ? 220 : 165), btnCol.R / 2 + 12, btnCol.G / 2 + 12, btnCol.B / 2 + 18));
                            Color rim = isLive ? Color.White : (isHov ? Color.White : btnCol);
                            if (isFace || isStick)
                            {
                                using (var br = new SolidBrush(fill)) using (var pn = new Pen(rim, isLive || isHov ? 2.6f : 1.8f)) { g.FillEllipse(br, z.Rect); g.DrawEllipse(pn, z.Rect); }
                                if (isStick) { var inner = new Rectangle(z.Rect.X + 14, z.Rect.Y + 14, z.Rect.Width - 28, z.Rect.Height - 28); using (var ibr = new SolidBrush(Color.FromArgb(28, 34, 48))) using (var ipn = new Pen(isLive ? OkGreen : Color.FromArgb(90, 108, 138), isLive ? 2f : 1.2f)) { g.FillEllipse(ibr, inner); g.DrawEllipse(ipn, inner); } }
                            }
                            else using (var p = DeviceBadge.RoundedRect(z.Rect, 7)) using (var br = new SolidBrush(fill)) using (var pn = new Pen(rim, isLive || isHov ? 2.2f : 1.2f)) { g.FillPath(br, p); g.DrawPath(pn, p); }
                            drawCentered(g, z.Display, isFace ? fBig : fKey, z.Rect, Color.White);
                        }
                        string styleName = _padStyle == 0 ? "PS5 DualSense" : (_padStyle == 1 ? "Xbox Controller" : "Nintendo Switch Pro");
                        string liveTag = _activePadMask != 0 ? "  •  ● LIVE" : "";
                        drawCentered(g, styleName + liveTag + "  •  " + (id ? "Klik tombol mana saja untuk ubah mapping" : "Click any button to remap"), fTiny, new Rectangle(200, 304, 516, 20), _activePadMask != 0 ? OkGreen : AccentSoft);
                    }
                }
                g.Restore(stScale);
            };

            host.Controls.AddRange(new Control[] { tabKb, tabPad, stylePs5, styleXbox, styleSw, resetBtn, tableBtn, canvas, infoBar, legendLbl });
            return host;
        }

        private void ShowPadRemapDialog()
        {
            var padDefs = new[] {
                new[] { "cross", "Cross (X)", "a" },
                new[] { "circle", "Circle (O)", "b" },
                new[] { "square", "Square ([])", "x" },
                new[] { "triangle", "Triangle (/\\)", "y" },
                new[] { "l1", "L1", "leftshoulder" },
                new[] { "r1", "R1", "rightshoulder" },
                new[] { "l3", "L3 (Stick Click)", "leftstick" },
                new[] { "r3", "R3 (Stick Click)", "rightstick" },
                new[] { "select", "Select", "back" },
                new[] { "start", "Start", "start" },
                new[] { "dpad_up", "D-Pad Up", "dpup" },
                new[] { "dpad_down", "D-Pad Down", "dpdown" },
                new[] { "dpad_left", "D-Pad Left", "dpleft" },
                new[] { "dpad_right", "D-Pad Right", "dpright" }
            };
            string[] sdlButtons = { "a", "b", "x", "y", "leftshoulder", "rightshoulder", "leftstick", "rightstick", "back", "start", "dpup", "dpdown", "dpleft", "dpright" };

            string keysPath = Path.Combine(ResolveSafe(_manifest.gameDir ?? "game"), "keys.ini");
            var current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(keysPath))
            {
                foreach (var raw in File.ReadAllLines(keysPath, Encoding.UTF8))
                {
                    string t = raw.Trim();
                    if (t.StartsWith("#") || !t.Contains("=")) continue;
                    int eq = t.IndexOf('=');
                    string k = t.Substring(0, eq).Trim();
                    string v = t.Substring(eq + 1).Trim().ToLowerInvariant();
                    if (k.StartsWith("pad_", StringComparison.OrdinalIgnoreCase))
                        current[k.Substring(4)] = v;
                }
            }

            using (var dlg = new Form())
            {
                dlg.Text = (_manifest.title ?? "Game") + " - Remap Controller (game\\keys.ini)";
                dlg.Size = new Size(460, 520);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = BgDark;
                dlg.ForeColor = TextMain;
                dlg.KeyPreview = true;
                dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

                var boxes = new List<ComboBox>();
                for (int i = 0; i < padDefs.Length; i++)
                {
                    int y = 16 + i * 30;
                    dlg.Controls.Add(new Label { Text = padDefs[i][1], Location = new Point(20, y + 4), AutoSize = true, ForeColor = TextMain });
                    var cb = new ThemedCombo
                    {
                        Location = new Point(210, y), Width = 215, Height = 25,
                        BoxBg = InputBg, BoxBorder = CardBorder, BoxHover = AccentB, BoxText = TextMain, BoxAccent = Accent
                    };
                    cb.Items.AddRange(sdlButtons);
                    string val = current.ContainsKey(padDefs[i][0]) ? current[padDefs[i][0]] : padDefs[i][2];
                    SelectText(cb, val);
                    if (cb.SelectedIndex < 0) SelectText(cb, padDefs[i][2]);
                    dlg.Controls.Add(cb);
                    boxes.Add(cb);
                }

                var saveBtn = new RoundButton("Save Controller Map", 20, 442, 180, 34)
                { CornerRadius = 8, IsGradient = true, ColorA = Accent, ColorB = AccentB, TextCol = AccentText, Font = new Font("Segoe UI", 9.0f, FontStyle.Bold) };
                saveBtn.Click += (s, e) =>
                {
                    try
                    {
                        string content = File.Exists(keysPath) ? File.ReadAllText(keysPath, Encoding.UTF8) : "";
                        for (int i = 0; i < padDefs.Length; i++)
                            content = SetIniLine(content, "pad_" + padDefs[i][0], boxes[i].Text);
                        Directory.CreateDirectory(Path.GetDirectoryName(keysPath));
                        File.WriteAllText(keysPath, content, new UTF8Encoding(false));
                        _statusLbl.Text = "Saved controller map to game\\keys.ini";
                    }
                    catch { }
                    dlg.Close();
                };

                var resetBtn = CreateSecondaryButton("Reset Defaults", 210, 442, 120, 34);
                resetBtn.Click += (s, e) => { for (int i = 0; i < padDefs.Length; i++) SelectText(boxes[i], padDefs[i][2]); };

                var cancelBtn = CreateSecondaryButton("Cancel", 340, 442, 85, 34);
                cancelBtn.Click += (s, e) => dlg.Close();

                dlg.Controls.AddRange(new Control[] { saveBtn, resetBtn, cancelBtn });
                dlg.ShowDialog(this);
            }
        }

        private void ApplyDarkScroll(Control c)
        {
            if (c == null) return;
            c.HandleCreated += (s, e) => { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
        }

        private void ShowInGameCodesDialog()
        {
            if (string.IsNullOrWhiteSpace(_inGameCodesText)) return;
            using (var dlg = new Form())
            {
                dlg.Text = (_manifest.title ?? "Game") + " - Built-In Cheat Codes & Notes";
                dlg.Size = new Size(560, 460);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = BgDark;
                dlg.ForeColor = TextMain;
                dlg.KeyPreview = true;
                dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

                var tb = new TextBox
                {
                    Location = new Point(16, 16),
                    Size = new Size(512, 344),
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = InputBg,
                    ForeColor = TextMain,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = new Font("Consolas", 9.0f),
                    Text = _inGameCodesText
                };
                tb.SelectionStart = 0;
                tb.SelectionLength = 0;
                ApplyDarkScroll(tb);
                dlg.Controls.Add(tb);

                var copyBtn = new RoundButton("Copy All", 16, 372, 130, 36)
                { CornerRadius = 8, IsGradient = true, ColorA = Accent, ColorB = AccentB, TextCol = AccentText, Font = new Font("Segoe UI", 9.0f, FontStyle.Bold) };
                copyBtn.Click += (s, e) => { try { Clipboard.SetText(_inGameCodesText); copyBtn.Text = "Copied!"; } catch { } };

                var closeBtn = CreateSecondaryButton("Close", 434, 372, 94, 36);
                closeBtn.Click += (s, e) => dlg.Close();

                dlg.Controls.Add(copyBtn);
                dlg.Controls.Add(closeBtn);
                dlg.ShowDialog(this);
            }
        }

        private void BuildCheatsPage(Control parent)
        {
            _cheatsPage = new Panel { Dock = DockStyle.Fill, BackColor = BgDark };

            var listCard = CreateCard(22, 16, 404, 490, "Active Cheats (game\\cheats.pnach)");
            foreach (Control c in listCard.Controls)
                if (c is Label) { _cheatCardHeadingLbl = (Label)c; break; }

            _viewCodesBtn = new RoundButton("In-Game Codes", 274, 8, 116, 25)
            {
                CornerRadius = 7,
                IsGradient = true,
                ColorA = Accent,
                ColorB = AccentB,
                TextCol = AccentText,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                Visible = false
            };
            _viewCodesBtn.Click += (s, e) => ShowInGameCodesDialog();
            listCard.Controls.Add(_viewCodesBtn);
            _viewCodesBtn.BringToFront();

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
            ApplyDarkScroll(_cheatList);
            _cheatList.ItemCheck += (s, e) =>
            {
                if (_loadingCheats) return;
                BeginInvoke((Action)(() =>
                {
                    if (e.Index >= 0 && e.Index < _cheats.Count)
                    {
                        _cheats[e.Index].Enabled = _cheatList.GetItemChecked(e.Index);
                        SaveDisabledCheatsOnly();
                    }
                }));
            };
            _cheatList.SelectedIndexChanged += (s, e) => ShowSelectedCheat();
            listCard.Controls.Add(_cheatList);

            _inGameCodesBox = new TextBox
            {
                Location = new Point(14, 40),
                Size = new Size(376, 360),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = InputBg,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.8f),
                Visible = false
            };
            ApplyDarkScroll(_inGameCodesBox);
            listCard.Controls.Add(_inGameCodesBox);

            _enAllCheatsBtn = CreateSecondaryButton("Enable All", 14, 412, 92, 32);
            _enAllCheatsBtn.Click += (s, e) => SetAllCheats(true);
            _disAllCheatsBtn = CreateSecondaryButton("Disable All", 112, 412, 92, 32);
            _disAllCheatsBtn.Click += (s, e) => SetAllCheats(false);
            _impCheatBtn = CreateSecondaryButton("Import .pnach", 210, 412, 102, 32);
            _impCheatBtn.Click += (s, e) => ImportPnachFile();
            _delCheatBtn = CreateSecondaryButton("Delete", 318, 412, 72, 32);
            _delCheatBtn.Click += (s, e) => DeleteSelectedCheat();
            listCard.Controls.Add(_enAllCheatsBtn);
            listCard.Controls.Add(_disAllCheatsBtn);
            listCard.Controls.Add(_impCheatBtn);
            listCard.Controls.Add(_delCheatBtn);

            _cheatHintLeftLbl = AddHint(listCard, "Cheats can also be toggled live in-game via F1 -> Cheats.", 14, 456);
            _cheatsPage.Controls.Add(listCard);

            var addCard = CreateCard(438, 16, 400, 490, "Add / Edit Cheat (PNACH or Raw PS2 Hex)", out _addCheatCardLbl);
            _lblCheatName = AddLabel(addCard, "Cheat Name:", 14, 42);
            _cheatNameBox = new TextBox
            {
                Location = new Point(14, 66), Width = 372, Height = 26,
                BackColor = InputBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle
            };
            addCard.Controls.Add(_cheatNameBox);

            _lblCheatCode = AddLabel(addCard, "Cheat Code Lines (patch=1,EE,... OR XXXXXXXX YYYYYYYY):", 14, 102);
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
            ApplyDarkScroll(_cheatCodeBox);
            addCard.Controls.Add(_cheatCodeBox);

            _cheatInfoLbl = new Label
            {
                Text = "Supports 0/1/2 RAM writes, 4-type serial unlocks, and D/E conditionals.",
                UseMnemonic = false,
                ForeColor = TextMuted,
                BackColor = CardBg,
                Font = new Font("Segoe UI", 8.3f),
                AutoSize = true,
                Location = new Point(14, 368)
            };
            addCard.Controls.Add(_cheatInfoLbl);

            _addCheatBtn = new RoundButton("Save / Add Cheat", 14, 402, 180, 36)
            {
                CornerRadius = 9,
                IsGradient = true,
                ColorA = Accent,
                ColorB = AccentB,
                TextCol = AccentText,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _addCheatBtn.Click += (s, e) => AddOrUpdateCheat();
            addCard.Controls.Add(_addCheatBtn);

            _clearCheatBtn = CreateSecondaryButton("Clear Form", 204, 402, 110, 36);
            _clearCheatBtn.Click += (s, e) => { _cheatNameBox.Text = ""; _cheatCodeBox.Text = ""; };
            addCard.Controls.Add(_clearCheatBtn);

            _cheatHintRightLbl = AddHint(addCard, "Note: RAM cheats apply live; code hooks need static build.", 14, 456);
            _cheatsPage.Controls.Add(addCard);

            parent.Controls.Add(_cheatsPage);
        }

        private static GraphicsPath CreateRoundPath(Rectangle r, int radius)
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

        private RoundButton CreateTabButton(string text, int x, int y, int w)
        {
            return new RoundButton(text, x, y, w, 36)
            {
                CornerRadius = 17,
                ColorA = Color.FromArgb(200, CardBg.R, CardBg.G, CardBg.B),
                ColorB = Color.FromArgb(200, CardBg.R, CardBg.G, CardBg.B),
                BorderCol = CardBorder,
                TextCol = TextMuted,
                Font = new Font("Segoe UI", 8.9f, FontStyle.Bold)
            };
        }

        private void SwitchTab(int idx)
        {
            CancelKeyCapture();
            _playPage.Visible = idx == 0;
            _controlsPage.Visible = idx == 1;
            _cheatsPage.Visible = idx == 2;
            RoundButton[] tabs = { _tabPlayBtn, _tabControlsBtn, _tabCheatsBtn };
            for (int i = 0; i < tabs.Length; i++)
            {
                bool active = i == idx;
                tabs[i].IsGradient = active;
                tabs[i].ColorA = active ? Accent : Color.FromArgb(200, CardBg.R, CardBg.G, CardBg.B);
                tabs[i].ColorB = active ? AccentB : Color.FromArgb(200, CardBg.R, CardBg.G, CardBg.B);
                tabs[i].BorderCol = active ? Color.FromArgb(100, 255, 255, 255) : CardBorder;
                tabs[i].TextCol = active ? AccentText : TextMuted;
                tabs[i].Invalidate();
            }
            if (idx == 2) LoadCheats();
        }

        private Panel CreateCard(int x, int y, int w, int h, string heading)
        {
            Label dummy;
            return CreateCard(x, y, w, h, heading, out dummy);
        }

        private Panel CreateCard(int x, int y, int w, int h, string heading, out Label headingLbl)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = BgDark };
            p.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, p.Width - 1, p.Height - 1);
                using (var path = CreateRoundPath(rect, 11))
                using (var bg = new SolidBrush(CardBg))
                using (var pen = new Pen(CardBorder, 1.1f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(pen, path);
                }
                // Subtle colorful gradient bar on the card's top-left corner
                using (var bar = new LinearGradientBrush(new Rectangle(16, 0, 74, 3), Accent, AccentB, 0f))
                    g.FillRectangle(bar, 16, 1, 74, 3);
            };
            headingLbl = new Label { Text = heading, UseMnemonic = false, ForeColor = AccentSoft, BackColor = CardBg, Font = new Font("Segoe UI", 9.8f, FontStyle.Bold), AutoSize = true, Location = new Point(16, 11) };
            p.Controls.Add(headingLbl);
            return p;
        }

        private static Label AddLabel(Control parent, string text, int x, int y)
        {
            var lbl = new Label { Text = text, UseMnemonic = false, ForeColor = TextMain, BackColor = CardBg, AutoSize = true, Location = new Point(x, y) };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private static Label AddHint(Control parent, string text, int x, int y)
        {
            var lbl = new Label { Text = text, UseMnemonic = false, ForeColor = TextMuted, BackColor = CardBg, Font = new Font("Segoe UI", 8.2f), AutoSize = true, Location = new Point(x, y) };
            parent.Controls.Add(lbl);
            return lbl;
        }

        private ComboBox AddCombo(Control parent, int x, int y, int w, string[] items)
        {
            var cb = new ThemedCombo
            {
                Location = new Point(x, y),
                Width = w,
                Height = 26,
                BoxBg = InputBg,
                BoxBorder = CardBorder,
                BoxHover = AccentB,
                BoxText = TextMain,
                BoxAccent = Accent
            };
            cb.Items.AddRange(items);
            cb.SelectedIndex = 0;
            parent.Controls.Add(cb);
            return cb;
        }

        private void SetActivePreset(int idx)
        {
            _activePresetIdx = idx;
            if (_presetBtns == null) return;
            for (int i = 0; i < _presetBtns.Length; i++)
            {
                bool on = i == _activePresetIdx;
                _presetBtns[i].IsGradient = on;
                _presetBtns[i].ColorA = on ? Accent : InputBg;
                _presetBtns[i].ColorB = on ? AccentB : InputBg;
                _presetBtns[i].BorderCol = on ? AccentB : CardBorder;
                _presetBtns[i].TextCol = on ? AccentText : TextMain;
                _presetBtns[i].Invalidate();
            }
        }

        private void UpdateCheatsTabBadge()
        {
            if (_tabCheatsBtn == null) return;
            int total = _cheats.Count;
            bool id = IsId;
            if (total == 0)
            {
                _tabCheatsBtn.Text = !string.IsNullOrWhiteSpace(_inGameCodesText)
                    ? (id ? "Cheat (Kode)" : "Cheats (Codes)")
                    : (id ? "Cheat" : "Cheats");
            }
            else
            {
                int on = 0;
                foreach (var c in _cheats) if (c.Enabled) on++;
                _tabCheatsBtn.Text = (id ? "Cheat (" : "Cheats (") + on + "/" + total + ")";
            }
            _tabCheatsBtn.Invalidate();
        }

        private static CheckBox AddCheck(Control parent, string text, int x, int y, bool checkedVal)
        {
            var chk = new CheckBox { Text = text, UseMnemonic = false, Location = new Point(x, y), AutoSize = true, ForeColor = TextMain, BackColor = CardBg, Checked = checkedVal };
            parent.Controls.Add(chk);
            return chk;
        }

        private static RoundButton CreateSecondaryButton(string text, int x, int y, int w, int h)
        {
            return new RoundButton(text, x, y, w, h)
            {
                CornerRadius = 8,
                ColorA = InputBg,
                ColorB = InputBg,
                BorderCol = CardBorder,
                TextCol = TextMain,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
        }

        private void StartDevicePolling()
        {
            UpdateDeviceIndicators();
            _pollTimer = new Timer { Interval = 450 };
            _pollTimer.Tick += (s, e) => UpdateDeviceIndicators();
            _pollTimer.Start();
        }

        private static string StripTagVer(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string lower = s.Trim().ToLowerInvariant();
            int vIdx = lower.LastIndexOf("-v");
            if (vIdx > 0 && vIdx + 2 < lower.Length && char.IsDigit(lower[vIdx + 2]))
                return lower.Substring(0, vIdx);
            return lower;
        }

        private void CheckForUpdatesAsync()
        {
            string cachePath = Path.Combine(_baseDir, ".launcher_update_cache.json");
            System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    string json = null;
                    if (File.Exists(cachePath) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(cachePath)).TotalMinutes < 60)
                    {
                        json = File.ReadAllText(cachePath, Encoding.UTF8);
                    }
                    else
                    {
                        System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072 | System.Net.SecurityProtocolType.Tls11 | System.Net.SecurityProtocolType.Tls;
                        using (var wc = new System.Net.WebClient())
                        {
                            wc.Encoding = Encoding.UTF8;
                            wc.Headers.Add("User-Agent", "PS2NativeLauncher-RickyDzm/1.0");
                            json = wc.DownloadString("https://api.github.com/repos/RickyDzm/PS-2-NATIVE-PC/releases?per_page=50");
                        }
                        if (!string.IsNullOrEmpty(json))
                            try { File.WriteAllText(cachePath, json, new UTF8Encoding(false)); } catch { }
                    }
                    if (string.IsNullOrEmpty(json)) return;

                    var js = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024 };
                    var arr = js.DeserializeObject(json) as object[];
                    if (arr == null) return;

                    DateTime localExeUtc = DateTime.MinValue;
                    try { localExeUtc = File.GetLastWriteTimeUtc(Application.ExecutablePath); } catch { }

                    string localTag = "", localUpdatedAt = "";
                    long localSize = 0;
                    string hvPath = Path.Combine(_baseDir, ".hub_version.json");
                    if (File.Exists(hvPath))
                    {
                        try
                        {
                            var hv = js.DeserializeObject(File.ReadAllText(hvPath, Encoding.UTF8)) as Dictionary<string, object>;
                            if (hv != null)
                            {
                                if (hv.ContainsKey("tag")) localTag = Convert.ToString(hv["tag"]) ?? "";
                                if (hv.ContainsKey("updatedAt")) localUpdatedAt = Convert.ToString(hv["updatedAt"]) ?? "";
                                if (hv.ContainsKey("size")) long.TryParse(Convert.ToString(hv["size"]), out localSize);
                            }
                        }
                        catch { }
                    }

                    string localBase = StripTagVer(localTag);
                    string myTitle = Regex.Replace((_manifest.title ?? "").ToLowerInvariant(), "[^a-z0-9]", "");
                    string gameUrl = null, gameDl = null, gameTag = null, gameUpd = null, hubUrl = null;
                    long gameSize = 0;
                    bool gameNewer = false, hubNewer = false;

                    foreach (var item in arr)
                    {
                        var d = item as Dictionary<string, object>;
                        if (d == null) continue;
                        string tag = d.ContainsKey("tag_name") ? Convert.ToString(d["tag_name"]) : "";
                        string html = d.ContainsKey("html_url") ? Convert.ToString(d["html_url"]) : "";
                        string dl = "", updated = "";
                        long remSize = 0;
                        if (d.ContainsKey("assets"))
                        {
                            var assets = d["assets"] as object[];
                            if (assets != null)
                            {
                                foreach (var ao in assets)
                                {
                                    var ad = ao as Dictionary<string, object>;
                                    if (ad == null) continue;
                                    string an = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                                    if (an.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                    {
                                        dl = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                                        updated = ad.ContainsKey("updated_at") ? Convert.ToString(ad["updated_at"]) : "";
                                        if (ad.ContainsKey("size")) long.TryParse(Convert.ToString(ad["size"]), out remSize);
                                        break;
                                    }
                                }
                            }
                        }
                        DateTime remUtc;
                        if (!DateTime.TryParse(updated, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out remUtc)) continue;

                        if (tag.StartsWith("ps2-native-hub", StringComparison.OrdinalIgnoreCase))
                        {
                            string hubRoot = Path.GetDirectoryName(Path.GetDirectoryName(_baseDir.TrimEnd('\\', '/'))) ?? "";
                            string hubExe = Path.Combine(hubRoot, "PS2 Native Hub.exe");
                            if (!File.Exists(hubExe)) { hubRoot = _baseDir; hubExe = Path.Combine(_baseDir, "PS2 Native Hub.exe"); }
                            if (File.Exists(hubExe))
                            {
                                string svPath = Path.Combine(hubRoot, ".hub_self_version.json");
                                if (File.Exists(svPath))
                                {
                                    try
                                    {
                                        var sv = js.DeserializeObject(File.ReadAllText(svPath, Encoding.UTF8)) as Dictionary<string, object>;
                                        if (sv != null)
                                        {
                                            string svTag = sv.ContainsKey("tag") ? Convert.ToString(sv["tag"]) : "";
                                            string svUpd = sv.ContainsKey("updatedAt") ? Convert.ToString(sv["updatedAt"]) : "";
                                            long svSz = 0; if (sv.ContainsKey("size")) long.TryParse(Convert.ToString(sv["size"]), out svSz);
                                            if (!string.Equals(svTag, tag, StringComparison.OrdinalIgnoreCase) ||
                                                (svSz > 0 && remSize > 0 && svSz != remSize) ||
                                                (!string.IsNullOrEmpty(svUpd) && !string.Equals(svUpd, updated, StringComparison.OrdinalIgnoreCase)))
                                            {
                                                hubNewer = true; hubUrl = html;
                                            }
                                        }
                                    }
                                    catch { }
                                }
                                else
                                {
                                    DateTime hubLocal = File.GetLastWriteTimeUtc(hubExe);
                                    if (remUtc > hubLocal.AddMinutes(10)) { hubNewer = true; hubUrl = html; }
                                }
                            }
                            continue;
                        }

                        string remBase = StripTagVer(tag);
                        bool isMyGame;
                        if (!string.IsNullOrEmpty(localBase))
                            isMyGame = string.Equals(remBase, localBase, StringComparison.OrdinalIgnoreCase);
                        else
                            isMyGame = !string.IsNullOrEmpty(myTitle) &&
                                       string.Equals(Regex.Replace(remBase, "[^a-z0-9]", ""), myTitle, StringComparison.OrdinalIgnoreCase);
                        if (!isMyGame) continue;

                        if (!string.IsNullOrEmpty(localTag))
                        {
                            bool tagDiff = !string.Equals(tag, localTag, StringComparison.OrdinalIgnoreCase);
                            bool sizeDiff = (localSize > 0 && remSize > 0 && remSize != localSize);
                            DateTime localUpdUtc;
                            bool timeNewer = DateTime.TryParse(localUpdatedAt, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out localUpdUtc)
                                ? remUtc > localUpdUtc.AddSeconds(5)
                                : false;
                            if (tagDiff || sizeDiff || timeNewer)
                            {
                                gameNewer = true;
                                gameUrl = html;
                                gameDl = dl;
                                gameTag = tag;
                                gameUpd = updated;
                                gameSize = remSize;
                            }
                        }
                        else if (localExeUtc != DateTime.MinValue && remUtc > localExeUtc.AddMinutes(10))
                        {
                            gameNewer = true;
                            gameUrl = html;
                            gameDl = dl;
                            gameTag = tag;
                            gameUpd = updated;
                            gameSize = remSize;
                        }
                    }

                    if ((gameNewer || hubNewer) && !IsDisposed)
                    {
                        BeginInvoke((Action)(() =>
                        {
                            if (IsDisposed || _updateBtn == null) return;
                            _isGameUpdate = gameNewer;
                            if (gameNewer)
                            {
                                _updateUrl = gameUrl;
                                _updateDownloadUrl = gameDl;
                                _updateTag = gameTag;
                                _updateRemoteTime = gameUpd;
                                _updateRemoteSize = gameSize;
                                _updateBtn.Text = "Game Update!";
                            }
                            else
                            {
                                _updateUrl = hubUrl;
                                _updateDownloadUrl = null;
                                _updateBtn.Text = "Hub Update!";
                            }
                            _updateBtn.Visible = true;
                        }));
                    }
                }
                catch { }
            });
        }

        private void StartGameSelfUpdate()
        {
            if (_selfUpdating || string.IsNullOrEmpty(_updateDownloadUrl)) return;
            _selfUpdating = true;
            _updateBtn.Enabled = false;
            _updateBtn.Text = "Updating...";

            string tempZip = Path.Combine(Path.GetTempPath(), "ps2game_upd_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".zip");
            string tempDir = Path.Combine(Path.GetTempPath(), "ps2game_upd_dir_" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string exePath = Application.ExecutablePath;
            try { System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072 | System.Net.SecurityProtocolType.Tls11 | System.Net.SecurityProtocolType.Tls; } catch { }

            var wc = new System.Net.WebClient();
            wc.Headers.Add("User-Agent", "PS2NativeLauncher-RickyDzm/1.0");
            wc.DownloadProgressChanged += (s, ev) =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() => { if (!IsDisposed) _updateBtn.Text = "Update " + ev.ProgressPercentage + "%"; }));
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
                            _selfUpdating = false;
                            _updateBtn.Enabled = true;
                            _updateBtn.Text = "Game Update!";
                            if (ev.Error != null)
                                MessageBox.Show("Update gagal: " + ev.Error.Message + "\n\nMembuka halaman release di browser.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            if (!string.IsNullOrEmpty(_updateUrl))
                                try { Process.Start(new ProcessStartInfo { FileName = _updateUrl, UseShellExecute = true }); } catch { }
                        }));
                    }
                    return;
                }

                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        Directory.CreateDirectory(tempDir);
                        string baseFull = Path.GetFullPath(tempDir);
                        if (!baseFull.EndsWith(Path.DirectorySeparatorChar.ToString())) baseFull += Path.DirectorySeparatorChar;
                        using (var archive = ZipFile.OpenRead(tempZip))
                        {
                            foreach (var entry in archive.Entries)
                            {
                                if (string.IsNullOrEmpty(entry.Name)) continue;
                                string rel = entry.FullName;
                                int slash = rel.IndexOfAny(new[] { '/', '\\' });
                                if (slash > 0) rel = rel.Substring(slash + 1);
                                if (string.IsNullOrEmpty(rel)) continue;
                                string norm = rel.Replace('\\', '/').TrimStart('/').ToLowerInvariant();
                                if ((norm == "launcher_settings.json" || norm == "game/keys.ini" || norm == "game/cheats_disabled.txt") &&
                                    File.Exists(Path.Combine(_baseDir, rel)))
                                    continue;
                                string fullDest = Path.GetFullPath(Path.Combine(baseFull, rel));
                                if (!fullDest.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase)) continue;
                                string parent = Path.GetDirectoryName(fullDest);
                                if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                                entry.ExtractToFile(fullDest, true);
                            }
                        }
                        try
                        {
                            var hv = new Dictionary<string, object>
                            {
                                { "tag", _updateTag ?? "" },
                                { "updatedAt", _updateRemoteTime ?? "" },
                                { "size", _updateRemoteSize }
                            };
                            File.WriteAllText(Path.Combine(_baseDir, ".hub_version.json"), _json.Serialize(hv), new UTF8Encoding(false));
                            string cachePath = Path.Combine(_baseDir, ".launcher_update_cache.json");
                            if (File.Exists(cachePath)) File.Delete(cachePath);
                        }
                        catch { }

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
                                        "  try { Copy-Item -Recurse -Force -Path (Join-Path $env:UPD_SRC '*') -Destination $env:UPD_DST -ErrorAction Stop; break } " +
                                        "  catch { Start-Sleep -Milliseconds 600 } " +
                                        "} " +
                                        "Start-Process -FilePath $env:UPD_EXE; " +
                                        "Remove-Item -Force -LiteralPath $env:UPD_ZIP -ErrorAction SilentlyContinue; " +
                                        "Remove-Item -Recurse -Force -LiteralPath $env:UPD_SRC -ErrorAction SilentlyContinue\"",
                                    CreateNoWindow = true,
                                    UseShellExecute = false
                                };
                                psi.EnvironmentVariables["UPD_SRC"] = tempDir;
                                psi.EnvironmentVariables["UPD_DST"] = _baseDir.TrimEnd('\\', '/');
                                psi.EnvironmentVariables["UPD_EXE"] = exePath;
                                psi.EnvironmentVariables["UPD_ZIP"] = tempZip;
                                Process.Start(psi);
                                Application.Exit();
                            }
                            catch (Exception ex)
                            {
                                _selfUpdating = false;
                                _updateBtn.Enabled = true;
                                _updateBtn.Text = "Game Update!";
                                MessageBox.Show("Gagal menerapkan update: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }
                        }));
                    }
                    catch (Exception ex)
                    {
                        try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                        try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
                        if (!IsDisposed)
                        {
                            BeginInvoke((Action)(() =>
                            {
                                _selfUpdating = false;
                                _updateBtn.Enabled = true;
                                _updateBtn.Text = "Game Update!";
                                MessageBox.Show("Extract update gagal: " + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            }));
                        }
                    }
                });
            };
            wc.DownloadFileAsync(new Uri(_updateDownloadUrl), tempZip);
        }

        private void UpdateDeviceIndicators()
        {
            bool id = IsId;
            if (_pollTimer != null)
            {
                int wantInterval = (_controlsPage != null && _controlsPage.Visible) ? 90 : 450;
                if (_pollTimer.Interval != wantInterval) _pollTimer.Interval = wantInterval;
            }

            int stickCount;
            string stickSummary;
            bool stickActive;
            int padMask;
            NativeGamepad.Probe(id, out stickCount, out stickSummary, out stickActive, out padMask);

            if (padMask != _activePadMask)
            {
                _activePadMask = padMask;
                if (_padTable != null) _padTable.Invalidate();
                if (_visualCanvas != null && _ctrlVisualPanel != null && _ctrlVisualPanel.Visible) _visualCanvas.Invalidate();
            }

            bool kbFresh = (DateTime.UtcNow - _lastKeyTime).TotalSeconds < 3.0;
            bool mouseFresh = (DateTime.UtcNow - _lastMouseTime).TotalSeconds < 3.0;
            bool mousePresent = SystemInformation.MousePresent;

            _kbBadge.SetTitle("Keyboard");
            _mouseBadge.SetTitle("Mouse");
            _stickBadge.SetTitle(id ? "Stick / Pad" : "Controller");

            _kbBadge.SetState(true, kbFresh ? (id ? "Aktif" : "Active") : (id ? "Siap" : "Ready"));
            _mouseBadge.SetState(mousePresent, mousePresent ? (mouseFresh ? (id ? "Aktif" : "Active") : (id ? "Siap" : "Ready")) : (id ? "Tidak Ada" : "Missing"));
            _stickBadge.SetState(stickCount > 0, stickSummary);

            if (_stickLiveLbl != null)
            {
                _stickLiveLbl.Text = stickCount > 0
                    ? "●  " + stickSummary + (stickActive ? "  •  LIVE" : "")
                    : (id ? "●  Belum Terhubung  •  Pakai KB / Mouse" : "●  Not Connected  •  Using KB / Mouse");
                _stickLiveLbl.ForeColor = stickCount > 0 ? OkGreen : TextMuted;
            }
        }

        public bool PreFilterMessage(ref Message m)
        {
            if (IsDisposed) return false;
            int msg = m.Msg;
            if (msg == 0x0100 || msg == 0x0104) _lastKeyTime = DateTime.UtcNow;
            else if (msg == 0x0201 || msg == 0x0204 || msg == 0x0207 || msg == 0x020B || msg == 0x020A) _lastMouseTime = DateTime.UtcNow;

            if (_swallowMouseUpMsg != 0 && msg == _swallowMouseUpMsg)
            {
                _swallowMouseUpMsg = 0;
                return true;
            }

            if (!_capturing || _controlsPage == null || !_controlsPage.Visible || !ContainsFocus)
                return false;

            // Clicking the "Cancel Remap" button itself cancels capture cleanly
            if (msg == 0x0201 && _captureBtn != null && _captureBtn.IsHandleCreated && m.HWnd == _captureBtn.Handle)
            {
                _swallowMouseUpMsg = 0x0202;
                CancelKeyCapture();
                return true;
            }

            if (msg == 0x0100 || msg == 0x0104) // WM_KEYDOWN / WM_SYSKEYDOWN
            {
                Keys vk = (Keys)((int)m.WParam.ToInt64() & 0xFFFF);
                long lp = m.LParam.ToInt64();
                bool ext = (lp & (1L << 24)) != 0;
                int scan = (int)((lp >> 16) & 0xFF);
                if (vk == Keys.Pause)
                {
                    CancelKeyCapture();
                    return true;
                }
                string name = ToKeymapNameFromMsg(vk, ext, scan);
                if (!string.IsNullOrEmpty(name)) AssignCapturedInput(name);
                return true;
            }
            if (msg == 0x0201) { _swallowMouseUpMsg = 0x0202; AssignCapturedInput("Left Mouse"); return true; }
            if (msg == 0x0204) { _swallowMouseUpMsg = 0x0205; AssignCapturedInput("Right Mouse"); return true; }
            if (msg == 0x0207) { _swallowMouseUpMsg = 0x0208; AssignCapturedInput("Middle Mouse"); return true; }
            if (msg == 0x020B)
            {
                int xbtn = (int)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                _swallowMouseUpMsg = 0x020C;
                AssignCapturedInput(xbtn == 2 ? "Mouse X2" : "Mouse X1");
                return true;
            }
            if (msg == 0x020A)
            {
                short delta = unchecked((short)((m.WParam.ToInt64() >> 16) & 0xFFFF));
                if (delta != 0) AssignCapturedInput(delta > 0 ? "Wheel Up" : "Wheel Down");
                return true;
            }
            return false;
        }

        private void BeginKeyCapture()
        {
            if (_capturing)
            {
                CancelKeyCapture();
                return;
            }
            if (_keyList.SelectedIndices.Count == 0) return;
            _captureRow = _keyList.SelectedIndices[0];
            _capturing = true;
            _remapPromptLbl.Text = IsId
                ? "TEKAN TOMBOL KEYBOARD / MOUSE untuk [" + KeyActions[_captureRow].Label + "]  •  Klik 'Batal Ubah' untuk batal"
                : "PRESS ANY KEY OR MOUSE BUTTON for [" + KeyActions[_captureRow].Label + "]  •  Click 'Cancel Remap' to abort";
            _remapPromptLbl.ForeColor = WarnOrange;
            _captureBtn.Text = IsId ? "Batal Ubah" : "Cancel Remap";
            Focus();
        }

        private void CancelKeyCapture()
        {
            if (!_capturing) return;
            _capturing = false;
            _captureRow = -1;
            _remapPromptLbl.Text = IsId
                ? "Pilih aksi lalu klik 'Ubah Tombol' (atau klik 2x pada baris)."
                : "Select an action and click 'Remap Key / Mouse' (or double-click any row).";
            _remapPromptLbl.ForeColor = TextMuted;
            _captureBtn.Text = IsId ? "Ubah Tombol" : "Remap Key / Mouse";
        }

        private void AssignCapturedInput(string inputName)
        {
            if (IsReservedHotkey(inputName))
            {
                _remapPromptLbl.Text = IsId
                    ? inputName + " dipakai sistem runtime (F1/F2/F5/F8/F9/F11). Pilih tombol lain."
                    : inputName + " is reserved for the runtime (F1/F2/F5/F8/F9/F11). Pick another key.";
                _remapPromptLbl.ForeColor = WarnOrange;
                return;
            }
            if (_captureRow >= 0 && _captureRow < KeyActions.Length)
            {
                var act = KeyActions[_captureRow];
                _keyMap[act.Key] = inputName;
                RefreshKeyList(_captureRow);
                SaveKeysIni();
                _remapPromptLbl.Text = IsId
                    ? "Tersimpan: [" + act.Label + "] -> " + inputName + " (keys.ini)"
                    : "Bound [" + act.Label + "] -> " + inputName + " (saved to keys.ini)";
                _remapPromptLbl.ForeColor = OkGreen;
            }
            _capturing = false;
            _captureRow = -1;
            _captureBtn.Text = IsId ? "Ubah Tombol" : "Remap Key / Mouse";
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

        private static string ToKeymapNameFromMsg(Keys k, bool extended, int scanCode)
        {
            if (k == Keys.ShiftKey || k == Keys.LShiftKey || k == Keys.RShiftKey)
                return (k == Keys.RShiftKey || scanCode == 0x36) ? "Right Shift" : "Left Shift";
            if (k == Keys.ControlKey || k == Keys.LControlKey || k == Keys.RControlKey)
                return (k == Keys.RControlKey || extended) ? "Right Ctrl" : "Left Ctrl";
            if (k == Keys.Menu || k == Keys.LMenu || k == Keys.RMenu)
                return (k == Keys.RMenu || extended) ? "Right Alt" : "Left Alt";
            if (k == Keys.Return) return extended ? "Keypad Enter" : "Enter";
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
            if (k == Keys.OemSemicolon) return "Semicolon";
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Keypad " + (int)(k - Keys.NumPad0);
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
            _cheatHeaderLines.Clear();
            _inGameCodesText = "";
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
                try { ParsePnachLines(File.ReadAllLines(pnachPath, Encoding.UTF8), disabled, true); } catch { }
            }

            RebuildInGameCodesPreview();
            RefreshCheatList();
            _loadingCheats = false;
        }

        private void RebuildInGameCodesPreview()
        {
            var sb = new StringBuilder();
            bool hasInterestingCodeDoc = false;
            foreach (string raw in _cheatHeaderLines)
            {
                string t = raw.Trim();
                if (string.IsNullOrEmpty(t) || t.StartsWith("gametitle=", StringComparison.OrdinalIgnoreCase)) continue;
                string cleaned = null;
                if (t.StartsWith("comment=", StringComparison.OrdinalIgnoreCase))
                    cleaned = raw.Substring(raw.IndexOf('=') + 1);
                else if (t.StartsWith("//"))
                {
                    int sl = raw.IndexOf("//", StringComparison.Ordinal);
                    cleaned = raw.Substring(sl + 2);
                    if (cleaned.StartsWith(" ")) cleaned = cleaned.Substring(1);
                }
                if (cleaned == null) continue;
                string low = cleaned.ToLowerInvariant();
                if (low.Contains("code") || low.Contains("password") || low.Contains("secret") || low.Contains("menu") || low.Contains("safe") || low.Contains("unlock"))
                    hasInterestingCodeDoc = true;
                sb.AppendLine(cleaned);
            }
            _inGameCodesText = hasInterestingCodeDoc ? sb.ToString().Trim() : "";
        }

        private void ParsePnachLines(string[] rawLines, HashSet<string> disabled, bool isMainFile)
        {
            CheatSection current = null;
            string pendingComment = null;
            foreach (string raw in rawLines)
            {
                string line = raw.Trim();
                if (string.IsNullOrEmpty(line))
                {
                    if (isMainFile && current == null && _cheatHeaderLines.Count > 0)
                        _cheatHeaderLines.Add("");
                    continue;
                }
                if (line.StartsWith("[") && line.EndsWith("]") && line.Length > 2)
                {
                    string name = line.Substring(1, line.Length - 2).Trim();
                    current = GetOrCreateCheat(name, disabled == null || !disabled.Contains(name));
                    pendingComment = null;
                    continue;
                }
                if (current == null)
                {
                    if (isMainFile && (line.StartsWith("gametitle=", StringComparison.OrdinalIgnoreCase) ||
                                       line.StartsWith("comment=", StringComparison.OrdinalIgnoreCase) ||
                                       line.StartsWith("//")))
                    {
                        _cheatHeaderLines.Add(raw);
                        continue;
                    }
                    if (line.StartsWith("//"))
                    {
                        string cmt = line.Substring(2).Trim();
                        if (!string.IsNullOrEmpty(cmt)) pendingComment = cmt;
                        continue;
                    }
                }
                else if (line.StartsWith("//") ||
                         line.StartsWith("author=", StringComparison.OrdinalIgnoreCase) ||
                         line.StartsWith("description=", StringComparison.OrdinalIgnoreCase) ||
                         line.StartsWith("comment=", StringComparison.OrdinalIgnoreCase))
                {
                    current.MetaLines.Add(raw);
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

            bool hasPnach = _cheats.Count > 0;
            bool hasGuide = !string.IsNullOrWhiteSpace(_inGameCodesText);
            if (_inGameCodesBox != null)
            {
                if (!hasPnach && hasGuide)
                {
                    _cheatList.Visible = false;
                    _inGameCodesBox.Text = _inGameCodesText;
                    _inGameCodesBox.SelectionStart = 0;
                    _inGameCodesBox.SelectionLength = 0;
                    _inGameCodesBox.Visible = true;
                    if (_cheatCardHeadingLbl != null)
                        _cheatCardHeadingLbl.Text = IsId ? "Kode Rahasia Bawaan Game (cheats.pnach)" : "Built-In In-Game Codes (game\\cheats.pnach)";
                }
                else
                {
                    _inGameCodesBox.Visible = false;
                    _cheatList.Visible = true;
                    if (_cheatCardHeadingLbl != null)
                        _cheatCardHeadingLbl.Text = IsId ? "Cheat Aktif (game\\cheats.pnach)" : "Active Cheats (game\\cheats.pnach)";
                }
            }
            if (_viewCodesBtn != null) _viewCodesBtn.Visible = hasPnach && hasGuide;
            if (_enAllCheatsBtn != null) _enAllCheatsBtn.Enabled = hasPnach;
            if (_disAllCheatsBtn != null) _disAllCheatsBtn.Enabled = hasPnach;
            if (_delCheatBtn != null) _delCheatBtn.Enabled = hasPnach;

            UpdateCheatsTabBadge();
        }

        private void SaveDisabledCheatsOnly()
        {
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            if (string.IsNullOrEmpty(gameDir)) return;
            Directory.CreateDirectory(gameDir);
            var dis = new StringBuilder();
            foreach (var c in _cheats)
                if (c.Lines.Count > 0 && !c.Enabled) dis.AppendLine(c.Name);
            try { File.WriteAllText(Path.Combine(gameDir, "cheats_disabled.txt"), dis.ToString(), new UTF8Encoding(false)); } catch { }
            UpdateCheatsTabBadge();
        }

        private void SaveCheats()
        {
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            if (string.IsNullOrEmpty(gameDir)) return;
            Directory.CreateDirectory(gameDir);

            var pnach = new StringBuilder();
            if (_cheatHeaderLines.Count > 0)
            {
                int lastNonEmpty = _cheatHeaderLines.Count - 1;
                while (lastNonEmpty >= 0 && string.IsNullOrWhiteSpace(_cheatHeaderLines[lastNonEmpty])) lastNonEmpty--;
                for (int i = 0; i <= lastNonEmpty; i++) pnach.AppendLine(_cheatHeaderLines[i]);
            }
            else if (!string.IsNullOrWhiteSpace(_manifest.title))
            {
                pnach.AppendLine("gametitle=" + _manifest.title);
            }
            var dis = new StringBuilder();

            foreach (var c in _cheats)
            {
                if (c.Lines.Count == 0) continue;
                pnach.AppendLine();
                pnach.AppendLine("[" + c.Name + "]");
                foreach (string ml in c.MetaLines) pnach.AppendLine(ml);
                foreach (string l in c.Lines) pnach.AppendLine(l);
                if (!c.Enabled) dis.AppendLine(c.Name);
            }

            try
            {
                File.WriteAllText(Path.Combine(gameDir, "cheats.pnach"), pnach.ToString(), new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(gameDir, "cheats_disabled.txt"), dis.ToString(), new UTF8Encoding(false));
            }
            catch { }
            UpdateCheatsTabBadge();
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
                    ParsePnachLines(File.ReadAllLines(dlg.FileName, Encoding.UTF8), null, false);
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
            SaveDisabledCheatsOnly();
            _cheatInfoLbl.Text = enabled ? "All cheats enabled." : "All cheats disabled.";
            _cheatInfoLbl.ForeColor = enabled ? OkGreen : TextMuted;
        }

        private void BrowseIso()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = IsId ? "Pilih File Disc Game PS2 (.iso / .bin / .chd)" : "Select your PS2 Game Disc Image";
                dlg.Filter = "PS2 Disc Images (*.iso;*.bin;*.cue;*.chd;*.cso)|*.iso;*.bin;*.cue;*.chd;*.cso|All Files (*.*)|*.*";
                if (!string.IsNullOrWhiteSpace(_isoBox.Text) && Directory.Exists(Path.GetDirectoryName(_isoBox.Text)))
                    dlg.InitialDirectory = Path.GetDirectoryName(_isoBox.Text);
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _isoBox.Text = dlg.FileName;
                    RefreshIsoStatus();
                    SaveSettings();
                    if (_isoSerialMismatch && !string.IsNullOrEmpty(_detectedIsoSerial))
                    {
                        MessageBox.Show(this,
                            IsId
                                ? string.Format("Perhatian: Disc yang dipilih memiliki serial {0}, sedangkan launcher {1} ini membutuhkan serial {2}.\n\nGame mungkin gagal dijalankan jika disc berasal dari judul atau region berbeda.", _detectedIsoSerial, _manifest.title ?? "PS2", _manifest.serial ?? "")
                                : string.Format("Warning: Selected disc has serial {0}, while this launcher ({1}) expects {2}.\n\nThe game may fail to boot if this is a different game or region.", _detectedIsoSerial, _manifest.title ?? "PS2", _manifest.serial ?? ""),
                            Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
        }

        private void ApplyPreset(int scale, int sharp, int eeSpeed, int paceIdx, string msg)
        {
            _scaleBox.SelectedIndex = Math.Max(0, Math.Min(3, scale - 1));
            _sharpBox.SelectedIndex = Math.Max(0, Math.Min(2, sharp));
            SelectPrefix(_speedBox, eeSpeed + "%");
            if (paceIdx >= 0 && paceIdx < _paceBox.Items.Count) _paceBox.SelectedIndex = paceIdx;
            _mipChk.Checked = true;
            _deintChk.Checked = true;
            SaveSettings();
            _statusLbl.Text = msg;
        }

        private void ShowSaveStatesDialog()
        {
            bool id = IsId;
            string quickDir = ResolveSafe(_manifest.quickDir ?? "saves\\states");
            Directory.CreateDirectory(quickDir);
            using (var dlg = new Form())
            {
                dlg.Text = (_manifest.title ?? "Game") + (id ? " - Save State" : " - Save States");
                dlg.Size = new Size(520, 360);
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = BgDark;
                dlg.ForeColor = TextMain;

                var lv = new ListView
                {
                    Location = new Point(16, 16), Size = new Size(472, 240),
                    View = View.Details, FullRowSelect = true, GridLines = true,
                    BackColor = InputBg, ForeColor = TextMain, BorderStyle = BorderStyle.FixedSingle
                };
                ApplyDarkScroll(lv);
                lv.Columns.Add(id ? "File State" : "State File", 220);
                lv.Columns.Add(id ? "Disimpan" : "Saved", 145);
                lv.Columns.Add(id ? "Ukuran" : "Size", 82);

                Action reload = () =>
                {
                    lv.Items.Clear();
                    var files = new DirectoryInfo(quickDir).GetFiles("*.state");
                    Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                    foreach (var f in files)
                    {
                        var it = new ListViewItem(f.Name) { Tag = f.FullName };
                        it.SubItems.Add(f.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
                        it.SubItems.Add((f.Length / 1048576.0).ToString("0.0") + " MB");
                        lv.Items.Add(it);
                    }
                    if (lv.Items.Count > 0) lv.Items[0].Selected = true;
                };
                reload();
                dlg.Controls.Add(lv);

                var loadBtn = new RoundButton(id ? "Muat & Main" : "Load & Play", 16, 270, 140, 36)
                { CornerRadius = 8, IsGradient = true, ColorA = Accent, ColorB = AccentB, TextCol = AccentText, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                loadBtn.Click += (s, e) =>
                {
                    if (lv.SelectedItems.Count == 0) return;
                    string stateFile = lv.SelectedItems[0].Tag as string;
                    dlg.Close();
                    LaunchGame(stateFile);
                };

                var delBtn = CreateSecondaryButton(id ? "Hapus" : "Delete", 166, 270, 96, 36);
                delBtn.Click += (s, e) =>
                {
                    if (lv.SelectedItems.Count == 0) return;
                    string stateFile = lv.SelectedItems[0].Tag as string;
                    string fname = Path.GetFileName(stateFile ?? "");
                    var confirm = MessageBox.Show(dlg,
                        id ? ("Hapus save state '" + fname + "' secara permanen?") : ("Permanently delete save state '" + fname + "'?"),
                        dlg.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (confirm != DialogResult.Yes) return;
                    try { if (File.Exists(stateFile)) File.Delete(stateFile); } catch { }
                    reload();
                };

                var openBtn = CreateSecondaryButton(id ? "Buka Folder" : "Open Folder", 272, 270, 112, 36);
                openBtn.Click += (s, e) => OpenFolder(quickDir);

                var closeBtn = CreateSecondaryButton(id ? "Tutup" : "Close", 394, 270, 94, 36);
                closeBtn.Click += (s, e) => dlg.Close();
                dlg.KeyPreview = true;
                dlg.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) dlg.Close(); };

                dlg.Controls.AddRange(new Control[] { loadBtn, delBtn, openBtn, closeBtn });
                dlg.ShowDialog(this);
            }
        }

        private string FindFallbackIso()
        {
            string[] cands = {
                Path.Combine(_baseDir, "disc.iso"),
                Path.Combine(_baseDir, _manifest.gameDir ?? "game", "disc.iso"),
                Path.Combine(_baseDir, "..", "..", "ps2-native-recomp", "games", new DirectoryInfo(_baseDir).Name, "disc.iso")
            };
            foreach (var c in cands)
            {
                try { string full = Path.GetFullPath(c); if (File.Exists(full)) return full; } catch { }
            }
            return string.Empty;
        }

        private void RefreshIsoStatus()
        {
            bool id = IsId;
            _detectedIsoSerial = null;
            _isoSerialMismatch = false;
            string iso = ResolveSafe(_isoBox.Text);
            bool hasRunner = File.Exists(ResolveSafe(_manifest.runner ?? "bin\\ps2run.exe"));
            bool hasIso = !string.IsNullOrEmpty(iso) && File.Exists(iso);
            if (!hasRunner)
            {
                _isoStatus.Text = (id ? "Runtime tidak ditemukan: " : "Missing runtime: ") + (_manifest.runner ?? "bin\\ps2run.exe");
                _isoStatus.ForeColor = WarnOrange;
                _playBtn.Enabled = false;
                return;
            }
            if (hasIso)
            {
                _detectedIsoSerial = Ps2DiscInspector.TryReadSerial(iso);
                if (!string.IsNullOrEmpty(_detectedIsoSerial) && !string.IsNullOrEmpty(_manifest.serial) &&
                    !string.Equals(Ps2DiscInspector.NormalizeSerial(_detectedIsoSerial), Ps2DiscInspector.NormalizeSerial(_manifest.serial), StringComparison.OrdinalIgnoreCase))
                {
                    _isoSerialMismatch = true;
                    _isoStatus.Text = id
                        ? string.Format("⚠ Serial disc berbeda! Terdeteksi {0} (seharusnya {1}) — {2}", _detectedIsoSerial, _manifest.serial, Path.GetFileName(iso))
                        : string.Format("⚠ Disc serial mismatch! Detected {0} (expected {1}) — {2}", _detectedIsoSerial, _manifest.serial, Path.GetFileName(iso));
                    _isoStatus.ForeColor = WarnOrange;
                }
                else
                {
                    string serBadge = !string.IsNullOrEmpty(_detectedIsoSerial) ? ("  (" + _detectedIsoSerial + " ✓)") : "";
                    string ptBadge = ReadHubPlaytimeBadge();
                    _isoStatus.Text = (id ? "Disc siap: " : "Disc ready: ") + Path.GetFileName(iso) + serBadge + ptBadge;
                    _isoStatus.ForeColor = OkGreen;
                }
                _playBtn.Enabled = true;
            }
            else
            {
                _isoStatus.Text = id
                    ? "Belum ada disc dipilih. Klik 'Pilih ISO...' untuk memilih file .iso PS2."
                    : "No disc selected. Click Browse ISO... to pick your PS2 .iso";
                _isoStatus.ForeColor = WarnOrange;
                _playBtn.Enabled = false;
            }
        }

        private string GetHubRootDir()
        {
            try
            {
                string p1 = Path.GetDirectoryName(_baseDir.TrimEnd('\\', '/'));
                string p2 = string.IsNullOrEmpty(p1) ? null : Path.GetDirectoryName(p1);
                if (!string.IsNullOrEmpty(p2) &&
                    (File.Exists(Path.Combine(p2, "PS2 Native Hub.exe")) || File.Exists(Path.Combine(p2, ".hub_user_state.json"))))
                    return p2;
            }
            catch { }
            return null;
        }

        private string ReadSharedHubLanguage()
        {
            try
            {
                string root = GetHubRootDir();
                if (string.IsNullOrEmpty(root)) return null;
                string usp = Path.Combine(root, ".hub_user_state.json");
                if (!File.Exists(usp)) return null;
                var d = _json.DeserializeObject(File.ReadAllText(usp, Encoding.UTF8)) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("language"))
                {
                    string lg = Convert.ToString(d["language"]);
                    if (string.Equals(lg, "en", StringComparison.OrdinalIgnoreCase) || string.Equals(lg, "id", StringComparison.OrdinalIgnoreCase))
                        return lg.ToLowerInvariant();
                }
            }
            catch { }
            return null;
        }

        private void WriteSharedHubLanguage(string lang)
        {
            try
            {
                string root = GetHubRootDir();
                if (string.IsNullOrEmpty(root)) return;
                string usp = Path.Combine(root, ".hub_user_state.json");
                Dictionary<string, object> d = null;
                if (File.Exists(usp))
                    d = _json.DeserializeObject(File.ReadAllText(usp, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) d = new Dictionary<string, object>();
                d["language"] = lang;
                File.WriteAllText(usp, _json.Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }

        private string ReadHubPlaytimeBadge()
        {
            try
            {
                string root = GetHubRootDir();
                if (string.IsNullOrEmpty(root)) return "";
                string usp = Path.Combine(root, ".hub_user_state.json");
                if (!File.Exists(usp)) return "";
                var d = _json.DeserializeObject(File.ReadAllText(usp, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("stats")) return "";
                var stats = d["stats"] as Dictionary<string, object>;
                if (stats == null) return "";
                string key = !string.IsNullOrWhiteSpace(_manifest.serial)
                    ? _manifest.serial.Trim().ToUpperInvariant()
                    : Regex.Replace((_manifest.title ?? "GAME").ToUpperInvariant(), "[^A-Z0-9]", "");
                foreach (var kv in stats)
                {
                    if (!string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase)) continue;
                    var entry = kv.Value as Dictionary<string, object>;
                    if (entry == null || !entry.ContainsKey("playSeconds")) return "";
                    long sec = 0;
                    long.TryParse(Convert.ToString(entry["playSeconds"]), out sec);
                    if (sec <= 0) return "";
                    if (sec < 60) return IsId ? ("  •  " + sec + " dtk") : ("  •  " + sec + "s");
                    if (sec < 3600) return "  •  " + (sec / 60) + "m";
                    long h = sec / 3600, m = (sec % 3600) / 60;
                    return IsId ? ("  •  " + h + "j " + m + "m") : ("  •  " + h + "h " + m + "m");
                }
            }
            catch { }
            return "";
        }

        private void RecordHubPlaytime(long elapsedSec)
        {
            try
            {
                string root = GetHubRootDir();
                if (string.IsNullOrEmpty(root)) return;
                string usp = Path.Combine(root, ".hub_user_state.json");
                Dictionary<string, object> d = null;
                if (File.Exists(usp))
                    d = _json.DeserializeObject(File.ReadAllText(usp, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) d = new Dictionary<string, object>();

                var stats = d.ContainsKey("stats") ? (d["stats"] as Dictionary<string, object>) : null;
                if (stats == null)
                {
                    stats = new Dictionary<string, object>();
                    d["stats"] = stats;
                }
                string key = !string.IsNullOrWhiteSpace(_manifest.serial)
                    ? _manifest.serial.Trim().ToUpperInvariant()
                    : Regex.Replace((_manifest.title ?? "GAME").ToUpperInvariant(), "[^A-Z0-9]", "");
                Dictionary<string, object> entry = null;
                foreach (var kv in stats)
                    if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                    { entry = kv.Value as Dictionary<string, object>; key = kv.Key; break; }
                if (entry == null)
                {
                    entry = new Dictionary<string, object> { { "favorite", false }, { "playSeconds", 0L } };
                    stats[key] = entry;
                }
                long prev = 0;
                if (entry.ContainsKey("playSeconds")) long.TryParse(Convert.ToString(entry["playSeconds"]), out prev);
                entry["playSeconds"] = prev + Math.Max(1L, elapsedSec);
                entry["lastPlayedUtc"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
                File.WriteAllText(usp, _json.Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }

        private void ToggleLanguage()
        {
            _lang = IsId ? "en" : "id";
            SaveSettings();
            WriteSharedHubLanguage(_lang);
            ApplyLanguage();
        }

        private void ApplyLanguage()
        {
            bool id = IsId;
            if (_langBtn != null) _langBtn.Text = id ? "BHS: ID" : "LANG: EN";
            if (_subLbl != null) _subLbl.Text = id ? "Port PC PS2 Native  -  Gunakan disc sendiri" : "Native PS2 PC port  -  Bring your own disc";
            if (_tabPlayBtn != null) _tabPlayBtn.Text = id ? "Main & Grafis" : "Play & Graphics";
            if (_tabControlsBtn != null) _tabControlsBtn.Text = id ? "Kontrol" : "Controls";
            UpdateCheatsTabBadge();

            if (_hotkeyLbl != null)
                _hotkeyLbl.Text = id
                    ? "Di game:   F1 Menu cepat   |   F2 Gaya gambar   |   F5 Simpan cepat   |   F8 Muat cepat   |   F11 Layar penuh"
                    : "In-game:   F1 Quick menu   |   F2 Picture style   |   F5 Quick save   |   F8 Quick load   |   F11 Fullscreen";
            if (_openSavesBtn != null) _openSavesBtn.Text = id ? "Folder Save" : "Open saves";
            if (_saveStatesBtn != null) _saveStatesBtn.Text = id ? "Save State" : "Save states";
            if (_gameFolderBtn != null) _gameFolderBtn.Text = id ? "Folder Game" : "Game folder";
            if (_playBtn != null) _playBtn.Text = id ? "MAIN GAME" : "PLAY GAME";
            if (_statusLbl != null && (_statusLbl.Text == "Ready" || _statusLbl.Text == "Siap"))
                _statusLbl.Text = id ? "Siap" : "Ready";

            // Play & Graphics page
            if (_discCardLbl != null) _discCardLbl.Text = id ? "File Disc Game PS2 (.iso / .bin / .chd)" : "PS2 Game Disc Image (.iso / .bin / .chd)";
            if (_browseIsoBtn != null) _browseIsoBtn.Text = id ? "Pilih ISO..." : "Browse ISO...";
            if (_gfxCardLbl != null) _gfxCardLbl.Text = id ? "Tampilan & Kualitas Grafis" : "Display & Graphics Quality";
            if (_lblGpu != null) _lblGpu.Text = id ? "Perender GPU:" : "GPU Renderer:";
            if (_lblScale != null) _lblScale.Text = id ? "Resolusi Internal:" : "Internal Resolution:";
            if (_lblSharp != null) _lblSharp.Text = id ? "Ketajaman 2D / UI:" : "2D / UI Sharpness:";
            if (_lblLook != null) _lblLook.Text = id ? "Gaya Gambar (F2):" : "Picture Style (F2):";
            if (_lblVideo != null) _lblVideo.Text = id ? "Region Video:" : "Video Region:";
            if (_wideChk != null) _wideChk.Text = id ? "Layar Lebar (16:9)" : "Widescreen (16:9)";
            if (_fullChk != null) _fullChk.Text = id ? "Layar Penuh (F11)" : "Fullscreen (F11)";
            if (_hwChk != null) _hwChk.Text = id ? "Mode Gambar HW (Uji)" : "Experimental HW Draw";
            if (_patchChk != null)
            {
                bool hasPatches = File.Exists(Path.Combine(ResolveSafe(_manifest.gameDir ?? "game"), "patches.txt"));
                _patchChk.Text = hasPatches
                    ? (id ? "Pakai Patch (patches.txt)" : "Apply Patches (patches.txt)")
                    : (id ? "Pakai Patch (kosong)" : "Apply Patches (none)");
            }
            if (_gfxHintLbl != null)
                _gfxHintLbl.Text = id
                    ? "Tips: 2x-3x stabil 60 FPS & suara jernih; 4x (4K) butuh GPU kuat dan bisa melambat saat efek berat."
                    : "Tip: 2x-3x stays locked 60 FPS with clean audio; 4x (4K) needs heavy GPU and may slow down during intense FX.";

            if (_perfCardLbl != null) _perfCardLbl.Text = id ? "Performa, FPS & Preset Cepat" : "Performance, FPS & Presets";
            if (_lblSpeed != null) _lblSpeed.Text = id ? "Kecepatan EE:" : "EE CPU Speed:";
            if (_lblPace != null) _lblPace.Text = id ? "Batas FPS:" : "Frame Pace:";
            if (_lblPreset != null) _lblPreset.Text = "Preset:";
            if (_resetGfxBtn != null) _resetGfxBtn.Text = id ? "Reset Grafis" : "Reset Defaults";
            if (_multitapChk != null) _multitapChk.Text = id ? "Aktifkan Multitap (hingga 4 Stick di Port 1)" : "Enable Multitap (up to 4 Sticks on Port 1)";
            if (_perfHintLbl != null) _perfHintLbl.Text = id ? "Default/60Hz + Smooth Motion = sinkron 120Hz+." : "Default/60Hz + NVIDIA Smooth Motion = 120Hz+ synced.";

            // Controls page
            if (_kmCardLbl != null) _kmCardLbl.Text = id ? "Keyboard & Mouse  •  Klik 2x untuk ubah tombol" : "Keyboard & Mouse  •  Double-click to remap";
            if (_keyList != null && _keyList.Columns.Count >= 2)
            {
                _keyList.Columns[0].Text = id ? "Aksi PS2" : "PS2 Action";
                _keyList.Columns[1].Text = id ? "Tombol / Mouse" : "Key / Mouse";
                _keyList.Invalidate();
            }
            if (!_capturing)
            {
                if (_remapPromptLbl != null)
                    _remapPromptLbl.Text = id
                        ? "Pilih aksi lalu klik 'Ubah Tombol' (atau klik 2x pada baris)."
                        : "Select an action and click 'Remap Key / Mouse' (or double-click any row).";
                if (_captureBtn != null) _captureBtn.Text = id ? "Ubah Tombol" : "Remap Key / Mouse";
            }
            if (_clearKeyBtn != null) _clearKeyBtn.Text = id ? "Kosong" : "Clear";
            if (_resetKmBtn != null) _resetKmBtn.Text = id ? "Reset Awal" : "Reset Defaults";
            if (_saveKmBtn != null) _saveKmBtn.Text = id ? "Simpan" : "Save";
            if (_mouseBox != null) _mouseBox.Invalidate();
            if (_stickCardLbl != null) _stickCardLbl.Text = id ? "Stick / Controller" : "Controller / Gamepad";
            if (_padTable != null) _padTable.Invalidate();
            if (_visualMapBtn != null) _visualMapBtn.Text = id ? "Peta Visual (KB / Mouse / Stick)..." : "Visual Map (KB / Mouse / Pad)...";
            if (_remapPadBtn != null) _remapPadBtn.Text = id ? "Atur Tombol Stick / Controller..." : "Remap Controller Buttons...";

            // Cheats page
            if (_viewCodesBtn != null) _viewCodesBtn.Text = id ? "Kode Bawaan" : "In-Game Codes";
            if (_enAllCheatsBtn != null) _enAllCheatsBtn.Text = id ? "Aktif Semua" : "Enable All";
            if (_disAllCheatsBtn != null) _disAllCheatsBtn.Text = id ? "Matikan" : "Disable All";
            if (_impCheatBtn != null) _impCheatBtn.Text = id ? "Impor .pnach" : "Import .pnach";
            if (_delCheatBtn != null) _delCheatBtn.Text = id ? "Hapus" : "Delete";
            if (_cheatHintLeftLbl != null) _cheatHintLeftLbl.Text = id ? "Cheat juga bisa diubah langsung di dalam game lewat F1 -> Cheats." : "Cheats can also be toggled live in-game via F1 -> Cheats.";
            if (_addCheatCardLbl != null) _addCheatCardLbl.Text = id ? "Tambah / Ubah Cheat (PNACH atau Hex PS2)" : "Add / Edit Cheat (PNACH or Raw PS2 Hex)";
            if (_lblCheatName != null) _lblCheatName.Text = id ? "Nama Cheat:" : "Cheat Name:";
            if (_lblCheatCode != null) _lblCheatCode.Text = id ? "Baris Kode Cheat (patch=1,EE,... ATAU XXXXXXXX YYYYYYYY):" : "Cheat Code Lines (patch=1,EE,... OR XXXXXXXX YYYYYYYY):";
            if (_cheatInfoLbl != null) _cheatInfoLbl.Text = id ? "Mendukung RAM write 0/1/2, serial 4-tipe, & kondisi D/E." : "Supports 0/1/2 RAM writes, 4-type serial unlocks, and D/E conditionals.";
            if (_addCheatBtn != null) _addCheatBtn.Text = id ? "Simpan / Tambah" : "Save / Add Cheat";
            if (_clearCheatBtn != null) _clearCheatBtn.Text = id ? "Bersihkan" : "Clear Form";
            if (_cheatHintRightLbl != null) _cheatHintRightLbl.Text = id ? "Catatan: Cheat RAM aktif langsung di dalam game." : "Note: RAM cheats apply live; code hooks need static build.";

            RefreshCheatList();
            RefreshIsoStatus();
            UpdateDeviceIndicators();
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

            string sharedLang = ReadSharedHubLanguage();
            if (!string.IsNullOrEmpty(sharedLang))
                _lang = sharedLang;
            else if (!string.IsNullOrEmpty(s.language) && (string.Equals(s.language, "en", StringComparison.OrdinalIgnoreCase) || string.Equals(s.language, "id", StringComparison.OrdinalIgnoreCase)))
                _lang = s.language.ToLowerInvariant();
            else
                _lang = "id";
            _padStyle = (s.padStyle >= 0 && s.padStyle <= 2) ? s.padStyle : 0;

            if (string.IsNullOrWhiteSpace(s.isoPath) || !File.Exists(ResolveSafe(s.isoPath)))
            {
                s.isoPath = FindFallbackIso();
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
            bool hasPatches = File.Exists(patchFile);
            if (hasPatches)
            {
                _patchChk.Enabled = true;
                _patchChk.AutoCheck = true;
                _patchChk.ForeColor = TextMain;
                _patchChk.Checked = s.usePatches;
            }
            else
            {
                _patchChk.Checked = false;
                _patchChk.AutoCheck = false;
                _patchChk.ForeColor = TextMuted;
                _patchChk.Text = IsId ? "Pakai Patch (kosong)" : "Apply Patches (none)";
            }
            ApplyLanguage();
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
                multitap = _multitapChk.Checked,
                language = _lang,
                padStyle = _padStyle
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

        private void LaunchGame(string loadStateFile = null)
        {
            SaveSettings();
            SaveKeysIni();
            string runner = ResolveSafe(_manifest.runner ?? "bin\\ps2run.exe");
            string iso = ResolveSafe(_isoBox.Text);
            string gameDir = ResolveSafe(_manifest.gameDir ?? "game");
            string memcard = ResolveSafe(_manifest.memcard ?? "saves\\memcard.ps2");
            string quickDir = ResolveSafe(_manifest.quickDir ?? "saves\\states");

            if (!File.Exists(runner) || !File.Exists(iso)) { RefreshIsoStatus(); return; }
            if (_isoSerialMismatch && !string.IsNullOrEmpty(_detectedIsoSerial))
            {
                var confirm = MessageBox.Show(this,
                    IsId
                        ? string.Format("Serial disc yang dipilih ({0}) tidak cocok dengan game ini ({1}).\n\nTetap jalankan game?", _detectedIsoSerial, _manifest.serial ?? "")
                        : string.Format("Selected disc serial ({0}) does not match this game ({1}).\n\nLaunch anyway?", _detectedIsoSerial, _manifest.serial ?? ""),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (confirm != DialogResult.Yes) return;
            }

            Directory.CreateDirectory(gameDir);
            string memParent = Path.GetDirectoryName(memcard);
            if (!string.IsNullOrEmpty(memParent)) Directory.CreateDirectory(memParent);
            Directory.CreateDirectory(quickDir);
            UpdateKeysIniLook(gameDir);

            var args = new List<string>();
            string elfPath = Path.Combine(gameDir, "patched_boot.elf");
            if (File.Exists(elfPath)) args.Add(Quote(elfPath));

            args.Add("--disc"); args.Add(Quote(iso));
            args.Add("--game-dir"); args.Add(Quote(gameDir));
            args.Add("--memcard"); args.Add(Quote(memcard));
            args.Add("--quick-dir"); args.Add(Quote(quickDir));
            if (!string.IsNullOrEmpty(loadStateFile) && File.Exists(loadStateFile))
            {
                args.Add("--load-state"); args.Add(Quote(loadStateFile));
            }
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

            _statusLbl.Text = IsId ? "Membuka game..." : "Launching game...";
            _playBtn.Enabled = false;
            System.Threading.ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    DateTime launchUtc = DateTime.UtcNow;
                    var proc = Process.Start(psi);
                    if (proc == null) throw new InvalidOperationException("Failed to start ps2run.exe");
                    if (!IsDisposed)
                    {
                        try
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (!IsDisposed) _statusLbl.Text = IsId ? "Sedang menjalankan game..." : "Running game...";
                            }));
                        }
                        catch { }
                    }
                    proc.EnableRaisingEvents = true;
                    proc.Exited += (s, e) =>
                    {
                        int code = 0;
                        try { code = proc.ExitCode; } catch { }
                        try { proc.Dispose(); } catch { }
                        long elapsed = Math.Max(1L, (long)(DateTime.UtcNow - launchUtc).TotalSeconds);
                        RecordHubPlaytime(elapsed);
                        if (!IsDisposed)
                        {
                            try
                            {
                                BeginInvoke((Action)(() =>
                                {
                                    if (IsDisposed) return;
                                    _playBtn.Enabled = true;
                                    _statusLbl.Text = code == 0
                                        ? (IsId ? "Game ditutup dengan normal." : "Game closed cleanly.")
                                        : (IsId ? "Game keluar dengan kode " + code + " (cek folder saves/game)." : "Game exited with code " + code + " (check saves/game folder).");
                                    RefreshIsoStatus();
                                }));
                            }
                            catch { }
                        }
                    };
                }
                catch (Exception ex)
                {
                    if (!IsDisposed)
                    {
                        try
                        {
                            BeginInvoke((Action)(() =>
                            {
                                if (IsDisposed) return;
                                _playBtn.Enabled = true;
                                _statusLbl.Text = "Launch failed: " + ex.Message;
                                MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                            }));
                        }
                        catch { }
                    }
                }
            });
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
            if (disposing)
            {
                try { Application.RemoveMessageFilter(this); } catch { }
                if (_pollTimer != null) { _pollTimer.Dispose(); _pollTimer = null; }
                if (_keyRowImgList != null) { _keyRowImgList.Dispose(); _keyRowImgList = null; }
                if (_heroIcon != null) { _heroIcon.Dispose(); _heroIcon = null; }
                if (_bannerArt != null) { _bannerArt.Dispose(); _bannerArt = null; }
                if (_creatorLogo != null) { _creatorLogo.Dispose(); _creatorLogo = null; }
            }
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
