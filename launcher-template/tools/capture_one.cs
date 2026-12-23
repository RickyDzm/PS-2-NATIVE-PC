using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

class Program {
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    static void Main(string[] args) {
        if (args.Length < 2) {
            Console.WriteLine("Usage: capture_launchers.exe <exePath> <outPng>");
            Environment.Exit(1);
        }
        string exe = args[0];
        string outPng = args[1];
        Directory.CreateDirectory(Path.GetDirectoryName(outPng));

        var psi = new ProcessStartInfo(exe) {
            WorkingDirectory = Path.GetDirectoryName(exe),
            UseShellExecute = false
        };
        var p = Process.Start(psi);
        try {
            IntPtr hwnd = IntPtr.Zero;
            for (int i = 0; i < 60; i++) {
                p.Refresh();
                if (p.MainWindowHandle != IntPtr.Zero) {
                    RECT r;
                    if (GetWindowRect(p.MainWindowHandle, out r) && (r.Right - r.Left) > 400 && (r.Bottom - r.Top) > 400) {
                        hwnd = p.MainWindowHandle;
                        break;
                    }
                }
                Thread.Sleep(150);
            }
            if (hwnd == IntPtr.Zero) {
                Console.WriteLine("ERROR: No window found for " + exe);
                Environment.Exit(2);
            }
            ShowWindow(hwnd, 9); // SW_RESTORE
            SetForegroundWindow(hwnd);
            Thread.Sleep(1400); // let banner, icons, and LEDs settle

            RECT rect;
            GetWindowRect(hwnd, out rect);
            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;

            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb)) {
                using (var g = Graphics.FromImage(bmp)) {
                    IntPtr hdc = g.GetHdc();
                    bool ok = PrintWindow(hwnd, hdc, 2); // PW_RENDERFULLCONTENT
                    if (!ok) PrintWindow(hwnd, hdc, 0);
                    g.ReleaseHdc(hdc);
                }
                bmp.Save(outPng, ImageFormat.Png);
            }
            Console.WriteLine("CAPTURED " + Path.GetFileName(outPng) + " (" + w + "x" + h + ")");
        } finally {
            try { if (!p.HasExited) p.Kill(); } catch {}
            try { p.WaitForExit(2000); } catch {}
        }
    }
}
