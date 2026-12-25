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
                if (d > 18) outliers++;
            }
            return outliers < Math.Max(3, (int)(w * 0.008));
        }

        /// <summary>
        /// Finds the fixed top band and fixed bottom band (including floating overlays just
        /// above a fixed bottom bar) between two consecutive frames.
        /// Trims trailing/leading uniform background rows so sparse chat windows never absorb
        /// blank padding or short chat bubbles into the static bands.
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

            // Estimate dominant background colour from the middle scrolling region (20%..80%)
            // so we only trim blank scrollable padding matching the page background, never
            // solid-coloured header/footer bars or horizontal border lines.
            int bg0, bg1, bg2;
            EstimateBackground(a, h / 5, Math.Max(h / 5 + 1, h * 4 / 5), cw, out bg0, out bg1, out bg2);

            bool[] same = new bool[h];
            bool[] uniform = new bool[h];
            bool[] blankBg = new bool[h];
            int[] changedCount = new int[h];
            for (int y = 0; y < h; y++)
            {
                int oa = y * a.Stride, ob = y * b.Stride;
                long sum = 0; int unchanged = 0, changed = 0, nonBg = 0;
                for (int x = 0; x < cw; x++)
                {
                    int ia = oa + x * 4, ib = ob + x * 4;
                    int d = PixDiff(a.B, ia, b.B, ib);
                    sum += d;
                    if (d <= PixTol) unchanged++; else changed++;
                    if (Math.Abs(a.B[ia] - bg0) > 10 || Math.Abs(a.B[ia + 1] - bg1) > 10 || Math.Abs(a.B[ia + 2] - bg2) > 10)
                        nonBg++;
                }
                double mean = (double)sum / cw;
                double sameFrac = (double)unchanged / cw;
                // Strict equality: allows a blinking text cursor (~0.5%) while never
                // treating a scrolled short chat bubble (5-15% width) as static.
                same[y] = sameFrac >= 0.97 && mean <= 2.5;
                changedCount[y] = changed;
                uniform[y] = RowUniform(a, y, cw) && RowUniform(b, y, cw);
                blankBg[y] = uniform[y] && nonBg < Math.Max(3, (int)(cw * 0.008));
            }

            int yTop = 0;
            while (yTop < h && same[yTop]) yTop++;
            int top = yTop;
            // Trim blank scrollable padding below the actual header (never border lines or coloured bars).
            while (top > 0 && blankBg[top - 1]) top--;

            int yBot = h - 1;
            while (yBot >= 0 && same[yBot]) yBot--;
            int bot = h - 1 - yBot;
            // Trim blank scrollable padding above the actual bottom bar (never border lines or coloured bars).
            while (bot > 0 && blankBg[h - bot]) bot--;

            // Floating overlays (e.g. a scroll-to-bottom button) sitting just above the fixed bottom bar:
            // require a contiguous vertical block (>= 8 rows, allowing at most 1 gap row) where a
            // narrow high-contrast run stayed identical while the rest of the row scrolled.
            if (bot > 0)
            {
                int zone = Math.Min(90, Math.Max(48, h / 7));
                int y0 = Math.Max(top, h - bot - zone);
                int y1 = h - bot;
                bool[] hasRun = new bool[h];
                int minChanged = Math.Max(8, cw / 50);
                for (int y = y1 - 1; y >= y0; y--)
                {
                    if (uniform[y]) continue;
                    if (changedCount[y] < minChanged) continue;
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
                            if (len >= 12 && len <= (int)(cw * 0.25))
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
                    hasRun[y] = found;
                }

                // Scan upward from y1 - 1 for a vertical block of >= 8 overlay rows.
                int minOverlay = h;
                int runStart = -1;
                int runHits = 0;
                int gap = 0;
                for (int y = y1 - 1; y >= y0; y--)
                {
                    if (hasRun[y])
                    {
                        if (runStart < 0) runStart = y;
                        runHits++;
                        gap = 0;
                        if (runHits >= 8) minOverlay = y;
                    }
                    else
                    {
                        gap++;
                        if (gap > 1)
                        {
                            runStart = -1;
                            runHits = 0;
                            gap = 0;
                        }
                    }
                }
                if (minOverlay < h) bot = h - minOverlay;
            }

            // Hard safety caps: always preserve at least 45% of the viewport for scrolling.
            int maxTop = (int)(h * 0.30);
            int maxBot = (int)(h * 0.35);
            if (top > maxTop) top = maxTop;
            if (bot > maxBot) bot = maxBot;

            int minMid = Math.Max(100, (int)(h * 0.45));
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

        private static void EstimateBackground(Pixels a, int b0, int b1, int cw, out int bg0, out int bg1, out int bg2)
        {
            int bh = b1 - b0;
            int ny = Math.Min(16, Math.Max(1, bh));
            int nx = Math.Min(16, Math.Max(1, cw));
            int[] h0 = new int[256];
            int[] h1 = new int[256];
            int[] h2 = new int[256];
            int n = 0;
            for (int iy = 0; iy < ny; iy++)
            {
                int y = b0 + (iy * bh) / ny;
                int off = y * a.Stride;
                for (int ix = 0; ix < nx; ix++)
                {
                    int x = (ix * cw) / nx;
                    int i = off + x * 4;
                    h0[a.B[i]]++;
                    h1[a.B[i + 1]]++;
                    h2[a.B[i + 2]]++;
                    n++;
                }
            }
            bg0 = MedianHist(h0, n);
            bg1 = MedianHist(h1, n);
            bg2 = MedianHist(h2, n);
        }

        private static int MedianHist(int[] hist, int total)
        {
            int acc = 0;
            for (int v = 0; v < 256; v++)
            {
                acc += hist[v];
                if (acc * 2 >= total) return v;
            }
            return 0;
        }

        private static void EvalOverlapFull(
            Pixels a, Pixels b, int b0, int bh, int cw, int s,
            int bg0, int bg1, int bg2, int colStep, int marginTop, int marginBot,
            out double fullMae, out double activeMae, out int activeCount)
        {
            int ov = bh - s;
            int dyStart = (ov > 120) ? marginTop : 0;
            int dyEnd = (ov > 120) ? (ov - marginBot) : ov;
            long fullSum = 0;
            long fullPixels = 0;
            long actSum = 0;
            int actPixels = 0;
            const int bgTol = 18;

            for (int dy = dyStart; dy < dyEnd; dy++)
            {
                int oa = (b0 + s + dy) * a.Stride;
                int ob = (b0 + dy) * b.Stride;
                for (int x = 0; x < cw; x += colStep)
                {
                    int ia = oa + x * 4;
                    int ib = ob + x * 4;
                    int a0 = a.B[ia], a1 = a.B[ia + 1], a2 = a.B[ia + 2];
                    int b_0 = b.B[ib], b_1 = b.B[ib + 1], b_2 = b.B[ib + 2];
                    int d = Math.Abs(a0 - b_0) + Math.Abs(a1 - b_1) + Math.Abs(a2 - b_2);
                    fullSum += d;
                    fullPixels++;

                    bool aAct = Math.Abs(a0 - bg0) > bgTol || Math.Abs(a1 - bg1) > bgTol || Math.Abs(a2 - bg2) > bgTol;
                    bool bAct = Math.Abs(b_0 - bg0) > bgTol || Math.Abs(b_1 - bg1) > bgTol || Math.Abs(b_2 - bg2) > bgTol;
                    if (aAct || bAct)
                    {
                        actSum += d;
                        actPixels++;
                    }
                }
            }
            fullMae = fullPixels > 0 ? (double)fullSum / (fullPixels * 3.0) : 999.0;
            activeMae = actPixels > 0 ? (double)actSum / (actPixels * 3.0) : 999.0;
            activeCount = actPixels;
        }

        /// <summary>
        /// Rows the content scrolled down between prev and curr, matched across the FULL
        /// overlapping region inside [topStatic, H - bottomStatic) while ignoring the right scrollbar.
        /// Uses both full-overlap MAE and non-background (active) pixel MAE so sparse white chat
        /// windows never falsely match blank white space or small bubbles against blank rows.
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
            int cw = ContentWidth(w);

            int b0 = Math.Max(0, Math.Min(topStatic, h - 1));
            int b1 = h - Math.Max(0, bottomStatic);
            int bh = b1 - b0;
            if (bh < 24) return -1;

            // Check identical inside the scrolling band using both MAE and changed-pixel fraction
            // so a tiny movement on a sparse white chat isn't misclassified as identical.
            long diffSum = 0;
            long diffPix = 0;
            long totalPix = (long)bh * cw;
            for (int y = b0; y < b1; y++)
            {
                int oa = y * a.Stride, ob = y * b.Stride;
                for (int x = 0; x < cw; x++)
                {
                    int ia = oa + x * 4, ib = ob + x * 4;
                    int d0 = Math.Abs(a.B[ia] - b.B[ib]);
                    int d1 = Math.Abs(a.B[ia + 1] - b.B[ib + 1]);
                    int d2 = Math.Abs(a.B[ia + 2] - b.B[ib + 2]);
                    diffSum += d0 + d1 + d2;
                    if (d0 > PixTol || d1 > PixTol || d2 > PixTol) diffPix++;
                }
            }
            double sameMae = totalPix > 0 ? (double)diffSum / (totalPix * 3.0) : 0.0;
            double sameChanged = totalPix > 0 ? (double)diffPix / totalPix : 0.0;
            if (sameMae < 0.8 && sameChanged < 0.002)
            {
                identical = true;
                return -1;
            }

            int minOverlap = Math.Max(24, Math.Min(48, bh / 5));
            int maxShift = bh - minOverlap;
            if (maxShift < 1) return -1;

            int bg0, bg1, bg2;
            EstimateBackground(a, b0, b1, cw, out bg0, out bg1, out bg2);

            // Build 64-bin horizontal row signatures for fast coarse full-overlap search.
            const int Bins = 64;
            byte[] sigA = new byte[bh * Bins * 3];
            byte[] sigB = new byte[bh * Bins * 3];
            bool[] rowActA = new bool[bh];
            bool[] rowActB = new bool[bh];
            const int bgTol = 18;

            for (int dy = 0; dy < bh; dy++)
            {
                int oa = (b0 + dy) * a.Stride;
                int ob = (b0 + dy) * b.Stride;
                int sOff = dy * Bins * 3;
                int actA = 0, actB = 0;
                for (int bin = 0; bin < Bins; bin++)
                {
                    int x0 = (bin * cw) / Bins;
                    int x1 = ((bin + 1) * cw) / Bins;
                    if (x1 <= x0) x1 = x0 + 1;
                    int cnt = x1 - x0;
                    int sa0 = 0, sa1 = 0, sa2 = 0;
                    int sb0 = 0, sb1 = 0, sb2 = 0;
                    for (int x = x0; x < x1; x++)
                    {
                        int ia = oa + x * 4, ib = ob + x * 4;
                        int va0 = a.B[ia], va1 = a.B[ia + 1], va2 = a.B[ia + 2];
                        int vb0 = b.B[ib], vb1 = b.B[ib + 1], vb2 = b.B[ib + 2];
                        sa0 += va0; sa1 += va1; sa2 += va2;
                        sb0 += vb0; sb1 += vb1; sb2 += vb2;
                        if (Math.Abs(va0 - bg0) > bgTol || Math.Abs(va1 - bg1) > bgTol || Math.Abs(va2 - bg2) > bgTol) actA++;
                        if (Math.Abs(vb0 - bg0) > bgTol || Math.Abs(vb1 - bg1) > bgTol || Math.Abs(vb2 - bg2) > bgTol) actB++;
                    }
                    int bi = sOff + bin * 3;
                    sigA[bi] = (byte)(sa0 / cnt);
                    sigA[bi + 1] = (byte)(sa1 / cnt);
                    sigA[bi + 2] = (byte)(sa2 / cnt);
                    sigB[bi] = (byte)(sb0 / cnt);
                    sigB[bi + 1] = (byte)(sb1 / cnt);
                    sigB[bi + 2] = (byte)(sb2 / cnt);
                }
                rowActA[dy] = actA >= 3;
                rowActB[dy] = actB >= 3;
            }

            // Coarse pass: evaluate shifts s = 1..maxShift (step 2) over full overlap.
            int numCoarse = (maxShift + 1) / 2 + 1;
            int[] coarseS = new int[numCoarse];
            double[] coarseScore = new double[numCoarse];
            int cLen = 0;
            for (int s = 1; s <= maxShift; s += 2)
            {
                int ov = bh - s;
                long sumAll = 0, cntAll = 0;
                long sumAct = 0, cntAct = 0;
                int rowStep = ov > 120 ? 2 : 1;
                for (int dy = 0; dy < ov; dy += rowStep)
                {
                    int rA = s + dy;
                    int rB = dy;
                    bool isAct = rowActA[rA] || rowActB[rB];
                    int offA = rA * Bins * 3;
                    int offB = rB * Bins * 3;
                    int rowDiff = 0;
                    for (int k = 0; k < Bins * 3; k++)
                        rowDiff += Math.Abs(sigA[offA + k] - sigB[offB + k]);
                    sumAll += rowDiff;
                    cntAll += Bins * 3;
                    if (isAct)
                    {
                        sumAct += rowDiff;
                        cntAct += Bins * 3;
                    }
                }
                double mAll = cntAll > 0 ? (double)sumAll / cntAll : 999.0;
                double sc;
                if (cntAct > 0)
                {
                    double mAct = (double)sumAct / cntAct;
                    sc = 0.35 * mAll + 0.65 * mAct;
                }
                else
                {
                    // Pure blank overlap: penalize so it never beats real content.
                    sc = 50.0 + mAll;
                }
                coarseS[cLen] = s;
                coarseScore[cLen] = sc;
                cLen++;
            }

            // Pick top K coarse candidates (prioritizing local minima + overall best).
            const int TopK = 14;
            int[] candIdx = new int[TopK];
            double[] candVal = new double[TopK];
            int candCount = 0;
            for (int i = 0; i < cLen; i++)
            {
                bool isLocalMin = (i == 0 || coarseScore[i] <= coarseScore[i - 1])
                               && (i == cLen - 1 || coarseScore[i] <= coarseScore[i + 1]);
                double v = coarseScore[i];
                if (!isLocalMin && candCount == TopK && v >= candVal[TopK - 1]) continue;
                // Insert into sorted top-K list
                int pos = candCount;
                for (int j = 0; j < candCount; j++)
                {
                    if (v < candVal[j]) { pos = j; break; }
                }
                if (pos < TopK)
                {
                    int end = Math.Min(candCount, TopK - 1);
                    for (int j = end; j > pos; j--)
                    {
                        candIdx[j] = candIdx[j - 1];
                        candVal[j] = candVal[j - 1];
                    }
                    candIdx[pos] = coarseS[i];
                    candVal[pos] = v;
                    if (candCount < TopK) candCount++;
                }
            }

            // Fine full-resolution pass around each coarse candidate (plus small shifts 1..12).
            bool[] visited = new bool[maxShift + 1];
            double[] fineScore = new double[maxShift + 1];
            bool[] fineValid = new bool[maxShift + 1];
            for (int i = 0; i <= maxShift; i++) fineScore[i] = double.MaxValue;

            // Evaluate shift 0 baseline to guard against stationary jitter.
            double zFull, zAct; int zCnt;
            int mTop = topStatic > 0 ? 6 : 0;
            int mBot = bottomStatic > 0 ? 14 : 0;
            EvalOverlapFull(a, b, b0, bh, cw, 0, bg0, bg1, bg2, 2, mTop, mBot, out zFull, out zAct, out zCnt);
            double zeroScore = zCnt > 0 ? (0.35 * zFull + 0.65 * zAct) : zFull;

            double minValidScore = double.MaxValue;
            int minShiftLimit = Math.Min(12, maxShift);
            for (int s = 1; s <= minShiftLimit; s++)
            {
                if (visited[s]) continue;
                visited[s] = true;
                EvaluateCandidate(a, b, b0, bh, cw, s, bg0, bg1, bg2, mTop, mBot, fineScore, fineValid, ref minValidScore);
            }
            for (int c = 0; c < candCount; c++)
            {
                int center = candIdx[c];
                int s0 = Math.Max(1, center - 2);
                int s1 = Math.Min(maxShift, center + 2);
                for (int s = s0; s <= s1; s++)
                {
                    if (visited[s]) continue;
                    visited[s] = true;
                    EvaluateCandidate(a, b, b0, bh, cw, s, bg0, bg1, bg2, mTop, mBot, fineScore, fineValid, ref minValidScore);
                }
            }

            if (minValidScore == double.MaxValue) return -1;
            // If stationary (s=0) is strictly better than the best scroll match, content didn't scroll.
            if (zeroScore + 0.5 < minValidScore) return 0;

            // Among near-best valid candidates, prefer the smallest shift s so repeated
            // identical paragraphs are never skipped or duplicated.
            int bestS = -1;
            for (int s = 1; s <= maxShift; s++)
            {
                if (fineValid[s] && fineScore[s] <= minValidScore + 1.5)
                {
                    bestS = s;
                    break;
                }
            }
            if (bestS < 0) return -1;

            // Final exact colStep=1 verification on bestS to be 100% sure.
            double fFull, fAct; int fCnt;
            EvalOverlapFull(a, b, b0, bh, cw, bestS, bg0, bg1, bg2, 1, mTop, mBot, out fFull, out fAct, out fCnt);
            int ovBest = bh - bestS;
            int minAct = Math.Max(30, ovBest / 4);
            if (fFull > 5.5 || fAct > 13.0 || fCnt < minAct) return -1;
            return bestS;
        }

        private static void EvaluateCandidate(
            Pixels a, Pixels b, int b0, int bh, int cw, int s,
            int bg0, int bg1, int bg2, int mTop, int mBot,
            double[] fineScore, bool[] fineValid, ref double minValidScore)
        {
            double fullMae, activeMae;
            int activeCount;
            EvalOverlapFull(a, b, b0, bh, cw, s, bg0, bg1, bg2, 2, mTop, mBot, out fullMae, out activeMae, out activeCount);
            int ov = bh - s;
            // Because colStep=2 samples half the columns, halve the active-pixel threshold.
            int minAct = Math.Max(15, ov / 8);
            if (activeCount >= minAct && fullMae <= 5.0 && activeMae <= 12.0)
            {
                double sc = 0.35 * fullMae + 0.65 * activeMae;
                fineScore[s] = sc;
                fineValid[s] = true;
                if (sc < minValidScore) minValidScore = sc;
            }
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
        private readonly Button _btnMode;
        private readonly Timer _timer;
        private Bitmap _stitched;
        private Bitmap _lastFrame;
        private Bitmap _pendingFrame;
        private int _unmatchedStable = 0;
        private int _bandTop = 0;
        private int _bandBottom = 0;
        private int _stitchedBottom = 0;
        private bool _bandStarted = false;
        private int _bottomCount = 0;
        private int _autoTicks = 0;
        private int _noMoveScrolls = 0;
        private bool _wheelSentSinceCheck = false;
        private bool _manualMode = false;
        private bool _ignoreControlBarUntilLeave = false;
        private bool _finished = false;
        private Point _anchor;
        private IntPtr _targetWnd = IntPtr.Zero;
        private const int MaxHeight = 20000;
        private const int MaxAutoTicks = 80;
        private const int ManualIntervalMs = 90;

        private Native.LowLevelProc _hookProc;
        private IntPtr _hook = IntPtr.Zero;
        private Native.LowLevelProc _mouseHookProc;
        private IntPtr _mouseHook = IntPtr.Zero;
        private bool _autoMovedSinceStart = false;
        private bool _cursorParked = false;
        private Point _savedCursor;
        private Point _parkedCursor;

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
            _controlForm.Size = new Size(374, 46);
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
            _statusLabel.Bounds = new Rectangle(34, 12, 134, 22);
            _statusLabel.BackColor = Color.Transparent;
            _statusLabel.ForeColor = PixelPalette.Cocoa;
            _statusLabel.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            _statusLabel.Text = "截长图 · " + screenRegion.Height + " px";
            _controlForm.Controls.Add(_statusLabel);

            _btnMode = MakePixelBtn("暂停", new Rectangle(172, 9, 74, 26), PixelPalette.CreamShade, PixelPalette.Cocoa);
            _btnMode.Click += delegate
            {
                if (_manualMode) ResumeAutoMode();
                else EnterManualMode("user clicked pause");
            };
            _controlForm.Controls.Add(_btnMode);

            Button btnDone = MakePixelBtn("完成", new Rectangle(250, 9, 56, 26), PixelPalette.Mint, PixelPalette.Cocoa);
            btnDone.Click += delegate { FinishAndPreview(); };
            _controlForm.Controls.Add(btnDone);

            Button btnCancel = MakePixelBtn("取消", new Rectangle(310, 9, 54, 26), PixelPalette.SakuraLight, PixelPalette.Cocoa);
            btnCancel.Click += delegate { Cancel(); };
            _controlForm.Controls.Add(btnCancel);

            ToolTip tip = new ToolTip();
            tip.SetToolTip(_btnMode, "暂停 / 继续自动滚屏");
            tip.SetToolTip(btnDone, "完成 (Enter)");
            tip.SetToolTip(btnCancel, "取消 (Esc)");

            _controlForm.KeyPreview = true;
            _controlForm.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) Cancel();
                else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) FinishAndPreview();
            };

            _timer = new Timer();
            _timer.Interval = AutoIntervalMs();
            _timer.Tick += OnTick;
        }

        private static int AutoIntervalMs()
        {
            int sp0 = SettingsStore.Current.ScrollSpeed;
            return sp0 == 0 ? 650 : (sp0 == 2 ? 320 : 450);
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

            try
            {
                _mouseHookProc = MouseHook;
                _mouseHook = Native.SetWindowsHookEx(14, _mouseHookProc, Native.GetModuleHandle(null), 0);
            }
            catch { _mouseHook = IntPtr.Zero; }

            // Always begin in auto mode. The click that starts long-scroll leaves the
            // cursor on the capture toolbar, which sits where this control bar appears.
            _manualMode = false;
            _autoMovedSinceStart = false;
            _btnMode.Text = "暂停";
            _btnMode.BackColor = PixelPalette.CreamShade;
            _statusLabel.Text = "截长图 · " + _stitched.Height + " px";
            _savedCursor = Cursor.Position;

            AppLogger.Log("LongScroll start region=" + _screenRegion + " target=0x" + _targetWnd.ToInt64().ToString("X") + " hook=" + (_hook != IntPtr.Zero) + " mouseHook=" + (_mouseHook != IntPtr.Zero));
            SendScroll();
            _timer.Start();
        }

        private void EnterManualMode(string reason)
        {
            if (_manualMode) return;
            _manualMode = true;
            _wheelSentSinceCheck = false;
            _bottomCount = 0;
            RestoreParkedCursor();
            _timer.Interval = ManualIntervalMs;
            _btnMode.Text = "继续自动";
            _btnMode.BackColor = PixelPalette.Lemon;
            _statusLabel.Text = "手动 · " + (_stitched != null ? _stitched.Height : 0) + " px";
            AppLogger.Log("LongScroll paused for user (manual mode: " + reason + ") height=" + (_stitched != null ? _stitched.Height : 0));
        }

        private void ResumeAutoMode()
        {
            if (!_manualMode || _finished) return;
            _manualMode = false;
            _anchor = Cursor.Position;
            _ignoreControlBarUntilLeave = true;
            _bottomCount = 0;
            _noMoveScrolls = 0;
            _unmatchedStable = 0;
            _autoMovedSinceStart = false;
            _wheelSentSinceCheck = false;
            ClearPendingFrame();
            _timer.Interval = AutoIntervalMs();
            _btnMode.Text = "暂停";
            _btnMode.BackColor = PixelPalette.CreamShade;
            _statusLabel.Text = "截长图 · " + (_stitched != null ? _stitched.Height : 0) + " px";
            AppLogger.Log("LongScroll resumed auto mode height=" + (_stitched != null ? _stitched.Height : 0));
            SendScroll();
        }

        private void ClearPendingFrame()
        {
            if (_pendingFrame != null)
            {
                _pendingFrame.Dispose();
                _pendingFrame = null;
            }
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
            return dx * dx + dy * dy > 80 * 80;
        }

        private bool _usedPost = false;
        private bool _sawMotion = false;
        private int _postedNoMotion = 0;

        private int WheelDelta()
        {
            int sp = SettingsStore.Current.ScrollSpeed;
            return sp == 0 ? -120 : (sp == 2 ? -480 : -240);
        }

        private Point ScrollCenter()
        {
            return new Point(_screenRegion.Left + _screenRegion.Width / 2, _screenRegion.Top + _screenRegion.Height / 2);
        }

        private bool CursorOverScrollRegion()
        {
            Point cur = Cursor.Position;
            if (!_screenRegion.Contains(cur)) return false;
            if (_controlForm.Bounds.Contains(cur)) return false;
            return true;
        }

        private void ParkCursorInScrollRegion()
        {
            if (CursorOverScrollRegion()) return;
            Point center = ScrollCenter();
            if (!_cursorParked)
            {
                _savedCursor = Cursor.Position;
                _cursorParked = true;
            }
            Native.SetCursorPos(center.X, center.Y);
            _parkedCursor = center;
        }

        private void RestoreParkedCursor()
        {
            if (!_cursorParked) return;
            Point cur = Cursor.Position;
            int dx = cur.X - _parkedCursor.X;
            int dy = cur.Y - _parkedCursor.Y;
            if (dx * dx + dy * dy <= 12 * 12)
            {
                try { Native.SetCursorPos(_savedCursor.X, _savedCursor.Y); } catch { }
            }
            _cursorParked = false;
        }

        // Real SendInput wheel only. Posted WM_MOUSEWHEEL is ignored by Chromium/Electron/chat.
        // Cursor position never switches the session into manual mode.
        private bool SendScroll()
        {
            if (_manualMode) return false;
            int delta = WheelDelta();
            ParkCursorInScrollRegion();
            Native.SendMouseWheel(delta);
            _usedPost = false;
            _wheelSentSinceCheck = true;
            return true;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public Native.POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_finished && !_manualMode)
            {
                int msg = wParam.ToInt32();
                if (msg == 0x020A)
                {
                    MSLLHOOKSTRUCT info = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));
                    bool injected = (info.flags & 0x00000001) != 0;
                    if (!injected)
                    {
                        try { _controlForm.BeginInvoke((MethodInvoker)delegate { EnterManualMode("user wheel"); }); } catch { }
                    }
                }
            }
            return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (_finished) return;
            if (!_manualMode) _autoTicks++;

            Bitmap frame = Native.CaptureScreenRegion(_screenRegion);
            double changed = ImageStitcher.MiddleBandChangedFraction(_lastFrame, frame);
            bool identical;
            int shift = -1;
            int pairTop = 0, pairBottom = 0;
            bool sameSize = frame.Width == _lastFrame.Width && frame.Height == _lastFrame.Height;
            if (sameSize)
            {
                ImageStitcher.DetectStaticBands(_lastFrame, frame, out pairTop, out pairBottom);
                int useTop = Math.Max(_bandTop, pairTop);
                int useBottom = Math.Max(_bandBottom, pairBottom);
                shift = ImageStitcher.FindScrollShift(_lastFrame, frame, useTop, useBottom, out identical);
            }
            else identical = false;

            bool moved = changed >= 0.002 && !identical;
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
                if (!_manualMode) _autoMovedSinceStart = true;
                _postedNoMotion = 0;
                _noMoveScrolls = 0;
                bool accepted = false;
                if (sameSize && shift > 0)
                {
                    _unmatchedStable = 0;
                    ClearPendingFrame();
                    _bandTop = Math.Max(_bandTop, pairTop);
                    _bandBottom = Math.Max(_bandBottom, pairBottom);
                    int h = frame.Height;
                    int bandEnd = h - _bandBottom; // exclusive end of the scrolling band
                    if (!_bandStarted)
                    {
                        Bitmap head = ImageStitcher.CopyRows(_stitched, 0, bandEnd);
                        _stitched.Dispose();
                        _stitched = head;
                        _bandStarted = true;
                        _stitchedBottom = _bandBottom;
                    }
                    else if (_bandBottom > _stitchedBottom)
                    {
                        _stitched = ImageStitcher.TrimBottom(_stitched, _bandBottom - _stitchedBottom);
                        _stitchedBottom = _bandBottom;
                    }
                    if (shift > 2 && bandEnd - shift >= 0 && _stitched.Height + shift <= MaxHeight)
                    {
                        _stitched = ImageStitcher.AppendRows(_stitched, frame, bandEnd - shift, bandEnd);
                    }
                    accepted = true;
                }
                else if (sameSize && shift < 0 && _manualMode)
                {
                    // In manual mode, check if the user scrolled slightly back UP (ignore if so).
                    bool upIdent;
                    int useTop = Math.Max(_bandTop, pairTop);
                    int useBottom = Math.Max(_bandBottom, pairBottom);
                    int upShift = ImageStitcher.FindScrollShift(frame, _lastFrame, useTop, useBottom, out upIdent);
                    if (upShift > 0)
                    {
                        // User scrolled upward; keep _lastFrame as the lowest watermark.
                        _unmatchedStable = 0;
                        ClearPendingFrame();
                    }
                    else
                    {
                        // User jumped past the overlap window (e.g. fast scrollbar drag).
                        // Wait until the frame stabilizes for 3 consecutive ticks, then gap-append
                        // so the session never wedges and drops all subsequent content.
                        if (_pendingFrame != null && ImageStitcher.MiddleBandChangedFraction(_pendingFrame, frame) < 0.004)
                        {
                            _unmatchedStable++;
                        }
                        else
                        {
                            ClearPendingFrame();
                            _pendingFrame = new Bitmap(frame);
                            _unmatchedStable = 1;
                        }
                        if (_unmatchedStable >= 3 && !FramesShareContent(_lastFrame, frame))
                        {
                            _bandTop = Math.Max(_bandTop, pairTop);
                            _bandBottom = Math.Max(_bandBottom, pairBottom);
                            int h = frame.Height;
                            int bandEnd = h - _bandBottom;
                            if (!_bandStarted)
                            {
                                Bitmap head = ImageStitcher.CopyRows(_stitched, 0, bandEnd);
                                _stitched.Dispose();
                                _stitched = head;
                                _bandStarted = true;
                                _stitchedBottom = _bandBottom;
                            }
                            else if (_bandBottom > _stitchedBottom)
                            {
                                _stitched = ImageStitcher.TrimBottom(_stitched, _bandBottom - _stitchedBottom);
                                _stitchedBottom = _bandBottom;
                            }
                            int addRows = bandEnd - _bandTop;
                            if (addRows > 0 && _stitched.Height + addRows <= MaxHeight)
                            {
                                _stitched = ImageStitcher.AppendRows(_stitched, frame, _bandTop, bandEnd);
                            }
                            AppLogger.Log("LongScroll manual gap-append rows=" + addRows + " height=" + _stitched.Height);
                            _unmatchedStable = 0;
                            ClearPendingFrame();
                            accepted = true;
                        }
                    }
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

            if (!_manualMode && _bottomCount >= 2)
            {
                if (!_autoMovedSinceStart)
                {
                    _bottomCount = 0;
                    EnterManualMode("no auto motion");
                }
                else
                {
                    AppLogger.Log("LongScroll bottom detected height=" + _stitched.Height + " ticks=" + _autoTicks);
                    FinishAndPreview();
                    return;
                }
            }
            if ((!_manualMode && _autoTicks >= MaxAutoTicks) || _stitched.Height >= MaxHeight)
            {
                AppLogger.Log("LongScroll cap reached height=" + _stitched.Height + " ticks=" + _autoTicks);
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
                        EnterManualMode("cannot post scroll");
                    }
                }
            }
        }


        private static bool FramesShareContent(Bitmap prev, Bitmap curr)
        {
            if (prev == null || curr == null) return false;
            if (prev.Width != curr.Width || prev.Height != curr.Height) return false;
            bool ident;
            int down = ImageStitcher.FindScrollShift(prev, curr, 0, 0, out ident);
            if (ident || down > 0) return true;
            int up = ImageStitcher.FindScrollShift(curr, prev, 0, 0, out ident);
            if (ident || up > 0) return true;
            double changed = ImageStitcher.MiddleBandChangedFraction(prev, curr);
            return changed < 0.35;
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
            if (_mouseHook != IntPtr.Zero)
            {
                try { Native.UnhookWindowsHookEx(_mouseHook); } catch { }
                _mouseHook = IntPtr.Zero;
            }
            try { RestoreParkedCursor(); } catch { }
            try { _timer.Dispose(); } catch { }
            try { _frameForm.Close(); _frameForm.Dispose(); } catch { }
            try { _controlForm.Close(); _controlForm.Dispose(); } catch { }
            try { ClearPendingFrame(); } catch { }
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

