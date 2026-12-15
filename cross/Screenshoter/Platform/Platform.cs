using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using SkiaSharp;

namespace Screenshoter
{
    // Один монитор в момент снимка. Bounds — в единицах рабочего стола системы
    // (пиксели на Linux, точки на Mac); Shot — настоящие пиксели снимка.
    class Monitor
    {
        public PixelRect Bounds;
        public SKBitmap Shot;
        public double PixelsPerUnit => Bounds.Width > 0 ? (double)Shot.Width / Bounds.Width : 1;

        // Прямоугольник рабочего стола → пиксели снимка этого монитора
        public PixelRect ToShot(PixelRect r)
        {
            double k = PixelsPerUnit;
            int l = (int)Math.Round((r.X - Bounds.X) * k), t = (int)Math.Round((r.Y - Bounds.Y) * k);
            int rr = (int)Math.Round((r.Right - Bounds.X) * k), b = (int)Math.Round((r.Bottom - Bounds.Y) * k);
            return Geo.Intersect(new PixelRect(l, t, rr - l, b - t), new PixelRect(0, 0, Shot.Width, Shot.Height));
        }

        public bool Contains(PixelPoint p) { return Geo.Contains(Bounds, p); }
    }

    // Окно на рабочем столе в момент снимка
    class WinInfo
    {
        public long Id;
        public PixelRect Bounds;   // в единицах рабочего стола
        public string Title;
        public WinInfo(long id, PixelRect b, string t) { Id = id; Bounds = b; Title = t; }
    }

    class Capture : IDisposable
    {
        public Monitor[] Monitors;
        public WinInfo[] Windows = new WinInfo[0];   // сверху вниз
        public long Foreground;
        public PixelPoint Cursor;

        public Monitor MonitorAt(PixelPoint p)
        {
            foreach (Monitor m in Monitors) if (m.Contains(p)) return m;
            return Monitors[0];
        }

        public void Dispose() { foreach (Monitor m in Monitors) m.Shot?.Dispose(); }
    }

    interface IHotkeys
    {
        // Сообщение об ошибке или null
        string Register(int id, Combo c);
        void UnregisterAll();
        event Action<int> Pressed;
    }

    abstract class PlatformBase
    {
        public virtual bool CanListWindows => true;
        public virtual string Name => GetType().Name;

        public abstract Task<Capture> CaptureAsync();
        public abstract IHotkeys Hotkeys { get; }

        // Перед снимком: разрешения и т. п. Ошибка — текст для пользователя
        public virtual string CheckAccess() { return null; }

        // Окно выбора поверх всего на нужном мониторе
        public virtual void PlaceOverlay(Window w, Monitor m)
        {
            // Размер задаём явно: не все оконные менеджеры выполняют запрос полного экрана
            double k = App.ScalingAt(m.Bounds);
            w.Position = m.Bounds.Position;
            w.Width = m.Bounds.Width / k;
            w.Height = m.Bounds.Height / k;
            w.WindowState = WindowState.FullScreen;
        }

        public static PlatformBase Create()
        {
            string demo = Environment.GetEnvironmentVariable("SCREENSHOTER_DEMO");
            if (!string.IsNullOrEmpty(demo)) return new DemoPlatform(demo);
            if (Os.IsMac) return new Mac.MacPlatform();
            if (Os.IsWayland) return new Linux.WaylandPlatform();
            if (Os.IsLinux) return new Linux.X11Platform();
            return new DemoPlatform(null);
        }

        // Разрезать общий снимок рабочего стола на мониторы
        public static Monitor[] Split(SKBitmap all, PixelRect union, IList<PixelRect> screens)
        {
            double k = union.Width > 0 ? (double)all.Width / union.Width : 1;
            List<Monitor> list = new List<Monitor>();
            foreach (PixelRect s in screens)
            {
                PixelRect px = Geo.Intersect(new PixelRect((int)Math.Round((s.X - union.X) * k), (int)Math.Round((s.Y - union.Y) * k),
                    (int)Math.Round(s.Width * k), (int)Math.Round(s.Height * k)), new PixelRect(0, 0, all.Width, all.Height));
                if (Geo.IsEmpty(px)) continue;
                SKBitmap part = new SKBitmap(px.Width, px.Height, SKColorType.Bgra8888, SKAlphaType.Premul);
                using (SKCanvas c = new SKCanvas(part))
                    c.DrawBitmap(all, Geo.Sk(px), new SKRect(0, 0, px.Width, px.Height));
                list.Add(new Monitor { Bounds = s, Shot = part });
            }
            if (list.Count == 0) list.Add(new Monitor { Bounds = union, Shot = all.Copy() });
            return list.ToArray();
        }

        public static PixelRect Union(IList<PixelRect> rects)
        {
            if (rects.Count == 0) return default;
            int l = int.MaxValue, t = int.MaxValue, r = int.MinValue, b = int.MinValue;
            foreach (PixelRect x in rects)
            {
                l = Math.Min(l, x.X); t = Math.Min(t, x.Y); r = Math.Max(r, x.Right); b = Math.Max(b, x.Bottom);
            }
            return new PixelRect(l, t, r - l, b - t);
        }
    }

    // Без настоящего экрана: картинка из файла (для проверки и разработки на Windows)
    class DemoPlatform : PlatformBase
    {
        readonly string file;
        public DemoPlatform(string imageFile) { file = imageFile; }

        class NoKeys : IHotkeys
        {
            public string Register(int id, Combo c) { return null; }
            public void UnregisterAll() { }
#pragma warning disable 67
            public event Action<int> Pressed;
#pragma warning restore 67
        }
        readonly NoKeys keys = new NoKeys();
        public override IHotkeys Hotkeys => keys;

        public override void PlaceOverlay(Window w, Monitor m)
        {
            w.Position = new PixelPoint(0, 0);
            w.Width = m.Bounds.Width;
            w.Height = m.Bounds.Height;
        }

        public override Task<Capture> CaptureAsync()
        {
            SKBitmap b = file != null && File.Exists(file) ? SKBitmap.Decode(file) : null;
            if (b == null) b = Sample(1280, 800);
            else if (b.ColorType != SKColorType.Bgra8888) { SKBitmap c = b.Copy(SKColorType.Bgra8888); b.Dispose(); b = c; }
            PixelRect r = new PixelRect(0, 0, b.Width, b.Height);
            Capture cap = new Capture
            {
                Monitors = new[] { new Monitor { Bounds = r, Shot = b } },
                Windows = new[]
                {
                    new WinInfo(1, new PixelRect(r.Width / 8, r.Height / 8, r.Width / 2, r.Height / 2), "Demo window"),
                    new WinInfo(2, new PixelRect(r.Width / 3, r.Height / 3, r.Width / 2, r.Height / 2), "Second window")
                },
                Foreground = 1,
                Cursor = new PixelPoint(r.Width / 2, r.Height / 2)
            };
            return Task.FromResult(cap);
        }

        // Картинка-заглушка: градиент и пара «окон»
        public static SKBitmap Sample(int w, int h)
        {
            SKBitmap b = new SKBitmap(w, h, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (SKCanvas c = new SKCanvas(b))
            using (SKPaint p = new SKPaint { IsAntialias = true })
            {
                p.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(w, h),
                    new[] { new SKColor(40, 90, 160), new SKColor(150, 60, 120) }, SKShaderTileMode.Clamp);
                c.DrawRect(0, 0, w, h, p);
                p.Shader = null;
                p.Color = new SKColor(245, 245, 248);
                c.DrawRect(w / 8, h / 8, w / 2, h / 2, p);
                p.Color = new SKColor(30, 30, 36);
                c.DrawRect(w / 3, h / 3, w / 2, h / 2, p);
                p.Color = new SKColor(255, 200, 40);
                for (int i = 0; i < 12; i++) c.DrawCircle(w / 8 + 40 + i * 30, h / 8 + 60, 10, p);
            }
            return b;
        }
    }
}
