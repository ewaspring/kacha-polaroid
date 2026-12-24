using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

namespace KachaPolaroid
{
    public static class Native
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_MULTIPLY = 0x6A; // Numpad *
        public const uint VK_SUBTRACT = 0x6D; // Numpad -

        public const int SM_XVIRTUALSCREEN = 76;
        public const int SM_YVIRTUALSCREEN = 77;
        public const int SM_CXVIRTUALSCREEN = 78;
        public const int SM_CYVIRTUALSCREEN = 79;

        public const int SRCCOPY = 0x00CC0020;
        public const int CAPTUREBLT = 0x40000000;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x80000;
        public const int WS_EX_TRANSPARENT = 0x20;
        public const int WS_EX_TOOLWINDOW = 0x80;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const uint INPUT_MOUSE = 0;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        public static void SendMouseWheel(int delta)
        {
            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].mi.mouseData = unchecked((uint)delta);
            inputs[0].mi.dwFlags = MOUSEEVENTF_WHEEL;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }


        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
            public POINT(int x, int y) { X = x; Y = y; }
        }

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT pt);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        public delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        public const uint WM_MOUSEWHEEL = 0x020A;

        // Posts a wheel message straight to a window; never touches the cursor.
        public static bool PostMouseWheel(IntPtr hWnd, Point screenPt, int delta)
        {
            try
            {
                IntPtr wParam = new IntPtr(unchecked((int)((uint)(ushort)(short)delta << 16)));
                IntPtr lParam = new IntPtr(unchecked((int)(((uint)(ushort)(short)screenPt.Y << 16) | (ushort)(short)screenPt.X)));
                return PostMessage(hWnd, WM_MOUSEWHEEL, wParam, lParam);
            }
            catch { return false; }
        }

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll")]
        public static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);

        public static void DrawCursorOn(Bitmap bmp, Rectangle region)
        {
            try
            {
                CURSORINFO ci = new CURSORINFO();
                ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
                if (!GetCursorInfo(ref ci)) return;
                if ((ci.flags & 1) == 0 || ci.hCursor == IntPtr.Zero) return;
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    try { DrawIconEx(hdc, ci.ptScreenPos.X - region.X, ci.ptScreenPos.Y - region.Y, ci.hCursor, 0, 0, 0, IntPtr.Zero, 3); }
                    finally { g.ReleaseHdc(hdc); }
                }
            }
            catch { }
        }

        public static void InitDpiAwareness()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (IntPtr)(-4)
                if (SetProcessDpiAwarenessContext(new IntPtr(-4)))
                    return;
            }
            catch { }
            try { SetProcessDPIAware(); } catch { }
        }

        public static Rectangle GetVirtualScreenBounds()
        {
            int x = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int y = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int w = GetSystemMetrics(SM_CXVIRTUALSCREEN);
            int h = GetSystemMetrics(SM_CYVIRTUALSCREEN);
            if (w <= 0 || h <= 0)
            {
                Rectangle r = SystemInformation.VirtualScreen;
                return r;
            }
            return new Rectangle(x, y, w, h);
        }

        public static Bitmap CaptureScreenRegion(Rectangle region)
        {
            if (region.Width <= 0 || region.Height <= 0)
                return new Bitmap(1, 1, PixelFormat.Format32bppArgb);
            Bitmap bmp = new Bitmap(region.Width, region.Height, PixelFormat.Format32bppArgb);
            IntPtr hdcSrc = GetDC(IntPtr.Zero);
            try
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    IntPtr hdcDest = g.GetHdc();
                    try
                    {
                        BitBlt(hdcDest, 0, 0, region.Width, region.Height, hdcSrc, region.X, region.Y, SRCCOPY | CAPTUREBLT);
                    }
                    finally
                    {
                        g.ReleaseHdc(hdcDest);
                    }
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdcSrc);
            }
            return bmp;
        }

        public static bool IsElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal p = new WindowsPrincipal(id);
                    return p.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }
    }

    public static class AppLogger
    {
        private static readonly object _lock = new object();
        public static string BaseDir
        {
            get
            {
                try { return Path.GetDirectoryName(Application.ExecutablePath); }
                catch { return AppDomain.CurrentDomain.BaseDirectory; }
            }
        }

        public static string ScreenshotsDir
        {
            get
            {
                return SettingsStore.EffectiveSaveDir();
            }
        }

        public static string ScreenshotsDirLegacy
        {
            get
            {
                string dir = Path.Combine(BaseDir, "screenshots");
                try
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    return dir;
                }
                catch
                {
                    string fallback = Path.Combine(BaseDir, "screenshots");
                    if (!Directory.Exists(fallback)) Directory.CreateDirectory(fallback);
                    return fallback;
                }
            }
        }

        public static void Log(string msg)
        {
            try
            {
                lock (_lock)
                {
                    string logPath = Path.Combine(BaseDir, "kacha.log");
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + msg + Environment.NewLine;
                    File.AppendAllText(logPath, line, Encoding.UTF8);
                }
            }
            catch { }
        }
    }

    public static class ClipboardHelper
    {
        public static void SetImageSafe(Bitmap bmp)
        {
            if (bmp == null) return;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    DataObject data = new DataObject();
                    data.SetImage(bmp);
                    using (MemoryStream ms = new MemoryStream())
                    {
                        bmp.Save(ms, ImageFormat.Png);
                        byte[] bytes = ms.ToArray();
                        data.SetData("PNG", false, new MemoryStream(bytes));
                        Clipboard.SetDataObject(data, true);
                    }
                    return;
                }
                catch
                {
                    System.Threading.Thread.Sleep(40);
                }
            }
            try { Clipboard.SetImage(bmp); } catch { }
        }

        public static string SavePngWithDialog(Bitmap bmp, IWin32Window owner)
        {
            string dir = SettingsStore.EffectiveSaveDir();
            string ext = SettingsStore.Extension;
            string defaultName = "kacha_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ext;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "保存截图";
                sfd.InitialDirectory = dir;
                sfd.FileName = defaultName;
                sfd.Filter = "PNG 图片 (*.png)|*.png|JPG 图片 (*.jpg)|*.jpg";
                sfd.FilterIndex = ext == ".jpg" ? 2 : 1;
                sfd.DefaultExt = ext.TrimStart('.');
                sfd.AddExtension = true;
                if (sfd.ShowDialog(owner) == DialogResult.OK)
                {
                    SettingsStore.SaveBitmap(bmp, sfd.FileName);
                    return sfd.FileName;
                }
            }
            return null;
        }
    }

    public static class ElevationHelper
    {
        public static void RunElevatedRegistration(bool exitCurrentAfter)
        {
            try
            {
                string scriptPath = Path.Combine(AppLogger.BaseDir, "register-elevated-task.ps1");
                if (File.Exists(scriptPath))
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = "powershell.exe";
                    psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"";
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    if (exitCurrentAfter)
                    {
                        Application.Exit();
                    }
                }
                else
                {
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = Application.ExecutablePath;
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                    if (exitCurrentAfter)
                    {
                        Application.Exit();
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Log("Elevation cancelled or failed: " + ex.Message);
            }
        }
    }
}
