using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SkiaSharp;

namespace Screenshoter
{
    // Панель: верхний ряд — инструменты, нижний — действия
    class ToolPanel : Control
    {
        enum Kind { Action, Color, MoreColors, Level, Grip, Label }
        class Item
        {
            public Kind Kind; public Act Act; public string Icon, Text = "", Tip; public SKColor Color; public int Level; public Rect Box;
            public Tween Hover = new Tween();
        }

        public static readonly SKColor[] Palette = {
            new SKColor(232, 38, 38), new SKColor(255, 140, 0), new SKColor(255, 214, 10), new SKColor(40, 180, 70),
            new SKColor(0, 122, 255), SKColors.White, SKColors.Black };

        public event Action<Act> Clicked;
        public event Action<SKColor> ColorPicked;
        public event Action MoreColors;
        public event Action<int> LevelPicked;
        public event Action<double, double> Dragged;

        readonly List<Item> items = new List<Item>();
        Item hot, down;
        Point grab;
        bool full, built;
        readonly Settings s;
        Act tool = Act.Area;
        bool canUndo, canRedo;
        Rect pill, pillFrom, pillTo;
        readonly Tween pillT = new Tween();
        readonly bool canWindow;

        const double TextSize = 13;

        public ToolPanel(Settings settings, bool windows)
        {
            s = settings;
            canWindow = windows;
            ClipToBounds = true;
            Cursor = new Cursor(StandardCursorType.Arrow);
        }

        public bool HasSelectionLayout => full;

        public void SetState(Act activeTool, bool undo, bool redo)
        {
            bool moved = tool != activeTool;
            tool = activeTool;
            canUndo = undo;
            canRedo = redo;
            if (moved) MovePill(true);
            InvalidateVisual();
        }

        void MovePill(bool animate)
        {
            Item t = Find(tool);
            if (t == null) { pill = default; return; }
            pillTo = t.Box;
            if (!animate || pill.Width <= 0)
            {
                pillT.Set(1);
                pill = pillTo;
                return;
            }
            pillFrom = pill;
            pillT.Set(0);
            pillT.To(1, 220, delegate
            {
                double v = pillT.Value;
                pill = new Rect(pillFrom.X + (pillTo.X - pillFrom.X) * v, pillFrom.Y, pillFrom.Width + (pillTo.Width - pillFrom.Width) * v, pillFrom.Height);
                InvalidateVisual();
            });
        }

        Item Find(Act a)
        {
            foreach (Item i in items) if (i.Kind == Kind.Action && i.Act == a) return i;
            return null;
        }

        public void Setup(bool hasSelection)
        {
            if (built && full == hasSelection) return;
            built = true;
            full = hasSelection;
            items.Clear();
            hot = down = null;

            double pad = 5, h = 36, y = pad, width = 0;
            if (hasSelection)
            {
                double x1 = pad;
                Place(New(Kind.Grip, L.T("bar.Grip")), ref x1, y, 16, h);
                foreach (ActInfo a in ActInfo.Tools) Place(Action(a.Act, null, ""), ref x1, y, 34, h);
                x1 += 8;
                foreach (SKColor c in Palette)
                {
                    Item i = New(Kind.Color, L.T("bar.Color"));
                    i.Color = c;
                    Place(i, ref x1, y, 24, h);
                }
                Place(New(Kind.MoreColors, L.T("bar.MoreColors")), ref x1, y, 26, h);
                x1 += 8;
                string[] names = { L.T("bar.Thin"), L.T("bar.Medium"), L.T("bar.Thick") };
                for (int n = 0; n < 3; n++)
                {
                    Item i = New(Kind.Level, names[n]);
                    i.Level = n;
                    Place(i, ref x1, y, 28, h);
                }
                width = x1;
                y += h + 4;
            }

            double x = pad;
            Place(Action(Act.Full, "Full", L.T("bar.Full")), ref x, y, 0, h);
            if (hasSelection)
            {
                Place(Action(Act.Undo, "Undo", ""), ref x, y, 36, h);
                Place(Action(Act.Redo, "Redo", ""), ref x, y, 36, h);
                Place(Action(Act.Copy, "Copy", L.T("act.Copy")), ref x, y, 0, h);
                Place(Action(Act.Save, "Save", L.T("act.Save")), ref x, y, 0, h);
                Place(Action(Act.SaveAs, "SaveAs", L.T("act.SaveAs")), ref x, y, 0, h);
            }
            else
            {
                if (canWindow) Place(Action(Act.Window, "Window", L.T("bar.Window")), ref x, y, 0, h);
                Item hint = New(Kind.Label, "");
                hint.Text = canWindow ? L.T("bar.Hint") : L.T("main.Area");
                Place(hint, ref x, y, Look.Fmt(hint.Text, TextSize, Look.Sub).Width + 20, h);
            }
            Item close = Action(Act.Close, "Close", "");
            if (width > 0) x = Math.Max(x, width - 2 - 36);   // крестик у правого края
            Place(close, ref x, y, 36, h);
            width = Math.Max(width, x);

            Width = Math.Ceiling(width - 2 + pad);
            Height = Math.Ceiling(y + h + pad);
            pill = default;
            MovePill(false);
            InvalidateVisual();
        }

        static Item New(Kind k, string tipText)
        {
            return new Item { Kind = k, Tip = tipText };
        }

        Item Action(Act a, string icon, string t)
        {
            Item i = New(Kind.Action, "");
            i.Act = a; i.Icon = icon; i.Text = t;
            Combo k = s.Keymap[a];
            // Здесь каждый монитор — своё окно, поэтому «все мониторы сразу» не предлагаем
            i.Tip = ActInfo.Of(a).Name + (k.IsNone ? "" : " (" + k.Display() + ")");
            return i;
        }

        void Place(Item i, ref double x, double y, double w, double h)
        {
            if (w == 0) w = 36 + Look.Fmt(i.Text, TextSize, Look.Text).Width + 10;
            i.Box = new Rect(x, y, Math.Ceiling(w), h);
            x += Math.Ceiling(w) + 2;
            items.Add(i);
        }

        static Point Mid(Rect r) { return r.Center; }

        // Центр кнопки — нужен автотестам
        public Point CenterOf(Act a)
        {
            Item i = Find(a);
            return i == null ? default : Mid(i.Box);
        }

        public Point CenterOfColor(SKColor c)
        {
            foreach (Item i in items) if (i.Kind == Kind.Color && i.Color == c) return Mid(i.Box);
            return default;
        }

        public Point CenterOfLevel(int n)
        {
            foreach (Item i in items) if (i.Kind == Kind.Level && i.Level == n) return Mid(i.Box);
            return default;
        }

        Item At(Point p)
        {
            foreach (Item i in items) if (i.Box.Contains(p) && i.Kind != Kind.Label) return i;
            return null;
        }

        bool IsOn(Item i)
        {
            if (i.Kind != Kind.Action) return true;
            return i.Act == Act.Undo ? canUndo : i.Act == Act.Redo ? canRedo : true;
        }

        static Color C(SKColor c) { return Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue); }

        public override void Render(DrawingContext g)
        {
            Rect all = new Rect(Bounds.Size);
            g.DrawRectangle(Look.B(Look.Panel), new Pen(Look.B(Color.FromArgb(22, 255, 255, 255)), 1), all.Deflate(0.5), 10, 10);
            if (pill.Width > 0) Look.Fill(g, pill, 6, Look.Accent);

            foreach (Item i in items)
            {
                bool on = IsOn(i), tl = i.Kind == Kind.Action && ActInfo.IsTool(i.Act);
                float hv = on ? i.Hover.Value : 0;
                if (i.Kind == Kind.Action && i.Act == Act.Copy)
                    Look.Fill(g, i.Box, 6, Look.Lerp(Look.Accent, Look.AccentHot, hv));
                else if (i.Kind == Kind.Level && i.Level == s.Level)
                    Look.Fill(g, i.Box, 6, Look.Accent);
                else if (hv > 0.01f && i.Kind != Kind.Color && i.Kind != Kind.Grip && !(tl && i.Act == tool))
                    Look.Fill(g, i.Box, 6, Look.Alpha(i.Act == Act.Close && i.Kind == Kind.Action ? Color.FromRgb(196, 43, 28) : Look.Hover, hv));

                Color fg = on ? Colors.White : Color.FromRgb(95, 98, 106);
                Point c = Mid(i.Box);
                if (tl) DrawTool(g, i, c);
                else if (i.Kind == Kind.Action)
                {
                    Icons.Draw(g, i.Icon, new Point(i.Box.X + 18, c.Y), 18, fg);
                    if (i.Text.Length > 0)
                        Look.Draw(g, Look.Fmt(i.Text, TextSize, fg), new Rect(i.Box.X + 34, i.Box.Y, i.Box.Width - 34, i.Box.Height), false);
                }
                else if (i.Kind == Kind.Label)
                    Look.Draw(g, Look.Fmt(i.Text, TextSize, Look.Sub), i.Box, true);
                else if (i.Kind == Kind.Color) DrawSwatch(g, c, i.Color, i.Color == s.Color, hv);
                else if (i.Kind == Kind.MoreColors) DrawMore(g, c, hv);
                else if (i.Kind == Kind.Level)
                {
                    double r = 2.5 + i.Level * 2;
                    g.DrawEllipse(Brushes.White, null, c, r, r);
                }
                else
                    for (int dx = 0; dx < 2; dx++)
                        for (int dy = -1; dy <= 1; dy++)
                            g.DrawEllipse(Look.B(Color.FromRgb(120, 123, 130)), null, new Point(c.X - 2.5 + dx * 5, c.Y + dy * 6), 1.5, 1.5);
            }
        }

        void DrawSwatch(DrawingContext g, Point c, SKColor color, bool selected, float hv)
        {
            double r = 8 + hv * 1.5;
            g.DrawEllipse(Look.B(C(color)), new Pen(Look.B(Color.FromRgb(110, 112, 120)), 1), c, r, r);
            if (selected) g.DrawEllipse(null, new Pen(Brushes.White, 2), c, 11.5, 11.5);
        }

        // Свой цвет: показывает текущий, если его нет в палитре
        void DrawMore(DrawingContext g, Point c, float hv)
        {
            if (Array.IndexOf(Palette, s.Color) < 0) { DrawSwatch(g, c, s.Color, true, hv); return; }
            if (hv > 0.01f) Look.Fill(g, new Rect(c.X - 12, c.Y - 12, 24, 24), 12, Look.Alpha(Look.Hover, hv));
            for (int n = -1; n <= 1; n++) g.DrawEllipse(Brushes.White, null, new Point(c.X + n * 6, c.Y), 1.5, 1.5);
        }

        void DrawTool(DrawingContext g, Item i, Point c)
        {
            string icon = i.Act == Act.Pen ? "Pen" : i.Act == Act.Marker ? "Marker" : i.Act == Act.Text ? "Text" : null;
            if (icon != null) { Icons.Draw(g, icon, c, 18, Colors.White); return; }
            Pen p = new Pen(Brushes.White, 1.6);
            Rect box = new Rect(c.X - 8, c.Y - 8, 16, 16);
            switch (i.Act)
            {
                case Act.Area: g.DrawRectangle(null, new Pen(Brushes.White, 1.6, new DashStyle(new double[] { 2, 1.5 }, 0)), box); break;
                case Act.Rect: g.DrawRectangle(null, p, new Rect(box.X, box.Y + 2, box.Width, box.Height - 4)); break;
                case Act.Ellipse: g.DrawEllipse(null, p, new Rect(box.X, box.Y + 2, box.Width, box.Height - 4)); break;
                case Act.Line: g.DrawLine(p, box.BottomLeft, box.TopRight); break;
                case Act.Arrow:
                    g.DrawLine(p, box.BottomLeft, box.TopRight);
                    g.DrawLine(p, new Point(box.Right - 8, box.Y), box.TopRight);
                    g.DrawLine(p, box.TopRight, new Point(box.Right, box.Y + 8));
                    break;
                case Act.Blur:
                    for (int x = 0; x < 4; x++)
                        for (int y = 0; y < 4; y++)
                            g.FillRectangle(Look.B(Color.FromArgb((byte)((x + y) % 2 == 0 ? 255 : 90), 255, 255, 255)),
                                new Rect(c.X - 8 + x * 4, c.Y - 8 + y * 4, 4, 4));
                    break;
            }
        }

        void SetHot(Item i)
        {
            if (i == hot) return;
            if (hot != null) hot.Hover.To(0, 200, InvalidateVisual);
            hot = i;
            if (i != null) i.Hover.To(1, 110, InvalidateVisual);
            Cursor = new Cursor(i != null && i.Kind == Kind.Grip ? StandardCursorType.SizeAll : i != null ? StandardCursorType.Hand : StandardCursorType.Arrow);
            ToolTip.SetIsOpen(this, false);
            ToolTip.SetTip(this, i == null || string.IsNullOrEmpty(i.Tip) ? null : i.Tip);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            base.OnPointerMoved(e);
            Point p = e.GetPosition(this);
            if (down != null && down.Kind == Kind.Grip)
            {
                Dragged?.Invoke(p.X - grab.X, p.Y - grab.Y);
                e.Handled = true;
                return;
            }
            SetHot(At(p));
            e.Handled = true;
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            if (down == null) SetHot(null);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            e.Handled = true;
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            grab = e.GetPosition(this);
            down = At(grab);
            e.Pointer.Capture(this);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            e.Handled = true;
            if (e.InitialPressMouseButton != MouseButton.Left) return;
            e.Pointer.Capture(null);
            Item i = At(e.GetPosition(this)), d = down;
            down = null;
            if (i == null || i != d || !IsOn(i)) return;
            Press(i);
        }

        void Press(Item i)
        {
            if (i.Kind == Kind.Action) Clicked?.Invoke(i.Act);
            else if (i.Kind == Kind.Color) ColorPicked?.Invoke(i.Color);
            else if (i.Kind == Kind.MoreColors) MoreColors?.Invoke();
            else if (i.Kind == Kind.Level) LevelPicked?.Invoke(i.Level);
        }

        // Нажатие по точке панели — для автотестов
        public bool ClickAt(Point p)
        {
            Item i = At(p);
            if (i == null || !IsOn(i)) return false;
            Press(i);
            return true;
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            Anim.Stop(pillT);
            foreach (Item i in items) Anim.Stop(i.Hover);
        }
    }
}
