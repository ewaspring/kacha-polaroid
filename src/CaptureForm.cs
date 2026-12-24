using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace KachaPolaroid
{
    public enum CaptureMode
    {
        QuickSnap,
        Annotate
    }

    public class ToolbarButtonDef
    {
        public string Id;
        public string Tip;
        public ToolType Tool;
        public bool DividerBefore;
        public Rectangle Bounds;

        public ToolbarButtonDef(string id, string tip, ToolType tool, bool dividerBefore)
        {
            Id = id;
            Tip = tip;
            Tool = tool;
            DividerBefore = dividerBefore;
        }
    }

    public static class ToolbarRenderer
    {
        public static readonly Color[] SwatchColors = new Color[]
        {
            Color.FromArgb(255, 77, 109),  // Coral Red
            Color.FromArgb(255, 133, 161), // Sakura Pink
            Color.FromArgb(58, 155, 255),  // Sky Blue
            Color.FromArgb(46, 196, 134),  // Mint
            Color.FromArgb(255, 190, 11),  // Sunny Yellow
            Color.FromArgb(74, 50, 56),    // Warm Cocoa
            Color.FromArgb(255, 255, 255), // White
        };

        public static List<ToolbarButtonDef> CreateButtons()
        {
            return new List<ToolbarButtonDef>
            {
                new ToolbarButtonDef("rect",    "矩形",   ToolType.Rect,    false),
                new ToolbarButtonDef("ellipse", "圆形",   ToolType.Ellipse, false),
                new ToolbarButtonDef("arrow",   "箭头",   ToolType.Arrow,   false),
                new ToolbarButtonDef("pen",     "画笔",   ToolType.Pen,     false),
                new ToolbarButtonDef("text",    "文字",   ToolType.Text,    false),
                new ToolbarButtonDef("number",  "序号",   ToolType.Number,  false),
                new ToolbarButtonDef("mosaic",  "马赛克", ToolType.Mosaic,  false),
                new ToolbarButtonDef("pin",     "钉屏",   ToolType.None,    true),
                new ToolbarButtonDef("scroll",  "截长图", ToolType.None,    false),
                new ToolbarButtonDef("undo",    "撤销",   ToolType.None,    true),
                new ToolbarButtonDef("save",    "保存",   ToolType.None,    false),
                new ToolbarButtonDef("cancel",  "取消",   ToolType.None,    false),
                new ToolbarButtonDef("confirm", "复制",   ToolType.None,    false),
            };
        }

        public static Size MeasureToolbar(List<ToolbarButtonDef> buttons)
        {
            int padLeft = 36; // 8px margin + 20px mascot grip + 8px gap
            int padRight = 10;
            int btnSize = 32;
            int gap = 3;
            int x = padLeft;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i].DividerBefore) x += 9;
                x += btnSize;
                if (i < buttons.Count - 1) x += gap;
            }
            return new Size(x + padRight, 46);
        }

        public static void LayoutToolbar(List<ToolbarButtonDef> buttons, Rectangle barRect, out Rectangle gripRect)
        {
            gripRect = new Rectangle(barRect.X + 8, barRect.Y + 9, 24, 28);
            int x = barRect.X + 36;
            int y = barRect.Y + 7;
            int btnSize = 32;
            int gap = 3;
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i].DividerBefore) x += 9;
                buttons[i].Bounds = new Rectangle(x, y, btnSize, btnSize);
                x += btnSize + gap;
            }
        }

        public static void DrawToolbar(Graphics g, Rectangle barRect, List<ToolbarButtonDef> buttons,
            ToolType activeTool, string hoverId, Font tipFont)
        {
            PixelArt.DrawPixelPanel(g, barRect, PixelPalette.Cream);

            // Cute Polaroid mascot drag grip on left
            PixelArt.DrawPixelBitmap(g, PixelArt.GetMascot16(), new Rectangle(barRect.X + 9, barRect.Y + 11, 22, 22));

            ToolbarButtonDef hoveredBtn = null;

            for (int i = 0; i < buttons.Count; i++)
            {
                ToolbarButtonDef b = buttons[i];
                if (b.DividerBefore)
                {
                    int dx = b.Bounds.X - 6;
                    using (SolidBrush sep = new SolidBrush(PixelPalette.CreamShade))
                    {
                        g.FillRectangle(sep, dx, barRect.Y + 11, 2, barRect.Height - 22);
                    }
                }

                bool isActive = (b.Tool != ToolType.None && b.Tool == activeTool);
                bool isHover = (b.Id == hoverId);
                if (isHover) hoveredBtn = b;

                PixelArt.DrawPixelButtonBg(g, b.Bounds, isActive, isHover);

                // Draw crisp 16x16 icon scaled 1.5x or 2x? 24x24 is 1.5x; 20x20 or 16x16?
                // Integer 1x (16x16) or 2x (32x32) is purest nearest-neighbor; let's use 24x24? Wait:
                // Let's make button 32x32 and icon 24x24? No, 16x16 at 2x = 32x32 would touch edges,
                // while 36x36 button with 2x (32x32) icon OR 32x32 button with 16x16 icon?
                // Actually let's draw 16x16 at exact 1x? Too tiny on 4K! At exact 2x (28px? no 32px) inside 36x36?
                // Even better: draw 24x24? Wait: on NearestNeighbor, 2x = 32x32 looks ultra crisp! Let's check:
                // With icon padding of 2px in our 16x16 grids (rows 2..13 are drawn, 0..1 & 14..15 are transparent),
                // drawing the 16x16 grid at 32x32 leaves a clean 4px visual margin around every single icon!
                Bitmap icon = PixelArt.GetToolIcon(b.Id);
                PixelArt.DrawPixelBitmap(g, icon, new Rectangle(b.Bounds.X, b.Bounds.Y, 32, 32));
            }

            if (hoveredBtn != null && tipFont != null)
            {
                SizeF sz = g.MeasureString(hoveredBtn.Tip, tipFont);
                int tw = (int)Math.Ceiling(sz.Width) + 12;
                int th = (int)Math.Ceiling(sz.Height) + 6;
                int tx = hoveredBtn.Bounds.X + (hoveredBtn.Bounds.Width - tw) / 2;
                int ty = barRect.Y - th - 6;
                if (ty < 4) ty = barRect.Bottom + 6;
                PixelArt.DrawPixelBadge(g, tx, ty, hoveredBtn.Tip, tipFont);
            }
        }

        public static Rectangle ComputeSubBarRect(Rectangle mainBar, ToolType activeTool, Rectangle bounds)
        {
            bool showColors = activeTool != ToolType.Mosaic;
            int w = showColors ? 286 : 104;
            int h = 38;
            int x = mainBar.X;
            int y = mainBar.Bottom + 6;
            if (y + h > bounds.Bottom - 6) y = mainBar.Top - h - 6;
            if (x + w > bounds.Right - 6) x = bounds.Right - w - 6;
            if (x < bounds.Left + 6) x = bounds.Left + 6;
            return new Rectangle(x, y, w, h);
        }

        public static void DrawSubBar(Graphics g, Rectangle subRect, ToolType activeTool,
            int sizeLevel, Color activeColor, out Rectangle[] sizeRects, out Rectangle[] colorRects)
        {
            PixelArt.DrawPixelPanel(g, subRect, PixelPalette.Cream);

            sizeRects = new Rectangle[3];
            int sx = subRect.X + 10;
            int sy = subRect.Y + 6;
            int[] dotSizes = new int[] { 6, 10, 14 };
            for (int i = 0; i < 3; i++)
            {
                Rectangle r = new Rectangle(sx + i * 28, sy, 24, 24);
                sizeRects[i] = r;
                PixelArt.DrawPixelButtonBg(g, r, sizeLevel == i, false);
                int ds = dotSizes[i];
                int dx = r.X + (r.Width - ds) / 2;
                int dy = r.Y + (r.Height - ds) / 2;
                using (SolidBrush br = new SolidBrush(PixelPalette.Cocoa))
                {
                    g.FillRectangle(br, dx, dy, ds, ds);
                }
            }

            if (activeTool == ToolType.Mosaic)
            {
                colorRects = new Rectangle[0];
                return;
            }

            int divX = sx + 3 * 28 + 4;
            using (SolidBrush sep = new SolidBrush(PixelPalette.CreamShade))
            {
                g.FillRectangle(sep, divX, subRect.Y + 9, 2, subRect.Height - 18);
            }

            colorRects = new Rectangle[SwatchColors.Length];
            int cx = divX + 10;
            for (int i = 0; i < SwatchColors.Length; i++)
            {
                Rectangle r = new Rectangle(cx + i * 24, subRect.Y + 8, 20, 20);
                colorRects[i] = r;
                bool sel = (SwatchColors[i].ToArgb() == activeColor.ToArgb());
                using (SolidBrush border = new SolidBrush(sel ? PixelPalette.Cocoa : PixelPalette.CocoaSoft))
                {
                    g.FillRectangle(border, r.X, r.Y, r.Width, r.Height);
                }
                if (sel)
                {
                    using (SolidBrush whiteRim = new SolidBrush(Color.White))
                    {
                        g.FillRectangle(whiteRim, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
                    }
                    using (SolidBrush fill = new SolidBrush(SwatchColors[i]))
                    {
                        g.FillRectangle(fill, r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8);
                    }
                }
                else
                {
                    using (SolidBrush fill = new SolidBrush(SwatchColors[i]))
                    {
                        g.FillRectangle(fill, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
                    }
                }
            }
        }

        public static void DrawSelectionChrome(Graphics g, Rectangle sel, Font badgeFont)
        {
            if (sel.Width < 2 || sel.Height < 2) return;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.None;

            // 2px crisp sakura-pink selection border
            using (Pen outer = new Pen(PixelPalette.SakuraDeep, 2))
            {
                g.DrawRectangle(outer, sel.X, sel.Y, sel.Width, sel.Height);
            }

            // 8 chunky pixel resize handles
            Point[] handles = GetHandleCenters(sel);
            for (int i = 0; i < handles.Length; i++)
            {
                Rectangle hr = new Rectangle(handles[i].X - 4, handles[i].Y - 4, 8, 8);
                using (SolidBrush fill = new SolidBrush(PixelPalette.Cream))
                {
                    g.FillRectangle(fill, hr);
                }
                using (Pen border = new Pen(PixelPalette.Cocoa, 1))
                {
                    g.DrawRectangle(border, hr);
                }
            }

            // Live pixel dimension badge
            string dim = sel.Width + " × " + sel.Height;
            int bx = sel.X;
            int by = sel.Y - 28;
            if (by < 6) by = sel.Y + 6;
            PixelArt.DrawPixelBadge(g, bx, by, dim, badgeFont);

            g.SmoothingMode = old;
        }

        public static Point[] GetHandleCenters(Rectangle r)
        {
            int mx = r.X + r.Width / 2;
            int my = r.Y + r.Height / 2;
            return new Point[]
            {
                new Point(r.Left, r.Top),
                new Point(mx, r.Top),
                new Point(r.Right, r.Top),
                new Point(r.Right, my),
                new Point(r.Right, r.Bottom),
                new Point(mx, r.Bottom),
                new Point(r.Left, r.Bottom),
                new Point(r.Left, my),
            };
        }
    }

    public class CaptureForm : Form
    {
        private readonly CaptureMode _mode;
        private readonly Rectangle _virtualBounds;
        private readonly Bitmap _fullScreen;
        private Bitmap _mosaicPreview;
        private bool _mosaicDirty = true;

        private bool _hasSelection = false;
        private Rectangle _selection = Rectangle.Empty;

        private enum DragAction { None, NewSelect, MoveSelect, ResizeHandle, DrawAnnotation, MoveToolbar }
        private DragAction _dragAction = DragAction.None;
        private int _resizeHandleIndex = -1;
        private Point _dragStart;
        private Rectangle _origSelection;
        private Point _toolbarOffset = Point.Empty;
        private bool _toolbarMoved = false;
        private Point _mousePos = Point.Empty;

        private readonly List<ToolbarButtonDef> _buttons;
        private Rectangle _toolbarRect = Rectangle.Empty;
        private Rectangle _gripRect = Rectangle.Empty;
        private Rectangle _subBarRect = Rectangle.Empty;
        private Rectangle[] _sizeRects = new Rectangle[0];
        private Rectangle[] _colorRects = new Rectangle[0];
        private string _hoverId = null;

        private ToolType _activeTool = ToolType.None;
        private Color _activeColor = ToolbarRenderer.SwatchColors[0];
        private int _sizeLevel = 1;

        private readonly List<AnnotationItem> _annotations = new List<AnnotationItem>();
        private AnnotationItem _currentItem = null;

        private TextBox _inlineTextBox = null;
        private Point _inlineTextPos = Point.Empty;

        private readonly Font _badgeFont = new Font("Consolas", 10f, FontStyle.Bold);
        private readonly Font _tipFont = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);

        public CaptureForm(CaptureMode mode, Bitmap capturedScreen, Rectangle virtualBounds)
        {
            _mode = mode;
            _fullScreen = capturedScreen;
            _virtualBounds = virtualBounds;
            _buttons = ToolbarRenderer.CreateButtons();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            Bounds = virtualBounds;
            Cursor = Cursors.Cross;
            KeyPreview = true;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST,
                _virtualBounds.X, _virtualBounds.Y, _virtualBounds.Width, _virtualBounds.Height,
                Native.SWP_SHOWWINDOW);
            Activate();
            Focus();
        }

        private void CommitInlineText()
        {
            if (_inlineTextBox == null) return;
            string txt = _inlineTextBox.Text.Trim();
            Point loc = _inlineTextPos;
            Controls.Remove(_inlineTextBox);
            _inlineTextBox.Dispose();
            _inlineTextBox = null;

            if (!string.IsNullOrEmpty(txt))
            {
                TextItem ti = new TextItem();
                ti.Color = _activeColor;
                ti.SizeLevel = _sizeLevel;
                ti.Location = loc;
                ti.Text = txt;
                _annotations.Add(ti);
            }
            Invalidate();
        }

        private void CancelInlineText()
        {
            if (_inlineTextBox == null) return;
            Controls.Remove(_inlineTextBox);
            _inlineTextBox.Dispose();
            _inlineTextBox = null;
            Invalidate();
        }

        private void StartInlineText(Point p)
        {
            CommitInlineText();
            _inlineTextPos = p;
            _inlineTextBox = new TextBox();
            _inlineTextBox.Multiline = true;
            _inlineTextBox.BorderStyle = BorderStyle.FixedSingle;
            _inlineTextBox.BackColor = PixelPalette.Cream;
            _inlineTextBox.ForeColor = _activeColor.GetBrightness() > 0.85f ? PixelPalette.Cocoa : _activeColor;
            float fs = _sizeLevel == 0 ? 14f : (_sizeLevel == 1 ? 20f : 28f);
            _inlineTextBox.Font = new Font("Microsoft YaHei UI", fs, FontStyle.Bold, GraphicsUnit.Pixel);
            _inlineTextBox.Location = p;
            _inlineTextBox.Size = new Size(220, (int)fs + 16);
            _inlineTextBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Escape)
                {
                    ke.SuppressKeyPress = true;
                    CancelInlineText();
                }
                else if (ke.KeyCode == Keys.Enter && !ke.Shift)
                {
                    ke.SuppressKeyPress = true;
                    CommitInlineText();
                }
            };
            Controls.Add(_inlineTextBox);
            _inlineTextBox.Focus();
        }

        private int NextNumberStamp()
        {
            int count = 0;
            for (int i = 0; i < _annotations.Count; i++)
            {
                if (_annotations[i] is NumberItem) count++;
            }
            return count + 1;
        }

        private void EnsureMosaicPreview()
        {
            if (!_hasSelection || _selection.Width < 2 || _selection.Height < 2) return;
            bool hasMosaic = false;
            for (int i = 0; i < _annotations.Count; i++)
            {
                if (_annotations[i] is MosaicItem) { hasMosaic = true; break; }
            }
            if (_currentItem is MosaicItem) hasMosaic = true;

            if (!hasMosaic)
            {
                if (_mosaicPreview != null) { _mosaicPreview.Dispose(); _mosaicPreview = null; }
                _mosaicDirty = false;
                return;
            }

            if (!_mosaicDirty && _mosaicPreview != null && _mosaicPreview.Width == _selection.Width && _mosaicPreview.Height == _selection.Height)
                return;

            if (_mosaicPreview != null) _mosaicPreview.Dispose();
            _mosaicPreview = new Bitmap(_selection.Width, _selection.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(_mosaicPreview))
            {
                g.DrawImage(_fullScreen, new Rectangle(0, 0, _selection.Width, _selection.Height), _selection, GraphicsUnit.Pixel);
            }
            List<AnnotationItem> all = new List<AnnotationItem>(_annotations);
            if (_currentItem != null) all.Add(_currentItem);
            MosaicHelper.ApplyMosaicsToBitmap(_mosaicPreview, all, new Point(_selection.X, _selection.Y));
            _mosaicDirty = false;
        }

        private void UpdateToolbarLayout()
        {
            if (!_hasSelection || _mode != CaptureMode.Annotate)
            {
                _toolbarRect = Rectangle.Empty;
                _subBarRect = Rectangle.Empty;
                return;
            }

            Size sz = ToolbarRenderer.MeasureToolbar(_buttons);
            int tx, ty;
            if (_toolbarMoved)
            {
                tx = _toolbarOffset.X;
                ty = _toolbarOffset.Y;
            }
            else
            {
                tx = _selection.Right - sz.Width;
                if (tx < _selection.Left) tx = _selection.Left;
                ty = _selection.Bottom + 10;
                if (ty + sz.Height + 48 > ClientSize.Height)
                {
                    ty = _selection.Top - sz.Height - 10;
                }
                if (ty < 8)
                {
                    ty = Math.Max(8, _selection.Bottom - sz.Height - 10);
                }
            }

            tx = Math.Max(8, Math.Min(ClientSize.Width - sz.Width - 8, tx));
            ty = Math.Max(8, Math.Min(ClientSize.Height - sz.Height - 8, ty));

            _toolbarRect = new Rectangle(tx, ty, sz.Width, sz.Height);
            ToolbarRenderer.LayoutToolbar(_buttons, _toolbarRect, out _gripRect);

            if (_activeTool != ToolType.None)
            {
                _subBarRect = ToolbarRenderer.ComputeSubBarRect(_toolbarRect, _activeTool, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
            }
            else
            {
                _subBarRect = Rectangle.Empty;
            }
        }

        private int HitTestHandle(Point p)
        {
            if (!_hasSelection || _mode != CaptureMode.Annotate) return -1;
            Point[] centers = ToolbarRenderer.GetHandleCenters(_selection);
            for (int i = 0; i < centers.Length; i++)
            {
                if (Math.Abs(p.X - centers[i].X) <= 7 && Math.Abs(p.Y - centers[i].Y) <= 7)
                    return i;
            }
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button == MouseButtons.Right)
            {
                if (_inlineTextBox != null) { CancelInlineText(); return; }
                Close();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            if (_inlineTextBox != null)
            {
                CommitInlineText();
            }

            // Check toolbar clicks first
            if (_hasSelection && _mode == CaptureMode.Annotate)
            {
                if (_toolbarRect.Contains(e.Location))
                {
                    if (_gripRect.Contains(e.Location))
                    {
                        _dragAction = DragAction.MoveToolbar;
                        _dragStart = e.Location;
                        _toolbarOffset = new Point(_toolbarRect.X, _toolbarRect.Y);
                        return;
                    }
                    for (int i = 0; i < _buttons.Count; i++)
                    {
                        if (_buttons[i].Bounds.Contains(e.Location))
                        {
                            HandleToolbarAction(_buttons[i]);
                            return;
                        }
                    }
                    return;
                }

                if (!_subBarRect.IsEmpty && _subBarRect.Contains(e.Location))
                {
                    for (int i = 0; i < _sizeRects.Length; i++)
                    {
                        if (_sizeRects[i].Contains(e.Location))
                        {
                            _sizeLevel = i;
                            Invalidate();
                            return;
                        }
                    }
                    for (int i = 0; i < _colorRects.Length; i++)
                    {
                        if (_colorRects[i].Contains(e.Location))
                        {
                            _activeColor = ToolbarRenderer.SwatchColors[i];
                            Invalidate();
                            return;
                        }
                    }
                    return;
                }
            }

            if (!_hasSelection)
            {
                _dragAction = DragAction.NewSelect;
                _dragStart = e.Location;
                _selection = new Rectangle(e.X, e.Y, 0, 0);
                Invalidate();
                return;
            }

            // In Annotate mode with an active drawing tool
            if (_mode == CaptureMode.Annotate && _activeTool != ToolType.None && _selection.Contains(e.Location))
            {
                if (_activeTool == ToolType.Text)
                {
                    StartInlineText(e.Location);
                    return;
                }
                if (_activeTool == ToolType.Number)
                {
                    NumberItem ni = new NumberItem();
                    ni.Color = _activeColor;
                    ni.SizeLevel = _sizeLevel;
                    ni.Center = e.Location;
                    ni.Number = NextNumberStamp();
                    _annotations.Add(ni);
                    Invalidate();
                    return;
                }

                _dragAction = DragAction.DrawAnnotation;
                _dragStart = e.Location;
                if (_activeTool == ToolType.Rect)
                {
                    RectItem r = new RectItem();
                    r.Color = _activeColor; r.SizeLevel = _sizeLevel;
                    r.Start = e.Location; r.End = e.Location;
                    _currentItem = r;
                }
                else if (_activeTool == ToolType.Ellipse)
                {
                    EllipseItem el = new EllipseItem();
                    el.Color = _activeColor; el.SizeLevel = _sizeLevel;
                    el.Start = e.Location; el.End = e.Location;
                    _currentItem = el;
                }
                else if (_activeTool == ToolType.Arrow)
                {
                    ArrowItem ar = new ArrowItem();
                    ar.Color = _activeColor; ar.SizeLevel = _sizeLevel;
                    ar.Start = e.Location; ar.End = e.Location;
                    _currentItem = ar;
                }
                else if (_activeTool == ToolType.Pen)
                {
                    PenItem pe = new PenItem();
                    pe.Color = _activeColor; pe.SizeLevel = _sizeLevel;
                    pe.Points.Add(e.Location);
                    _currentItem = pe;
                }
                else if (_activeTool == ToolType.Mosaic)
                {
                    MosaicItem mo = new MosaicItem();
                    mo.Color = _activeColor; mo.SizeLevel = _sizeLevel;
                    mo.Points.Add(e.Location);
                    _currentItem = mo;
                    _mosaicDirty = true;
                }
                Invalidate();
                return;
            }

            // Resize handle?
            int hIdx = HitTestHandle(e.Location);
            if (hIdx >= 0)
            {
                _dragAction = DragAction.ResizeHandle;
                _resizeHandleIndex = hIdx;
                _dragStart = e.Location;
                _origSelection = _selection;
                return;
            }

            // Move selection?
            if (_selection.Contains(e.Location))
            {
                _dragAction = DragAction.MoveSelect;
                _dragStart = e.Location;
                _origSelection = _selection;
                return;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mousePos = e.Location;

            if (_dragAction == DragAction.NewSelect)
            {
                int x = Math.Min(_dragStart.X, e.X);
                int y = Math.Min(_dragStart.Y, e.Y);
                int w = Math.Abs(e.X - _dragStart.X);
                int h = Math.Abs(e.Y - _dragStart.Y);
                _selection = new Rectangle(x, y, w, h);
                Invalidate();
                return;
            }

            if (_dragAction == DragAction.MoveSelect)
            {
                int dx = e.X - _dragStart.X;
                int dy = e.Y - _dragStart.Y;
                int nx = Math.Max(0, Math.Min(ClientSize.Width - _origSelection.Width, _origSelection.X + dx));
                int ny = Math.Max(0, Math.Min(ClientSize.Height - _origSelection.Height, _origSelection.Y + dy));
                _selection = new Rectangle(nx, ny, _origSelection.Width, _origSelection.Height);
                _mosaicDirty = true;
                _toolbarMoved = false;
                Invalidate();
                return;
            }

            if (_dragAction == DragAction.ResizeHandle)
            {
                int l = _origSelection.Left;
                int t = _origSelection.Top;
                int r = _origSelection.Right;
                int b = _origSelection.Bottom;
                int dx = e.X - _dragStart.X;
                int dy = e.Y - _dragStart.Y;

                if (_resizeHandleIndex == 0 || _resizeHandleIndex == 6 || _resizeHandleIndex == 7) l += dx;
                if (_resizeHandleIndex == 2 || _resizeHandleIndex == 3 || _resizeHandleIndex == 4) r += dx;
                if (_resizeHandleIndex == 0 || _resizeHandleIndex == 1 || _resizeHandleIndex == 2) t += dy;
                if (_resizeHandleIndex == 4 || _resizeHandleIndex == 5 || _resizeHandleIndex == 6) b += dy;

                int x1 = Math.Max(0, Math.Min(l, r));
                int y1 = Math.Max(0, Math.Min(t, b));
                int x2 = Math.Min(ClientSize.Width, Math.Max(l, r));
                int y2 = Math.Min(ClientSize.Height, Math.Max(t, b));
                _selection = new Rectangle(x1, y1, Math.Max(8, x2 - x1), Math.Max(8, y2 - y1));
                _mosaicDirty = true;
                _toolbarMoved = false;
                Invalidate();
                return;
            }

            if (_dragAction == DragAction.MoveToolbar)
            {
                _toolbarMoved = true;
                _toolbarOffset = new Point(_toolbarOffset.X + (e.X - _dragStart.X), _toolbarOffset.Y + (e.Y - _dragStart.Y));
                _dragStart = e.Location;
                Invalidate();
                return;
            }

            if (_dragAction == DragAction.DrawAnnotation && _currentItem != null)
            {
                Point clamped = new Point(
                    Math.Max(_selection.Left, Math.Min(_selection.Right, e.X)),
                    Math.Max(_selection.Top, Math.Min(_selection.Bottom, e.Y)));

                if (_currentItem is RectItem) ((RectItem)_currentItem).End = clamped;
                else if (_currentItem is EllipseItem) ((EllipseItem)_currentItem).End = clamped;
                else if (_currentItem is ArrowItem) ((ArrowItem)_currentItem).End = clamped;
                else if (_currentItem is PenItem) ((PenItem)_currentItem).Points.Add(clamped);
                else if (_currentItem is MosaicItem)
                {
                    ((MosaicItem)_currentItem).Points.Add(clamped);
                    _mosaicDirty = true;
                }
                Invalidate();
                return;
            }

            // Update cursor & toolbar hover state
            string nextHover = null;
            if (_hasSelection && _mode == CaptureMode.Annotate && _toolbarRect.Contains(e.Location))
            {
                Cursor = _gripRect.Contains(e.Location) ? Cursors.SizeAll : Cursors.Hand;
                for (int i = 0; i < _buttons.Count; i++)
                {
                    if (_buttons[i].Bounds.Contains(e.Location)) { nextHover = _buttons[i].Id; break; }
                }
            }
            else if (_hasSelection && _mode == CaptureMode.Annotate && !_subBarRect.IsEmpty && _subBarRect.Contains(e.Location))
            {
                Cursor = Cursors.Hand;
            }
            else if (_hasSelection && _activeTool == ToolType.None)
            {
                int hi = HitTestHandle(e.Location);
                if (hi == 0 || hi == 4) Cursor = Cursors.SizeNWSE;
                else if (hi == 2 || hi == 6) Cursor = Cursors.SizeNESW;
                else if (hi == 1 || hi == 5) Cursor = Cursors.SizeNS;
                else if (hi == 3 || hi == 7) Cursor = Cursors.SizeWE;
                else if (_selection.Contains(e.Location)) Cursor = Cursors.SizeAll;
                else Cursor = Cursors.Cross;
            }
            else
            {
                Cursor = Cursors.Cross;
            }

            if (nextHover != _hoverId || !_hasSelection)
            {
                _hoverId = nextHover;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (_dragAction == DragAction.NewSelect)
            {
                _dragAction = DragAction.None;
                if (_selection.Width >= 4 && _selection.Height >= 4)
                {
                    _hasSelection = true;
                    if (_mode == CaptureMode.QuickSnap)
                    {
                        ConfirmAndCopy();
                        return;
                    }
                }
                else
                {
                    _selection = Rectangle.Empty;
                }
                Invalidate();
                return;
            }

            if (_dragAction == DragAction.DrawAnnotation)
            {
                if (_currentItem != null)
                {
                    _annotations.Add(_currentItem);
                    _currentItem = null;
                    _mosaicDirty = true;
                }
                _dragAction = DragAction.None;
                Invalidate();
                return;
            }

            _dragAction = DragAction.None;
            Invalidate();
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_mode == CaptureMode.Annotate && _hasSelection && _activeTool == ToolType.None && _selection.Contains(e.Location))
            {
                ConfirmAndCopy();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (_inlineTextBox != null) { CancelInlineText(); return; }
                Close();
            }
            else if (e.KeyCode == Keys.Enter && _hasSelection && _inlineTextBox == null)
            {
                ConfirmAndCopy();
            }
            else if (e.Control && e.KeyCode == Keys.Z && _annotations.Count > 0)
            {
                _annotations.RemoveAt(_annotations.Count - 1);
                _mosaicDirty = true;
                Invalidate();
            }
            else if (e.Control && e.KeyCode == Keys.S && _hasSelection)
            {
                SaveToFile();
            }
        }

        private void HandleToolbarAction(ToolbarButtonDef btn)
        {
            if (btn.Tool != ToolType.None)
            {
                _activeTool = (_activeTool == btn.Tool) ? ToolType.None : btn.Tool;
                Invalidate();
                return;
            }

            if (btn.Id == "undo")
            {
                if (_annotations.Count > 0)
                {
                    _annotations.RemoveAt(_annotations.Count - 1);
                    _mosaicDirty = true;
                    Invalidate();
                }
            }
            else if (btn.Id == "save")
            {
                SaveToFile();
            }
            else if (btn.Id == "cancel")
            {
                Close();
            }
            else if (btn.Id == "confirm")
            {
                ConfirmAndCopy();
            }
            else if (btn.Id == "pin")
            {
                PinSelection();
            }
            else if (btn.Id == "scroll")
            {
                StartLongScroll();
            }
        }

        private Bitmap RenderFinalCrop()
        {
            CommitInlineText();
            return MosaicHelper.RenderAnnotatedCrop(_fullScreen, _selection, _annotations);
        }

        private void ConfirmAndCopy()
        {
            if (!_hasSelection && _selection.Width < 4) { Close(); return; }
            using (Bitmap crop = RenderFinalCrop())
            {
                ClipboardHelper.SetImageSafe(crop);
                if (_mode == CaptureMode.QuickSnap && SettingsStore.Current.QuickAlsoSave)
                {
                    try { SettingsStore.AutoSave(crop); } catch (Exception ex) { AppLogger.Log("Quick save failed: " + ex.Message); }
                }
            }
            ShutterSound.PlayIfEnabled(_mode == CaptureMode.QuickSnap);
            Close();
        }

        private void SaveToFile()
        {
            using (Bitmap crop = RenderFinalCrop())
            {
                TopMost = false;
                string saved = ClipboardHelper.SavePngWithDialog(crop, this);
                if (!string.IsNullOrEmpty(saved))
                {
                    ShutterSound.PlayIfEnabled(_mode == CaptureMode.QuickSnap);
                    Close();
                }
                else
                {
                    TopMost = true;
                    Activate();
                }
            }
        }

        private void PinSelection()
        {
            Bitmap crop = RenderFinalCrop();
            Point screenLoc = new Point(_virtualBounds.X + _selection.X, _virtualBounds.Y + _selection.Y);
            Close();
            PinForm pf = new PinForm(crop, screenLoc);
            crop.Dispose();
            pf.Show();
        }

        private void StartLongScroll()
        {
            Rectangle screenReg = new Rectangle(
                _virtualBounds.X + _selection.X,
                _virtualBounds.Y + _selection.Y,
                _selection.Width,
                _selection.Height);
            Close();
            LongScrollSession session = new LongScrollSession(screenReg);
            session.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(_fullScreen, 0, 0);

            // Soft rose-cocoa dim mask
            using (SolidBrush dim = new SolidBrush(Color.FromArgb(95, 30, 20, 26)))
            {
                if (_selection.Width > 0 && _selection.Height > 0)
                {
                    g.FillRectangle(dim, 0, 0, ClientSize.Width, _selection.Top);
                    g.FillRectangle(dim, 0, _selection.Bottom, ClientSize.Width, ClientSize.Height - _selection.Bottom);
                    g.FillRectangle(dim, 0, _selection.Top, _selection.Left, _selection.Height);
                    g.FillRectangle(dim, _selection.Right, _selection.Top, ClientSize.Width - _selection.Right, _selection.Height);
                }
                else
                {
                    g.FillRectangle(dim, 0, 0, ClientSize.Width, ClientSize.Height);
                }
            }

            if (_selection.Width > 1 && _selection.Height > 1)
            {
                // Draw mosaic preview if present
                EnsureMosaicPreview();
                if (_mosaicPreview != null)
                {
                    g.DrawImageUnscaled(_mosaicPreview, _selection.X, _selection.Y);
                }

                // Draw annotations clipped to selection
                Region oldClip = g.Clip;
                g.SetClip(_selection);
                for (int i = 0; i < _annotations.Count; i++)
                {
                    if (!(_annotations[i] is MosaicItem))
                        _annotations[i].Draw(g, Point.Empty);
                }
                if (_currentItem != null && !(_currentItem is MosaicItem))
                {
                    _currentItem.Draw(g, Point.Empty);
                }
                g.Clip = oldClip;

                // Selection border, handles, and live dimension badge
                ToolbarRenderer.DrawSelectionChrome(g, _selection, _badgeFont);

                if (_mode == CaptureMode.Annotate && _hasSelection && _dragAction != DragAction.NewSelect)
                {
                    UpdateToolbarLayout();
                    ToolbarRenderer.DrawToolbar(g, _toolbarRect, _buttons, _activeTool, _hoverId, _tipFont);
                    if (_activeTool != ToolType.None && !_subBarRect.IsEmpty)
                    {
                        ToolbarRenderer.DrawSubBar(g, _subBarRect, _activeTool, _sizeLevel, _activeColor, out _sizeRects, out _colorRects);
                    }
                }
            }
            else if (_mousePos != Point.Empty)
            {
                // Cute subtle pixel guide crosshair before selection starts
                using (Pen guide = new Pen(Color.FromArgb(140, 255, 183, 200), 1))
                {
                    guide.DashStyle = DashStyle.Dot;
                    g.DrawLine(guide, _mousePos.X, 0, _mousePos.X, ClientSize.Height);
                    g.DrawLine(guide, 0, _mousePos.Y, ClientSize.Width, _mousePos.Y);
                }
                string modeTag = (_mode == CaptureMode.QuickSnap) ? "速截 · 框选即复制" : "咔嚓 · 框选标记";
                PixelArt.DrawPixelBadge(g, _mousePos.X + 14, _mousePos.Y + 14, modeTag, _tipFont);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_fullScreen != null) _fullScreen.Dispose();
                if (_mosaicPreview != null) _mosaicPreview.Dispose();
                _badgeFont.Dispose();
                _tipFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
