using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace KachaPolaroid
{
    public enum ToolType
    {
        None,
        Rect,
        Ellipse,
        Arrow,
        Pen,
        Text,
        Number,
        Mosaic
    }

    public abstract class AnnotationItem
    {
        public Color Color;
        public int SizeLevel; // 0=S, 1=M, 2=L

        public float StrokeWidth
        {
            get { return SizeLevel == 0 ? 2.5f : (SizeLevel == 1 ? 4.5f : 7.5f); }
        }

        public abstract void Draw(Graphics g, Point originOffset);
    }

    public class RectItem : AnnotationItem
    {
        public Point Start;
        public Point End;

        public override void Draw(Graphics g, Point originOffset)
        {
            Rectangle r = MakeRect(Start, End, originOffset);
            if (r.Width < 1 && r.Height < 1) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Color, StrokeWidth))
            {
                p.LineJoin = LineJoin.Miter;
                g.DrawRectangle(p, r);
            }
        }

        public static Rectangle MakeRect(Point a, Point b, Point offset)
        {
            int x1 = Math.Min(a.X, b.X) - offset.X;
            int y1 = Math.Min(a.Y, b.Y) - offset.Y;
            int x2 = Math.Max(a.X, b.X) - offset.X;
            int y2 = Math.Max(a.Y, b.Y) - offset.Y;
            return new Rectangle(x1, y1, Math.Max(1, x2 - x1), Math.Max(1, y2 - y1));
        }
    }

    public class EllipseItem : AnnotationItem
    {
        public Point Start;
        public Point End;

        public override void Draw(Graphics g, Point originOffset)
        {
            Rectangle r = RectItem.MakeRect(Start, End, originOffset);
            if (r.Width < 1 && r.Height < 1) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Color, StrokeWidth))
            {
                g.DrawEllipse(p, r);
            }
        }
    }

    public class ArrowItem : AnnotationItem
    {
        public Point Start;
        public Point End;

        public override void Draw(Graphics g, Point originOffset)
        {
            float x1 = Start.X - originOffset.X;
            float y1 = Start.Y - originOffset.Y;
            float x2 = End.X - originOffset.X;
            float y2 = End.Y - originOffset.Y;
            float dx = x2 - x1;
            float dy = y2 - y1;
            float len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 3f) return;

            g.SmoothingMode = SmoothingMode.AntiAlias;
            float ux = dx / len;
            float uy = dy / len;
            float px = -uy;
            float py = ux;

            float headLen = Math.Min(len * 0.45f, 12f + StrokeWidth * 2.4f);
            float headHalf = headLen * 0.52f;
            float tailHalf = Math.Max(1.0f, StrokeWidth * 0.35f);
            float neckHalf = Math.Max(2.0f, StrokeWidth * 0.72f);

            float bx = x2 - ux * headLen;
            float by = y2 - uy * headLen;

            PointF[] poly = new PointF[]
            {
                new PointF(x1 + px * tailHalf, y1 + py * tailHalf),
                new PointF(bx + px * neckHalf, by + py * neckHalf),
                new PointF(bx + px * headHalf, by + py * headHalf),
                new PointF(x2, y2),
                new PointF(bx - px * headHalf, by - py * headHalf),
                new PointF(bx - px * neckHalf, by - py * neckHalf),
                new PointF(x1 - px * tailHalf, y1 - py * tailHalf),
            };

            using (SolidBrush br = new SolidBrush(Color))
            {
                g.FillPolygon(br, poly);
            }
        }
    }

    public class PenItem : AnnotationItem
    {
        public List<Point> Points = new List<Point>();

        public override void Draw(Graphics g, Point originOffset)
        {
            if (Points.Count < 2) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Point[] pts = new Point[Points.Count];
            for (int i = 0; i < Points.Count; i++)
            {
                pts[i] = new Point(Points[i].X - originOffset.X, Points[i].Y - originOffset.Y);
            }
            using (Pen p = new Pen(Color, StrokeWidth))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                g.DrawLines(p, pts);
            }
        }
    }

    public class TextItem : AnnotationItem
    {
        public Point Location;
        public string Text = "";

        public float FontSize
        {
            get { return SizeLevel == 0 ? 14f : (SizeLevel == 1 ? 20f : 28f); }
        }

        public override void Draw(Graphics g, Point originOffset)
        {
            if (string.IsNullOrEmpty(Text)) return;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (Font f = new Font("Microsoft YaHei UI", FontSize, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                float x = Location.X - originOffset.X;
                float y = Location.Y - originOffset.Y;
                Color shadow = (Color.GetBrightness() > 0.65f)
                    ? Color.FromArgb(160, 48, 34, 40)
                    : Color.FromArgb(175, 255, 255, 255);
                using (SolidBrush sb = new SolidBrush(shadow))
                {
                    g.DrawString(Text, f, sb, x + 1, y + 1);
                }
                using (SolidBrush br = new SolidBrush(Color))
                {
                    g.DrawString(Text, f, br, x, y);
                }
            }
        }
    }

    public class NumberItem : AnnotationItem
    {
        public Point Center;
        public int Number;

        public override void Draw(Graphics g, Point originOffset)
        {
            int radius = SizeLevel == 0 ? 12 : (SizeLevel == 1 ? 15 : 19);
            int cx = Center.X - originOffset.X;
            int cy = Center.Y - originOffset.Y;
            Rectangle r = new Rectangle(cx - radius, cy - radius, radius * 2, radius * 2);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(70, 50, 34, 40)))
            {
                g.FillEllipse(shadow, r.X + 1, r.Y + 2, r.Width, r.Height);
            }
            using (SolidBrush fill = new SolidBrush(Color))
            {
                g.FillEllipse(fill, r);
            }
            using (Pen rim = new Pen(Color.White, 2f))
            {
                g.DrawEllipse(rim, r);
            }

            string label = Number.ToString();
            float fontSize = SizeLevel == 0 ? 13f : (SizeLevel == 1 ? 16f : 20f);
            using (Font f = new Font("Microsoft YaHei UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush fg = new SolidBrush(Color.GetBrightness() > 0.78f ? PixelPalette.Cocoa : Color.White))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(label, f, fg, new RectangleF(r.X, r.Y + 1, r.Width, r.Height), sf);
            }
        }
    }

    public class MosaicItem : AnnotationItem
    {
        public List<Point> Points = new List<Point>();

        public int BlockSize
        {
            get { return SizeLevel == 0 ? 8 : (SizeLevel == 1 ? 12 : 18); }
        }

        public int BrushRadius
        {
            get { return SizeLevel == 0 ? 12 : (SizeLevel == 1 ? 18 : 26); }
        }

        public override void Draw(Graphics g, Point originOffset)
        {
            // Applied directly to target bitmap via MosaicHelper
        }
    }

    public static class MosaicHelper
    {
        public static void ApplyMosaicsToBitmap(Bitmap target, List<AnnotationItem> items, Point originOffset)
        {
            List<MosaicItem> mosaics = new List<MosaicItem>();
            for (int i = 0; i < items.Count; i++)
            {
                MosaicItem m = items[i] as MosaicItem;
                if (m != null && m.Points.Count > 0) mosaics.Add(m);
            }
            if (mosaics.Count == 0) return;

            int w = target.Width;
            int h = target.Height;
            BitmapData data = target.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                byte[] pixels = new byte[stride * h];
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);

                for (int mi = 0; mi < mosaics.Count; mi++)
                {
                    MosaicItem m = mosaics[mi];
                    int bs = m.BlockSize;
                    int rad = m.BrushRadius;
                    HashSet<long> visitedBlocks = new HashSet<long>();

                    for (int pi = 0; pi < m.Points.Count; pi++)
                    {
                        Point p1 = new Point(m.Points[pi].X - originOffset.X, m.Points[pi].Y - originOffset.Y);
                        Point p0 = (pi > 0)
                            ? new Point(m.Points[pi - 1].X - originOffset.X, m.Points[pi - 1].Y - originOffset.Y)
                            : p1;

                        int dx = p1.X - p0.X;
                        int dy = p1.Y - p0.Y;
                        int steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy) / Math.Max(4, bs / 2)));

                        for (int s = 0; s <= steps; s++)
                        {
                            int cx = p0.X + dx * s / steps;
                            int cy = p0.Y + dy * s / steps;

                            int bx0 = Math.Max(0, (cx - rad) / bs);
                            int by0 = Math.Max(0, (cy - rad) / bs);
                            int bx1 = Math.Min((w - 1) / bs, (cx + rad) / bs);
                            int by1 = Math.Min((h - 1) / bs, (cy + rad) / bs);

                            for (int by = by0; by <= by1; by++)
                            {
                                for (int bx = bx0; bx <= bx1; bx++)
                                {
                                    long key = ((long)by << 32) | (uint)bx;
                                    if (!visitedBlocks.Add(key)) continue;

                                    int px0 = bx * bs;
                                    int py0 = by * bs;
                                    int px1 = Math.Min(w, px0 + bs);
                                    int py1 = Math.Min(h, py0 + bs);

                                    long sumB = 0, sumG = 0, sumR = 0;
                                    int cnt = 0;
                                    for (int y = py0; y < py1; y++)
                                    {
                                        int rowOff = y * stride;
                                        for (int x = px0; x < px1; x++)
                                        {
                                            int idx = rowOff + x * 4;
                                            sumB += pixels[idx];
                                            sumG += pixels[idx + 1];
                                            sumR += pixels[idx + 2];
                                            cnt++;
                                        }
                                    }
                                    if (cnt == 0) continue;
                                    byte avgB = (byte)(sumB / cnt);
                                    byte avgG = (byte)(sumG / cnt);
                                    byte avgR = (byte)(sumR / cnt);

                                    for (int y = py0; y < py1; y++)
                                    {
                                        int rowOff = y * stride;
                                        for (int x = px0; x < px1; x++)
                                        {
                                            int idx = rowOff + x * 4;
                                            pixels[idx] = avgB;
                                            pixels[idx + 1] = avgG;
                                            pixels[idx + 2] = avgR;
                                            pixels[idx + 3] = 255;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }

                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            }
            finally
            {
                target.UnlockBits(data);
            }
        }

        public static Bitmap RenderAnnotatedCrop(Bitmap fullScreen, Rectangle selection, List<AnnotationItem> items)
        {
            Bitmap crop = new Bitmap(Math.Max(1, selection.Width), Math.Max(1, selection.Height), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(crop))
            {
                g.DrawImage(fullScreen, new Rectangle(0, 0, crop.Width, crop.Height), selection, GraphicsUnit.Pixel);
            }
            Point offset = new Point(selection.X, selection.Y);
            ApplyMosaicsToBitmap(crop, items, offset);
            using (Graphics g = Graphics.FromImage(crop))
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (!(items[i] is MosaicItem))
                    {
                        items[i].Draw(g, offset);
                    }
                }
            }
            return crop;
        }
    }
}
