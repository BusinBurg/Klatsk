using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Platform.Storage;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;

namespace Screenshoter
{
    // Экран выбора области и редактор на одном мониторе.
    // Вся логика работает в пикселях снимка; на экран они выводятся с масштабом K.
    class OverlayView : Canvas
    {
        [Flags] enum Edge { None = 0, L = 1, T = 2, R = 4, B = 8 }
        enum Mode { None, New, Move, Resize, Draw }

        const int DimMax = 125;
        static readonly Color AccentSel = Color.FromRgb(0, 140, 255);

        readonly SKBitmap shot, canvas;
        readonly object sync = new object();
        readonly PixelRect full;
        readonly WinInfo[] wins;
        readonly WinInfo foreground;
        readonly Settings settings;
        readonly OverlaySession session;
        PixelRect sel, startSel, view;
        PixelPoint start, mouse;
        Mode mode;
        Edge edge;
        readonly ToolPanel bar;
        bool barMoved, barShown;
        Point barAt;
        bool busy, closing, released;
        int dimA = DimMax, flashA;

        WinInfo hoverWin;
        PixelRect hoverTo, hoverView;

        readonly object kOpen = new object(), kSel = new object(), kHover = new object(), kBar = new object(), kClose = new object();

        Act tool = Act.Area;
        readonly List<Shape> shapes = new List<Shape>(), undone = new List<Shape>();
        Shape cur;
        TextBox input;
        PixelPoint inputAt;

        public PixelRect Selection => sel;
        public PixelRect Hover => hoverTo;
        public ToolPanel Bar => bar;
        public TextBox Input => input;
        public int ShapeCount => shapes.Count;
        public Act Tool => tool;
        public bool Closing => closing;
        public bool BarVisible => bar.IsVisible;
        public SKBitmap Edited => canvas;

        public OverlayView(OverlaySession s, Monitor m, WinInfo[] windows, long fg, PixelPoint cursor, StartMode startMode, bool active)
        {
            session = s;
            settings = s.Settings;
            shot = m.Shot;
            canvas = shot.Copy();
            full = new PixelRect(0, 0, shot.Width, shot.Height);

            // Окна этого монитора в пикселях снимка
            List<WinInfo> list = new List<WinInfo>();
            foreach (WinInfo w in windows)
            {
                PixelRect r = m.ToShot(w.Bounds);
                if (r.Width >= 24 && r.Height >= 24) list.Add(new WinInfo(w.Id, r, w.Title));
            }
            wins = list.ToArray();
            foreach (WinInfo w in wins) if (w.Id == fg) foreground = w;
            if (foreground == null && wins.Length > 0 && active) foreground = wins[0];

            mouse = m.Contains(cursor)
                ? new PixelPoint((int)((cursor.X - m.Bounds.X) * m.PixelsPerUnit), (int)((cursor.Y - m.Bounds.Y) * m.PixelsPerUnit))
                : Geo.Center(full);

            Focusable = true;
            ClipToBounds = true;
            Background = Brushes.Transparent;   // иначе мышь проходит насквозь
            Cursor = Cursors.Get(StandardCursorType.Cross);

            surface = new Surface(this);
            Children.Add(surface);
            bar = new ToolPanel(settings, s.CanListWindows);
            bar.Clicked += Do;
            bar.ColorPicked += SetColor;
            bar.MoreColors += PickColor;
            bar.LevelPicked += SetLevel;
            bar.Dragged += DragBar;
            bar.IsVisible = false;
            Children.Add(bar);

            if (active)
            {
                if (startMode == StartMode.Full) sel = full;
                else if (startMode == StartMode.Window) sel = foreground != null ? foreground.Bounds : full;
            }
            view = sel;
            if (Anim.Enabled) dimA = 0;
        }

        // Пикселей снимка на единицу интерфейса
        public double K => Bounds.Width > 0 ? shot.Width / Bounds.Width : 1;

        PixelPoint Px(Point p) { double k = K; return new PixelPoint((int)Math.Floor(p.X * k), (int)Math.Floor(p.Y * k)); }
        Rect Dip(PixelRect r) { double k = K; return new Rect(r.X / k, r.Y / k, r.Width / k, r.Height / k); }

        bool HasSel => sel.Width > 0 && sel.Height > 0;
        float LineWidth => (float)Math.Round(new[] { 2.5f, 5f, 10f }[settings.Level] * K);
        PixelRect Clamp(PixelRect r) { return Geo.Intersect(r, full); }

        // Вызывается окном после первого показа
        public void Opened()
        {
            Anim.Run(kOpen, 220, t => { dimA = (int)(DimMax * Anim.Out(t)); Redraw(); }, null);
            PlaceBar();
            UpdateHover(mouse);
            Focus();
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            surface.Width = finalSize.Width;
            surface.Height = finalSize.Height;
            Size s = base.ArrangeOverride(finalSize);
            if (!barShown && finalSize.Width > 0) { barShown = true; PlaceBar(); }
            return s;
        }

        // ---------- отрисовка ----------

        // Снимок, затемнение и правки рисуются прямо в Skia
        sealed class Layer : ICustomDrawOperation
        {
            readonly OverlayView v;
            readonly int dim;
            readonly PixelRect lit;
            readonly Shape cur;
            public Rect Bounds { get; }
            public Layer(OverlayView view, int dimA, PixelRect litArea, Shape current)
            {
                v = view; dim = dimA; lit = litArea; cur = current;
                Bounds = new Rect(0, 0, view.shot.Width, view.shot.Height);
            }
            public void Dispose() { }
            public bool HitTest(Point p) { return false; }
            public bool Equals(ICustomDrawOperation other) { return false; }

            public void Render(ImmediateDrawingContext context)
            {
                ISkiaSharpApiLeaseFeature f = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
                if (f == null) return;
                using (ISkiaSharpApiLease lease = f.Lease())
                {
                    SKCanvas c = lease.SkCanvas;
                    lock (v.sync)
                    {
                        if (v.released) return;
                        using (SKPaint p = new SKPaint { FilterQuality = SKFilterQuality.None, IsAntialias = false })
                        {
                            c.DrawBitmap(v.shot, 0, 0, p);
                            if (dim > 0)
                            {
                                p.Color = new SKColor(8, 10, 16, (byte)dim);
                                c.DrawRect(0, 0, v.shot.Width, v.shot.Height, p);
                            }
                            if (!Geo.IsEmpty(lit))
                            {
                                SKRect r = Geo.Sk(lit);
                                c.DrawBitmap(v.canvas, r, r, new SKPaint { FilterQuality = SKFilterQuality.None });
                                if (cur != null)
                                {
                                    c.Save();
                                    c.ClipRect(r);
                                    cur.Draw(c, v.canvas);
                                    c.Restore();
                                }
                            }
                        }
                    }
                }
            }
        }

        // Panel.Render нельзя переопределить, поэтому рисует отдельный слой под панелью
        sealed class Surface : Control
        {
            readonly OverlayView owner;
            public Surface(OverlayView o) { owner = o; }
            public override void Render(DrawingContext ctx) { owner.Paint(ctx); }
        }

        readonly Surface surface;
        void Redraw() { surface.InvalidateVisual(); }

        void Paint(DrawingContext ctx)
        {
            double k = K;
            bool hoverOn = HoverOn && !Geo.IsEmpty(hoverView);
            PixelRect lit = !Geo.IsEmpty(view) ? view : hoverOn ? hoverView : default;
            Shape snapshot = null;
            if (cur != null)
                snapshot = new Shape { Tool = cur.Tool, Color = cur.Color, Width = cur.Width, Text = cur.Text, Points = new List<PixelPoint>(cur.Points) };

            using (ctx.PushTransform(Matrix.CreateScale(1 / k, 1 / k)))
            {
                ctx.Custom(new Layer(this, dimA, lit, snapshot));
                if (flashA > 0 && !Geo.IsEmpty(view))
                    ctx.FillRectangle(Look.B(Color.FromArgb((byte)flashA, 255, 255, 255)), R(view));
                if (hoverOn) DrawHover(ctx, k);
                if (!Geo.IsEmpty(view) && !closing) DrawSelection(ctx, k);
            }
        }

        static Rect R(PixelRect r) { return new Rect(r.X, r.Y, r.Width, r.Height); }

        void DrawSelection(DrawingContext g, double k)
        {
            g.DrawRectangle(null, new Pen(Look.B(AccentSel), Math.Max(1, Math.Round(k))), R(view).Deflate(0.5));
            if (mode != Mode.New)
                foreach (PixelPoint h in Handles(view))
                {
                    Point c = new Point(h.X + 0.5, h.Y + 0.5);
                    g.DrawEllipse(Brushes.White, null, c, 5 * k, 5 * k);
                    g.DrawEllipse(Look.B(AccentSel), null, c, 3.5 * k, 3.5 * k);
                }
            Rect lr = LabelRect(view, k);
            Look.Fill(g, lr, 5 * k, Color.FromArgb(225, 24, 25, 30));
            Look.Draw(g, Look.Fmt(SizeText(view), 13 * k, Colors.White), lr, true);
        }

        void DrawHover(DrawingContext g, double k)
        {
            Rect r = R(hoverView);
            g.FillRectangle(Look.B(Color.FromArgb((byte)(HasSel ? 34 : 14), 0, 140, 255)), r);
            g.DrawRectangle(null, new Pen(Look.B(AccentSel), 2 * Math.Max(1, Math.Round(k))), r.Deflate(k));
            Rect chip = HoverChip(hoverView, k);
            if (chip.Width <= 0) return;
            Look.Fill(g, chip, 6 * k, Color.FromArgb(235, 24, 25, 30));
            Icons.Draw(g, "Window", new Point(chip.X + 17 * k, chip.Center.Y), 15 * k, Look.AccentHot);
            Look.Draw(g, Look.Fmt(ChipText(), 13 * k, Colors.White, true),
                new Rect(chip.X + 30 * k, chip.Y, chip.Width - 38 * k, chip.Height), false);
        }

        string ChipText()
        {
            string t = hoverWin == null ? "" : hoverWin.Title;
            if (t.Length > 48) t = t.Substring(0, 47) + "…";
            return t + "  ·  " + L.T("ov.Chip");
        }

        Rect HoverChip(PixelRect r, double k)
        {
            if (Geo.IsEmpty(r)) return default;
            double tw = Look.Fmt(ChipText(), 13 * k, Colors.White, true).Width;
            double h = 30 * k, w = Math.Min(tw + 44 * k, Math.Max(r.Width - 16 * k, 120 * k));
            double x = Math.Max(8 * k, r.X + 10 * k), y = Math.Max(8 * k, r.Y + 10 * k);
            return new Rect(x, y, w, h);
        }

        static string SizeText(PixelRect r) { return r.Width + " × " + r.Height; }

        Rect LabelRect(PixelRect s, double k)
        {
            FormattedText t = Look.Fmt(SizeText(s), 13 * k, Colors.White);
            double w = t.Width + 16 * k, h = t.Height + 8 * k, x = s.X, y = s.Y - h - 8 * k;
            if (y < 0) y = s.Y + 8 * k;
            if (x < 2 * k) x = s.Y - h - 8 * k < 0 ? 8 * k : 2 * k;
            if (Math.Abs(y - (s.Y + 8 * k)) < 0.5 && Math.Abs(x - s.X) < 0.5) x += 8 * k;
            return new Rect(x, y, w, h);
        }

        static PixelPoint[] Handles(PixelRect s)
        {
            int l = s.X, r = s.Right - 1, t = s.Y, b = s.Bottom - 1, cx = (l + r) / 2, cy = (t + b) / 2;
            return new[] { new PixelPoint(l, t), new PixelPoint(cx, t), new PixelPoint(r, t), new PixelPoint(r, cy),
                new PixelPoint(r, b), new PixelPoint(cx, b), new PixelPoint(l, b), new PixelPoint(l, cy) };
        }

        void SetSel(PixelRect r)
        {
            Anim.Stop(kSel);
            HideHover();
            sel = view = Clamp(r);
            Redraw();
        }

        // Выделение плавно перетекает из прежнего места в новое
        void AnimateSel(PixelRect r, PixelRect from)
        {
            HideHover();
            sel = Clamp(r);
            if (Geo.IsEmpty(from) || !Anim.Enabled) { SetSel(sel); return; }
            PixelRect a = from, b = sel;
            Anim.Run(kSel, 230, t => { view = Geo.Lerp(a, b, Anim.Out(t)); Redraw(); }, null);
        }

        void ClearSel()
        {
            SetSel(default);
            barMoved = false;
            tool = Act.Area;
        }

        // Выделение на другом мониторе: здесь его убираем
        public void ClearFromOther()
        {
            if (closing) return;
            CommitText();
            if (!HasSel && Geo.IsEmpty(view)) return;
            ClearSel();
            PlaceBar();
        }

        // ---------- подсветка окна под курсором ----------

        bool HoverOn => tool == Act.Area && mode == Mode.None && !closing && input == null && (!HasSel || IsWholeMonitor(sel));

        void HideHover()
        {
            if (Geo.IsEmpty(hoverView) && Geo.IsEmpty(hoverTo)) return;
            Anim.Stop(kHover);
            hoverView = hoverTo = default;
            hoverWin = null;
            Redraw();
        }

        WinInfo WindowAt(PixelPoint p)
        {
            foreach (WinInfo w in wins) if (Geo.Contains(w.Bounds, p)) return w;
            return null;
        }

        void UpdateHover(PixelPoint p)
        {
            WinInfo w = HoverOn ? WindowAt(p) : null;
            PixelRect target = w == null ? default : w.Bounds;
            if (target == hoverTo && w == hoverWin) return;
            if (Geo.IsEmpty(target)) { HideHover(); return; }
            PixelRect from = hoverView;
            hoverWin = w;
            hoverTo = target;
            if (Geo.IsEmpty(from) || !Anim.Enabled)
            {
                Anim.Stop(kHover);
                hoverView = target;
                Redraw();
                return;
            }
            Anim.Run(kHover, 160, t => { hoverView = Geo.Lerp(from, target, Anim.Out(t)); Redraw(); }, null);
        }

        void SelectWindow(WinInfo w)
        {
            if (w == null) return;
            session.Selecting(this);
            PixelRect from = !Geo.IsEmpty(hoverView) ? hoverView : !Geo.IsEmpty(view) ? view : new PixelRect(Geo.Center(w.Bounds), new PixelSize(1, 1));
            mode = Mode.None;
            tool = Act.Area;
            barMoved = false;
            AnimateSel(w.Bounds, from);
            PlaceBar();
            UpdateCursor(mouse);
        }

        // ---------- панель ----------

        void PlaceBar()
        {
            if (Bounds.Width <= 0) return;
            bar.Setup(HasSel);
            UpdateBar();
            Rect m = new Rect(Bounds.Size), s = Dip(sel);
            double gap = 10, x, y, bw = bar.Width, bh = bar.Height;
            if (!HasSel)
            {
                x = (m.Width - bw) / 2;
                y = 24;
            }
            else if (barMoved) { x = barAt.X; y = barAt.Y; }
            else
            {
                x = s.Right - bw;
                y = s.Bottom + gap;
                if (y + bh > m.Bottom) y = s.Y - gap - bh;
                if (y < 0) y = Math.Min(s.Bottom, m.Bottom) - gap - bh;   // внутри выделения
            }
            x = Math.Max(gap, Math.Min(x, m.Right - bw - gap));
            y = Math.Max(0, Math.Min(y, m.Bottom - bh));
            barAt = new Point(x, y);
            Canvas.SetLeft(bar, Math.Round(x));

            if (!bar.IsVisible && Anim.Enabled && !closing)
            {
                // панель всплывает снизу
                double fromY = y + 14, toY = y;
                bar.Opacity = 0;
                bar.IsVisible = true;
                Anim.Run(kBar, 240, t =>
                {
                    float e = Anim.Out(t);
                    Canvas.SetTop(bar, Math.Round(fromY + (toY - fromY) * e));
                    bar.Opacity = e;
                }, null);
            }
            else
            {
                Anim.Stop(kBar);
                Canvas.SetTop(bar, Math.Round(y));
                bar.Opacity = 1;
                bar.IsVisible = !closing;
            }
        }

        void HideBar()
        {
            Anim.Stop(kBar);
            bar.IsVisible = false;
        }

        void DragBar(double dx, double dy)
        {
            barMoved = true;
            Anim.Stop(kBar);
            barAt = new Point(barAt.X + dx, barAt.Y + dy);
            PlaceBar();
        }

        void UpdateBar() { bar.SetState(tool, shapes.Count > 0, undone.Count > 0); }

        // ---------- мышь ----------

        Edge EdgeAt(PixelPoint p)
        {
            if (!HasSel) return Edge.None;
            int d = (int)Math.Round(6 * K);
            if (!Geo.Contains(Geo.Inflate(sel, d), p)) return Edge.None;
            if (tool != Act.Area && Geo.Contains(sel, p)) return Edge.None;   // внутри рисуем
            Edge e = Edge.None;
            if (Math.Abs(p.X - sel.X) <= d) e |= Edge.L;
            else if (Math.Abs(p.X - sel.Right + 1) <= d) e |= Edge.R;
            if (Math.Abs(p.Y - sel.Y) <= d) e |= Edge.T;
            else if (Math.Abs(p.Y - sel.Bottom + 1) <= d) e |= Edge.B;
            return e;
        }

        void UpdateCursor(PixelPoint p)
        {
            Edge e = EdgeAt(p);
            StandardCursorType c;
            if (e == (Edge.L | Edge.T)) c = StandardCursorType.TopLeftCorner;
            else if (e == (Edge.R | Edge.B)) c = StandardCursorType.BottomRightCorner;
            else if (e == (Edge.R | Edge.T)) c = StandardCursorType.TopRightCorner;
            else if (e == (Edge.L | Edge.B)) c = StandardCursorType.BottomLeftCorner;
            else if ((e & (Edge.L | Edge.R)) != 0) c = StandardCursorType.SizeWestEast;
            else if ((e & (Edge.T | Edge.B)) != 0) c = StandardCursorType.SizeNorthSouth;
            else if (tool != Act.Area) c = !Geo.Contains(sel, p) ? StandardCursorType.Arrow : tool == Act.Text ? StandardCursorType.Ibeam : StandardCursorType.Cross;
            else if (HasSel && Geo.Contains(sel, p) && !IsWholeMonitor(sel)) c = StandardCursorType.SizeAll;
            else c = StandardCursorType.Cross;
            Cursor = Cursors.Get(c);
        }

        // Если выделен весь экран, двигать его некуда — внутри рисуем новую область
        bool IsWholeMonitor(PixelRect r) { return r == full; }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (e.Handled || closing) return;
            PointerPointProperties pp = e.GetCurrentPoint(this).Properties;
            PixelPoint p = Px(e.GetPosition(this));
            mouse = p;
            e.Handled = true;
            if (pp.IsRightButtonPressed) { RightClick(p); return; }
            if (!pp.IsLeftButtonPressed) return;
            Focus();
            MouseDown(p, e.ClickCount, e.KeyModifiers);
            e.Pointer.Capture(this);
        }

        public void MouseDown(PixelPoint p, int clicks, KeyModifiers mods)
        {
            bool wasTyping = input != null;
            CommitText();
            if (clicks == 2 && tool == Act.Area)
            {
                if (HasSel && Geo.Contains(sel, p) && !IsWholeMonitor(sel))
                {
                    if (settings.DoubleClick != Act.None) { Do(settings.DoubleClick); return; }
                }
                else
                {
                    // Двойной щелчок по окну выделяет его целиком
                    WinInfo w = WindowAt(p);
                    if (w != null)
                    {
                        if (Geo.Contains(startSel, p) && IsWholeMonitor(startSel) && Geo.IsEmpty(sel)) SetSel(startSel);
                        SelectWindow(w);
                        return;
                    }
                }
            }
            start = p;
            startSel = sel;
            edge = EdgeAt(p);
            if (edge != Edge.None) mode = Mode.Resize;
            else if (tool != Act.Area)
            {
                if (!Geo.Contains(sel, p)) return;
                if (tool == Act.Text) { if (!wasTyping) BeginText(p); return; }
                mode = Mode.Draw;
                cur = NewShape(p);
                Redraw();
                return;   // панель при рисовании не прячем
            }
            else if (HasSel && Geo.Contains(sel, p) && !IsWholeMonitor(sel)) mode = Mode.Move;
            else mode = Mode.New;
            HideHover();
            if (mode == Mode.New) { session.Selecting(this); SetSel(default); }
            HideBar();
        }

        public void RightClick(PixelPoint p)
        {
            if (input != null) { CancelText(); return; }
            if (mode == Mode.Draw) { CancelDraw(); return; }
            if (settings.RightClick != Act.Reset) { Do(settings.RightClick); return; }
            mode = Mode.None;
            if (tool != Act.Area) SetTool(Act.Area);
            else if (HasSel) { ClearSel(); PlaceBar(); UpdateHover(p); }
            else { session.Close(false); return; }
            UpdateCursor(p);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            if (closing) return;
            MouseMove(Px(e.GetPosition(this)), e.KeyModifiers);
        }

        public void MouseMove(PixelPoint p, KeyModifiers mods)
        {
            mouse = p;
            if (mode == Mode.None) { UpdateCursor(p); UpdateHover(p); return; }
            int dx = p.X - start.X, dy = p.Y - start.Y;
            if (mode == Mode.Draw) DrawTo(p, (mods & KeyModifiers.Shift) != 0);
            else if (mode == Mode.New) SetSel(Geo.Span(start.X, start.Y, p.X, p.Y));
            else if (mode == Mode.Move)
            {
                int x = Math.Max(0, Math.Min(startSel.X + dx, full.Width - startSel.Width));
                int y = Math.Max(0, Math.Min(startSel.Y + dy, full.Height - startSel.Height));
                SetSel(new PixelRect(x, y, startSel.Width, startSel.Height));
            }
            else
            {
                int l = startSel.X, t = startSel.Y, r = startSel.Right - 1, b = startSel.Bottom - 1;
                if ((edge & Edge.L) != 0) l += dx;
                if ((edge & Edge.R) != 0) r += dx;
                if ((edge & Edge.T) != 0) t += dy;
                if ((edge & Edge.B) != 0) b += dy;
                SetSel(Geo.Span(l, t, r, b));
            }
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            e.Pointer.Capture(null);
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            MouseUp(Px(e.GetPosition(this)));
        }

        public void MouseUp(PixelPoint p)
        {
            if (mode == Mode.None || closing) return;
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
            if (click && Geo.Contains(startSel, start)) SetSel(startSel);
            else if (click) ClearSel();
            else Redraw();
            PlaceBar();
            UpdateCursor(p);
            UpdateHover(p);
        }

        // ---------- правки ----------

        Shape NewShape(PixelPoint p)
        {
            Shape s = new Shape { Tool = tool, Color = settings.Color, Width = LineWidth };
            s.Points.Add(p);
            return s;
        }

        void CancelDraw()
        {
            cur = null;
            mode = Mode.None;
            Redraw();
        }

        void DrawTo(PixelPoint p, bool shift)
        {
            if (cur.IsFreehand)
            {
                if (cur.Points[cur.Points.Count - 1] == p) return;
                cur.Points.Add(p);
                Redraw();
                return;
            }
            PixelPoint a = cur.Points[0];
            if (shift) p = Geo.Straight(a, p, cur.Tool);
            if (cur.Points.Count == 1) cur.Points.Add(p); else cur.Points[1] = p;
            Redraw();
        }

        void AddShape(Shape s)
        {
            if (s == null || s.IsEmpty) return;
            shapes.Add(s);
            undone.Clear();
            lock (sync) using (SKCanvas g = new SKCanvas(canvas)) s.Draw(g, canvas);
            Redraw();
            UpdateBar();
        }

        void Undo(bool back)
        {
            List<Shape> from = back ? shapes : undone, to = back ? undone : shapes;
            if (from.Count == 0) return;
            Shape s = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(s);
            lock (sync)
            {
                if (back) shot.CopyTo(canvas);
                using (SKCanvas g = new SKCanvas(canvas))
                {
                    if (back) foreach (Shape x in shapes) x.Draw(g, canvas);
                    else s.Draw(g, canvas);
                }
            }
            Redraw();
            UpdateBar();
        }

        void SetTool(Act t)
        {
            tool = t;
            if (t != Act.Area) HideHover();
            UpdateBar();
            UpdateCursor(mouse);
        }

        void SetColor(SKColor c)
        {
            settings.Color = c.WithAlpha(255);
            settings.Save();
            if (input != null) StyleInput();
            UpdateBar();
        }

        async void PickColor()
        {
            SKColor? c = await ColorDialog.Ask(TopLevel.GetTopLevel(this) as Window, settings.Color);
            if (c.HasValue) SetColor(c.Value);
            Focus();
        }

        void SetLevel(int n)
        {
            settings.Level = n;
            settings.Save();
            if (input != null) StyleInput();
            UpdateBar();
        }

        // ---------- ввод текста ----------

        void BeginText(PixelPoint p)
        {
            inputAt = p;
            input = new TextBox
            {
                AcceptsReturn = false,
                TextWrapping = TextWrapping.NoWrap,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                MinHeight = 0,
                MinWidth = 0,
                CornerRadius = new CornerRadius(0),
                FontWeight = FontWeight.Bold,
                VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Top
            };
            Canvas.SetLeft(input, p.X / K);
            Canvas.SetTop(input, p.Y / K);
            input.AddHandler(KeyDownEvent, InputKey, RoutingStrategies.Tunnel);
            input.TextChanged += delegate { SizeInput(); };
            StyleInput();
            Children.Insert(1, input);   // над снимком, но под панелью
            input.Focus();
        }

        void InputKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { CancelText(); e.Handled = true; }
            else if (e.Key == Key.Enter || e.Key == Key.Return) { CommitText(); e.Handled = true; }
        }

        void StyleInput()
        {
            SKColor c = settings.Color;
            Color fg = Color.FromRgb(c.Red, c.Green, c.Blue);
            float h, s, l;
            c.ToHsl(out h, out s, out l);
            IBrush bg = Look.B(l > 60 ? Color.FromRgb(50, 50, 54) : Colors.White);
            input.Foreground = Look.B(fg);
            input.Background = bg;
            input.CaretBrush = Look.B(fg);
            input.SelectionBrush = Look.B(Color.FromArgb(90, 0, 140, 255));
            // Свои цвета и в фокусе, и под курсором (иначе тема перекрашивает поле)
            foreach (string key in new[] { "TextControlBackgroundFocused", "TextControlBackgroundPointerOver" }) input.Resources[key] = bg;
            foreach (string key in new[] { "TextControlForegroundFocused", "TextControlForegroundPointerOver" }) input.Resources[key] = Look.B(fg);
            foreach (string key in new[] { "TextControlBorderBrushFocused", "TextControlBorderBrushPointerOver" }) input.Resources[key] = Brushes.Transparent;
            input.Resources["TextControlThemeMinHeight"] = 0.0;
            input.FontSize = Shape.FontSize(LineWidth) / K;
            using (SKTypeface tf = Shape.Typeface(input.Text)) input.FontFamily = new FontFamily(tf.FamilyName);
            SizeInput();
        }

        void SizeInput()
        {
            if (input == null) return;
            FormattedText t = new FormattedText((input.Text ?? "") + "W", System.Globalization.CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight, new Typeface(input.FontFamily, FontStyle.Normal, FontWeight.Bold), input.FontSize, Brushes.Black);
            input.Width = t.Width + input.FontSize;
            input.Height = t.Height + 4;
        }

        void CancelText()
        {
            if (input == null) return;
            TextBox t = input;
            input = null;
            Children.Remove(t);
            Focus();
        }

        void CommitText()
        {
            if (input == null) return;
            Shape s = new Shape { Tool = Act.Text, Color = settings.Color, Width = LineWidth, Text = (input.Text ?? "").Replace("\r\n", "\n") };
            s.Points.Add(inputAt);
            CancelText();
            AddShape(s);
        }

        // Для автотестов: набрать текст и подтвердить
        public void TypeText(string s)
        {
            if (input == null) return;
            input.Text = s;
            CommitText();
        }

        // ---------- клавиатура ----------

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled) return;
            if (closing || input != null) return;
            if (HandleKey(Combo.From(e))) e.Handled = true;
        }

        public bool HandleKey(Combo k)
        {
            Act a = settings.ActFor(k);
            if (a == Act.None && k.Key == Key.Enter && k.Mods == Mods.None) a = Act.Copy;
            if (a == Act.Close && tool != Act.Area)
            {
                // Первое нажатие только откладывает инструмент, чтобы не потерять правки
                CancelDraw();
                SetTool(Act.Area);
                return true;
            }
            if (a != Act.None) { Do(a); return true; }
            int step = (k.Mods & Mods.Shift) != 0 ? 10 : 1;
            if (k.Mods != Mods.None && k.Mods != Mods.Shift) return false;
            switch (k.Key)
            {
                case Key.Left: Nudge(-step, 0); return true;
                case Key.Right: Nudge(step, 0); return true;
                case Key.Up: Nudge(0, -step); return true;
                case Key.Down: Nudge(0, step); return true;
            }
            return false;
        }

        void Nudge(int dx, int dy)
        {
            if (!HasSel || mode != Mode.None) return;
            int x = Math.Max(0, Math.Min(sel.X + dx, full.Width - sel.Width));
            int y = Math.Max(0, Math.Min(sel.Y + dy, full.Height - sel.Height));
            SetSel(new PixelRect(x, y, sel.Width, sel.Height));
            PlaceBar();
        }

        // ---------- действия ----------

        public async void Do(Act a)
        {
            if (busy || closing) return;
            if (a == Act.Close) { session.Close(false); return; }
            if (mode != Mode.None)
            {
                CancelDraw();
                PlaceBar();
            }
            CommitText();
            if (a == Act.Full) { SelectFull(); return; }
            if (a == Act.Window)
            {
                if (!session.CanListWindows) return;
                WinInfo w = bar.IsVisible && new Rect(barAt, bar.Bounds.Size).Contains(new Point(mouse.X / K, mouse.Y / K)) ? foreground : WindowAt(mouse);
                SelectWindow(w ?? foreground);
                return;
            }
            if (!HasSel) return;
            if (ActInfo.IsTool(a)) { SetTool(a); return; }
            if (a == Act.Undo || a == Act.Redo) { Undo(a == Act.Undo); return; }
            busy = true;
            try
            {
                if (a == Act.Copy) await Copy();
                else if (a == Act.Save) SaveToFolder();
                else if (a == Act.SaveAs) await SaveAs();
            }
            finally { busy = false; }
        }

        void SelectFull()
        {
            session.Selecting(this);
            barMoved = false;
            AnimateSel(full, !Geo.IsEmpty(view) ? view : !Geo.IsEmpty(hoverView) ? hoverView : new PixelRect(mouse, new PixelSize(1, 1)));
            PlaceBar();
        }

        // Экран светлеет обратно, снимок вспыхивает — и окно закрывается
        public void CloseAnimated(bool flash, Action closed)
        {
            if (closing) return;
            CancelText();
            closing = true;
            HideBar();
            HideHover();
            Anim.Stop(kOpen);
            Anim.Stop(kSel);
            view = sel;
            if (!Anim.Enabled) { closed(); return; }
            int from = dimA;
            bool fl = flash && HasSel;
            Anim.Run(kClose, fl ? 300 : 180, t =>
            {
                dimA = (int)(from * (1 - Anim.Out(t)));
                flashA = fl ? (int)(170 * (1 - t) * (1 - t)) : 0;
                Redraw();
            }, closed);
        }

        public SKBitmap Crop()
        {
            SKBitmap b = new SKBitmap(sel.Width, sel.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            lock (sync)
                using (SKCanvas g = new SKCanvas(b))
                    g.DrawBitmap(canvas, Geo.Sk(sel), new SKRect(0, 0, sel.Width, sel.Height));
            return b;
        }

        public byte[] Encode(bool jpeg)
        {
            using (SKBitmap b = Crop())
            using (SKImage img = SKImage.FromBitmap(b))
            using (SKData d = img.Encode(jpeg ? SKEncodedImageFormat.Jpeg : SKEncodedImageFormat.Png, jpeg ? 95 : 100))
                return d.ToArray();
        }

        async Task Copy()
        {
            byte[] png = Encode(false);
            string err = await ClipboardImage.SetPng(png, TopLevel.GetTopLevel(this));
            if (err != null) { await Error(err); return; }
            session.OnCopied(this, png, sel.Width, sel.Height);
            session.Close(true);
        }

        static string NewName() { return L.T("ov.File") + " " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"); }

        public string SaveToFolder()
        {
            try
            {
                string dir = settings.SaveFolder;
                Directory.CreateDirectory(dir);
                string name = NewName(), path = Path.Combine(dir, name + ".png");
                for (int i = 2; File.Exists(path); i++) path = Path.Combine(dir, name + " (" + i + ").png");
                Write(path);
                Finish(path);
                return path;
            }
            catch (Exception ex)
            {
                _ = Error(L.F("ov.SaveFail", ex.Message) + "\n\n" + L.T("ov.SaveFailHint"));
                return null;
            }
        }

        async Task SaveAs()
        {
            TopLevel top = TopLevel.GetTopLevel(this);
            if (top == null) return;
            try
            {
                string dir = Directory.Exists(settings.LastSaveAs) ? settings.LastSaveAs : settings.SaveFolder;
                IStorageFolder folder = Directory.Exists(dir) ? await top.StorageProvider.TryGetFolderFromPathAsync(dir) : null;
                session.Lower(true);
                IStorageFile f = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
                {
                    Title = L.T("ov.SaveTitle"),
                    SuggestedFileName = NewName() + ".png",
                    DefaultExtension = "png",
                    SuggestedStartLocation = folder,
                    ShowOverwritePrompt = true,
                    FileTypeChoices = new[]
                    {
                        new FilePickerFileType("PNG") { Patterns = new[] { "*.png" }, MimeTypes = new[] { "image/png" }, AppleUniformTypeIdentifiers = new[] { "public.png" } },
                        new FilePickerFileType("JPEG") { Patterns = new[] { "*.jpg", "*.jpeg" }, MimeTypes = new[] { "image/jpeg" }, AppleUniformTypeIdentifiers = new[] { "public.jpeg" } }
                    }
                });
                session.Lower(false);
                Focus();
                if (f == null) return;
                string path = f.TryGetLocalPath();
                if (path == null)
                {
                    using (Stream st = await f.OpenWriteAsync())
                    {
                        byte[] data = Encode(f.Name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || f.Name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase));
                        st.Write(data, 0, data.Length);
                    }
                    session.Close(true);
                    return;
                }
                Write(path);
                settings.LastSaveAs = Path.GetDirectoryName(path);
                settings.Save();
                Finish(path);
            }
            catch (Exception ex)
            {
                session.Lower(false);
                await Error(L.F("ov.SaveFail", ex.Message));
            }
        }

        void Write(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            File.WriteAllBytes(path, Encode(ext == ".jpg" || ext == ".jpeg"));
        }

        void Finish(string path)
        {
            session.OnSaved(this, path);
            session.Close(true);
        }

        Task Error(string t)
        {
            return MessageWindow.Show(TopLevel.GetTopLevel(this) as Window, t);
        }

        public void Release()
        {
            foreach (object k in new[] { kOpen, kSel, kHover, kBar, kClose }) Anim.Stop(k);
            // Отрисовка идёт в своём потоке: освобождаем память чуть позже
            DispatcherTimer.RunOnce(() => { lock (sync) { released = true; canvas.Dispose(); shot.Dispose(); } }, TimeSpan.FromSeconds(2));
        }
    }

    static class Cursors
    {
        static readonly Dictionary<StandardCursorType, Cursor> cache = new Dictionary<StandardCursorType, Cursor>();
        public static Cursor Get(StandardCursorType t)
        {
            Cursor c;
            if (!cache.TryGetValue(t, out c)) cache[t] = c = new Cursor(t);
            return c;
        }
    }
}
