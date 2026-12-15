using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Threading;

namespace Screenshoter
{
    // Цвета, шрифт и рисование — как в Windows-версии
    static class Look
    {
        public static readonly Color Bg = Color.FromRgb(23, 24, 28);
        public static readonly Color Side = Color.FromRgb(29, 30, 35);
        public static readonly Color Card = Color.FromRgb(36, 38, 44);
        public static readonly Color Field = Color.FromRgb(27, 28, 33);
        public static readonly Color Hover = Color.FromRgb(50, 52, 60);
        public static readonly Color Line = Color.FromRgb(46, 48, 56);
        public static readonly Color Border = Color.FromRgb(56, 58, 66);
        public static readonly Color Text = Color.FromRgb(238, 239, 242);
        public static readonly Color Sub = Color.FromRgb(150, 153, 163);
        public static readonly Color Accent = Color.FromRgb(47, 129, 247);
        public static readonly Color AccentHot = Color.FromRgb(82, 152, 255);
        public static readonly Color Danger = Color.FromRgb(232, 72, 77);
        public static readonly Color Panel = Color.FromRgb(30, 31, 36);

        static readonly Dictionary<uint, IBrush> brushes = new Dictionary<uint, IBrush>();
        public static IBrush B(Color c)
        {
            IBrush b;
            if (!brushes.TryGetValue(c.ToUInt32(), out b)) brushes[c.ToUInt32()] = b = new ImmutableSolidColorBrush(c);
            return b;
        }

        public static Color Lerp(Color a, Color b, float t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }

        public static Color Alpha(Color c, float a) { return Color.FromArgb((byte)(255 * Math.Max(0f, Math.Min(1f, a))), c.R, c.G, c.B); }
        public static Color A(byte a, Color c) { return Color.FromArgb(a, c.R, c.G, c.B); }

        public static readonly Typeface Ui = new Typeface(FontFamily.Default);
        public static readonly Typeface UiBold = new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);

        public static FormattedText Fmt(string s, double size, Color c, bool bold = false)
        {
            return new FormattedText(s ?? "", CultureInfo.InvariantCulture, L.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
                bold ? UiBold : Ui, size, B(c));
        }

        public static void Fill(DrawingContext g, Rect r, double radius, Color c)
        {
            g.DrawRectangle(B(c), null, r, radius, radius);
        }

        // Текст по центру или слева в прямоугольнике
        public static void Draw(DrawingContext g, FormattedText t, Rect r, bool center)
        {
            double x = center ? r.X + (r.Width - t.Width) / 2 : r.X;
            g.DrawText(t, new Point(Math.Round(x), Math.Round(r.Y + (r.Height - t.Height) / 2)));
        }
    }

    // Простые анимации по таймеру интерфейса
    static class Anim
    {
        public static bool Enabled = true;

        class Job { public long Start; public int Ms; public Action<float> Step; public Action Done; }
        static readonly Dictionary<object, Job> jobs = new Dictionary<object, Job>();
        static DispatcherTimer timer;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        public static float Out(float t) { return 1 - (1 - t) * (1 - t) * (1 - t); }

        public static void Run(object key, int ms, Action<float> step, Action done)
        {
            if (!Enabled || ms <= 0)
            {
                Stop(key);
                step(1);
                done?.Invoke();
                return;
            }
            jobs[key] = new Job { Start = clock.ElapsedMilliseconds, Ms = ms, Step = step, Done = done };
            if (timer == null)
            {
                timer = new DispatcherTimer(TimeSpan.FromMilliseconds(1000.0 / 60), DispatcherPriority.Render, Tick);
            }
            if (!timer.IsEnabled) timer.Start();
            step(0);
        }

        public static void Stop(object key) { jobs.Remove(key); }
        public static bool Running(object key) { return jobs.ContainsKey(key); }

        static void Tick(object sender, EventArgs e)
        {
            long now = clock.ElapsedMilliseconds;
            foreach (KeyValuePair<object, Job> p in new List<KeyValuePair<object, Job>>(jobs))
            {
                Job j = p.Value;
                float t = Math.Min(1f, (now - j.Start) / (float)j.Ms);
                j.Step(t);
                if (t >= 1 && jobs.TryGetValue(p.Key, out Job cur) && cur == j)
                {
                    jobs.Remove(p.Key);
                    j.Done?.Invoke();
                }
            }
            if (jobs.Count == 0) timer.Stop();
        }
    }

    // Значение, плавно идущее к цели (подсветка кнопок и т. п.)
    class Tween
    {
        public float Value;
        float from, to;
        public void Set(float v) { Anim.Stop(this); Value = from = to = v; }
        public void To(float target, int ms, Action changed)
        {
            if (target == to && Anim.Running(this)) return;
            from = Value;
            to = target;
            Anim.Run(this, ms, t => { Value = from + (to - from) * Anim.Out(t); changed(); }, null);
        }
    }

    // Значки контурами в квадрате 24×24
    static class Icons
    {
        static readonly Dictionary<string, Geometry> cache = new Dictionary<string, Geometry>();
        static readonly Dictionary<string, string> paths = new Dictionary<string, string>
        {
            ["Full"] = "M4,9 V4 H9 M15,4 H20 V9 M20,15 V20 H15 M9,20 H4 V15",
            ["Window"] = "M4,5 H20 V19 H4 Z M4,9 H20",
            ["Undo"] = "M9,5 L4,10 L9,15 M4,10 H15 A5,5 0 0 1 15,20 H11",
            ["Redo"] = "M15,5 L20,10 L15,15 M20,10 H9 A5,5 0 0 0 9,20 H13",
            ["Copy"] = "M9,9 H20 V20 H9 Z M5,15 V4 H16",
            ["Save"] = "M12,4 V15 M7,10 L12,15 L17,10 M5,20 H19",
            ["SaveAs"] = "M3,6 H10 L12,8 H21 V19 H3 Z",
            ["Close"] = "M6,6 L18,18 M18,6 L6,18",
            ["Pen"] = "M4,20 L5,15 L15,5 L19,9 L9,19 Z M13,7 L17,11",
            ["Marker"] = "M9,15 L16,4 L20,7 L13,18 Z M9,15 L7,19 H11 M4,21 H20",
            ["Text"] = "M5,7 V4 H19 V7 M12,4 V20 M9,20 H15",
            ["Settings"] = "M12,8 A4,4 0 1 0 12.01,8 Z M12,2 V5 M12,19 V22 M2,12 H5 M19,12 H22 M4.9,4.9 L7,7 M17,17 L19.1,19.1 M4.9,19.1 L7,17 M17,7 L19.1,4.9",
            ["Keyboard"] = "M3,6 H21 V18 H3 Z M7,14 H17 M7,10 H8 M11,10 H12 M15,10 H16",
            ["Tools"] = "M4,20 L14,10 M14,10 A4,4 0 1 0 18,6 L16,8 L14,6 L16,4 A4,4 0 0 0 14,10",
            ["Mouse"] = "M8,3 H16 A3,3 0 0 1 19,6 V15 A7,7 0 0 1 5,15 V6 A3,3 0 0 1 8,3 Z M12,3 V9",
            ["Reset"] = "M4,12 A8,8 0 1 0 7,6 M4,3 V8 H9",
            ["Warn"] = "M12,3 L22,20 H2 Z M12,9 V14 M12,17 V17.5",
            ["Folder"] = "M3,6 H10 L12,8 H21 V19 H3 Z",
            ["Check"] = "M5,12 L10,17 L19,7"
        };

        public static Geometry Get(string name)
        {
            Geometry g;
            if (!cache.TryGetValue(name, out g)) cache[name] = g = Geometry.Parse(paths[name]);
            return g;
        }

        // Значок в квадрате size с центром c
        public static void Draw(DrawingContext ctx, string name, Point c, double size, Color color, double stroke = 1.7)
        {
            double k = size / 24;
            using (ctx.PushTransform(Matrix.CreateScale(k, k) * Matrix.CreateTranslation(c.X - size / 2, c.Y - size / 2)))
                ctx.DrawGeometry(null, new Pen(Look.B(color), stroke, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Get(name));
        }
    }
}
