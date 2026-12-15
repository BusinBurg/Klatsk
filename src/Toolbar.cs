using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Screenshoter
{
    // Панель: верхний ряд — инструменты, нижний — действия
    class ToolPanel : Control
    {
        enum Kind { Action, Color, MoreColors, Level, Grip, Label }
        class Item
        {
            public Kind Kind; public Act Act; public string Glyph, Text = "", Tip; public Color Color; public int Level; public Rectangle Box;
            public Tween Hover = new Tween();
        }

        static readonly Color Panel = Color.FromArgb(30, 31, 36);
        static readonly Color[] Palette = {
            Color.FromArgb(232, 38, 38), Color.FromArgb(255, 140, 0), Color.FromArgb(255, 214, 10), Color.FromArgb(40, 180, 70),
            Color.FromArgb(0, 122, 255), Color.White, Color.Black };

        public event Action<Act> Clicked;
        public event Action<Color> ColorPicked;
        public event Action MoreColors;
        public event Action<int> LevelPicked;
        public event Action<int, int> Dragged;

        List<Item> items = new List<Item>();
        Item hot, down;
        Point grab;
        float scale;
        Font text, glyph;
        ToolTip tip = new ToolTip();
        bool full;
        Settings s;
        Act tool = Act.Area;
        bool canUndo, canRedo;
        RectangleF pill, pillFrom, pillTo;
        Tween pillT = new Tween();

        public ToolPanel(Settings settings)
        {
            s = settings;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Panel;
            Cursor = Cursors.Default;
        }

        public void SetState(Act activeTool, bool undo, bool redo)
        {
            bool moved = tool != activeTool;
            tool = activeTool;
            canUndo = undo;
            canRedo = redo;
            if (moved) MovePill(true);
            Invalidate();
        }

        void MovePill(bool animate)
        {
            Item t = Find(tool);
            if (t == null) { pill = RectangleF.Empty; return; }
            pillTo = t.Box;
            if (!animate || pill.IsEmpty)
            {
                pillT.Set(1);
                pill = pillTo;
                return;
            }
            pillFrom = pill;
            pillT.Set(0);
            pillT.To(1, 220, delegate
            {
                float v = pillT.Value;
                pill = new RectangleF(pillFrom.X + (pillTo.X - pillFrom.X) * v, pillFrom.Y, pillFrom.Width + (pillTo.Width - pillFrom.Width) * v, pillFrom.Height);
                Invalidate();
            });
        }

        Item Find(Act a)
        {
            foreach (Item i in items) if (i.Kind == Kind.Action && i.Act == a) return i;
            return null;
        }

        public void Setup(bool hasSelection, float dpiScale)
        {
            if (items.Count > 0 && full == hasSelection && scale == dpiScale) return;
            full = hasSelection;
            scale = dpiScale;
            if (text != null) { text.Dispose(); glyph.Dispose(); }
            text = Theme.Ui(13f * scale);
            glyph = Theme.Icons(15f * scale);
            items.Clear();
            hot = down = null;

            int pad = S(5), h = S(36), y = pad, width = 0;
            if (hasSelection)
            {
                int x1 = pad;
                Place(New(Kind.Grip, L.T("bar.Grip")), ref x1, y, S(16), h);
                foreach (ActInfo a in ActInfo.Tools) Place(Action(a.Act, "", ""), ref x1, y, S(34), h);
                x1 += S(8);
                foreach (Color c in Palette)
                {
                    Item i = New(Kind.Color, L.T("bar.Color"));
                    i.Color = c;
                    Place(i, ref x1, y, S(24), h);
                }
                Place(New(Kind.MoreColors, L.T("bar.MoreColors")), ref x1, y, S(26), h);
                x1 += S(8);
                string[] names = { L.T("bar.Thin"), L.T("bar.Medium"), L.T("bar.Thick") };
                for (int n = 0; n < 3; n++)
                {
                    Item i = New(Kind.Level, names[n]);
                    i.Level = n;
                    Place(i, ref x1, y, S(28), h);
                }
                width = x1;
                y += h + S(4);
            }

            int x = pad;
            Place(Action(Act.Full, "", L.T("bar.Full")), ref x, y, 0, h);
            if (hasSelection)
            {
                Place(Action(Act.Undo, "", ""), ref x, y, S(36), h);
                Place(Action(Act.Redo, "", ""), ref x, y, S(36), h);
                Place(Action(Act.Copy, "", L.T("act.Copy")), ref x, y, 0, h);
                Place(Action(Act.Save, "", L.T("act.Save")), ref x, y, 0, h);
                Place(Action(Act.SaveAs, "", L.T("act.SaveAs")), ref x, y, 0, h);
            }
            else
            {
                Place(Action(Act.Window, "", L.T("bar.Window")), ref x, y, 0, h);
                Item hint = New(Kind.Label, "");
                hint.Text = L.T("bar.Hint");
                Place(hint, ref x, y, TextRenderer.MeasureText(hint.Text, text).Width + S(20), h);
            }
            Item close = Action(Act.Close, "", "");
            if (width > 0) x = Math.Max(x, width - S(2) - S(36));   // крестик у правого края
            Place(close, ref x, y, S(36), h);
            width = Math.Max(width, x);

            Size = new Size(width - S(2) + pad, y + h + pad);
            using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, Width, Height), S(10)))
            {
                Region old = Region;
                Region = new Region(p);
                if (old != null) old.Dispose();
            }
            pill = RectangleF.Empty;
            MovePill(false);
            Invalidate();
        }

        int S(float v) { return (int)Math.Round(v * scale); }

        static Item New(Kind k, string tipText)
        {
            Item i = new Item();
            i.Kind = k;
            i.Tip = tipText;
            return i;
        }

        Item Action(Act a, string g, string t)
        {
            Item i = New(Kind.Action, "");
            i.Act = a; i.Glyph = g; i.Text = t;
            Keys k = s.Keymap[a];
            i.Tip = ActInfo.Of(a).Name + (k == Keys.None ? "" : " (" + HotkeyText.Format(k) + ")");
            if (a == Act.Full) i.Tip += L.T("bar.AllMonitors");
            return i;
        }

        void Place(Item i, ref int x, int y, int w, int h)
        {
            if (w == 0) w = S(36) + TextRenderer.MeasureText(i.Text, text, Size.Empty, TextFormatFlags.NoPadding).Width + S(10);
            i.Box = new Rectangle(x, y, w, h);
            x += w + S(2);
            items.Add(i);
        }

        static Point Mid(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

        // Центр кнопки — нужен автотесту
        public Point CenterOf(Act a)
        {
            Item i = Find(a);
            return i == null ? Point.Empty : Mid(i.Box);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Panel);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(10), Color.FromArgb(22, 255, 255, 255), 1);
            if (!pill.IsEmpty) Theme.Fill(g, pill, S(6), Theme.Accent);

            foreach (Item i in items)
            {
                bool on = IsOn(i), tl = i.Kind == Kind.Action && ActInfo.IsTool(i.Act);
                float hv = on ? i.Hover.Value : 0;
                if (i.Kind == Kind.Action && i.Act == Act.Copy)
                    Theme.Fill(g, i.Box, S(6), Theme.Lerp(Theme.Accent, Theme.AccentHot, hv));
                else if (i.Kind == Kind.Level && i.Level == s.Level)
                    Theme.Fill(g, i.Box, S(6), Theme.Accent);
                else if (hv > 0.01f && i.Kind != Kind.Color && i.Kind != Kind.Grip && !(tl && i.Act == tool))
                    Theme.Fill(g, i.Box, S(6), Theme.Alpha(i.Act == Act.Close && i.Kind == Kind.Action ? Color.FromArgb(196, 43, 28) : Theme.Hover, hv));

                Color fg = on ? Color.White : Color.FromArgb(95, 98, 106);
                Point c = Mid(i.Box);
                if (tl) DrawTool(g, i, c);
                else if (i.Kind == Kind.Action)
                {
                    Rectangle gr = new Rectangle(i.Box.X, i.Box.Y, S(36), i.Box.Height);
                    Theme.Draw(g, i.Glyph, glyph, gr, fg, Theme.Center);
                    if (i.Text.Length > 0)
                        Theme.Draw(g, i.Text, text, Rectangle.FromLTRB(i.Box.X + S(34), i.Box.Y, i.Box.Right, i.Box.Bottom), fg, Theme.Left);
                }
                else if (i.Kind == Kind.Label)
                    Theme.Draw(g, i.Text, text, i.Box, Theme.Sub, Theme.Center);
                else if (i.Kind == Kind.Color) DrawSwatch(g, c, i.Color, i.Color.ToArgb() == s.Color.ToArgb(), hv);
                else if (i.Kind == Kind.MoreColors) DrawMore(g, c, hv);
                else if (i.Kind == Kind.Level)
                {
                    int r = S(2.5f + i.Level * 2);
                    g.FillEllipse(Brushes.White, c.X - r, c.Y - r, r * 2, r * 2);
                }
                else
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 123, 130)))
                        for (int dx = 0; dx < 2; dx++)
                            for (int dy = -1; dy <= 1; dy++)
                                g.FillEllipse(b, c.X - S(4) + dx * S(5), c.Y + dy * S(6) - S(1), S(3), S(3));
            }
        }

        void DrawSwatch(Graphics g, Point c, Color color, bool selected, float hv)
        {
            float r = S(8) + hv * S(1.5f);
            using (SolidBrush b = new SolidBrush(color)) g.FillEllipse(b, c.X - r, c.Y - r, r * 2, r * 2);
            using (Pen p = new Pen(Color.FromArgb(110, 112, 120), 1)) g.DrawEllipse(p, c.X - r, c.Y - r, r * 2, r * 2);
            if (selected)
            {
                float q = S(11.5f);
                using (Pen p = new Pen(Color.White, 2 * scale)) g.DrawEllipse(p, c.X - q, c.Y - q, q * 2, q * 2);
            }
        }

        // Свой цвет: показывает текущий, если его нет в палитре
        void DrawMore(Graphics g, Point c, float hv)
        {
            bool custom = true;
            foreach (Color p in Palette) if (p.ToArgb() == s.Color.ToArgb()) custom = false;
            if (custom) { DrawSwatch(g, c, s.Color, true, hv); return; }
            if (hv > 0.01f) Theme.Fill(g, new RectangleF(c.X - S(12), c.Y - S(12), S(24), S(24)), S(12), Theme.Alpha(Theme.Hover, hv));
            for (int n = -1; n <= 1; n++) g.FillEllipse(Brushes.White, c.X + n * S(6) - S(1.5f), c.Y - S(1.5f), S(3), S(3));
        }

        void DrawTool(Graphics g, Item i, Point c)
        {
            int r = S(8);
            Rectangle box = new Rectangle(c.X - r, c.Y - r, r * 2, r * 2);
            string mdl = i.Act == Act.Pen ? "" : i.Act == Act.Marker ? "" : i.Act == Act.Text ? "" : null;
            if (mdl != null)
            {
                Theme.Draw(g, mdl, glyph, i.Box, Color.White, Theme.Center);
                return;
            }
            using (Pen p = new Pen(Color.White, 1.6f * scale))
            {
                if (i.Act == Act.Area) { p.DashPattern = new float[] { 2f, 1.5f }; g.DrawRectangle(p, box); }
                else if (i.Act == Act.Rect) g.DrawRectangle(p, box.X, box.Y + S(2), box.Width, box.Height - S(4));
                else if (i.Act == Act.Ellipse) g.DrawEllipse(p, box.X, box.Y + S(2), box.Width, box.Height - S(4));
                else if (i.Act == Act.Line) g.DrawLine(p, box.X, box.Bottom, box.Right, box.Y);
                else if (i.Act == Act.Arrow)
                {
                    g.DrawLine(p, box.X, box.Bottom, box.Right, box.Y);
                    g.DrawLines(p, new Point[] { new Point(box.Right - S(8), box.Y), new Point(box.Right, box.Y), new Point(box.Right, box.Y + S(8)) });
                }
                else if (i.Act == Act.Blur)
                {
                    int q = S(4);
                    g.SmoothingMode = SmoothingMode.None;
                    for (int x = 0; x < 4; x++)
                        for (int y = 0; y < 4; y++)
                            using (SolidBrush b = new SolidBrush(Color.FromArgb((x + y) % 2 == 0 ? 255 : 90, 255, 255, 255)))
                                g.FillRectangle(b, c.X - 2 * q + x * q, c.Y - 2 * q + y * q, q, q);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                }
            }
        }

        void SetHot(Item i)
        {
            if (i == hot) return;
            if (hot != null) hot.Hover.To(0, 200, delegate { Invalidate(); });
            hot = i;
            if (i != null) i.Hover.To(1, 110, delegate { Invalidate(); });
            Cursor = i != null && i.Kind == Kind.Grip ? Cursors.SizeAll : i != null ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, i == null ? "" : i.Tip);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (down != null && down.Kind == Kind.Grip)
            {
                if (Dragged != null) Dragged(e.X - grab.X, e.Y - grab.Y);
                return;
            }
            SetHot(At(e.Location));
        }
        protected override void OnMouseLeave(EventArgs e) { SetHot(null); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            down = At(e.Location);
            grab = e.Location;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Item i = At(e.Location), d = down;
            down = null;
            if (i == null || i != d || !IsOn(i)) return;
            if (i.Kind == Kind.Action && Clicked != null) Clicked(i.Act);
            else if (i.Kind == Kind.Color && ColorPicked != null) ColorPicked(i.Color);
            else if (i.Kind == Kind.MoreColors && MoreColors != null) MoreColors();
            else if (i.Kind == Kind.Level && LevelPicked != null) LevelPicked(i.Level);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tip.Dispose();
                Anim.Stop(pillT);
                foreach (Item i in items) Anim.Stop(i.Hover);
                if (text != null) { text.Dispose(); glyph.Dispose(); }
            }
            base.Dispose(disposing);
        }
    }
}
