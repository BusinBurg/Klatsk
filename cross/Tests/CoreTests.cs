using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Input;
using Screenshoter;
using SkiaSharp;
using Xunit;

namespace Screenshoter.Tests
{
    public class CoreTests
    {
        [Fact]
        public void AllTranslationsComplete()
        {
            Assert.Empty(L.Missing());
            Assert.Empty(Tr.Missing());
            Assert.Equal(15, L.Codes.Length);
            // Каждая новая надпись переведена на каждый язык (не пустая)
            foreach (string key in Tr.Keys)
                for (int i = 0; i < L.Codes.Length; i++)
                {
                    L.Set(L.Codes[i]);
                    Assert.False(string.IsNullOrWhiteSpace(Tr.T(key)), key + " / " + L.Codes[i]);
                }
            L.Set("en");
        }

        [Theory]
        [InlineData("pt_BR.UTF-8", "pt")]
        [InlineData("zh-Hans-CN", "zh")]
        [InlineData("ru_RU", "ru")]
        [InlineData("de", "de")]
        [InlineData("", "en")]
        public void LocaleCodes(string locale, string code)
        {
            Assert.Equal(code, Os.Code(locale));
        }

        [Fact]
        public void ComboRoundTrip()
        {
            Combo c = new Combo(Key.S, Mods.Ctrl | Mods.Shift);
            Assert.Equal("Ctrl+Shift+S", c.ToString());
            Assert.Equal(c, Combo.Parse(c.ToString()));
            Assert.Equal(new Combo(Key.PrintScreen), Combo.Parse("PrintScreen"));
            Assert.Equal(new Combo(Key.PrintScreen), new Combo(Key.Snapshot));
            Assert.Equal(new Combo(Key.D1, Mods.Meta | Mods.Alt), Combo.Parse("cmd+option+D1"));
            Assert.True(Combo.Parse("").IsNone);
            Assert.True(Combo.Parse("Ctrl+Nonsense").IsNone);
        }

        [Fact]
        public void GlobalShortcutRules()
        {
            Assert.True(new Combo(Key.PrintScreen).IsValidGlobal);
            Assert.True(new Combo(Key.F9).IsValidGlobal);
            Assert.True(new Combo(Key.D1, Mods.Ctrl | Mods.Shift).IsValidGlobal);
            Assert.False(new Combo(Key.A).IsValidGlobal);              // мешало бы набирать текст
            Assert.False(new Combo(Key.A, Mods.Shift).IsValidGlobal);
            Assert.False(new Combo(Key.LeftCtrl, Mods.Ctrl).IsValidGlobal);
        }

        [Fact]
        public void SettingsRoundTrip()
        {
            string dir = Path.Combine(Path.GetTempPath(), "scr-test-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(dir, "settings.ini");
            try
            {
                Settings s = Settings.Load(file);
                Assert.True(s.FirstRun);
                s.AreaKey = new Combo(Key.F8);
                s.Keymap[Act.Copy] = new Combo(Key.K, Mods.Ctrl);
                s.Color = new SKColor(1, 2, 3);
                s.Level = 2;
                s.Folder = "/tmp/shots";
                s.Language = "ja";
                s.Animations = false;
                s.RightClick = Act.Close;
                s.Save();

                Settings t = Settings.Load(file);
                Assert.False(t.FirstRun);
                Assert.Equal(new Combo(Key.F8), t.AreaKey);
                Assert.Equal(Settings.DefaultFull, t.FullKey);
                Assert.Equal(new Combo(Key.K, Mods.Ctrl), t.Keymap[Act.Copy]);
                Assert.Equal(new SKColor(1, 2, 3), t.Color);
                Assert.Equal(2, t.Level);
                Assert.Equal("/tmp/shots", t.Folder);
                Assert.Equal("ja", t.Language);
                Assert.False(t.Animations);
                Assert.Equal(Act.Close, t.RightClick);
                Assert.Equal(Act.Copy, t.ActFor(new Combo(Key.K, Mods.Ctrl)));
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public void DefaultKeysDoNotClash()
        {
            Settings s = new Settings();
            var all = s.Keymap.Values.Concat(new[] { s.AreaKey, s.FullKey, s.WindowKey }).Where(k => !k.IsNone).ToList();
            Assert.Equal(all.Count, all.Distinct().Count());
            Assert.True(s.AreaKey.IsValidGlobal && s.FullKey.IsValidGlobal && s.WindowKey.IsValidGlobal);
        }

        [Fact]
        public void StraightLinesAndSquares()
        {
            PixelPoint a = new PixelPoint(10, 10);
            Assert.Equal(new PixelPoint(110, 10), Geo.Straight(a, new PixelPoint(110, 14), Act.Line));
            PixelPoint d = Geo.Straight(a, new PixelPoint(80, 90), Act.Arrow);
            Assert.Equal(d.X - a.X, d.Y - a.Y);                          // 45°
            Assert.Equal(new PixelPoint(60, 60), Geo.Straight(a, new PixelPoint(60, 30), Act.Rect));
            Assert.Equal(new PixelPoint(-40, 60), Geo.Straight(a, new PixelPoint(-40, 30), Act.Ellipse));
        }

        [Fact]
        public void SpanAndIntersect()
        {
            Assert.Equal(new PixelRect(5, 6, 6, 5), Geo.Span(10, 10, 5, 6));
            Assert.Equal(new PixelRect(5, 5, 5, 5), Geo.Intersect(new PixelRect(0, 0, 10, 10), new PixelRect(5, 5, 10, 10)));
            Assert.True(Geo.IsEmpty(Geo.Intersect(new PixelRect(0, 0, 4, 4), new PixelRect(5, 5, 4, 4))));
        }

        static SKBitmap Plain(SKColor c)
        {
            SKBitmap b = new SKBitmap(200, 120, SKColorType.Bgra8888, SKAlphaType.Premul);
            b.Erase(c);
            return b;
        }

        static int Changed(SKBitmap a, SKBitmap b)
        {
            int n = 0;
            for (int y = 0; y < a.Height; y++)
                for (int x = 0; x < a.Width; x++)
                    if (a.GetPixel(x, y) != b.GetPixel(x, y)) n++;
            return n;
        }

        [Theory]
        [InlineData((int)Act.Pen)]
        [InlineData((int)Act.Marker)]
        [InlineData((int)Act.Line)]
        [InlineData((int)Act.Arrow)]
        [InlineData((int)Act.Rect)]
        [InlineData((int)Act.Ellipse)]
        public void ShapesPaint(int toolId)
        {
            Act tool = (Act)toolId;
            using (SKBitmap before = Plain(SKColors.White))
            using (SKBitmap b = before.Copy())
            using (SKCanvas g = new SKCanvas(b))
            {
                Shape s = new Shape { Tool = tool, Color = new SKColor(232, 38, 38), Width = 5 };
                s.Points.Add(new PixelPoint(20, 20));
                s.Points.Add(new PixelPoint(90, 60));
                s.Points.Add(new PixelPoint(160, 90));
                Assert.False(s.IsEmpty);
                s.Draw(g, b);
                g.Flush();
                Assert.True(Changed(before, b) > 100, tool + " drew nothing");
                // Маркер полупрозрачный, остальные — точно цветом
                SKColor mid = b.GetPixel(90, 60);
                if (tool == Act.Marker) Assert.True(mid.Green > 100 && mid.Red > 200);
            }
        }

        [Fact]
        public void TextPaintsAnyScript()
        {
            foreach (string text in new[] { "Hello", "Привет", "你好" })
                using (SKBitmap before = Plain(SKColors.White))
                using (SKBitmap b = before.Copy())
                using (SKCanvas g = new SKCanvas(b))
                {
                    Shape s = new Shape { Tool = Act.Text, Color = SKColors.Black, Width = 5, Text = text };
                    s.Points.Add(new PixelPoint(10, 10));
                    s.Draw(g, b);
                    g.Flush();
                    Assert.True(Changed(before, b) > 30, text);
                }
            Shape empty = new Shape { Tool = Act.Text, Text = "  " };
            empty.Points.Add(new PixelPoint(0, 0));
            Assert.True(empty.IsEmpty);
        }

        [Fact]
        public void MosaicHidesDetail()
        {
            using (SKBitmap b = Plain(SKColors.White))
            {
                using (SKCanvas g = new SKCanvas(b))
                using (SKPaint p = new SKPaint { Color = SKColors.Black })
                    for (int x = 0; x < 200; x += 2) g.DrawRect(x, 0, 1, 120, p);   // мелкие полосы
                Shape s = new Shape { Tool = Act.Blur, Width = 5 };
                s.Points.Add(new PixelPoint(0, 0));
                s.Points.Add(new PixelPoint(99, 59));
                using (SKCanvas g = new SKCanvas(b)) s.Draw(g, b);
                // Внутри клетки цвет одинаковый, полос больше нет
                Assert.Equal(b.GetPixel(2, 2), b.GetPixel(3, 2));
                Assert.Equal(b.GetPixel(2, 2), b.GetPixel(10, 10));
                // Снаружи всё как было
                Assert.NotEqual(b.GetPixel(150, 100), b.GetPixel(151, 100));
            }
        }

        [Fact]
        public void SplitDesktopIntoMonitors()
        {
            using (SKBitmap all = new SKBitmap(300, 100, SKColorType.Bgra8888, SKAlphaType.Premul))
            {
                using (SKCanvas c = new SKCanvas(all))
                {
                    c.Clear(SKColors.Red);
                    using (SKPaint p = new SKPaint { Color = SKColors.Blue }) c.DrawRect(200, 0, 100, 100, p);
                }
                PixelRect[] screens = { new PixelRect(0, 0, 200, 100), new PixelRect(200, 0, 100, 100) };
                Monitor[] m = PlatformBase.Split(all, PlatformBase.Union(screens), screens);
                Assert.Equal(2, m.Length);
                Assert.Equal(200, m[0].Shot.Width);
                Assert.Equal(SKColors.Red, m[0].Shot.GetPixel(10, 10));
                Assert.Equal(SKColors.Blue, m[1].Shot.GetPixel(10, 10));
                // Окно на втором мониторе в пикселях его снимка
                Assert.Equal(new PixelRect(10, 20, 30, 40), m[1].ToShot(new PixelRect(210, 20, 30, 40)));
            }
        }

        [Fact]
        public void HiDpiMonitorMapsPointsToPixels()
        {
            Monitor m = new Monitor { Bounds = new PixelRect(1440, 0, 1280, 800), Shot = new SKBitmap(2560, 1600) };
            Assert.Equal(2.0, m.PixelsPerUnit);
            Assert.Equal(new PixelRect(200, 100, 400, 200), m.ToShot(new PixelRect(1540, 50, 200, 100)));
        }

        [Fact]
        public void PortalTriggerFormat()
        {
            Assert.Equal("CTRL+SHIFT+1", Linux.WaylandHotkeys.Trigger(new Combo(Key.D1, Mods.Ctrl | Mods.Shift)));
            Assert.Equal("Print", Linux.WaylandHotkeys.Trigger(new Combo(Key.PrintScreen)));
            Assert.Equal("ALT+LOGO+a", Linux.WaylandHotkeys.Trigger(new Combo(Key.A, Mods.Alt | Mods.Meta)));
        }

        [Fact]
        public void KeyCodesCoverDefaults()
        {
            Settings s = new Settings();
            foreach (Combo c in new[] { s.AreaKey, s.FullKey, s.WindowKey, new Combo(Key.PrintScreen), new Combo(Key.F12) })
            {
                Assert.True(Linux.X.Keysym(c.Key) != 0, c.ToString());
                Assert.True(Mac.MacHotkeys.KeyCode(c.Key) >= 0, c.ToString());
            }
        }

        [Fact]
        public void IpcDeliversCommands()
        {
            string sock = Path.Combine(Path.GetTempPath(), "scr-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".sock");
            using (Ipc server = Ipc.Listen(sock))
            {
                Assert.NotNull(server);
                string got = null;
                System.Threading.ManualResetEventSlim done = new System.Threading.ManualResetEventSlim();
                server.Command += c => { got = c; done.Set(); };
                Assert.Null(Ipc.Listen(sock));           // вторая копия не стартует
                Assert.True(Ipc.Send("area", sock));
                Assert.True(done.Wait(5000));
                Assert.Equal("area", got);
            }
            Assert.False(Ipc.Send("area", sock));
        }

        [Fact]
        public void OldNameSettingsAreCopiedOnce()
        {
            string dir = Path.Combine(Path.GetTempPath(), "klatsk-move-" + Guid.NewGuid().ToString("N"));
            string old = Path.Combine(dir, "Screenshoter", "settings.ini"), file = Path.Combine(dir, "Klatsk", "settings.ini");
            try
            {
                Assert.False(Os.CopyOldSettings(old, file));       // переносить нечего
                Directory.CreateDirectory(Path.GetDirectoryName(old));
                File.WriteAllText(old, "lang=ja\nlevel=2\n");
                Assert.True(Os.CopyOldSettings(old, file));
                Settings s = Settings.Load(file);
                Assert.False(s.FirstRun);
                Assert.Equal("ja", s.Language);
                Assert.Equal(2, s.Level);
                Assert.True(File.Exists(old));                     // старое не удаляем
                File.WriteAllText(file, "lang=de\n");
                Assert.False(Os.CopyOldSettings(old, file));       // новое не затираем
                Assert.Equal("de", Settings.Load(file).Language);
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [Fact]
        public void AutostartEntryLaunchesTray()
        {
            string t = Os.AutostartText("/home/u/Klatsk.AppImage");
            Assert.Contains("--tray", t);
            Assert.Contains("Klatsk.AppImage", t);
        }
    }
}
