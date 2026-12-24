using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KachaPolaroid
{
    public class PinForm : Form
    {
        private readonly Bitmap _image;
        private float _scale = 1.0f;
        private bool _dragging = false;
        private Point _dragStartMouse;
        private Point _dragStartForm;
        private const int BorderPad = 3;

        public PinForm(Bitmap img, Point screenLocation)
        {
            _image = new Bitmap(img);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = PixelPalette.Cocoa;
            Location = new Point(screenLocation.X - BorderPad, screenLocation.Y - BorderPad);
            ClientSize = new Size(_image.Width + BorderPad * 2, _image.Height + BorderPad * 2);

            ContextMenuStrip cms = new ContextMenuStrip();
            cms.Items.Add("复制", null, delegate { ClipboardHelper.SetImageSafe(_image); });
            cms.Items.Add("保存 PNG", null, delegate { ClipboardHelper.SavePngWithDialog(_image, this); });
            cms.Items.Add(new ToolStripSeparator());
            cms.Items.Add("关闭 (Esc)", null, delegate { Close(); });
            ContextMenuStrip = cms;

            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.Control && e.KeyCode == Keys.C) ClipboardHelper.SetImageSafe(_image);
                else if (e.Control && e.KeyCode == Keys.S) ClipboardHelper.SavePngWithDialog(_image, this);
            };
            DoubleClick += delegate { Close(); };
            MouseDown += OnPinMouseDown;
            MouseMove += OnPinMouseMove;
            MouseUp += delegate { _dragging = false; };
            MouseWheel += OnPinMouseWheel;
        }

        private void OnPinMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _dragStartMouse = Cursor.Position;
                _dragStartForm = Location;
            }
        }

        private void OnPinMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragging)
            {
                Point cur = Cursor.Position;
                Location = new Point(_dragStartForm.X + (cur.X - _dragStartMouse.X),
                                     _dragStartForm.Y + (cur.Y - _dragStartMouse.Y));
            }
        }

        private void OnPinMouseWheel(object sender, MouseEventArgs e)
        {
            float factor = e.Delta > 0 ? 1.1f : 0.91f;
            float next = Math.Max(0.25f, Math.Min(3.0f, _scale * factor));
            if (Math.Abs(next - _scale) < 0.005f) return;

            _scale = next;
            int newW = Math.Max(48, (int)Math.Round(_image.Width * _scale)) + BorderPad * 2;
            int newH = Math.Max(48, (int)Math.Round(_image.Height * _scale)) + BorderPad * 2;
            ClientSize = new Size(newW, newH);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = _scale < 1.0f ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
            Rectangle dst = new Rectangle(BorderPad, BorderPad, ClientSize.Width - BorderPad * 2, ClientSize.Height - BorderPad * 2);
            g.DrawImage(_image, dst);

            using (Pen outer = new Pen(PixelPalette.Cocoa, 2))
            {
                g.DrawRectangle(outer, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
            using (Pen inner = new Pen(PixelPalette.Sakura, 1))
            {
                g.DrawRectangle(inner, 2, 2, ClientSize.Width - 5, ClientSize.Height - 5);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _image != null) _image.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Long-screenshot stitching that ignores fixed / sticky areas.
    /// Fixed top headers, fixed bottom bars (e.g. a chat "Type your message..." input) and
    /// floating buttons pinned above them (e.g. a scroll-to-bottom "down" circle) do not move
    /// when the page scrolls. They are detected per frame pair, excluded from overlap matching,
    /// and kept only once: the top band from the first frame, the bottom band from the last frame.
    /// </summary>
    public static class ImageStitcher
    {
        private const int ScrollbarPx = 18;
        private const int PixTol = 12;

        private class Pixels
        {
            public byte[] B;
            public int Stride;
            public int W;
            public int H;
        }

        private static Pixels Read(Bitmap bmp, int w, int h)
        {
            Pixels p = new Pixels();
            p.W = w; p.H = h;
            BitmapData d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                p.Stride = d.Stride;
                p.B = new byte[d.Stride * h];
                Marshal.Copy(d.Scan0, p.B, 0, p.B.Length);
            }
            finally { bmp.UnlockBits(d); }
            return p;
        }

        private static int PixDiff(byte[] a, int ia, byte[] b, int ib)
        {
            int d0 = Math.Abs(a[ia] - b[ib]);
            int d1 = Math.Abs(a[ia + 1] - b[ib + 1]);
            int d2 = Math.Abs(a[ia + 2] - b[ib + 2]);
            return Math.Max(d0, Math.Max(d1, d2));
        }

        private static int ContentWidth(int w)
        {
            return w > 80 ? w - ScrollbarPx : w;
        }

        private static bool RowUniform(Pixels p, int y, int w)
        {
            int[] hist = new int[256];
            int off = y * p.Stride;
            int[] chan = new int[3];
            for (int c = 0; c < 3; c++)
            {
                Array.Clear(hist, 0, 256);
                for (int x = 0; x < w; x++) hist[p.B[off + x * 4 + c]]++;
                int acc = 0, med = 0;
                for (int v = 0; v < 256; v++)
                {
                    acc += hist[v];
                    if (acc * 2 >= w) { med = v; break; }
                }
                chan[c] = med;
            }
            int outliers = 0;
            for (int x = 0; x < w; x++)
            {
                int i = off + x * 4;
                int d = Math.Max(Math.Abs(p.B[i] - chan[0]), Math.Max(Math.Abs(p.B[i + 1] - chan[1]), Math.Abs(p.B[i + 2] - chan[2])));
                if (d > 20) outliers++;
            }
            return outliers < w * 0.01;
        }

        /// <summary>
        /// Finds the fixed top band and fixed bottom band (including floating overlays just
        /// above a fixed bottom bar) between two consecutive frames.
        /// </summary>
        public static void DetectStaticBands(Bitmap prev, Bitmap curr, out int topStatic, out int bottomStatic)
        {
            topStatic = 0;
            bottomStatic = 0;
            int w = Math.Min(prev.Width, curr.Width);
            int h = Math.Min(prev.Height, curr.Height);
            if (w < 16 || h < 32) return;
            Pixels a = Read(prev, w, h);
            Pixels b = Read(curr, w, h);
            int cw = ContentWidth(w);

            bool[] same = new bool[h];
            bool[] uniform = new bool[h];
            int[] changedCount = new int[h];
            for (int y = 0; y < h; y++)
            {
                int oa = y * a.Stride, ob = y * b.Stride;
                long sum = 0; int unchanged = 0, changed = 0;
                for (int x = 0; x < cw; x++)
                {
                    int d = PixDiff(a.B, oa + x * 4, b.B, ob + x * 4);
                    sum += d;
                    if (d <= PixTol) unchanged++; else changed++;
                }
                double mean = (double)sum / cw;
                double sameFrac = (double)unchanged / cw;
                same[y] = mean <= 3.0 || sameFrac >= 0.85;
                changedCount[y] = changed;
                uniform[y] = RowUniform(a, y, cw);
            }

            int yTop = 0;
            while (yTop < h && same[yTop]) yTop++;
            int top = yTop;
            if (top > 0)
            {
                bool allUni = true;
                for (int y = 0; y < top; y++) if (!uniform[y]) { allUni = false; break; }
                if (allUni) top = 0;
            }

            int yBot = h - 1;
            while (yBot >= 0 && same[yBot]) yBot--;
            int bot = h - 1 - yBot;
            if (bot > 0)
            {
                bool allUni = true;
                for (int y = h - bot; y < h; y++) if (!uniform[y]) { allUni = false; break; }
                if (allUni) bot = 0;
            }

            // Floating overlays (e.g. a scroll-to-bottom button) sitting just above the fixed bottom bar:
            // rows where a narrow run of pixels stayed identical while the rest of the row scrolled.
            if (bot > 0)
            {
                int zone = Math.Max(60, h / 6);
                int y0 = Math.Max(top, h - bot - zone);
                int minOverlay = h;
                for (int y = h - bot - 1; y >= y0; y--)
                {
                    if (uniform[y]) continue;
                    if ((double)changedCount[y] / cw < 0.03) continue;
                    int oa = y * a.Stride, ob = y * b.Stride;
                    bool found = false;
                    int x = 0;
                    while (x < cw && !found)
                    {
                        if (PixDiff(a.B, oa + x * 4, b.B, ob + x * 4) <= PixTol)
                        {
                            int s = x;
                            while (x < cw && PixDiff(a.B, oa + x * 4, b.B, ob + x * 4) <= PixTol) x++;
                            int len = x - s;
                            if (len >= 12 && len <= (int)(cw * 0.30))
                            {
                                int contrast = 0;
                                for (int c = 0; c < 3; c++)
                                {
                                    int mn = 255, mx = 0;
                                    for (int xx = s; xx < x; xx++)
                                    {
                                        int v = a.B[oa + xx * 4 + c];
                                        if (v < mn) mn = v;
                                        if (v > mx) mx = v;
                                    }
                                    contrast = Math.Max(contrast, mx - mn);
                                }
                                if (contrast > 30) found = true;
                            }
                        }
                        else x++;
                    }
                    if (found) minOverlay = y;
                }
                if (minOverlay < h) bot = h - minOverlay;
            }

            int minMid = Math.Max(80, h / 3);
            if (top + bot > h - minMid)
            {
                int excess = top + bot - (h - minMid);
                if (bot >= top)
                {
                    int red = Math.Min(bot, excess); bot -= red; excess -= red;
                    top -= Math.Min(top, excess);
                }
                else
                {
                    int red = Math.Min(top, excess); top -= red; excess -= red;
                    bot -= Math.Min(bot, excess);
                }
            }
            topStatic = top;
            bottomStatic = bot;
        }

        private static double BlockDiff(Pixels a, Pixels b, int yA, int yB, int rows, int cw)
        {
            long total = 0;
            for (int dy = 0; dy < rows; dy++)
            {
                int oa = (yA + dy) * a.Stride;
                int ob = (yB + dy) * b.Stride;
                for (int x = 0; x < cw; x++)
                {
                    int ia = oa + x * 4, ib = ob + x * 4;
                    total += Math.Abs(a.B[ia] - b.B[ib]) + Math.Abs(a.B[ia + 1] - b.B[ib + 1]) + Math.Abs(a.B[ia + 2] - b.B[ib + 2]);
                }
            }
            long count = (long)rows * cw * 3;
            return count == 0 ? 999.0 : (double)total / count;
        }

        /// <summary>
        /// Rows the content scrolled down between prev and curr, matched only inside the
        /// scrolling band [topStatic, H - bottomStatic) and ignoring the right scrollbar.
        /// Returns -1 when no reliable match exists. identical is true when the frames are the same.
        /// </summary>
        public static int FindScrollShift(Bitmap prev, Bitmap curr, int topStatic, int bottomStatic, out bool identical)
        {
            identical = false;
            int w = Math.Min(prev.Width, curr.Width);
            int h = Math.Min(prev.Height, curr.Height);
            if (w < 16 || h < 32) return -1;
            Pixels a = Read(prev, w, h);
            Pixels b = Read(curr, w, h);
            int cw = w > 60 ? w - ScrollbarPx : w;

            double same = BlockDiff(a, b, h / 6, h / 6, Math.Max(1, h * 2 / 3), cw) ;
            if (same < 1.0) { identical = true; return -1; }

            int b0 = Math.Max(0, Math.Min(topStatic, h - 1));
            int b1 = h - Math.Max(0, bottomStatic);
            int bh = b1 - b0;
            if (bh < 24) return -1;
            int stripH = Math.Max(12, Math.Min(48, bh / 3));
            int ps = b1 - stripH;

            int n = ps - b0 + 1;
            if (n <= 0) return -1;
            double[] scores = new double[n];
            double[] strips = new double[n];
            double minScore = double.MaxValue;
            for (int y = b0; y <= ps; y++)
            {
                double dd = BlockDiff(a, b, ps, y, stripH, cw);
                int ctx = Math.Min(Math.Min(ps - b0, y - b0), 96);
                double score = dd;
                if (ctx > 0)
                {
                    double dc = BlockDiff(a, b, ps - ctx, y - ctx, ctx, cw);
                    score = 0.5 * dd + 0.5 * dc;
                }
                scores[y - b0] = score;
                strips[y - b0] = dd;
                if (score < minScore) minScore = score;
            }
            const double thr = 6.0;
            if (minScore > thr) return -1;
            // Among near-best candidates prefer the lowest position in curr (smallest scroll),
            // so repeated paragraphs are not matched to an earlier copy and pasted twice.
            int bestY = -1;
            for (int i = 0; i < n; i++)
            {
                if (scores[i] <= minScore + 1.5 && strips[i] <= thr) bestY = b0 + i;
            }
            if (bestY < 0) return -1;
            return ps - bestY;
        }

        public static Bitmap CopyRows(Bitmap src, int y0, int y1)
        {
            int rows = Math.Max(1, y1 - y0);
            Bitmap dst = new Bitmap(src.Width, rows, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(dst))
            {
                if (y1 > y0)
                    g.DrawImage(src, new Rectangle(0, 0, src.Width, rows), new Rectangle(0, y0, src.Width, rows), GraphicsUnit.Pixel);
            }
            return dst;
        }

        public static Bitmap AppendRows(Bitmap dst, Bitmap src, int y0, int y1)
        {
            int add = y1 - y0;
            if (add <= 0) return dst;
            Bitmap merged = new Bitmap(dst.Width, dst.Height + add, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(merged))
            {
                g.DrawImageUnscaled(dst, 0, 0);
                g.DrawImage(src, new Rectangle(0, dst.Height, Math.Min(dst.Width, src.Width), add),
                    new Rectangle(0, y0, Math.Min(dst.Width, src.Width), add), GraphicsUnit.Pixel);
            }
            dst.Dispose();
            return merged;
        }

        public static Bitmap TrimBottom(Bitmap dst, int cut)
        {
            if (cut <= 0 || dst.Height - cut < 1) return dst;
            Bitmap t = CopyRows(dst, 0, dst.Height - cut);
            dst.Dispose();
            return t;
        }

        // Fraction of pixels in the middle vertical band (15%..80% of height, skipping
        // fixed headers / bottom input bars) whose colour changed noticeably.
        public static double MiddleBandChangedFraction(Bitmap prev, Bitmap next)
        {
            int w = Math.Min(prev.Width, next.Width);
            int h = Math.Min(prev.Height, next.Height);
            if (w < 4 || h < 8) return 1.0;
            int y0 = (int)(h * 0.15);
            int y1 = (int)(h * 0.80);
            if (y1 <= y0) { y0 = 0; y1 = h; }
            int x0 = Math.Min(8, w / 20);
            int x1 = w - x0;

            BitmapData dPrev = prev.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            BitmapData dNext = next.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] a = new byte[dPrev.Stride * h];
                byte[] b = new byte[dNext.Stride * h];
                Marshal.Copy(dPrev.Scan0, a, 0, a.Length);
                Marshal.Copy(dNext.Scan0, b, 0, b.Length);
                long changed = 0, total = 0;
                for (int y = y0; y < y1; y++)
                {
                    int oa = y * dPrev.Stride;
                    int ob = y * dNext.Stride;
                    for (int x = x0; x < x1; x++)
                    {
                        int ia = oa + x * 4;
                        int ib = ob + x * 4;
                        if (Math.Abs(a[ia] - b[ib]) > 12 || Math.Abs(a[ia + 1] - b[ib + 1]) > 12 || Math.Abs(a[ia + 2] - b[ib + 2]) > 12)
                            changed++;
                        total++;
                    }
                }
                return total == 0 ? 1.0 : (double)changed / total;
            }
            finally
            {
                prev.UnlockBits(dPrev);
                next.UnlockBits(dNext);
            }
        }
    }

    // Static root keeps the running session alive (no local reference is held by the caller).
    public static class LongScrollKeeper
    {
        public static LongScrollSession Current;
    }

    public class LongScrollSession : IDisposable
    {
        private readonly Rectangle _screenRegion;
        private readonly Form _frameForm;
        private readonly Form _controlForm;
        private readonly Label _statusLabel;
        private readonly Timer _timer;
        private Bitmap _stitched;
        private Bitmap _lastFrame;
        private int _bandTop = 0;
        private int _bandBottom = 0;
        private int _stitchedBottom = 0;
        private bool _bandStarted = false;
        private int _bottomCount = 0;
        private int _ticks = 0;
        private int _noMoveScrolls = 0;
        private bool _wheelSentSinceCheck = false;
        private bool _manualMode = false;
        private bool _finished = false;
        private Point _anchor;
        private IntPtr _targetWnd = IntPtr.Zero;
        private const int MaxHeight = 20000;
        private const int MaxTicks = 80;

        private Native.LowLevelProc _hookProc;
        private IntPtr _hook = IntPtr.Zero;

        public LongScrollSession(Rectangle screenRegion)
        {
            _screenRegion = screenRegion;

            _frameForm = new Form();
            _frameForm.FormBorderStyle = FormBorderStyle.None;
            _frameForm.ShowInTaskbar = false;
            _frameForm.TopMost = true;
            _frameForm.StartPosition = FormStartPosition.Manual;
            _frameForm.BackColor = Color.Magenta;
            _frameForm.TransparencyKey = Color.Magenta;
            _frameForm.Bounds = new Rectangle(screenRegion.X - 3, screenRegion.Y - 3, screenRegion.Width + 6, screenRegion.Height + 6);
            _frameForm.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(PixelPalette.SakuraDeep, 3))
                {
                    p.DashStyle = DashStyle.Dash;
                    e.Graphics.DrawRectangle(p, 1, 1, _frameForm.Width - 3, _frameForm.Height - 3);
                }
            };

            _controlForm = new Form();
            _controlForm.FormBorderStyle = FormBorderStyle.None;
            _controlForm.ShowInTaskbar = false;
            _controlForm.TopMost = true;
            _controlForm.StartPosition = FormStartPosition.Manual;
            _controlForm.Size = new Size(300, 46);
            _controlForm.BackColor = PixelPalette.Cream;

            // Place the control bar where it never covers the capture region:
            // below if it fits in the working area, otherwise above, otherwise to a side.
            Size cs = _controlForm.Size;
            Rectangle wa = Screen.FromRectangle(screenRegion).WorkingArea;
            int ctrlX = screenRegion.Left + (screenRegion.Width - cs.Width) / 2;
            int ctrlY;
            if (screenRegion.Bottom + 8 + cs.Height <= wa.Bottom)
                ctrlY = screenRegion.Bottom + 8;
            else if (screenRegion.Top - 8 - cs.Height >= wa.Top)
                ctrlY = screenRegion.Top - 8 - cs.Height;
            else if (screenRegion.Right + 8 + cs.Width <= wa.Right)
            {
                ctrlX = screenRegion.Right + 8;
                ctrlY = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - cs.Height - 4, screenRegion.Bottom - cs.Height));
            }
            else if (screenRegion.Left - 8 - cs.Width >= wa.Left)
            {
                ctrlX = screenRegion.Left - 8 - cs.Width;
                ctrlY = Math.Max(wa.Top + 4, Math.Min(wa.Bottom - cs.Height - 4, screenRegion.Bottom - cs.Height));
            }
            else
                ctrlY = Math.Max(wa.Top + 4, wa.Bottom - cs.Height - 4);
            ctrlX = Math.Max(wa.Left + 4, Math.Min(wa.Right - cs.Width - 4, ctrlX));
            _controlForm.Location = new Point(ctrlX, ctrlY);

            _controlForm.Paint += delegate(object s, PaintEventArgs e)
            {
                PixelArt.DrawPixelPanel(e.Graphics, new Rectangle(0, 0, _controlForm.Width - 3, _controlForm.Height - 3), PixelPalette.Cream);
                PixelArt.DrawPixelBitmap(e.Graphics, PixelArt.GetMascot16(), new Rectangle(9, 11, 20, 20));
            };

            _statusLabel = new Label();
            _statusLabel.AutoSize = false;
            _statusLabel.Bounds = new Rectangle(34, 12, 140, 22);
            _statusLabel.BackColor = Color.Transparent;
            _statusLabel.ForeColor = PixelPalette.Cocoa;
            _statusLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _statusLabel.Text = "截长图 · " + screenRegion.Height + " px";
            _controlForm.Controls.Add(_statusLabel);

            Button btnDone = MakePixelBtn("完成", new Rectangle(178, 9, 56, 26), PixelPalette.Mint, PixelPalette.Cocoa);
            btnDone.Click += delegate { FinishAndPreview(); };
            _controlForm.Controls.Add(btnDone);

            Button btnCancel = MakePixelBtn("取消", new Rectangle(238, 9, 52, 26), PixelPalette.SakuraLight, PixelPalette.Cocoa);
            btnCancel.Click += delegate { Cancel(); };
            _controlForm.Controls.Add(btnCancel);

            ToolTip tip = new ToolTip();
            tip.SetToolTip(btnDone, "完成 (Enter)");
            tip.SetToolTip(btnCancel, "取消 (Esc)");

            _controlForm.KeyPreview = true;
            _controlForm.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Cancel();
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) FinishAndPreview();
            };

            _timer = new Timer();
            _timer.Interval = 450;
            int sp0 = SettingsStore.Current.ScrollSpeed;
            _timer.Interval = sp0 == 0 ? 650 : (sp0 == 2 ? 320 : 450);
            _timer.Tick += OnTick;
        }

        private static Button MakePixelBtn(string text, Rectangle bounds, Color bg, Color fg)
        {
            Button b = new Button();
            b.Text = text;
            b.Bounds = bounds;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = bg;
            b.ForeColor = fg;
            b.FlatAppearance.BorderColor = PixelPalette.Cocoa;
            b.FlatAppearance.BorderSize = 1;
            b.Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        // Enter / Space = finish, Esc = cancel, regardless of which window has focus.
        // Keys are passed through (not swallowed) so nothing else changes.
        private IntPtr KeyboardHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_finished)
            {
                int msg = wParam.ToInt32();
                if (msg == 0x0100 || msg == 0x0104)
                {
                    int vk = Marshal.ReadInt32(lParam);
                    if (vk == 0x0D || vk == 0x20)
                    {
                        try { _controlForm.BeginInvoke((MethodInvoker)delegate { FinishAndPreview(); }); } catch { }
                        return new IntPtr(1);
                    }
                    else if (vk == 0x1B)
                    {
                        try { _controlForm.BeginInvoke((MethodInvoker)delegate { Cancel(); }); } catch { }
                        return new IntPtr(1);
                    }
                }
            }
            return Native.CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        public void Start()
        {
            LongScrollKeeper.Current = this;
            _frameForm.Show();
            int ex = Native.GetWindowLong(_frameForm.Handle, Native.GWL_EXSTYLE);
            Native.SetWindowLong(_frameForm.Handle, Native.GWL_EXSTYLE, ex | Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW);

            _controlForm.Show();

            _lastFrame = Native.CaptureScreenRegion(_screenRegion);
            _stitched = new Bitmap(_lastFrame);
            _statusLabel.Text = "截长图 · " + _stitched.Height + " px";

            // Never move the user's cursor. Scroll by posting WM_MOUSEWHEEL to the
            // window under the region centre; fall back to SendInput only while the
            // cursor is inside the region by itself.
            _anchor = Cursor.Position;
            Point center = new Point(_screenRegion.Left + _screenRegion.Width / 2, _screenRegion.Top + _screenRegion.Height / 2);
            _targetWnd = Native.WindowFromPoint(new Native.POINT(center.X, center.Y));

            try
            {
                _hookProc = KeyboardHook;
                _hook = Native.SetWindowsHookEx(13, _hookProc, Native.GetModuleHandle(null), 0);
            }
            catch { _hook = IntPtr.Zero; }

            AppLogger.Log("LongScroll start region=" + _screenRegion + " target=0x" + _targetWnd.ToInt64().ToString("X") + " hook=" + (_hook != IntPtr.Zero));
            SendScroll();
            _timer.Start();
        }

        private bool CursorNearControlBar()
        {
            Rectangle r = _controlForm.Bounds;
            r.Inflate(14, 14);
            return r.Contains(Cursor.Position);
        }

        private bool CursorMovedAway()
        {
            Point c = Cursor.Position;
            int dx = c.X - _anchor.X;
            int dy = c.Y - _anchor.Y;
            return dx * dx + dy * dy > 40 * 40;
        }

        private bool _usedPost = false;
        private bool _sawMotion = false;
        private int _postedNoMotion = 0;

        private int WheelDelta()
        {
            int sp = SettingsStore.Current.ScrollSpeed;
            return sp == 0 ? -120 : (sp == 2 ? -480 : -240);
        }

        // Returns true if a scroll was actually sent. Never moves the cursor.
        private bool SendScroll()
        {
            if (_manualMode) return false;
            if (CursorNearControlBar() || CursorMovedAway())
            {
                _manualMode = true;
                _statusLabel.Text = "手动 · " + _stitched.Height + " px";
                AppLogger.Log("LongScroll paused for user (manual mode) height=" + _stitched.Height);
                return false;
            }

            int delta = WheelDelta();
            Point cur = Cursor.Position;
            if (_screenRegion.Contains(cur) && !_controlForm.Bounds.Contains(cur))
            {
                Native.SendMouseWheel(delta);
                _usedPost = false;
                _wheelSentSinceCheck = true;
                return true;
            }

            if (_targetWnd != IntPtr.Zero)
            {
                Point center = new Point(_screenRegion.Left + _screenRegion.Width / 2, _screenRegion.Top + _screenRegion.Height / 2);
                if (Native.PostMouseWheel(_targetWnd, center, delta))
                {
                    _usedPost = true;
                    _wheelSentSinceCheck = true;
                    return true;
                }
            }
            return false;
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_finished) return;
            _ticks++;

            Bitmap frame = Native.CaptureScreenRegion(_screenRegion);
            double changed = ImageStitcher.MiddleBandChangedFraction(_lastFrame, frame);
            bool identical;
            int shift = -1;
            int pairTop = 0, pairBottom = 0;
            bool sameSize = frame.Width == _lastFrame.Width && frame.Height == _lastFrame.Height;
            if (sameSize)
            {
                ImageStitcher.DetectStaticBands(_lastFrame, frame, out pairTop, out pairBottom);
                // Bands only grow during a session so a band missed on one pair stays excluded.
                int useTop = Math.Max(_bandTop, pairTop);
                int useBottom = Math.Max(_bandBottom, pairBottom);
                shift = ImageStitcher.FindScrollShift(_lastFrame, frame, useTop, useBottom, out identical);
            }
            else identical = false;

            bool moved = changed >= 0.005 && !identical;
            bool bottomCandidate = !moved || (shift == 0);

            if (_wheelSentSinceCheck)
            {
                if (bottomCandidate) _bottomCount++;
                else _bottomCount = 0;
            }
            _wheelSentSinceCheck = false;

            if (moved)
            {
                _sawMotion = true;
                _postedNoMotion = 0;
                _noMoveScrolls = 0;
                bool accepted = false;
                if (sameSize && shift > 0)
                {
                    _bandTop = Math.Max(_bandTop, pairTop);
                    _bandBottom = Math.Max(_bandBottom, pairBottom);
                    int h = frame.Height;
                    int bandEnd = h - _bandBottom; // exclusive end of the scrolling band
                    if (!_bandStarted)
                    {
                        // First accepted scroll: keep the first frame only down to the bottom of
                        // the scrolling band (fixed bottom bar / floating button come back at the end).
                        Bitmap head = ImageStitcher.CopyRows(_stitched, 0, bandEnd);
                        _stitched.Dispose();
                        _stitched = head;
                        _bandStarted = true;
                        _stitchedBottom = _bandBottom;
                    }
                    else if (_bandBottom > _stitchedBottom)
                    {
                        // Bottom band grew (e.g. floating button detected): drop rows that now belong to it.
                        _stitched = ImageStitcher.TrimBottom(_stitched, _bandBottom - _stitchedBottom);
                        _stitchedBottom = _bandBottom;
                    }
                    if (shift > 2 && bandEnd - shift >= 0 && _stitched.Height + shift <= MaxHeight)
                    {
                        // Append only newly revealed rows inside the scrolling band.
                        _stitched = ImageStitcher.AppendRows(_stitched, frame, bandEnd - shift, bandEnd);
                    }
                    accepted = true;
                }
                if (accepted)
                {
                    _lastFrame.Dispose();
                    _lastFrame = frame;
                }
                else
                {
                    frame.Dispose();
                }
                if (!_manualMode) _statusLabel.Text = "截长图 · " + _stitched.Height + " px";
                else _statusLabel.Text = "手动 · " + _stitched.Height + " px";
            }
            else
            {
                frame.Dispose();
            }

            if (_bottomCount >= 2)
            {
                if (!_sawMotion)
                {
                    // Nothing ever moved: either the page cannot scroll, or posted wheel was ignored.
                    _bottomCount = 0;
                    if (!_manualMode)
                    {
                        _manualMode = true;
                        _statusLabel.Text = "手动 · " + _stitched.Height + " px";
                        AppLogger.Log("LongScroll no motion; switched to manual. ticks=" + _ticks);
                    }
                }
                else
                {
                    AppLogger.Log("LongScroll bottom detected height=" + _stitched.Height + " ticks=" + _ticks);
                    FinishAndPreview();
                    return;
                }
            }
            if (_ticks >= MaxTicks || _stitched.Height >= MaxHeight)
            {
                AppLogger.Log("LongScroll cap reached height=" + _stitched.Height + " ticks=" + _ticks);
                FinishAndPreview();
                return;
            }

            if (!_manualMode)
            {
                bool sent = SendScroll();
                if (!sent && !_manualMode)
                {
                    _noMoveScrolls++;
                    if (_noMoveScrolls >= 3)
                    {
                        // Cannot scroll this window automatically; let the user scroll manually and press 完成.
                        _manualMode = true;
                        _statusLabel.Text = "手动 · " + _stitched.Height + " px";
                    }
                }
            }
        }

        private void FinishAndPreview()
        {
            if (_finished) return;
            _finished = true;
            _timer.Stop();
            if (_bandStarted && _bandBottom > 0 && _stitched != null && _lastFrame != null
                && _lastFrame.Width == _stitched.Width && _bandBottom < _lastFrame.Height)
            {
                // Fixed bottom bar (and floating button above it) from the final frame, exactly once.
                _stitched = ImageStitcher.AppendRows(_stitched, _lastFrame, _lastFrame.Height - _bandBottom, _lastFrame.Height);
            }
            AppLogger.Log("LongScroll bands top=" + _bandTop + " bottom=" + _bandBottom);
            Bitmap result = _stitched != null ? new Bitmap(_stitched) : null;
            AppLogger.Log("LongScroll finished height=" + (result != null ? result.Height : 0));
            Dispose();
            if (result != null)
            {
                LongPreviewForm preview = new LongPreviewForm(result);
                preview.Show();
            }
        }

        private void Cancel()
        {
            if (_finished) return;
            _finished = true;
            _timer.Stop();
            AppLogger.Log("LongScroll cancelled");
            Dispose();
        }

        public void Dispose()
        {
            _finished = true;
            try { _timer.Stop(); } catch { }
            if (_hook != IntPtr.Zero)
            {
                try { Native.UnhookWindowsHookEx(_hook); } catch { }
                _hook = IntPtr.Zero;
            }
            try { _timer.Dispose(); } catch { }
            try { _frameForm.Close(); _frameForm.Dispose(); } catch { }
            try { _controlForm.Close(); _controlForm.Dispose(); } catch { }
            try { if (_lastFrame != null) _lastFrame.Dispose(); } catch { }
            try { if (_stitched != null) _stitched.Dispose(); } catch { }
            if (LongScrollKeeper.Current == this) LongScrollKeeper.Current = null;
        }
    }

    public class LongPreviewForm : Form
    {
        private readonly Bitmap _image;

        public LongPreviewForm(Bitmap stitched)
        {
            _image = stitched;
            Text = "咔嚓拍立得 · 长图预览 (" + _image.Width + " × " + _image.Height + ")";
            Icon = PixelArt.CreateTrayIcon();
            BackColor = PixelPalette.Cream;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(Math.Min(1000, Math.Max(460, _image.Width + 64)),
                            Math.Min(820, Math.Max(420, _image.Height + 110)));

            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 48;
            topBar.BackColor = PixelPalette.SakuraLight;
            topBar.Padding = new Padding(10, 8, 10, 8);

            Label info = new Label();
            info.AutoSize = true;
            info.Location = new Point(14, 14);
            info.ForeColor = PixelPalette.Cocoa;
            info.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            info.Text = "长图 " + _image.Width + " × " + _image.Height + " px";
            topBar.Controls.Add(info);

            Button btnCopy = MakeBarBtn("复制剪贴板", PixelPalette.Mint, 110);
            btnCopy.Dock = DockStyle.Right;
            btnCopy.Click += delegate { ClipboardHelper.SetImageSafe(_image); Close(); };

            Button btnSave = MakeBarBtn("保存 PNG", PixelPalette.Sky, 96);
            btnSave.Dock = DockStyle.Right;
            btnSave.Click += delegate { ClipboardHelper.SavePngWithDialog(_image, this); };

            Button btnPin = MakeBarBtn("钉在屏幕", PixelPalette.Lemon, 92);
            btnPin.Dock = DockStyle.Right;
            btnPin.Click += delegate
            {
                PinForm pf = new PinForm(_image, new Point(Left + 40, Top + 40));
                pf.Show();
                Close();
            };

            topBar.Controls.Add(btnPin);
            topBar.Controls.Add(btnSave);
            topBar.Controls.Add(btnCopy);

            Panel scrollHost = new Panel();
            scrollHost.Dock = DockStyle.Fill;
            scrollHost.AutoScroll = true;
            scrollHost.BackColor = Color.FromArgb(245, 236, 232);

            PictureBox pb = new PictureBox();
            pb.Image = _image;
            pb.SizeMode = PictureBoxSizeMode.AutoSize;
            pb.Location = new Point(16, 16);
            scrollHost.Controls.Add(pb);

            Controls.Add(scrollHost);
            Controls.Add(topBar);

            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Close();
                else if (e.Control && e.KeyCode == Keys.C) { ClipboardHelper.SetImageSafe(_image); Close(); }
                else if (e.Control && e.KeyCode == Keys.S) ClipboardHelper.SavePngWithDialog(_image, this);
            };
        }

        private static Button MakeBarBtn(string text, Color bg, int w)
        {
            Button b = new Button();
            b.Text = text;
            b.Width = w;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = bg;
            b.ForeColor = PixelPalette.Cocoa;
            b.FlatAppearance.BorderColor = PixelPalette.Cocoa;
            b.FlatAppearance.BorderSize = 1;
            b.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            b.Cursor = Cursors.Hand;
            return b;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _image != null) _image.Dispose();
            base.Dispose(disposing);
        }
    }
}

