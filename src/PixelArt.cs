using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace KachaPolaroid
{
    public static class PixelPalette
    {
        public static readonly Color Cocoa = Color.FromArgb(74, 50, 56);        // #4A3238 outline
        public static readonly Color CocoaSoft = Color.FromArgb(116, 84, 92);   // #74545C secondary text
        public static readonly Color Cream = Color.FromArgb(255, 248, 242);     // #FFF8F2 panel bg
        public static readonly Color CreamShade = Color.FromArgb(242, 224, 218);// #F2E0DA shadow
        public static readonly Color SakuraLight = Color.FromArgb(255, 217, 227);// #FFD9E3
        public static readonly Color Sakura = Color.FromArgb(255, 183, 200);    // #FFB7C8
        public static readonly Color SakuraDeep = Color.FromArgb(255, 127, 163);// #FF7FA3 selection
        public static readonly Color Coral = Color.FromArgb(255, 107, 130);     // #FF6B82 cancel/red
        public static readonly Color Mint = Color.FromArgb(106, 212, 165);      // #6AD4A5 confirm
        public static readonly Color MintLight = Color.FromArgb(174, 240, 214); // #AEF0D6
        public static readonly Color Sky = Color.FromArgb(124, 194, 255);       // #7CC2FF
        public static readonly Color Lemon = Color.FromArgb(255, 224, 125);     // #FFE07D
        public static readonly Color White = Color.White;
        public static readonly Color HoverBg = Color.FromArgb(255, 236, 241);   // #FFECF1
        public static readonly Color ActiveBg = Color.FromArgb(255, 214, 225);  // #FFD6E1
    }

    public static class PixelArt
    {
        private static readonly Dictionary<char, Color> MascotPalette = new Dictionary<char, Color>
        {
            { '.', Color.Transparent },
            { 'O', Color.FromArgb(74, 50, 56) },    // Warm cocoa outline
            { 'P', Color.FromArgb(255, 183, 200) }, // Sakura pink top cap
            { 'p', Color.FromArgb(255, 217, 227) }, // Sakura highlight
            { 'd', Color.FromArgb(240, 141, 166) }, // Sakura shadow
            { 'C', Color.FromArgb(255, 248, 242) }, // Cream body
            { 'c', Color.FromArgb(240, 221, 212) }, // Cream shade
            { 'W', Color.FromArgb(255, 255, 255) }, // Pure white highlight
            { 'R', Color.FromArgb(255, 127, 150) }, // Coral red (shutter / rainbow)
            { 'Y', Color.FromArgb(255, 224, 125) }, // Lemon yellow (rainbow / flash)
            { 'M', Color.FromArgb(132, 224, 186) }, // Mint green (rainbow / sparkle)
            { 'B', Color.FromArgb(138, 200, 255) }, // Sky blue (rainbow / photo sky)
            { 'E', Color.FromArgb(56, 36, 44) },    // Deep cocoa eye / lens core
            { 'K', Color.FromArgb(255, 156, 182) }, // Rosy cheek blush
            { 'S', Color.FromArgb(226, 212, 210) }, // Lens silver ring
            { 'G', Color.FromArgb(172, 156, 160) }, // Dark lens silver / slot
            { 'L', Color.FromArgb(104, 82, 96) },   // Lens inner glass
        };

        // 32x32 adorable pastel pixel-art Polaroid camera mascot
        private static readonly string[] Polaroid32 = new string[]
        {
            "................................",
            "................................",
            "......OOOO......................",
            ".....ORRRRO.....................",
            "....OOOOOOOOOOOOOO...OOOOO......",
            "...OppppppppppppPPO.OYYYYYO.....",
            "..OpPPPPPPPPPPPPPPPOOYWWYYO.....",
            "..OPPPPPPPPPPPPPPPPPOYYYYYO.....",
            "..OPPPpPPPPPPPPPPPPPPOOOOO......",
            "..OddddddddddddddddddddddO......",
            "..OOOOOOOOOOOOOOOOOOOOOOOOO.....",
            "..OCCCCCCCCCCCCCCCCCCCCCCCO.....",
            "..OCCWCCCCCCCCCCCCCCCCCCCCO.....",
            "..OCCCCEOCCCCOOOOOCCCCEOCCO.....",
            "..OCCCWEOCCCOSSSSSOCCWEOCCO.....",
            "..OCCCCEOCCOSLLLLLSOCCEOCCO.....",
            "..OCCKKCCCCOSLEWWLSOCCKKCCO.....",
            "..OCCCCCCCCOSLEELLSOCCCCCCCO....".Replace("OCCCCCCCO....", "OCCCCCCO....."),
            "..OCCCCCCCCOSLLEMLSOCCCCCCCO....".Replace("OCCCCCCCO....", "OCCCCCCO....."),
            "..OCCCCCCCCCOSSSSSOCCCCCCCO.....",
            "..OcCCCCCCCCCOOOOOCCCCCCcCO.....",
            "..OcccCCCCCRRYYMMBBCCCCCccO.....",
            "..OOOOOOOOORRYYMMBBOOOOOOOO.....",
            "...OGGGGGGGRRYYMMBBGGGGGGO......",
            "....OOOOOOWWWWWWWWWWOOOOO.......",
            "........OOWBBBBBBBBWOO..........",
            "........OOWBBWBBWBBWOO..........",
            "........OOWBBBBBBBBWOO..........",
            "........OOWMMMMMMMMWOO..........",
            "........OOWWWWWWWWWWOO..........",
            "........OOOOOOOOOOOOOO..........",
            "................................",
        };

        // 16x16 crisp Polaroid mini mascot for small tray & toolbar grip
        private static readonly string[] Polaroid16 = new string[]
        {
            "................",
            "...OOO..........",
            "..OOOOOOO..OOO..",
            ".OpPPPPPPOOYWYO.",
            ".OPPPPPPPPOOOOO.",
            ".OOOOOOOOOOOOOO.",
            ".OCCCCCCCCCCCCO.",
            ".OCEOCOOOCOECCO.",
            ".OCKOOSWSOOKCCO.",
            ".OCCOOSMSOCCCCO.",
            ".OcccCOOOCCcccO.",
            ".OOOOORYMBOOOOO.",
            "..OOOOWWWWOOOO..",
            "....OOWBBWOO....",
            "....OOWWWWOO....",
            "....OOOOOOOO....",
        };

        private static readonly Dictionary<char, Color> IconPalette = new Dictionary<char, Color>
        {
            { '.', Color.Transparent },
            { 'O', Color.FromArgb(74, 50, 56) },     // Warm cocoa
            { 'P', Color.FromArgb(255, 146, 174) },  // Sakura pink
            { 'p', Color.FromArgb(255, 206, 220) },  // Soft pink
            { 'R', Color.FromArgb(255, 98, 122) },   // Coral red
            { 'M', Color.FromArgb(84, 198, 148) },   // Mint green
            { 'm', Color.FromArgb(166, 236, 206) },  // Soft mint
            { 'B', Color.FromArgb(106, 180, 255) },  // Sky blue
            { 'b', Color.FromArgb(196, 228, 255) },  // Soft sky
            { 'Y', Color.FromArgb(255, 210, 96) },   // Lemon yellow
            { 'W', Color.FromArgb(255, 255, 255) },  // White
            { 'C', Color.FromArgb(255, 246, 238) },  // Cream
        };

        private static readonly Dictionary<string, string[]> ToolGrids = new Dictionary<string, string[]>
        {
            { "rect", new string[] {
                "................",
                "................",
                "..OOOOOOOOOOOO..",
                "..OPppppppppPO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..Op........pO..",
                "..OPppppppppPO..",
                "..OOOOOOOOOOOO..",
                "................",
                "................",
            }},
            { "ellipse", new string[] {
                "................",
                "................",
                ".....OOOOOO.....",
                "...OOppppppOO...",
                "..OpO......OpO..",
                "..Op........pO..",
                ".Op..........pO.",
                ".Op..........pO.",
                ".Op..........pO.",
                ".Op..........pO.",
                "..Op........pO..",
                "..OpO......OpO..",
                "...OOppppppOO...",
                ".....OOOOOO.....",
                "................",
                "................",
            }},
            { "arrow", new string[] {
                "................",
                "................",
                ".......OOOOOOO..",
                ".......OrrrrRO..".Replace('r', 'P'),
                "........OOOPPO..",
                ".........OPOPO..",
                "........OPO.OO..",
                ".......OPO..OO..",
                "......OPO.......",
                ".....OPO........",
                "....OPO.........",
                "...OPO..........",
                "..OPO...........",
                "..OO............",
                "................",
                "................",
            }},
            { "pen", new string[] {
                "................",
                "...........OOO..",
                "..........OPpPO.",
                ".........OPPPPO.",
                "........OOOPOO..",
                ".......OYYYO....",
                "......OYYYO.....",
                ".....OYYYO......",
                "....OYYYO.......",
                "...OCCCO........",
                "..OCCCO.........",
                "..OOCO..........",
                "..OO............",
                "..O.............",
                "................",
                "................",
            }},
            { "text", new string[] {
                "................",
                "................",
                "..OOOOOOOOOOOO..",
                "..OppppppppppO..",
                "..OO..OOOO..OO..",
                "......OppO......",
                "......OppO......",
                "......OppO......",
                "......OppO......",
                "......OppO......",
                "......OppO......",
                "......OppO......",
                "....OOppppOO....",
                "....OOOOOOOO....",
                "................",
                "................",
            }},
            { "number", new string[] {
                "................",
                "....OOOOOOOO....",
                "...ORRRRRRRRO...",
                "..ORRRRRRRRRRO..",
                ".ORRRRRRWWRRRRO.",
                ".ORRRRRWWWRRRRO.",
                ".ORRRRWRWWRRRRO.",
                ".ORRRRRRWWRRRRO.",
                ".ORRRRRRWWRRRRO.",
                ".ORRRRRRWWRRRRO.",
                ".ORRRRWWWWWWRRO.",
                "..ORRRRRRRRRRO..",
                "...ORRRRRRRRO...",
                "....OOOOOOOO....",
                "................",
                "................",
            }},
            { "mosaic", new string[] {
                "................",
                "................",
                "..OOOOOOOOOOOO..",
                "..OPPWWBBWWPPO..",
                "..OPPWWBBWWPPO..",
                "..OWWMMWWPPWWO..",
                "..OWWMMWWPPWWO..",
                "..OBBWWYYWWMMO..",
                "..OBBWWYYWWMMO..",
                "..OWWPPWWBBWWO..",
                "..OWWPPWWBBWWO..",
                "..OMMWWPPWWYYO..",
                "..OMMWWPPWWYYO..",
                "..OOOOOOOOOOOO..",
                "................",
                "................",
            }},
            { "pin", new string[] {
                "................",
                ".....OOOOOO.....",
                "....ORRRRRRO....",
                "....ORWWWRRO....",
                "....ORRRRRRO....",
                ".....OORROO.....",
                ".....OORROO.....",
                "...OORRRRRROO...",
                "...OOOOOOOOOO...",
                ".......OO.......",
                ".......OO.......",
                ".......OO.......",
                ".......OO.......",
                ".......OO.......",
                "................",
                "................",
            }},
            { "scroll", new string[] {
                "................",
                "...OOOOOOOOOO...",
                "...ObbbbbbbbO...",
                "...ObOOOOOObO...",
                "...ObbbbbbbbO...",
                "...ObOOOOOObO...",
                "...ObbbbbbbbO...",
                "...OOOOOO..OO...",
                ".......OO.......",
                ".....OOOOOO.....",
                "......OOOO......",
                ".......OO.......",
                "...OOOOOOOOOO...",
                "...OMMMMMMMMO...",
                "................",
                "................",
            }},
            { "undo", new string[] {
                "................",
                "................",
                ".....OO.........",
                "....OO..........",
                "...OOOOOOOOOO...",
                "..OOppppppppOO..",
                "...OOOOOO..OpO..",
                "....OO......pO..",
                ".....OO.....pO..",
                "............pO..",
                "...........OpO..",
                "......OOOOOpO...",
                "......OOOOOO....",
                "................",
                "................",
                "................",
            }},
            { "save", new string[] {
                "................",
                "..OOOOOOOOOOO...",
                "..OBBWCCCCWBBO..",
                "..OBBWCCCCWBBO..",
                "..OBBWWWWWWBBO..",
                "..OBBBBBBBBBBO..",
                "..OBBBBBBBBBBO..",
                "..OBBWWWWWWBBO..",
                "..OBBWCCCCWBBO..",
                "..OBBWCCCCWBBO..",
                "..OBBWCCCCWBBO..",
                "..OBBWWWWWWBBO..",
                "..OBBBBBBBBBBO..",
                "..OOOOOOOOOOOO..",
                "................",
                "................",
            }},
            { "cancel", new string[] {
                "................",
                "................",
                "..OOO......OOO..",
                "..ORRO....ORRO..",
                "...ORRO..ORRO...",
                "....ORROORRO....",
                ".....ORRRRO.....",
                "......ORRO......",
                ".....ORRRRO.....",
                "....ORROORRO....",
                "...ORRO..ORRO...",
                "..ORRO....ORRO..",
                "..OOO......OOO..",
                "................",
                "................",
                "................",
            }},
            { "confirm", new string[] {
                "................",
                "................",
                "................",
                "...........OOO..",
                "..........OMMO..",
                ".........OMMO...",
                "........OMMO....",
                "..OOO..OMMO.....",
                "..OMMOOMMO......",
                "...OMMMMO.......",
                "....OMMO........",
                ".....OO.........",
                "................",
                "................",
                "................",
                "................",
            }},
        };

        private static readonly Dictionary<string, Bitmap> _cache = new Dictionary<string, Bitmap>();

        public static Bitmap RenderGrid(string[] grid, Dictionary<char, Color> palette)
        {
            int h = grid.Length;
            int w = 0;
            for (int y = 0; y < h; y++)
            {
                if (grid[y].Length > w) w = grid[y].Length;
            }
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++)
            {
                string row = grid[y];
                for (int x = 0; x < row.Length; x++)
                {
                    Color c;
                    if (palette.TryGetValue(row[x], out c) && c.A > 0)
                    {
                        bmp.SetPixel(x, y, c);
                    }
                }
            }
            return bmp;
        }

        public static Bitmap GetMascot32()
        {
            Bitmap b;
            if (!_cache.TryGetValue("__mascot32", out b))
            {
                b = RenderGrid(Polaroid32, MascotPalette);
                _cache["__mascot32"] = b;
            }
            return b;
        }

        public static Bitmap GetMascot16()
        {
            Bitmap b;
            if (!_cache.TryGetValue("__mascot16", out b))
            {
                b = RenderGrid(Polaroid16, MascotPalette);
                _cache["__mascot16"] = b;
            }
            return b;
        }

        public static Bitmap GetToolIcon(string name)
        {
            Bitmap b;
            if (_cache.TryGetValue(name, out b)) return b;
            string[] grid;
            if (ToolGrids.TryGetValue(name, out grid))
            {
                b = RenderGrid(grid, IconPalette);
                _cache[name] = b;
                return b;
            }
            return GetMascot16();
        }

        public static Icon CreateTrayIcon()
        {
            using (MemoryStream ms = new MemoryStream())
            {
                WriteMultiSizeIco(ms, GetMascot16(), GetMascot32());
                ms.Position = 0;
                return new Icon(ms);
            }
        }

        public static void SaveIcoFile(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                WriteMultiSizeIco(fs, GetMascot16(), GetMascot32());
            }
        }

        private static byte[] BitmapToPngBytes(Bitmap bmp)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                bmp.Save(ms, ImageFormat.Png);
                return ms.ToArray();
            }
        }

        public static void WriteMultiSizeIco(Stream output, Bitmap bmp16, Bitmap bmp32)
        {
            byte[] png16 = BitmapToPngBytes(bmp16);
            byte[] png32 = BitmapToPngBytes(bmp32);
            using (BinaryWriter bw = new BinaryWriter(output, System.Text.Encoding.UTF8, true))
            {
                // ICONDIR
                bw.Write((ushort)0); // reserved
                bw.Write((ushort)1); // type = 1 (icon)
                bw.Write((ushort)2); // count = 2

                int offset16 = 6 + 16 * 2;
                int offset32 = offset16 + png16.Length;

                // Entry 1: 16x16
                bw.Write((byte)16);
                bw.Write((byte)16);
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)png16.Length);
                bw.Write((uint)offset16);

                // Entry 2: 32x32
                bw.Write((byte)32);
                bw.Write((byte)32);
                bw.Write((byte)0);
                bw.Write((byte)0);
                bw.Write((ushort)1);
                bw.Write((ushort)32);
                bw.Write((uint)png32.Length);
                bw.Write((uint)offset32);

                bw.Write(png16);
                bw.Write(png32);
            }
        }

        public static void DrawPixelBitmap(Graphics g, Bitmap src, Rectangle dest)
        {
            InterpolationMode oldInterp = g.InterpolationMode;
            PixelOffsetMode oldOffset = g.PixelOffsetMode;
            SmoothingMode oldSmooth = g.SmoothingMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.SmoothingMode = SmoothingMode.None;
            g.DrawImage(src, dest, new Rectangle(0, 0, src.Width, src.Height), GraphicsUnit.Pixel);
            g.InterpolationMode = oldInterp;
            g.PixelOffsetMode = oldOffset;
            g.SmoothingMode = oldSmooth;
        }

        // Draws a crisp pixel-art panel with warm cocoa border, cream fill, subtle bevel, and pixel shadow
        public static void DrawPixelPanel(Graphics g, Rectangle rect, Color fill)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            // Pixel drop shadow
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(65, 58, 36, 44)))
            {
                g.FillRectangle(shadow, rect.X + 3, rect.Y + 3, rect.Width, rect.Height);
            }

            // Fill body
            using (SolidBrush bg = new SolidBrush(fill))
            {
                g.FillRectangle(bg, rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
            }

            // Top/left crisp white highlight bevel
            using (SolidBrush hi = new SolidBrush(Color.White))
            {
                g.FillRectangle(hi, rect.X + 2, rect.Y + 2, rect.Width - 4, 2);
                g.FillRectangle(hi, rect.X + 2, rect.Y + 2, 2, rect.Height - 4);
            }

            // Bottom/right sakura-cream bevel
            using (SolidBrush lo = new SolidBrush(PixelPalette.CreamShade))
            {
                g.FillRectangle(lo, rect.X + 2, rect.Bottom - 4, rect.Width - 4, 2);
                g.FillRectangle(lo, rect.Right - 4, rect.Y + 2, 2, rect.Height - 4);
            }

            // Pixel-rounded 2px cocoa outer border (cut corners by 2px for charming retro pixel look)
            using (SolidBrush border = new SolidBrush(PixelPalette.Cocoa))
            {
                // Top & bottom
                g.FillRectangle(border, rect.X + 2, rect.Y, rect.Width - 4, 2);
                g.FillRectangle(border, rect.X + 2, rect.Bottom - 2, rect.Width - 4, 2);
                // Left & right
                g.FillRectangle(border, rect.X, rect.Y + 2, 2, rect.Height - 4);
                g.FillRectangle(border, rect.Right - 2, rect.Y + 2, 2, rect.Height - 4);
                // Inner corner pixels
                g.FillRectangle(border, rect.X + 2, rect.Y + 2, 2, 2);
                g.FillRectangle(border, rect.Right - 4, rect.Y + 2, 2, 2);
                g.FillRectangle(border, rect.X + 2, rect.Bottom - 4, 2, 2);
                g.FillRectangle(border, rect.Right - 4, rect.Bottom - 4, 2, 2);
            }

            g.SmoothingMode = old;
        }

        public static void DrawPixelButtonBg(Graphics g, Rectangle rect, bool active, bool hover)
        {
            if (!active && !hover) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            Color bg = active ? PixelPalette.ActiveBg : PixelPalette.HoverBg;
            using (SolidBrush b = new SolidBrush(bg))
            {
                g.FillRectangle(b, rect.X + 1, rect.Y + 1, rect.Width - 2, rect.Height - 2);
            }

            if (active)
            {
                using (SolidBrush border = new SolidBrush(PixelPalette.Cocoa))
                {
                    g.FillRectangle(border, rect.X + 1, rect.Y, rect.Width - 2, 1);
                    g.FillRectangle(border, rect.X + 1, rect.Bottom - 1, rect.Width - 2, 1);
                    g.FillRectangle(border, rect.X, rect.Y + 1, 1, rect.Height - 2);
                    g.FillRectangle(border, rect.Right - 1, rect.Y + 1, 1, rect.Height - 2);
                }
            }
            else if (hover)
            {
                using (SolidBrush border = new SolidBrush(PixelPalette.Sakura))
                {
                    g.FillRectangle(border, rect.X + 1, rect.Y, rect.Width - 2, 1);
                    g.FillRectangle(border, rect.X + 1, rect.Bottom - 1, rect.Width - 2, 1);
                    g.FillRectangle(border, rect.X, rect.Y + 1, 1, rect.Height - 2);
                    g.FillRectangle(border, rect.Right - 1, rect.Y + 1, 1, rect.Height - 2);
                }
            }

            g.SmoothingMode = old;
        }

        public static void DrawPixelBadge(Graphics g, int x, int y, string text, Font font)
        {
            SizeF sz = g.MeasureString(text, font);
            int padX = 8;
            int padY = 4;
            int w = (int)Math.Ceiling(sz.Width) + padX * 2;
            int h = (int)Math.Ceiling(sz.Height) + padY * 2;
            Rectangle r = new Rectangle(x, y, w, h);

            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            using (SolidBrush bg = new SolidBrush(Color.FromArgb(242, 74, 50, 56)))
            {
                g.FillRectangle(bg, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            }
            using (SolidBrush border = new SolidBrush(PixelPalette.Sakura))
            {
                g.FillRectangle(border, r.X + 1, r.Y, r.Width - 2, 1);
                g.FillRectangle(border, r.X + 1, r.Bottom - 1, r.Width - 2, 1);
                g.FillRectangle(border, r.X, r.Y + 1, 1, r.Height - 2);
                g.FillRectangle(border, r.Right - 1, r.Y + 1, 1, r.Height - 2);
            }
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cream))
            {
                g.DrawString(text, font, fg, r.X + padX, r.Y + padY);
            }

            g.SmoothingMode = old;
        }
    }
}
