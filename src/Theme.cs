using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Screenshoter
{
    // ───────────────────────────── Цвета и шрифты ─────────────────────────────

    static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(23, 24, 28);
        public static readonly Color Side = Color.FromArgb(29, 30, 35);
        public static readonly Color Card = Color.FromArgb(36, 38, 44);
        public static readonly Color Field = Color.FromArgb(27, 28, 33);
        public static readonly Color Hover = Color.FromArgb(50, 52, 60);
        public static readonly Color Line = Color.FromArgb(46, 48, 56);
        public static readonly Color Border = Color.FromArgb(56, 58, 66);
        public static readonly Color Text = Color.FromArgb(238, 239, 242);
        public static readonly Color Sub = Color.FromArgb(150, 153, 163);
        public static readonly Color Accent = Color.FromArgb(47, 129, 247);
        public static readonly Color AccentHot = Color.FromArgb(82, 152, 255);
        public static readonly Color Danger = Color.FromArgb(232, 72, 77);
        public static readonly Color Ok = Color.FromArgb(52, 199, 89);

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, float a) { return Color.FromArgb((int)(255 * Math.Max(0f, Math.Min(1f, a))), c); }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            if (c.A == 0 || r.Width <= 0 || r.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w)
        {
            if (c.A == 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(r, rad))
            using (Pen pen = new Pen(c, w)) g.DrawPath(pen, p);
        }

        public static Font Ui(float px) { return new Font("Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Ui(float px, FontStyle s) { return new Font(s == FontStyle.Bold ? "Segoe UI Semibold" : "Segoe UI", px, FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Icons(float px) { return new Font("Segoe MDL2 Assets", px, FontStyle.Regular, GraphicsUnit.Pixel); }

        public static void Draw(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags fl)
        {
            if (L.Rtl) fl |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(g, t, f, r, c, fl | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        public const TextFormatFlags Center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        // Тёмный заголовок окна (Windows 10 20H1 и новее)
        public static void DarkTitle(IntPtr h)
        {
            int on = 1;
            try { if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4); }
            catch (Exception) { }
        }

        public static ContextMenuStrip Menu(float k)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Renderer = new DarkRenderer(k);
            m.BackColor = Card;
            m.ForeColor = Text;
            m.Font = Ui(13.5f * k);
            m.ShowImageMargin = false;
            m.Padding = new Padding((int)(4 * k));
            return m;
        }

        public static ToolStripMenuItem Item(ContextMenuStrip m, string text, float k, EventHandler click)
        {
            ToolStripMenuItem i = new ToolStripMenuItem(text);
            i.Padding = new Padding((int)(10 * k), (int)(7 * k), (int)(18 * k), (int)(7 * k));
            i.Click += click;
            m.Items.Add(i);
            return i;
        }
    }

    // Тёмное меню со скруглённой подсветкой
    class DarkRenderer : ToolStripProfessionalRenderer
    {
        float k;
        public DarkRenderer(float scale) { k = scale; RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Theme.Card); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            Theme.Fill(e.Graphics, new RectangleF(2 * k, 1, e.Item.Width - 4 * k, e.Item.Height - 2), 5 * k, Theme.Hover);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            bool on = mi != null && mi.Checked;
            e.TextColor = !e.Item.Enabled ? Theme.Sub : on ? Theme.AccentHot : Theme.Text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(Theme.Line)) e.Graphics.DrawLine(p, 10 * k, y, e.Item.Width - 10 * k, y);
        }
    }

    // ───────────────────────────── Анимации ─────────────────────────────

    class Anim
    {
        static readonly List<Anim> running = new List<Anim>();
        static Timer timer;
        public static bool Enabled = true;

        object key;
        int ms;
        Action<float> step;
        Action done;
        Stopwatch clock;

        // step получает t от 0 до 1; анимация с тем же ключом заменяет прежнюю
        public static void Run(object key, int ms, Action<float> step, Action done)
        {
            Stop(key);
            if (!Enabled || ms <= 0)
            {
                step(1f);
                if (done != null) done();
                return;
            }
            Anim a = new Anim();
            a.key = key; a.ms = ms; a.step = step; a.done = done;
            a.clock = Stopwatch.StartNew();
            running.Add(a);
            if (timer == null)
            {
                timer = new Timer();
                timer.Interval = 15;
                timer.Tick += Tick;
            }
            timer.Start();
        }

        public static void Stop(object key)
        {
            if (key != null) running.RemoveAll(delegate(Anim a) { return a.key == key; });
        }

        public static bool IsRunning(object key)
        {
            foreach (Anim a in running) if (a.key == key) return true;
            return false;
        }

        static void Tick(object sender, EventArgs e)
        {
            foreach (Anim a in running.ToArray())
            {
                if (!running.Contains(a)) continue;
                float t = Math.Min(1f, (float)a.clock.Elapsed.TotalMilliseconds / a.ms);
                try
                {
                    a.step(t);
                    if (t >= 1f)
                    {
                        running.Remove(a);
                        if (a.done != null) a.done();
                    }
                }
                catch (ObjectDisposedException) { running.Remove(a); }
            }
            if (running.Count == 0) timer.Stop();
        }

        public static float Out(float t) { float u = 1 - t; return 1 - u * u * u; }
        public static float InOut(float t) { return t < 0.5f ? 4 * t * t * t : 1 - (float)Math.Pow(-2 * t + 2, 3) / 2; }

        public static Rectangle Lerp(Rectangle a, Rectangle b, float t)
        {
            return Rectangle.FromLTRB(L(a.Left, b.Left, t), L(a.Top, b.Top, t), L(a.Right, b.Right, t), L(a.Bottom, b.Bottom, t));
        }
        static int L(int a, int b, float t) { return (int)Math.Round(a + (b - a) * t); }
    }

    // Плавно меняющееся число от 0 до 1
    class Tween
    {
        public float Value;
        float from, to;

        public void To(float target, int ms, Action changed)
        {
            if (to == target && (Value == target || Anim.IsRunning(this))) return;
            from = Value;
            to = target;
            Anim.Run(this, ms, delegate(float t) { Value = from + (to - from) * Anim.Out(t); changed(); }, null);
        }

        public void Set(float v)
        {
            Anim.Stop(this);
            Value = from = to = v;
        }
    }

    // ───────────────────────────── Элементы интерфейса ─────────────────────────────

    abstract class Widget : Control
    {
        protected Tween hover = new Tween(), focus = new Tween();

        protected Widget()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
        }

        protected float K { get { return DeviceDpi / 96f; } }
        protected int S(float v) { return (int)Math.Round(v * K); }
        void Redraw() { Invalidate(); }

        protected override void OnMouseEnter(EventArgs e) { hover.To(1, 140, Redraw); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover.To(0, 200, Redraw); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { focus.To(1, 160, Redraw); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { focus.To(0, 160, Redraw); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    }

    enum ButtonKind { Primary, Secondary, Ghost }

    class FlatButton : Widget
    {
        public ButtonKind Kind;
        public string Glyph;
        Tween press = new Tween();

        public FlatButton(string text, ButtonKind kind, string glyph)
        {
            Text = text;
            Kind = kind;
            Glyph = glyph;
            TabStop = true;
        }

        // Ширина по тексту; вызывать после добавления на форму
        public FlatButton Fit(float k, int height)
        {
            using (Font f = Theme.Ui(13.5f * k, FontStyle.Bold))
            {
                int w = Text.Length > 0 ? TextRenderer.MeasureText(Text, f).Width : 0;
                Size = new Size(w + (int)((Glyph != null ? (Text.Length > 0 ? 44 : 16) : 26) * k) + (Glyph != null && Text.Length == 0 ? height - (int)(16 * k) : 0), height);
            }
            return this;
        }

        void Redraw() { Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { press.To(1, 70, Redraw); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { press.To(0, 160, Redraw); base.OnMouseUp(e); }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Color baseC, hotC, fg;
            if (Kind == ButtonKind.Primary) { baseC = Theme.Accent; hotC = Theme.AccentHot; fg = Color.White; }
            else if (Kind == ButtonKind.Secondary) { baseC = Color.FromArgb(46, 48, 56); hotC = Color.FromArgb(60, 62, 72); fg = Theme.Text; }
            else { baseC = Theme.Alpha(Theme.Hover, 0); hotC = Theme.Hover; fg = Theme.Lerp(Theme.Sub, Theme.Text, hover.Value); }
            if (!Enabled) { fg = Theme.Sub; hotC = baseC; }
            float inset = press.Value * 1.5f * K;
            RectangleF r = new RectangleF(inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2);
            Theme.Fill(g, r, 7 * K, Theme.Lerp(baseC, hotC, hover.Value));
            if (focus.Value > 0.01f && ShowFocusCues)
                Theme.Stroke(g, RectangleF.Inflate(r, -1, -1), 7 * K, Theme.Alpha(Theme.AccentHot, focus.Value), 2 * K);

            using (Font f = Theme.Ui(13.5f * K, FontStyle.Bold))
            using (Font gf = Theme.Icons(14 * K))
            {
                int tw = Text.Length > 0 ? TextRenderer.MeasureText(Text, f).Width : 0;
                int gw = Glyph != null ? S(16) : 0, gap = Glyph != null && tw > 0 ? S(8) : 0;
                int x = (Width - tw - gw - gap) / 2;
                if (Glyph != null) Theme.Draw(g, Glyph, gf, new Rectangle(x, 0, gw, Height), fg, Theme.Center);
                if (tw > 0) Theme.Draw(g, Text, f, new Rectangle(x + gw + gap, 0, tw + 2, Height), fg, Theme.Left);
            }
        }
    }

    // Переключатель «вкл/выкл»
    class Toggle : Widget
    {
        bool on;
        Tween knob = new Tween();
        public event EventHandler Changed;

        public Toggle() { TabStop = true; }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                knob.To(on ? 1 : 0, 220, delegate { Invalidate(); });
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }

        public void Init(bool v) { on = v; knob.Set(v ? 1 : 0); Invalidate(); }

        protected override void OnClick(EventArgs e) { Focus(); Checked = !Checked; base.OnClick(e); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) Checked = !Checked; base.OnKeyDown(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            float h = Height - 1, w = Width - 1, v = knob.Value;
            Color off = Theme.Lerp(Color.FromArgb(62, 64, 74), Color.FromArgb(76, 78, 90), hover.Value);
            Color onC = Theme.Lerp(Theme.Accent, Theme.AccentHot, hover.Value);
            Theme.Fill(g, new RectangleF(0, 0, w, h), h / 2, Theme.Lerp(off, onC, v));
            if (focus.Value > 0.01f && ShowFocusCues) Theme.Stroke(g, new RectangleF(1, 1, w - 2, h - 2), h / 2, Theme.Alpha(Color.White, 0.5f * focus.Value), 1.5f * K);
            float pad = 3 * K, d = h - pad * 2, x = pad + (w - h) * v;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(40, 0, 0, 0))) g.FillEllipse(b, x, pad + 1, d, d);
            g.FillEllipse(Brushes.White, x, pad, d, d);
        }
    }

    // Поле сочетания клавиш: нажмите клавиши, и они появятся «клавишами»
    class KeyBox : Widget
    {
        public readonly string Title;
        readonly bool global;   // работает во всей системе, а не только на экране скриншота
        Keys value;
        public event EventHandler Changed;

        public KeyBox(string title, bool isGlobal)
        {
            Title = title;
            global = isGlobal;
            TabStop = true;
        }

        public Keys Value
        {
            get { return value; }
            set
            {
                this.value = value;
                Invalidate();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
        }

        Rectangle ClearBox { get { int s = S(22); return new Rectangle(Width - s - S(6), (Height - s) / 2, s, s); } }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (value != Keys.None && !Focused && ClearBox.Contains(e.Location)) { Value = Keys.None; return; }
            Focus();
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e) { Invalidate(); base.OnMouseMove(e); }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Tab || k == (Keys.Shift | Keys.Tab) || k == (Keys.Alt | Keys.F4) || (global && k == Keys.Escape))
                return base.ProcessCmdKey(ref msg, k);
            if (k == Keys.Back || k == Keys.Delete) Value = Keys.None;
            else if (global ? HotkeyText.IsValid(k) : HotkeyText.IsKey(k)) Value = k;
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            // Print Screen присылает только отпускание клавиши
            if (global && (m.Msg == 0x0101 || m.Msg == 0x0105) && (Keys)(int)m.WParam == Keys.PrintScreen)
            {
                Value = Keys.PrintScreen | Control.ModifierKeys;
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            Theme.Fill(g, r, 7 * K, Theme.Lerp(Theme.Field, Color.FromArgb(31, 33, 39), hover.Value));
            Theme.Stroke(g, r, 7 * K, Theme.Lerp(Theme.Lerp(Theme.Border, Color.FromArgb(72, 75, 86), hover.Value), Theme.Accent, focus.Value), (1 + focus.Value) * K);

            if (value == Keys.None)
            {
                using (Font f = Theme.Ui(13 * K))
                    Theme.Draw(g, Focused ? L.T("key.Press") : L.T("key.None"), f, new Rectangle(0, 0, Width, Height),
                        Focused ? Theme.AccentHot : Theme.Sub, Theme.Center);
                return;
            }

            string[] parts = HotkeyText.Parts(value);
            using (Font f = Theme.Ui(12.5f * K, FontStyle.Bold))
            {
                int gap = S(5), pad = S(8), h = Height - S(14), total = -gap;
                int[] w = new int[parts.Length];
                for (int i = 0; i < parts.Length; i++) { w[i] = TextRenderer.MeasureText(parts[i], f).Width + pad; total += w[i] + gap; }
                int x = (Width - total) / 2, y = (Height - h) / 2 - S(1);
                for (int i = 0; i < parts.Length; i++)
                {
                    RectangleF cap = new RectangleF(x, y, w[i], h);
                    Theme.Fill(g, new RectangleF(cap.X, cap.Y + S(2), cap.Width, cap.Height), 5 * K, Color.FromArgb(22, 23, 27));
                    Theme.Fill(g, cap, 5 * K, Theme.Lerp(Color.FromArgb(54, 57, 66), Color.FromArgb(40, 70, 120), focus.Value));
                    Theme.Draw(g, parts[i], f, Rectangle.Round(cap), Theme.Text, Theme.Center);
                    x += w[i] + gap;
                }
            }

            if (!Focused && hover.Value > 0.01f)
            {
                bool over = ClearBox.Contains(PointToClient(Cursor.Position));
                Rectangle c = ClearBox;
                Theme.Fill(g, c, c.Width / 2f, Theme.Alpha(over ? Theme.Danger : Theme.Hover, hover.Value));
                using (Font f = Theme.Icons(9 * K))
                    Theme.Draw(g, "", f, c, Theme.Alpha(Color.White, hover.Value), Theme.Center);
            }
        }
    }

    // Выпадающий список в тёмном стиле
    class DropButton : Widget
    {
        public readonly List<KeyValuePair<int, string>> Items = new List<KeyValuePair<int, string>>();
        int selected;
        public event EventHandler Changed;

        public DropButton() { TabStop = true; }

        public int Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty); }
        }

        string Label
        {
            get
            {
                foreach (KeyValuePair<int, string> p in Items) if (p.Key == selected) return p.Value;
                return "";
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Focus();
            ContextMenuStrip m = Theme.Menu(K);
            foreach (KeyValuePair<int, string> p in Items)
            {
                int a = p.Key;
                ToolStripMenuItem i = Theme.Item(m, p.Value, K, delegate { Selected = a; });
                i.Checked = a == selected;
            }
            m.MinimumSize = new Size(Width, 0);
            m.Closed += delegate { BeginInvoke(new Action(m.Dispose)); };
            m.Show(this, new Point(0, Height + S(4)));
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            Theme.Fill(g, r, 7 * K, Theme.Lerp(Theme.Field, Color.FromArgb(31, 33, 39), hover.Value));
            Theme.Stroke(g, r, 7 * K, Theme.Lerp(Theme.Lerp(Theme.Border, Color.FromArgb(72, 75, 86), hover.Value), Theme.Accent, focus.Value), (1 + focus.Value) * K);
            using (Font f = Theme.Ui(13 * K))
                Theme.Draw(g, Label, f, new Rectangle(S(12), 0, Width - S(40), Height), Theme.Text, Theme.Left);
            using (Font f = Theme.Icons(10 * K))
                Theme.Draw(g, "", f, new Rectangle(Width - S(32), 0, S(22), Height), Theme.Lerp(Theme.Sub, Theme.Text, hover.Value), Theme.Center);
        }
    }

    // Боковое меню разделов с плавным индикатором
    class SideNav : Widget
    {
        readonly string[] glyphs, names;
        int index, hot = -1;
        Tween pos = new Tween();
        Tween[] hov;
        Icon icon;
        public event Action<int> Changed;

        public SideNav(string[] glyphs, string[] names, Icon appIcon)
        {
            this.glyphs = glyphs;
            this.names = names;
            icon = appIcon;
            hov = new Tween[names.Length];
            for (int i = 0; i < hov.Length; i++) hov[i] = new Tween();
            SetStyle(ControlStyles.Selectable, false);
        }

        public int Index { get { return index; } }
        int Top0 { get { return S(92); } }
        Rectangle ItemRect(int i) { return new Rectangle(S(12), Top0 + i * S(44), Width - S(24), S(38)); }

        public void Select(int i)
        {
            if (i == index) return;
            index = i;
            pos.To(i, 260, delegate { Invalidate(); });
            if (Changed != null) Changed(i);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = -1;
            for (int i = 0; i < names.Length; i++) if (ItemRect(i).Contains(e.Location)) h = i;
            Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
            if (h == hot) return;
            if (hot >= 0) hov[hot].To(0, 200, delegate { Invalidate(); });
            hot = h;
            if (hot >= 0) hov[hot].To(1, 120, delegate { Invalidate(); });
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hot >= 0) hov[hot].To(0, 200, delegate { Invalidate(); });
            hot = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            for (int i = 0; i < names.Length; i++) if (ItemRect(i).Contains(e.Location)) Select(i);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Side);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (icon != null)
                using (Bitmap b = icon.ToBitmap()) g.DrawImage(b, new Rectangle(S(20), S(26), S(32), S(32)));
            using (Font f = Theme.Ui(16 * K, FontStyle.Bold))
                Theme.Draw(g, L.T("app"), f, new Rectangle(S(62), S(22), Width - S(66), S(22)), Theme.Text, Theme.Left);
            using (Font f = Theme.Ui(12 * K))
                Theme.Draw(g, L.T("set.Settings"), f, new Rectangle(S(62), S(44), Width - S(66), S(18)), Theme.Sub, Theme.Left);

            // индикатор едет между пунктами
            Rectangle a = ItemRect(0);
            RectangleF ind = new RectangleF(a.X, a.Y + pos.Value * S(44), a.Width, a.Height);
            Theme.Fill(g, ind, 8 * K, Color.FromArgb(40, 47, 129, 247));
            Theme.Fill(g, new RectangleF(ind.X, ind.Y + S(9), S(3), ind.Height - S(18)), 1.5f * K, Theme.Accent);

            using (Font f = Theme.Ui(13.5f * K))
            using (Font gf = Theme.Icons(16 * K))
                for (int i = 0; i < names.Length; i++)
                {
                    Rectangle r = ItemRect(i);
                    if (i != index && hov[i].Value > 0.01f) Theme.Fill(g, r, 8 * K, Theme.Alpha(Theme.Hover, hov[i].Value * 0.7f));
                    Color c = i == index ? Theme.Text : Theme.Lerp(Theme.Sub, Theme.Text, hov[i].Value);
                    Theme.Draw(g, glyphs[i], gf, new Rectangle(r.X + S(14), r.Y, S(20), r.Height), i == index ? Theme.AccentHot : c, Theme.Center);
                    Theme.Draw(g, names[i], f, new Rectangle(r.X + S(46), r.Y, r.Width - S(50), r.Height), c, Theme.Left);
                }

            using (Font f = Theme.Ui(11.5f * K))
                Theme.Draw(g, L.F("set.Version", "2.2"), f, new Rectangle(S(24), Height - S(40), Width - S(30), S(20)), Color.FromArgb(96, 99, 108), Theme.Left);
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
        }
    }

    // ───────────────────────────── Всплывающее уведомление ─────────────────────────────

    class Toast : Form
    {
        static Toast current;
        Bitmap thumb;
        string title, text, path;
        bool error, hovering, leaving;
        float k;
        int baseY;
        Timer life = new Timer();

        public static void Popup(string title, string text, Image image, string path, bool error)
        {
            if (current != null && !current.IsDisposed) current.Close();
            current = new Toast(title, text, image, path, error);
            current.Show();
        }

        Toast(string title, string text, Image image, string path, bool error)
        {
            this.title = title;
            this.text = text;
            this.path = path;
            this.error = error;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Theme.Card;
            DoubleBuffered = true;
            AutoScaleMode = AutoScaleMode.None;
            Opacity = 0;
            Point cur = Cursor.Position;
            k = Native.ScaleAt(cur);

            int tw = 0, th = 0;
            if (image != null)
            {
                float f = Math.Min(S(96) / (float)image.Width, S(64) / (float)image.Height);
                tw = Math.Max(1, (int)(image.Width * f));
                th = Math.Max(1, (int)(image.Height * f));
                thumb = new Bitmap(tw, th);
                using (Graphics g = Graphics.FromImage(thumb))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(image, 0, 0, tw, th);
                }
            }
            int w = S(380), h = S(thumb != null ? 92 : 78);
            Rectangle wa = Screen.FromPoint(cur).WorkingArea;
            baseY = wa.Bottom - h - S(18);
            Bounds = new Rectangle(wa.Right - w - S(18), baseY + S(16), w, h);
            using (GraphicsPath p = Theme.Round(new RectangleF(0, 0, w, h), S(12))) Region = new Region(p);
            Cursor = path != null ? Cursors.Hand : Cursors.Default;
            life.Interval = error ? 6000 : 3200;
            life.Tick += delegate { if (!hovering) FadeOut(); };
        }

        int S(float v) { return (int)Math.Round(v * k); }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x80 | 0x08000000;   // без кнопки в панели задач и без фокуса
                cp.ClassStyle |= 0x20000;           // тень
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Anim.Run(this, 260, delegate(float t)
            {
                float v = Anim.Out(t);
                Opacity = v;
                Top = baseY + (int)(S(16) * (1 - v));
            }, null);
            life.Start();
        }

        void FadeOut()
        {
            if (leaving) return;
            leaving = true;
            life.Stop();
            Anim.Run(this, 220, delegate(float t)
            {
                Opacity = 1 - t;
                Top = baseY + (int)(S(10) * t * t);
            }, delegate { Close(); });
        }

        protected override void OnMouseEnter(EventArgs e) { hovering = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovering = false; Invalidate(); life.Stop(); life.Start(); base.OnMouseLeave(e); }

        protected override void OnClick(EventArgs e)
        {
            if (path != null && File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
            else if (path != null && Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
            FadeOut();
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(hovering && path != null ? Color.FromArgb(42, 44, 51) : Theme.Card);
            Theme.Stroke(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), S(12), Theme.Border, 1);
            int x = S(16);
            if (thumb != null)
            {
                Rectangle tr = new Rectangle(S(14), (Height - thumb.Height) / 2, thumb.Width, thumb.Height);
                using (GraphicsPath p = Theme.Round(tr, S(6)))
                {
                    g.SetClip(p);
                    g.DrawImage(thumb, tr);
                    g.ResetClip();
                }
                Theme.Stroke(g, tr, S(6), Color.FromArgb(70, 255, 255, 255), 1);
                x = tr.Right + S(14);
            }
            Color mark = error ? Theme.Danger : Theme.Ok;
            int cy = S(thumb != null ? 22 : 20);
            Theme.Fill(g, new RectangleF(x, cy - S(9), S(18), S(18)), S(9), mark);
            using (Font f = Theme.Icons(10 * k))
                Theme.Draw(g, error ? "" : "", f, new Rectangle(x, cy - S(9), S(18), S(18)), Color.White, Theme.Center);
            using (Font f = Theme.Ui(14.5f * k, FontStyle.Bold))
                Theme.Draw(g, title, f, new Rectangle(x + S(26), cy - S(11), Width - x - S(40), S(22)), Theme.Text, Theme.Left);
            using (Font f = Theme.Ui(12.5f * k))
            {
                Theme.Draw(g, text, f, new Rectangle(x, cy + S(14), Width - x - S(16), S(36)), Theme.Sub,
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Anim.Stop(this);
                life.Dispose();
                if (thumb != null) thumb.Dispose();
                if (current == this) current = null;
            }
            base.Dispose(disposing);
        }
    }
}
