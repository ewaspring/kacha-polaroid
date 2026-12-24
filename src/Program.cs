using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace KachaPolaroid
{
    public class HotkeyWindow : NativeWindow, IDisposable
    {
        public event Action<CaptureMode> HotkeyPressed;
        public bool MultiplyRegistered { get; private set; }
        public bool SubtractRegistered { get; private set; }

        private const int ID_MULTIPLY = 1;
        private const int ID_SUBTRACT = 2;

        public HotkeyWindow()
        {
            CreateHandle(new CreateParams());
            ApplyFromSettings();
        }

        public void ApplyFromSettings()
        {
            try { Native.UnregisterHotKey(Handle, ID_MULTIPLY); } catch { }
            try { Native.UnregisterHotKey(Handle, ID_SUBTRACT); } catch { }
            AppSettings s = SettingsStore.Current;
            MultiplyRegistered = Native.RegisterHotKey(Handle, ID_MULTIPLY, Native.MOD_NOREPEAT | s.AnnotateMods, s.AnnotateVk);
            SubtractRegistered = Native.RegisterHotKey(Handle, ID_SUBTRACT, Native.MOD_NOREPEAT | s.QuickMods, s.QuickVk);
            AppLogger.Log("Hotkeys registered: annotate " + HotkeyNames.Describe(s.AnnotateMods, s.AnnotateVk) + "=" + MultiplyRegistered
                + ", quick " + HotkeyNames.Describe(s.QuickMods, s.QuickVk) + "=" + SubtractRegistered
                + ", IsElevated=" + Native.IsElevated());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == ID_MULTIPLY && HotkeyPressed != null)
                {
                    HotkeyPressed(CaptureMode.Annotate);
                }
                else if (id == ID_SUBTRACT && HotkeyPressed != null)
                {
                    HotkeyPressed(CaptureMode.QuickSnap);
                }
            }
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            try { Native.UnregisterHotKey(Handle, ID_MULTIPLY); } catch { }
            try { Native.UnregisterHotKey(Handle, ID_SUBTRACT); } catch { }
            try { DestroyHandle(); } catch { }
        }
    }

    public class KachaAppContext : ApplicationContext
    {
        private readonly NotifyIcon _trayIcon;
        private readonly HotkeyWindow _hotkeys;
        private CaptureForm _activeCapture = null;
        private ContextMenuStrip _menu;
        private SettingsForm _settings;

        public KachaAppContext()
        {
            bool elevated = Native.IsElevated();

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("设置…", null, delegate { OpenSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("标记截图 (" + HotkeyNames.Describe(SettingsStore.Current.AnnotateMods, SettingsStore.Current.AnnotateVk) + ")", null, delegate { StartCapture(CaptureMode.Annotate); });
            menu.Items.Add("快速截图 (" + HotkeyNames.Describe(SettingsStore.Current.QuickMods, SettingsStore.Current.QuickVk) + ")", null, delegate { StartCapture(CaptureMode.QuickSnap); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("打开截图文件夹", null, delegate
            {
                try { Process.Start("explorer.exe", AppLogger.ScreenshotsDir); } catch { }
            });

            if (elevated)
            {
                ToolStripMenuItem st = new ToolStripMenuItem("✓ 已获最高权限 (可截管理员窗口)");
                st.Enabled = false;
                menu.Items.Add(st);
            }
            else
            {
                menu.Items.Add("以管理员权限重启 (最高权限)", null, delegate
                {
                    ElevationHelper.RunElevatedRegistration(true);
                });
            }

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出 咔嚓拍立得", null, delegate { ExitThread(); });

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = PixelArt.CreateTrayIcon();
            _trayIcon.Text = elevated
                ? "咔嚓拍立得 [最高权限] (* 标记 / - 速截)"
                : "咔嚓拍立得 (* 标记 / - 速截)";
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { StartCapture(CaptureMode.Annotate); };

            _hotkeys = new HotkeyWindow();
            _hotkeys.HotkeyPressed += StartCapture;
            _menu = menu;
            SettingsForm.SettingsSaved += OnSettingsSaved;

            AppLogger.Log("Tray started cleanly. PID=" + Process.GetCurrentProcess().Id + " Elevated=" + elevated);
        }

        private void OpenSettings()
        {
            if (_settings != null && !_settings.IsDisposed)
            {
                _settings.Activate();
                return;
            }
            _settings = new SettingsForm();
            _settings.FormClosed += delegate { _settings = null; };
            _settings.Show();
        }

        private void OnSettingsSaved()
        {
            _hotkeys.ApplyFromSettings();
            if (_menu != null && _menu.Items.Count >= 4)
            {
                _menu.Items[2].Text = "标记截图 (" + HotkeyNames.Describe(SettingsStore.Current.AnnotateMods, SettingsStore.Current.AnnotateVk) + ")";
                _menu.Items[3].Text = "快速截图 (" + HotkeyNames.Describe(SettingsStore.Current.QuickMods, SettingsStore.Current.QuickVk) + ")";
            }
            if (!_hotkeys.MultiplyRegistered || !_hotkeys.SubtractRegistered)
            {
                _trayIcon.ShowBalloonTip(2500, "咔嚓拍立得", "快捷键被占用", ToolTipIcon.None);
            }
        }

        private void StartCapture(CaptureMode mode)
        {
            if (_activeCapture != null && !_activeCapture.IsDisposed)
            {
                _activeCapture.Activate();
                return;
            }
            try
            {
                Rectangle vBounds = Native.GetVirtualScreenBounds();
                Bitmap screen = Native.CaptureScreenRegion(vBounds);
                if (SettingsStore.Current.IncludeCursor) Native.DrawCursorOn(screen, vBounds);
                _activeCapture = new CaptureForm(mode, screen, vBounds);
                _activeCapture.FormClosed += delegate { _activeCapture = null; };
                _activeCapture.Show();
            }
            catch (Exception ex)
            {
                AppLogger.Log("StartCapture error: " + ex.Message);
            }
        }

        protected override void ExitThreadCore()
        {
            try { _hotkeys.Dispose(); } catch { }
            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
            base.ExitThreadCore();
        }
    }

    public static class PreviewRenderer
    {
        public static void RenderAll(string outDir)
        {
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            PixelArt.SaveIcoFile(Path.Combine(outDir, "kacha.ico"));
            RenderMascotSheet(Path.Combine(outDir, "kacha-preview-mascot.png"));
            RenderToolbarMockup(Path.Combine(outDir, "kacha-preview-toolbar.png"));
        }

        private static void RenderMascotSheet(string path)
        {
            int w = 920, h = 540;
            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            using (Font titleFont = new Font("Microsoft YaHei UI", 22f, FontStyle.Bold))
            using (Font subFont = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold))
            using (Font labelFont = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold))
            {
                g.Clear(Color.FromArgb(255, 243, 246));

                // Soft pastel dot pattern background
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(255, 224, 234)))
                {
                    for (int y = 16; y < h; y += 24)
                        for (int x = 16; x < w; x += 24)
                            g.FillRectangle(dot, x, y, 4, 4);
                }

                // Main showcase card
                Rectangle card = new Rectangle(28, 28, w - 56, h - 56);
                PixelArt.DrawPixelPanel(g, card, PixelPalette.Cream);

                // Left mascot pedestal
                Rectangle ped = new Rectangle(58, 66, 260, 290);
                PixelArt.DrawPixelPanel(g, ped, Color.FromArgb(255, 238, 243));
                PixelArt.DrawPixelBitmap(g, PixelArt.GetMascot32(), new Rectangle(92, 86, 192, 192));

                // Tray 16x16 & 32x32 actual size preview below mascot
                PixelArt.DrawPixelBitmap(g, PixelArt.GetMascot32(), new Rectangle(84, 296, 32, 32));
                PixelArt.DrawPixelBitmap(g, PixelArt.GetMascot16(), new Rectangle(128, 304, 16, 16));
                using (SolidBrush cocoa = new SolidBrush(PixelPalette.CocoaSoft))
                {
                    g.DrawString("32px / 16px 托盘", labelFont, cocoa, 156, 305);
                }

                // Title & hotkey pills on right
                using (SolidBrush cocoa = new SolidBrush(PixelPalette.Cocoa))
                {
                    g.DrawString("咔嚓拍立得 · Kacha Polaroid", titleFont, cocoa, 352, 72);
                }
                PixelArt.DrawPixelBadge(g, 352, 124, "小键盘 *  标记编辑截图", subFont);
                PixelArt.DrawPixelBadge(g, 560, 124, "小键盘 -  速截直贴", subFont);

                // Pixel toolbar icons grid (2 rows)
                List<ToolbarButtonDef> btns = ToolbarRenderer.CreateButtons();
                int gx = 352, gy = 186;
                int cols = 7;
                for (int i = 0; i < btns.Count; i++)
                {
                    int col = i % cols;
                    int row = i / cols;
                    int bx = gx + col * 74;
                    int by = gy + row * 94;
                    Rectangle box = new Rectangle(bx, by, 62, 62);
                    PixelArt.DrawPixelPanel(g, box, Color.White);
                    PixelArt.DrawPixelBitmap(g, PixelArt.GetToolIcon(btns[i].Id), new Rectangle(bx + 7, by + 7, 48, 48));

                    SizeF lsz = g.MeasureString(btns[i].Tip, labelFont);
                    using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                    {
                        g.DrawString(btns[i].Tip, labelFont, fg, bx + (62 - lsz.Width) / 2, by + 66);
                    }
                }

                // Live assembled toolbar strip at bottom
                Size tbSz = ToolbarRenderer.MeasureToolbar(btns);
                Rectangle tbRect = new Rectangle((w - tbSz.Width) / 2, 420, tbSz.Width, tbSz.Height);
                Rectangle grip;
                ToolbarRenderer.LayoutToolbar(btns, tbRect, out grip);
                ToolbarRenderer.DrawToolbar(g, tbRect, btns, ToolType.Arrow, null, labelFont);

                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static void RenderToolbarMockup(string path)
        {
            int w = 1120, h = 720;
            using (Bitmap mockDesktop = new Bitmap(w, h, PixelFormat.Format32bppArgb))
            using (Font uiFont = new Font("Microsoft YaHei UI", 13f, FontStyle.Regular))
            using (Font uiBold = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold))
            using (Font badgeFont = new Font("Consolas", 10f, FontStyle.Bold))
            using (Font tipFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold))
            {
                // Draw a realistic clean chat window mock desktop
                using (Graphics dg = Graphics.FromImage(mockDesktop))
                {
                    dg.SmoothingMode = SmoothingMode.AntiAlias;
                    dg.Clear(Color.FromArgb(244, 246, 250));

                    // Left sidebar
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(232, 236, 244)))
                        dg.FillRectangle(sb, 0, 0, 260, h);
                    using (SolidBrush card = new SolidBrush(Color.White))
                        dg.FillRectangle(card, 260, 0, w - 260, h);

                    // Chat bubbles inside the selection area
                    string[] msgs = new string[]
                    {
                        "今天的新版页面上线前，记得先把数据库做个定点备份～",
                        "好的，我已经导出一份完整存档发到群里了！",
                        "秘密口令：草莓蛋糕在冰箱第二层（这里涂马赛克）",
                        "太棒了，这一块用序号和箭头标出来发给团队看吧！"
                    };
                    int cy = 110;
                    for (int i = 0; i < msgs.Length; i++)
                    {
                        bool right = (i % 2 == 1);
                        Rectangle bubble = new Rectangle(right ? 460 : 320, cy, 480, 68);
                        using (SolidBrush br = new SolidBrush(right ? Color.FromArgb(219, 236, 255) : Color.FromArgb(243, 245, 249)))
                        {
                            dg.FillRectangle(br, bubble);
                        }
                        using (SolidBrush fg = new SolidBrush(Color.FromArgb(44, 48, 58)))
                        {
                            dg.DrawString(msgs[i], uiFont, fg, bubble.X + 16, bubble.Y + 22);
                        }
                        cy += 96;
                    }
                }

                Rectangle sel = new Rectangle(290, 80, 680, 440);

                // Sample annotations inside selection
                List<AnnotationItem> items = new List<AnnotationItem>();

                // Mosaic over the secret token line
                MosaicItem mo = new MosaicItem();
                mo.SizeLevel = 1;
                for (int mx = 420; mx <= 700; mx += 16)
                    mo.Points.Add(new Point(mx, 336));
                items.Add(mo);

                // Rectangle around first bubble
                RectItem ri = new RectItem();
                ri.Color = ToolbarRenderer.SwatchColors[0]; // Coral Red
                ri.SizeLevel = 1;
                ri.Start = new Point(314, 104);
                ri.End = new Point(806, 184);
                items.Add(ri);

                // Arrow pointing to bubble 2
                ArrowItem ai = new ArrowItem();
                ai.Color = ToolbarRenderer.SwatchColors[1]; // Sakura Pink
                ai.SizeLevel = 1;
                ai.Start = new Point(350, 260);
                ai.End = new Point(454, 240);
                items.Add(ai);

                // Numbered stamps 1 & 2
                NumberItem n1 = new NumberItem();
                n1.Color = ToolbarRenderer.SwatchColors[0];
                n1.SizeLevel = 1;
                n1.Center = new Point(314, 104);
                n1.Number = 1;
                items.Add(n1);

                NumberItem n2 = new NumberItem();
                n2.Color = ToolbarRenderer.SwatchColors[2];
                n2.SizeLevel = 1;
                n2.Center = new Point(460, 206);
                n2.Number = 2;
                items.Add(n2);

                // Text note
                TextItem ti = new TextItem();
                ti.Color = ToolbarRenderer.SwatchColors[0];
                ti.SizeLevel = 1;
                ti.Location = new Point(620, 466);
                ti.Text = "重点标记 ✓";
                items.Add(ti);

                // Compose final preview image
                using (Bitmap finalImg = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(finalImg))
                {
                    g.DrawImageUnscaled(mockDesktop, 0, 0);

                    // Dim outside selection
                    using (SolidBrush dim = new SolidBrush(Color.FromArgb(95, 30, 20, 26)))
                    {
                        g.FillRectangle(dim, 0, 0, w, sel.Top);
                        g.FillRectangle(dim, 0, sel.Bottom, w, h - sel.Bottom);
                        g.FillRectangle(dim, 0, sel.Top, sel.Left, sel.Height);
                        g.FillRectangle(dim, sel.Right, sel.Top, w - sel.Right, sel.Height);
                    }

                    // Render cropped mosaic + annotations cleanly inside selection
                    using (Bitmap annotatedCrop = MosaicHelper.RenderAnnotatedCrop(mockDesktop, sel, items))
                    {
                        g.DrawImageUnscaled(annotatedCrop, sel.X, sel.Y);
                    }

                    // Selection chrome
                    ToolbarRenderer.DrawSelectionChrome(g, sel, badgeFont);

                    // Floating pixel toolbar + active color/size sub-bar
                    List<ToolbarButtonDef> btns = ToolbarRenderer.CreateButtons();
                    Size tbSz = ToolbarRenderer.MeasureToolbar(btns);
                    Rectangle tbRect = new Rectangle(sel.Right - tbSz.Width, sel.Bottom + 12, tbSz.Width, tbSz.Height);
                    Rectangle grip;
                    ToolbarRenderer.LayoutToolbar(btns, tbRect, out grip);
                    ToolbarRenderer.DrawToolbar(g, tbRect, btns, ToolType.Number, "number", tipFont);

                    Rectangle subRect = ToolbarRenderer.ComputeSubBarRect(tbRect, ToolType.Number, new Rectangle(0, 0, w, h));
                    Rectangle[] sRects, cRects;
                    ToolbarRenderer.DrawSubBar(g, subRect, ToolType.Number, 1, ToolbarRenderer.SwatchColors[0], out sRects, out cRects);

                    finalImg.Save(path, ImageFormat.Png);
                }
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Native.InitDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            SettingsStore.Load();

            if (args != null && args.Length >= 2 && args[0] == "--render-preview")
            {
                PreviewRenderer.RenderAll(args[1]);
                return;
            }
            if (args != null && args.Length >= 2 && args[0] == "--render-settings")
            {
                SettingsForm sf = new SettingsForm();
                sf.StartPosition = FormStartPosition.Manual;
                sf.Location = new Point(-20000, -20000);
                sf.Show();
                Application.DoEvents();
                using (Bitmap bmp = new Bitmap(sf.Width, sf.Height))
                {
                    sf.DrawToBitmap(bmp, new Rectangle(0, 0, sf.Width, sf.Height));
                    bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                }
                sf.Close();
                return;
            }

            // If another instance is already running, replace it cleanly if we are elevated or simply exit
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "Local\\KachaPolaroid_XingXia_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    if (Native.IsElevated())
                    {
                        // Gracefully close any older non-elevated instance so elevated takes over
                        int myPid = Process.GetCurrentProcess().Id;
                        Process[] procs = Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName);
                        for (int i = 0; i < procs.Length; i++)
                        {
                            if (procs[i].Id != myPid)
                            {
                                try { procs[i].Kill(); procs[i].WaitForExit(1500); } catch { }
                            }
                        }
                    }
                    else
                    {
                        AppLogger.Log("Another instance is already running; exiting.");
                        return;
                    }
                }

                try
                {
                    Application.Run(new KachaAppContext());
                }
                catch (Exception ex)
                {
                    AppLogger.Log("Fatal error: " + ex.ToString());
                }
            }
        }
    }
}
