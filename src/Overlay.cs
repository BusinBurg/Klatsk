using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Screenshoter
{
    // Одна правка на снимке
    class Shape
    {
        public Act Tool;
        public Color Color;
        public float Width;
        public List<Point> Points = new List<Point>();
        public string Text;

        Point A { get { return Points[0]; } }
        Point B { get { return Points[Points.Count - 1]; } }

        public bool IsFreehand { get { return Tool == Act.Pen || Tool == Act.Marker; } }

        public Rectangle Box
        {
            get { return Rectangle.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X) + 1, Math.Max(A.Y, B.Y) + 1); }
        }

        public bool IsEmpty
        {
            get
            {
                if (Tool == Act.Text) return Text.Trim().Length == 0;
                return !IsFreehand && Box.Width < 4 && Box.Height < 4;
            }
        }

        // Запас вокруг точек, который может занять линия или наконечник
        public int Margin { get { return (int)(Width * 5) + 14; } }

        public static Font TextFont(float width)
        {
            return new Font("Segoe UI", 14 + width * 2.2f, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public void Draw(Graphics g, Bitmap under)
        {
            g.CompositingMode = CompositingMode.SourceOver;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.None;
            using (Pen p = new Pen(Color, Width))
            using (SolidBrush b = new SolidBrush(Color))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (Tool)
                {
                    case Act.Marker:
                        p.Width = Width * 4;
                        p.Color = b.Color = Color.FromArgb(110, Color);
                        Freehand(g, p, b);
                        break;
                    case Act.Pen: Freehand(g, p, b); break;
                    case Act.Line: g.DrawLine(p, A, B); break;
                    case Act.Arrow: Arrow(g, p, b); break;
                    case Act.Rect:
                        p.LineJoin = LineJoin.Miter;
                        g.DrawRectangle(p, Box.X, Box.Y, Box.Width - 1, Box.Height - 1);
                        break;
                    case Act.Ellipse: g.DrawEllipse(p, Box.X, Box.Y, Box.Width - 1, Box.Height - 1); break;
                    case Act.Text:
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        using (Font f = TextFont(Width)) g.DrawString(Text, f, b, A, StringFormat.GenericTypographic);
                        break;
                    case Act.Blur: Mosaic(g, under); break;
                }
            }
        }

        void Freehand(Graphics g, Pen p, Brush b)
        {
            if (Points.Count < 2) g.FillEllipse(b, A.X - p.Width / 2, A.Y - p.Width / 2, p.Width, p.Width);
            else g.DrawLines(p, Points.ToArray());
        }

        void Arrow(Graphics g, Pen p, Brush b)
        {
            float dx = B.X - A.X, dy = B.Y - A.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
            if (len < 1) return;
            dx /= len; dy /= len;
            float head = Math.Min(Width * 3.5f + 8, len), half = head * 0.48f;
            PointF neck = new PointF(B.X - dx * head, B.Y - dy * head);
            p.EndCap = LineCap.Flat;
            if (len > head) g.DrawLine(p, A, new PointF(neck.X + dx * head * 0.2f, neck.Y + dy * head * 0.2f));
            g.FillPolygon(b, new PointF[] { B, new PointF(neck.X - dy * half, neck.Y + dx * half), new PointF(neck.X + dy * half, neck.Y - dx * half) });
        }

        void Mosaic(Graphics g, Bitmap under)
        {
            Rectangle r = Rectangle.Intersect(Box, new Rectangle(Point.Empty, under.Size));
            if (r.Width < 1 || r.Height < 1) return;
            int block = 8 + (int)(Width * 2);
            int w = (r.Width + block - 1) / block, h = (r.Height + block - 1) / block;
            using (Bitmap small = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                using (Graphics q = Graphics.FromImage(small))
                {
                    q.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    q.PixelOffsetMode = PixelOffsetMode.Half;
                    q.DrawImage(under, new Rectangle(0, 0, w, h), r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel, ia);
                }
                g.SmoothingMode = SmoothingMode.None;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, r, 0, 0, w, h, GraphicsUnit.Pixel, ia);
            }
        }
    }

    // Окно на рабочем столе в момент снимка
    class WinInfo
    {
        public IntPtr Handle;
        public Rectangle Bounds;   // в координатах экрана выбора
        public string Title;
        public WinInfo(IntPtr h, Rectangle b, string t) { Handle = h; Bounds = b; Title = t; }
    }

    enum StartMode { Area, Full, Window }

    // Экран выбора области и редактор
    class OverlayForm : Form
    {
        [Flags]
        enum Edge { None = 0, L = 1, T = 2, R = 4, B = 8 }
        enum Mode { None, New, Move, Resize, Draw }

        const int DimMax = 125;

        Bitmap shot, canvas, dim;     // снимок, снимок с правками, затемнённый фон
        Rectangle virt;               // весь рабочий стол в координатах экрана
        Rectangle[] monitors;         // мониторы в координатах окна
        WinInfo[] wins;               // окна сверху вниз
        WinInfo foreground;
        Settings settings;
        Rectangle sel, startSel;      // выделение (куда оно едет)
        Rectangle view;               // выделение на экране прямо сейчас
        Point start;
        Mode mode;
        Edge edge;
        ToolPanel bar;
        bool barMoved;                // панель передвинули вручную
        Font labelFont, chipFont;
        float dpi;
        bool busy, closing;
        int dimA = DimMax, flashA;

        WinInfo hoverWin;
        Rectangle hoverTo, hoverView;

        readonly object kOpen = new object(), kSel = new object(), kHover = new object(), kBar = new object(), kClose = new object();

        Act tool = Act.Area;
        List<Shape> shapes = new List<Shape>(), undone = new List<Shape>();
        Shape cur;
        TextBox input;

        public Action<string, Bitmap> Saved;
        public Action<Bitmap> Copied;

        public Rectangle Selection { get { return sel; } }
        public Rectangle Hover { get { return hoverTo; } }
        public ToolPanel Bar { get { return bar; } }
        public TextBox Input { get { return input; } }
        public int ShapeCount { get { return shapes.Count; } }
        public Act Tool { get { return tool; } }

        public OverlayForm(Bitmap screenshot, Rectangle virtualBounds, Rectangle[] screens, WinInfo[] windows, IntPtr fg, Settings s, StartMode startMode)
        {
            settings = s;
            virt = virtualBounds;
            wins = windows;
            monitors = new Rectangle[screens.Length];
            for (int i = 0; i < screens.Length; i++)
            {
                monitors[i] = screens[i];
                monitors[i].Offset(-virt.X, -virt.Y);
            }
            foreach (WinInfo w in wins) if (w.Handle == fg) foreground = w;
            if (foreground == null && wins.Length > 0) foreground = wins[0];

            shot = screenshot;
            canvas = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            Blit(shot, canvas);
            dim = new Bitmap(shot.Width, shot.Height, PixelFormat.Format32bppPArgb);
            Blit(shot, dim);
            using (Graphics g = Graphics.FromImage(dim))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(DimMax, 8, 10, 16)))
                g.FillRectangle(b, 0, 0, dim.Width, dim.Height);

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Text = L.T("app");
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Opaque, true);
            Bounds = virt;
            dpi = Native.ScaleAt(Cursor.Position);
            labelFont = Theme.Ui(13f * dpi);
            chipFont = Theme.Ui(13f * dpi, FontStyle.Bold);

            bar = new ToolPanel(settings);
            bar.Clicked += Do;
            bar.ColorPicked += SetColor;
            bar.MoreColors += PickColor;
            bar.LevelPicked += SetLevel;
            bar.Dragged += DragBar;
            bar.Visible = false;
            Controls.Add(bar);

            if (startMode == StartMode.Full) sel = MonitorAt(MousePos());
            else if (startMode == StartMode.Window) sel = foreground != null ? foreground.Bounds : MonitorAt(MousePos());
            view = sel;
            if (Anim.Enabled) dimA = 0;
            PlaceBar();
        }

        static void Blit(Bitmap from, Bitmap to)
        {
            Rectangle r = new Rectangle(Point.Empty, from.Size);
            using (Graphics g = Graphics.FromImage(to))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(from, r, r, GraphicsUnit.Pixel);
            }
        }

        // Снимает все мониторы, запоминает окна и создаёт экран выбора
        public static OverlayForm TakeShot(Settings s, StartMode m)
        {
            IntPtr fg = Native.GetForegroundWindow();
            Rectangle v = SystemInformation.VirtualScreen;
            WinInfo[] w = Native.VisibleWindows(v);
            Bitmap bmp = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(v.Location, Point.Empty, v.Size, CopyPixelOperation.SourceCopy);
            Screen[] all = Screen.AllScreens;
            Rectangle[] r = new Rectangle[all.Length];
            for (int i = 0; i < all.Length; i++) r[i] = all[i].Bounds;
            return new OverlayForm(bmp, v, r, w, fg, s, m);
        }

        protected override void SetBoundsCore(int x, int y, int w, int h, BoundsSpecified sp)
        {
            // Окно всегда точно накрывает рабочий стол
            base.SetBoundsCore(virt.X, virt.Y, virt.Width, virt.Height, BoundsSpecified.All);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetForegroundWindow(Handle);
            Activate();
            // экран плавно темнеет, выделенное остаётся ярким
            Anim.Run(kOpen, 220, delegate(float t) { dimA = (int)(DimMax * Anim.Out(t)); Invalidate(); }, null);
            UpdateHover(MousePos());
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (object k in new object[] { kOpen, kSel, kHover, kBar, kClose }) Anim.Stop(k);
            base.OnFormClosed(e);
        }

        Point MousePos() { Point p = Cursor.Position; return new Point(p.X - virt.X, p.Y - virt.Y); }

        Rectangle MonitorAt(Point p)
        {
            foreach (Rectangle m in monitors) if (m.Contains(p)) return m;
            return monitors[0];
        }

        WinInfo WindowAt(Point p)
        {
            foreach (WinInfo w in wins) if (w.Bounds.Contains(p)) return w;
            return null;
        }

        static Point Center(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }
        bool HasSel { get { return sel.Width > 0 && sel.Height > 0; } }
        float LineWidth { get { return (float)Math.Round(new float[] { 2.5f, 5f, 10f }[settings.Level] * dpi); } }
        Rectangle Clamp(Rectangle r) { return Rectangle.Intersect(r, new Rectangle(Point.Empty, virt.Size)); }

        // ---------- отрисовка ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingMode = CompositingMode.SourceCopy;
            Rectangle c = e.ClipRectangle;
            if (dimA >= DimMax) g.DrawImage(dim, c, c, GraphicsUnit.Pixel);
            else
            {
                g.DrawImage(shot, c, c, GraphicsUnit.Pixel);
                g.CompositingMode = CompositingMode.SourceOver;
                if (dimA > 0)
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(dimA, 8, 10, 16))) g.FillRectangle(b, c);
                g.CompositingMode = CompositingMode.SourceCopy;
            }

            bool hoverOn = HoverOn && !hoverView.IsEmpty;
            Rectangle litArea = view.Width > 0 && view.Height > 0 ? view : hoverOn ? hoverView : Rectangle.Empty;
            Rectangle lit = Rectangle.Intersect(c, litArea);
            if (lit.Width > 0 && lit.Height > 0)
            {
                g.DrawImage(canvas, lit, lit, GraphicsUnit.Pixel);
                if (cur != null)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(lit, CombineMode.Intersect);
                    cur.Draw(g, canvas);
                    g.Restore(st);
                }
            }

            g.CompositingMode = CompositingMode.SourceOver;
            g.PixelOffsetMode = PixelOffsetMode.None;
            if (flashA > 0 && !view.IsEmpty)
                using (SolidBrush b = new SolidBrush(Color.FromArgb(flashA, 255, 255, 255))) g.FillRectangle(b, Rectangle.Intersect(c, view));

            if (hoverOn) DrawHover(g);
            if (!view.IsEmpty && !closing) DrawSelection(g);
        }

        void DrawSelection(Graphics g)
        {
            Color accent = Color.FromArgb(0, 140, 255);
            using (Pen p = new Pen(accent)) g.DrawRectangle(p, view.X, view.Y, view.Width - 1, view.Height - 1);
            if (mode != Mode.New)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(accent))
                    foreach (Point h in Handles(view))
                    {
                        g.FillEllipse(Brushes.White, h.X - 5, h.Y - 5, 10, 10);
                        g.FillEllipse(b, h.X - 3.5f, h.Y - 3.5f, 7, 7);
                    }
            }
            Rectangle lr = LabelRect(view);
            Theme.Fill(g, lr, 5 * dpi, Color.FromArgb(225, 24, 25, 30));
            Theme.Draw(g, SizeText(view), labelFont, lr, Color.White, Theme.Center);
        }

        void DrawHover(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.None;
            Rectangle r = hoverView;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(HasSel ? 34 : 14, 0, 140, 255))) g.FillRectangle(b, r);
            using (Pen p = new Pen(Color.FromArgb(0, 140, 255), 2)) g.DrawRectangle(p, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
            Rectangle chip = HoverChip(r);
            if (chip.IsEmpty) return;
            Theme.Fill(g, chip, 6 * dpi, Color.FromArgb(235, 24, 25, 30));
            int gw = (int)(22 * dpi);
            using (Font gf = Theme.Icons(13 * dpi))
                Theme.Draw(g, "", gf, new Rectangle(chip.X + (int)(6 * dpi), chip.Y, gw, chip.Height), Theme.AccentHot, Theme.Center);
            Theme.Draw(g, ChipText(), chipFont, new Rectangle(chip.X + gw + (int)(8 * dpi), chip.Y, chip.Width - gw - (int)(16 * dpi), chip.Height), Color.White, Theme.Left);
        }

        string ChipText()
        {
            string t = hoverWin == null ? "" : hoverWin.Title;
            if (t.Length > 48) t = t.Substring(0, 47) + "…";
            return t + "  ·  " + L.T("ov.Chip");
        }

        Rectangle HoverChip(Rectangle r)
        {
            if (r.IsEmpty) return Rectangle.Empty;
            Size t = TextRenderer.MeasureText(ChipText(), chipFont);
            int h = (int)(30 * dpi), w = Math.Min(t.Width + (int)(44 * dpi), Math.Max(r.Width - (int)(16 * dpi), (int)(120 * dpi)));
            Rectangle m = MonitorAt(Center(r));
            int x = Math.Max(m.X + 8, r.X + (int)(10 * dpi)), y = Math.Max(m.Y + 8, r.Y + (int)(10 * dpi));
            return new Rectangle(x, y, w, h);
        }

        string SizeText(Rectangle r) { return r.Width + " × " + r.Height; }

        Rectangle LabelRect(Rectangle s)
        {
            Size t = TextRenderer.MeasureText(SizeText(s), labelFont, Size.Empty, TextFormatFlags.NoPadding);
            Rectangle m = MonitorAt(Center(s));
            Rectangle r = new Rectangle(s.X, 0, t.Width + 16, t.Height + 8);
            r.Y = s.Y - r.Height - 8;
            if (r.Y < m.Y) r.Y = s.Y + 8;
            if (r.X < m.X + 2) r.X = s.Y - r.Height - 8 < m.Y ? m.X + 8 : m.X + 2;
            if (r.Y == s.Y + 8 && r.X == s.X) r.X += 8;
            return r;
        }

        static Point[] Handles(Rectangle s)
        {
            int l = s.X, r = s.Right - 1, t = s.Y, b = s.Bottom - 1, cx = (l + r) / 2, cy = (t + b) / 2;
            return new Point[] { new Point(l, t), new Point(cx, t), new Point(r, t), new Point(r, cy),
                new Point(r, b), new Point(cx, b), new Point(l, b), new Point(l, cy) };
        }

        Rectangle DirtyOf(Rectangle s)
        {
            if (s.Width <= 0 || s.Height <= 0) return Rectangle.Empty;
            return Rectangle.Union(Rectangle.Inflate(s, 8, 8), Rectangle.Inflate(LabelRect(s), 2, 2));
        }

        void InvalidateView() { Rectangle d = DirtyOf(view); if (!d.IsEmpty) Invalidate(d); }

        void SetSel(Rectangle r)
        {
            Anim.Stop(kSel);
            HideHover();
            InvalidateView();
            sel = view = Clamp(r);
            InvalidateView();
        }

        // Выделение плавно перетекает из прежнего места в новое
        void AnimateSel(Rectangle r, Rectangle from)
        {
            HideHover();
            sel = Clamp(r);
            if (from.IsEmpty || !Anim.Enabled) { SetSel(sel); return; }
            Rectangle a = from, b = sel;
            Anim.Run(kSel, 230, delegate(float t)
            {
                InvalidateView();
                view = Anim.Lerp(a, b, Anim.Out(t));
                InvalidateView();
            }, null);
        }

        void ClearSel()
        {
            SetSel(Rectangle.Empty);
            barMoved = false;
            tool = Act.Area;
        }

        // ---------- подсветка окна под курсором ----------

        bool HoverOn
        {
            get { return tool == Act.Area && mode == Mode.None && !closing && input == null && (!HasSel || IsWholeMonitor(sel)); }
        }

        void InvalidateHover()
        {
            if (hoverView.IsEmpty) return;
            Invalidate(Rectangle.Union(Rectangle.Inflate(hoverView, 4, 4), Rectangle.Inflate(HoverChip(hoverView), 2, 2)));
        }

        void HideHover()
        {
            if (hoverView.IsEmpty && hoverTo.IsEmpty) return;
            Anim.Stop(kHover);
            InvalidateHover();
            hoverView = hoverTo = Rectangle.Empty;
            hoverWin = null;
        }

        void UpdateHover(Point p)
        {
            WinInfo w = HoverOn ? WindowAt(p) : null;
            Rectangle target = w == null ? Rectangle.Empty : w.Bounds;
            if (target == hoverTo && w == hoverWin) return;
            if (target.IsEmpty) { HideHover(); return; }
            Rectangle from = hoverView;
            InvalidateHover();
            hoverWin = w;
            hoverTo = target;
            if (from.IsEmpty || !Anim.Enabled)
            {
                Anim.Stop(kHover);
                hoverView = target;
                InvalidateHover();
                return;
            }
            Anim.Run(kHover, 160, delegate(float t)
            {
                InvalidateHover();
                hoverView = Anim.Lerp(from, target, Anim.Out(t));
                InvalidateHover();
            }, null);
        }

        void SelectWindow(WinInfo w)
        {
            if (w == null) return;
            Rectangle from = !hoverView.IsEmpty ? hoverView : !view.IsEmpty ? view : new Rectangle(Center(w.Bounds), new Size(1, 1));
            mode = Mode.None;
            tool = Act.Area;
            barMoved = false;
            AnimateSel(w.Bounds, from);
            PlaceBar();
            UpdateCursor(MousePos());
        }

        // ---------- панель ----------

        void PlaceBar()
        {
            Rectangle m = MonitorAt(HasSel ? Center(sel) : MousePos());
            Point onScreen = new Point(m.X + virt.X + m.Width / 2, m.Y + virt.Y + m.Height / 2);
            float k = Native.ScaleAt(onScreen);
            bar.Setup(HasSel, k);
            UpdateBar();
            int gap = (int)(10 * k), x, y;
            if (!HasSel)
            {
                x = m.X + (m.Width - bar.Width) / 2;
                y = m.Y + (int)(24 * k);
            }
            else if (barMoved) { x = bar.Left; y = bar.Top; }
            else
            {
                x = sel.Right - bar.Width;
                y = sel.Bottom + gap;
                if (y + bar.Height > m.Bottom) y = sel.Y - gap - bar.Height;
                if (y < m.Y) y = Math.Min(sel.Bottom, m.Bottom) - gap - bar.Height;   // внутри выделения
            }
            x = Math.Max(m.X + gap, Math.Min(x, m.Right - bar.Width - gap));
            y = Math.Max(m.Y, Math.Min(y, m.Bottom - bar.Height));

            if (!bar.Visible && Anim.Enabled && !closing)
            {
                // панель всплывает снизу
                int fromY = y + (int)(14 * k), toY = y, fx = x;
                bar.Location = new Point(fx, fromY);
                bar.Visible = true;
                Anim.Run(kBar, 240, delegate(float t) { bar.Location = new Point(fx, fromY + (int)((toY - fromY) * Anim.Out(t))); }, null);
            }
            else
            {
                Anim.Stop(kBar);
                bar.Location = new Point(x, y);
                bar.Visible = !closing;
            }
        }

        void HideBar()
        {
            Anim.Stop(kBar);
            bar.Visible = false;
        }

        void DragBar(int dx, int dy)
        {
            barMoved = true;
            Anim.Stop(kBar);
            bar.Location = new Point(bar.Left + dx, bar.Top + dy);
            PlaceBar();
            Update();
        }

        void UpdateBar() { bar.SetState(tool, shapes.Count > 0, undone.Count > 0); }

        // ---------- мышь ----------

        Edge EdgeAt(Point p)
        {
            if (!HasSel) return Edge.None;
            const int d = 6;
            if (!Rectangle.Inflate(sel, d, d).Contains(p)) return Edge.None;
            if (tool != Act.Area && sel.Contains(p)) return Edge.None;   // внутри рисуем
            Edge e = Edge.None;
            if (Math.Abs(p.X - sel.X) <= d) e |= Edge.L;
            else if (Math.Abs(p.X - sel.Right + 1) <= d) e |= Edge.R;
            if (Math.Abs(p.Y - sel.Y) <= d) e |= Edge.T;
            else if (Math.Abs(p.Y - sel.Bottom + 1) <= d) e |= Edge.B;
            return e;
        }

        void UpdateCursor(Point p)
        {
            Edge e = EdgeAt(p);
            if (e == (Edge.L | Edge.T) || e == (Edge.R | Edge.B)) Cursor = Cursors.SizeNWSE;
            else if (e == (Edge.R | Edge.T) || e == (Edge.L | Edge.B)) Cursor = Cursors.SizeNESW;
            else if ((e & (Edge.L | Edge.R)) != 0) Cursor = Cursors.SizeWE;
            else if ((e & (Edge.T | Edge.B)) != 0) Cursor = Cursors.SizeNS;
            else if (tool != Act.Area) Cursor = !sel.Contains(p) ? Cursors.Default : tool == Act.Text ? Cursors.IBeam : Cursors.Cross;
            else if (HasSel && sel.Contains(p) && !IsWholeMonitor(sel)) Cursor = Cursors.SizeAll;
            else Cursor = Cursors.Cross;
        }

        // Если выделен весь экран, двигать его некуда — внутри рисуем новую область
        bool IsWholeMonitor(Rectangle r)
        {
            if (r.Size == virt.Size) return true;
            foreach (Rectangle m in monitors) if (m == r) return true;
            return false;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (closing) return;
            if (e.Button == MouseButtons.Right) { RightClick(e.Location); return; }
            if (e.Button != MouseButtons.Left) return;
            bool wasTyping = input != null;
            CommitText();
            if (e.Clicks == 2 && tool == Act.Area)
            {
                if (HasSel && sel.Contains(e.Location) && !IsWholeMonitor(sel))
                {
                    if (settings.DoubleClick != Act.None) { Do(settings.DoubleClick); return; }
                }
                else
                {
                    // Двойной щелчок по окну выделяет его целиком
                    WinInfo w = WindowAt(e.Location);
                    if (w != null)
                    {
                        if (startSel.Contains(e.Location) && IsWholeMonitor(startSel) && sel.IsEmpty) SetSel(startSel);
                        SelectWindow(w);
                        return;
                    }
                }
            }
            start = e.Location;
            startSel = sel;
            edge = EdgeAt(e.Location);
            if (edge != Edge.None) mode = Mode.Resize;
            else if (tool != Act.Area)
            {
                if (!sel.Contains(e.Location)) return;
                if (tool == Act.Text) { if (!wasTyping) BeginText(e.Location); return; }
                mode = Mode.Draw;
                cur = NewShape(e.Location);
                InvalidateCur();
                return;   // панель при рисовании не прячем
            }
            else if (HasSel && sel.Contains(e.Location) && !IsWholeMonitor(sel)) mode = Mode.Move;
            else mode = Mode.New;
            HideHover();
            if (mode == Mode.New) SetSel(Rectangle.Empty);
            HideBar();
        }

        void RightClick(Point p)
        {
            if (input != null) { CancelText(); return; }
            if (mode == Mode.Draw) { CancelDraw(); return; }
            if (settings.RightClick != Act.Reset) { Do(settings.RightClick); return; }
            mode = Mode.None;
            if (tool != Act.Area) SetTool(Act.Area);
            else if (HasSel) { ClearSel(); PlaceBar(); UpdateHover(p); }
            else { CloseAnimated(false); return; }
            UpdateCursor(p);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (closing) return;
            if (mode == Mode.None) { UpdateCursor(e.Location); UpdateHover(e.Location); return; }
            int dx = e.X - start.X, dy = e.Y - start.Y;
            if (mode == Mode.Draw) DrawTo(e.Location);
            else if (mode == Mode.New) SetSel(Span(start.X, start.Y, e.X, e.Y));
            else if (mode == Mode.Move)
            {
                Rectangle r = startSel;
                r.X = Math.Max(0, Math.Min(r.X + dx, virt.Width - r.Width));
                r.Y = Math.Max(0, Math.Min(r.Y + dy, virt.Height - r.Height));
                SetSel(r);
            }
            else
            {
                int l = startSel.X, t = startSel.Y, r = startSel.Right - 1, b = startSel.Bottom - 1;
                if ((edge & Edge.L) != 0) l += dx;
                if ((edge & Edge.R) != 0) r += dx;
                if ((edge & Edge.T) != 0) t += dy;
                if ((edge & Edge.B) != 0) b += dy;
                SetSel(Span(l, t, r, b));
            }
        }

        static Rectangle Span(int x1, int y1, int x2, int y2)
        {
            return Rectangle.FromLTRB(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2) + 1, Math.Max(y1, y2) + 1);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || mode == Mode.None || closing) return;
            if (mode == Mode.Draw)
            {
                Shape s = cur;
                CancelDraw();
                AddShape(s);
                return;
            }
            bool click = mode == Mode.New && sel.Width < 4 && sel.Height < 4;
            mode = Mode.None;
            // Щелчок внутри полного экрана выделение не сбрасывает
            if (click && startSel.Contains(start)) SetSel(startSel);
            else if (click) ClearSel();
            else InvalidateView();
            PlaceBar();
            UpdateCursor(e.Location);
            UpdateHover(e.Location);
        }

        // ---------- правки ----------

        Shape NewShape(Point p)
        {
            Shape s = new Shape();
            s.Tool = tool;
            s.Color = settings.Color;
            s.Width = LineWidth;
            s.Points.Add(p);
            return s;
        }

        void InvalidateCur()
        {
            if (cur == null) return;
            Rectangle r = cur.Box;
            if (cur.IsFreehand)
                foreach (Point p in cur.Points) r = Rectangle.Union(r, new Rectangle(p, new Size(1, 1)));
            Invalidate(Rectangle.Inflate(r, cur.Margin, cur.Margin));
        }

        void CancelDraw()
        {
            InvalidateCur();
            cur = null;
            mode = Mode.None;
        }

        void DrawTo(Point p)
        {
            if (cur.IsFreehand)
            {
                Point last = cur.Points[cur.Points.Count - 1];
                if (last == p) return;
                cur.Points.Add(p);
                Invalidate(Rectangle.Inflate(Span(last.X, last.Y, p.X, p.Y), cur.Margin, cur.Margin));
                return;
            }
            InvalidateCur();
            Point a = cur.Points[0];
            if ((Control.ModifierKeys & Keys.Shift) != 0) p = Straight(a, p, cur.Tool);
            if (cur.Points.Count == 1) cur.Points.Add(p); else cur.Points[1] = p;
            InvalidateCur();
        }

        // Shift: квадрат, круг или линия под углом, кратным 45°
        static Point Straight(Point a, Point p, Act t)
        {
            int dx = p.X - a.X, dy = p.Y - a.Y;
            if (t == Act.Line || t == Act.Arrow)
            {
                double ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4), len = Math.Sqrt(dx * dx + dy * dy);
                return new Point(a.X + (int)Math.Round(Math.Cos(ang) * len), a.Y + (int)Math.Round(Math.Sin(ang) * len));
            }
            int d = Math.Max(Math.Abs(dx), Math.Abs(dy));
            return new Point(a.X + (dx < 0 ? -d : d), a.Y + (dy < 0 ? -d : d));
        }

        void AddShape(Shape s)
        {
            if (s == null || s.IsEmpty) return;
            shapes.Add(s);
            undone.Clear();
            using (Graphics g = Graphics.FromImage(canvas)) s.Draw(g, canvas);
            Invalidate(sel);
            UpdateBar();
        }

        void Undo(bool back)
        {
            List<Shape> from = back ? shapes : undone, to = back ? undone : shapes;
            if (from.Count == 0) return;
            Shape s = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(s);
            if (back) Blit(shot, canvas);
            using (Graphics g = Graphics.FromImage(canvas))
            {
                if (back) foreach (Shape x in shapes) x.Draw(g, canvas);
                else s.Draw(g, canvas);
            }
            Invalidate(sel);
            UpdateBar();
        }

        void SetTool(Act t)
        {
            tool = t;
            if (t != Act.Area) HideHover();
            UpdateBar();
            UpdateCursor(MousePos());
        }

        void SetColor(Color c)
        {
            settings.Color = Color.FromArgb(255, c);
            settings.Save();
            if (input != null) StyleInput();
            UpdateBar();
        }

        void PickColor()
        {
            using (ColorDialog d = new ColorDialog())
            {
                d.Color = settings.Color;
                d.FullOpen = true;
                if (d.ShowDialog(this) == DialogResult.OK) SetColor(d.Color);
            }
        }

        void SetLevel(int n)
        {
            settings.Level = n;
            settings.Save();
            if (input != null) StyleInput();
            UpdateBar();
        }

        // ---------- ввод текста ----------

        void BeginText(Point p)
        {
            input = new TextBox();
            input.Multiline = true;
            input.WordWrap = false;
            input.BorderStyle = BorderStyle.None;
            input.Location = p;
            input.TextChanged += delegate { SizeInput(); };
            StyleInput();
            Controls.Add(input);
            StyleInput();
            bar.BringToFront();
            input.Focus();
        }

        void StyleInput()
        {
            input.ForeColor = settings.Color;
            input.BackColor = settings.Color.GetBrightness() > 0.6f ? Color.FromArgb(50, 50, 54) : Color.White;
            input.Font = Shape.TextFont(LineWidth);
            if (input.IsHandleCreated) Native.SendMessage(input.Handle, 0xD3, (IntPtr)3, IntPtr.Zero);   // без полей по бокам
            SizeInput();
        }

        void SizeInput()
        {
            if (input == null) return;
            Size t = TextRenderer.MeasureText(input.Text + "W", input.Font, Size.Empty, TextFormatFlags.NoPadding);
            int lines = Math.Max(1, input.Lines.Length);
            input.Size = new Size(t.Width + input.Font.Height, input.Font.Height * lines + 4);
        }

        void CancelText()
        {
            if (input == null) return;
            TextBox t = input;
            input = null;
            Controls.Remove(t);
            t.Dispose();
            ActiveControl = null;
            Focus();
        }

        void CommitText()
        {
            if (input == null) return;
            Shape s = new Shape();
            s.Tool = Act.Text;
            s.Color = settings.Color;
            s.Width = LineWidth;
            s.Text = input.Text.Replace("\r\n", "\n");
            s.Points.Add(input.Location);
            CancelText();
            AddShape(s);
        }

        // ---------- клавиатура ----------

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (closing) return true;
            if (input != null)
            {
                // Пока вводится текст, буквы и сочетания принадлежат полю ввода
                if (k == Keys.Escape) { CancelText(); return true; }
                if (k == Keys.Enter) { CommitText(); return true; }
                return base.ProcessCmdKey(ref msg, k);
            }
            return HandleKey(k) || base.ProcessCmdKey(ref msg, k);
        }

        public bool HandleKey(Keys k)
        {
            Act a = settings.ActFor(k);
            if (a == Act.None && k == Keys.Enter) a = Act.Copy;
            if (a == Act.Close && tool != Act.Area)
            {
                // Первое нажатие только откладывает инструмент, чтобы не потерять правки
                CancelDraw();
                SetTool(Act.Area);
                return true;
            }
            if (a != Act.None) { Do(a); return true; }
            int step = (k & Keys.Shift) != 0 ? 10 : 1;
            switch (k & ~Keys.Shift)
            {
                case Keys.Left: Nudge(-step, 0); return true;
                case Keys.Right: Nudge(step, 0); return true;
                case Keys.Up: Nudge(0, -step); return true;
                case Keys.Down: Nudge(0, step); return true;
            }
            return false;
        }

        void Nudge(int dx, int dy)
        {
            if (!HasSel || mode != Mode.None) return;
            Rectangle r = sel;
            r.X = Math.Max(0, Math.Min(r.X + dx, virt.Width - r.Width));
            r.Y = Math.Max(0, Math.Min(r.Y + dy, virt.Height - r.Height));
            SetSel(r);
            PlaceBar();
        }

        // ---------- действия ----------

        public void Do(Act a)
        {
            if (busy || closing) return;
            if (a == Act.Close) { CloseAnimated(false); return; }
            if (mode != Mode.None)
            {
                CancelDraw();
                Invalidate();
                PlaceBar();
            }
            CommitText();
            if (a == Act.Full) { SelectFull(); return; }
            if (a == Act.Window)
            {
                Point p = MousePos();
                WinInfo w = bar.Visible && bar.Bounds.Contains(p) ? foreground : WindowAt(p);
                SelectWindow(w != null ? w : foreground);
                return;
            }
            if (!HasSel) return;
            if (ActInfo.IsTool(a)) { SetTool(a); return; }
            if (a == Act.Undo || a == Act.Redo) { Undo(a == Act.Undo); return; }
            busy = true;
            try
            {
                if (a == Act.Copy) Copy();
                else if (a == Act.Save) SaveToFolder();
                else if (a == Act.SaveAs) SaveAs();
            }
            finally { busy = false; }
        }

        void SelectFull()
        {
            Rectangle m = MonitorAt(HasSel ? Center(sel) : MousePos());
            Rectangle target = sel == m ? new Rectangle(Point.Empty, virt.Size) : m;
            barMoved = false;
            AnimateSel(target, !view.IsEmpty ? view : !hoverView.IsEmpty ? hoverView : new Rectangle(MousePos(), new Size(1, 1)));
            PlaceBar();
        }

        // Экран светлеет обратно, снимок вспыхивает — и окно закрывается
        void CloseAnimated(bool flash)
        {
            if (closing) return;
            CancelText();
            closing = true;
            HideBar();
            HideHover();
            Anim.Stop(kOpen);
            Anim.Stop(kSel);
            view = sel;
            if (!Anim.Enabled) { Close(); return; }
            int from = dimA;
            Anim.Run(kClose, flash ? 300 : 180, delegate(float t)
            {
                dimA = (int)(from * (1 - Anim.Out(t)));
                flashA = flash ? (int)(170 * (1 - t) * (1 - t)) : 0;
                Invalidate();
            }, delegate { Close(); });
        }

        public Bitmap Crop()
        {
            Bitmap b = new Bitmap(sel.Width, sel.Height, PixelFormat.Format24bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(canvas, new Rectangle(0, 0, b.Width, b.Height), sel, GraphicsUnit.Pixel);
            }
            return b;
        }

        void Copy()
        {
            using (Bitmap b = Crop())
            {
                try
                {
                    DataObject d = new DataObject();
                    d.SetImage(b);
                    Clipboard.SetDataObject(d, true, 10, 50);
                }
                catch (ExternalException)
                {
                    Error(L.T("ov.ClipBusy"));
                    return;
                }
                if (Copied != null) Copied(b);
            }
            CloseAnimated(true);
        }

        static string NewName() { return L.T("ov.File") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"); }

        void SaveToFolder()
        {
            try
            {
                string dir = settings.SaveFolder;
                Directory.CreateDirectory(dir);
                string name = NewName(), path = Path.Combine(dir, name + ".png");
                for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, name + " (" + i + ").png");
                Write(path);
                Finish(path);
            }
            catch (Exception ex) { Error(L.F("ov.SaveFail", ex.Message) + "\n\n" + L.T("ov.SaveFailHint")); }
        }

        void SaveAs()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = L.T("ov.SaveTitle");
                d.Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg";
                d.DefaultExt = "png";
                d.FileName = NewName();
                d.InitialDirectory = Directory.Exists(settings.LastSaveAs) ? settings.LastSaveAs : settings.SaveFolder;
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    Write(d.FileName);
                    settings.LastSaveAs = Path.GetDirectoryName(d.FileName);
                    settings.Save();
                    Finish(d.FileName);
                }
                catch (Exception ex) { Error(L.F("ov.SaveFail", ex.Message)); }
            }
        }

        void Write(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            using (Bitmap b = Crop())
            using (MemoryStream ms = new MemoryStream())
            {
                if (ext == ".jpg" || ext == ".jpeg")
                {
                    using (EncoderParameters ep = new EncoderParameters(1))
                    {
                        ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                        foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
                            if (c.FormatID == ImageFormat.Jpeg.Guid) { b.Save(ms, c, ep); break; }
                    }
                }
                else b.Save(ms, ImageFormat.Png);
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        void Finish(string path)
        {
            if (Saved != null)
                using (Bitmap b = Crop()) Saved(path, b);
            CloseAnimated(true);
        }

        void Error(string t) { MessageBox.Show(this, t, L.T("app"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                shot.Dispose();
                canvas.Dispose();
                dim.Dispose();
                labelFont.Dispose();
                chipFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
