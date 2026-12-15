using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Screenshoter;
using SkiaSharp;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(Screenshoter.Tests.TestApp))]

namespace Screenshoter.Tests
{
    public class TestApp
    {
        public static AppBuilder BuildAvaloniaApp()
        {
            App.Platform = new DemoPlatform(null);
            App.Config = new Settings();
            return AppBuilder.Configure<App>()
                .UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        }
    }

    public class UiTests
    {
        static readonly string Out = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "out");

        static void Snap(Window w, string name)
        {
            Directory.CreateDirectory(Out);
            Dispatcher.UIThread.RunJobs();
            using (var frame = w.CaptureRenderedFrame()) frame?.Save(Path.Combine(Out, name + ".png"));
        }

        static Settings Fresh(string folder = null)
        {
            Settings s = Settings.Load(Path.Combine(Path.GetTempPath(), "scr-ui-" + Guid.NewGuid().ToString("N"), "settings.ini"));
            if (folder != null) s.Folder = folder;
            return s;
        }

        static (OverlaySession, OverlayWindow, OverlayView) Open(Settings s, StartMode mode = StartMode.Area)
        {
            Anim.Enabled = false;
            L.Set("en");
            DemoPlatform p = new DemoPlatform(null);
            Capture c = p.CaptureAsync().Result;
            OverlaySession session = new OverlaySession(p, s, c, mode);
            OverlayWindow w = session.Windows[0];
            Dispatcher.UIThread.RunJobs();
            return (session, w, w.View);
        }

        static void Drag(Window w, Point a, Point b, RawInputModifiers mods = RawInputModifiers.None)
        {
            w.MouseMove(a, mods);
            w.MouseDown(a, MouseButton.Left, mods);
            w.MouseMove(new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2), mods);
            w.MouseMove(b, mods);
            w.MouseUp(b, MouseButton.Left, mods);
            Dispatcher.UIThread.RunJobs();
        }

        static Point BarPoint(OverlayView v, Point inBar)
        {
            return new Point(Canvas.GetLeft(v.Bar) + inBar.X, Canvas.GetTop(v.Bar) + inBar.Y);
        }

        [AvaloniaFact]
        public void SelectAreaWithMouse()
        {
            var (session, w, v) = Open(Fresh());
            Assert.Equal(1280, w.Bounds.Width);
            Assert.False(v.BarVisible && v.Bar.HasSelectionLayout);
            Snap(w, "01-start");

            Drag(w, new Point(100, 100), new Point(500, 400));
            Assert.Equal(new PixelRect(100, 100, 401, 301), v.Selection);
            Assert.True(v.BarVisible);
            Assert.True(v.Bar.HasSelectionLayout);
            Snap(w, "02-selected");

            // Перетаскивание выделения целиком
            Drag(w, new Point(300, 250), new Point(320, 260));
            Assert.Equal(new PixelRect(120, 110, 401, 301), v.Selection);

            // Ручка в правом нижнем углу
            Drag(w, new Point(520, 410), new Point(600, 450));
            Assert.Equal(new PixelRect(120, 110, 481, 341), v.Selection);

            // Стрелки сдвигают выделение, с Shift — на 10
            v.HandleKey(new Combo(Key.Left));
            v.HandleKey(new Combo(Key.Down, Mods.Shift));
            Assert.Equal(new PixelRect(119, 120, 481, 341), v.Selection);

            // Правый щелчок сбрасывает выделение, второй закрывает
            v.RightClick(new PixelPoint(10, 10));
            Assert.True(Geo.IsEmpty(v.Selection));
            v.RightClick(new PixelPoint(10, 10));
            Assert.True(v.Closing);
        }

        [AvaloniaFact]
        public void DrawUndoRedoWithToolbarAndKeys()
        {
            var (session, w, v) = Open(Fresh());
            Drag(w, new Point(80, 80), new Point(900, 600));

            // Инструмент с панели
            w.MouseMove(BarPoint(v, v.Bar.CenterOf(Act.Arrow)));
            w.MouseDown(BarPoint(v, v.Bar.CenterOf(Act.Arrow)), MouseButton.Left);
            w.MouseUp(BarPoint(v, v.Bar.CenterOf(Act.Arrow)), MouseButton.Left);
            Assert.Equal(Act.Arrow, v.Tool);
            Drag(w, new Point(150, 500), new Point(400, 300));
            Assert.Equal(1, v.ShapeCount);

            // Инструменты клавишами
            foreach ((Key k, Act a, Point from, Point to) in new[]
            {
                (Key.R, Act.Rect, new Point(450, 120), new Point(650, 260)),
                (Key.O, Act.Ellipse, new Point(680, 120), new Point(860, 260)),
                (Key.P, Act.Pen, new Point(120, 120), new Point(300, 220)),
                (Key.M, Act.Marker, new Point(120, 260), new Point(400, 262)),
                (Key.L, Act.Line, new Point(450, 320), new Point(860, 330)),
                (Key.B, Act.Blur, new Point(160, 140), new Point(420, 200))
            })
            {
                v.HandleKey(new Combo(k));
                Assert.Equal(a, v.Tool);
                Drag(w, from, to);
            }
            Assert.Equal(7, v.ShapeCount);

            // Цвет и толщина с панели
            w.MouseMove(BarPoint(v, v.Bar.CenterOfColor(ToolPanel.Palette[4])));
            w.MouseDown(BarPoint(v, v.Bar.CenterOfColor(ToolPanel.Palette[4])), MouseButton.Left);
            w.MouseUp(BarPoint(v, v.Bar.CenterOfColor(ToolPanel.Palette[4])), MouseButton.Left);
            Assert.Equal(ToolPanel.Palette[4], session.Settings.Color);
            Assert.True(v.Bar.ClickAt(v.Bar.CenterOfLevel(2)));
            Assert.Equal(2, session.Settings.Level);

            // Текст
            v.HandleKey(new Combo(Key.T));
            w.MouseDown(new Point(460, 420), MouseButton.Left);
            w.MouseUp(new Point(460, 420), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.NotNull(v.Input);
            Snap(w, "03-typing");
            v.TypeText("Привет, Screenshoter!");
            Assert.Equal(8, v.ShapeCount);
            Snap(w, "04-edited");

            Combo undo = session.Settings.Keymap[Act.Undo], redo = session.Settings.Keymap[Act.Redo];
            v.HandleKey(undo);
            v.HandleKey(undo);
            Assert.Equal(6, v.ShapeCount);
            v.HandleKey(redo);
            Assert.Equal(7, v.ShapeCount);

            // Esc сначала убирает инструмент, потом закрывает
            v.HandleKey(new Combo(Key.Escape));
            Assert.Equal(Act.Area, v.Tool);
            Assert.False(v.Closing);
            v.HandleKey(new Combo(Key.Escape));
            Assert.True(v.Closing);
        }

        [AvaloniaFact]
        public void ShiftDrawsSquares()
        {
            var (session, w, v) = Open(Fresh());
            Drag(w, new Point(50, 50), new Point(800, 700));
            v.HandleKey(new Combo(Key.R));
            Drag(w, new Point(100, 100), new Point(300, 160), RawInputModifiers.Shift);
            Assert.Equal(1, v.ShapeCount);
            SKBitmap b = v.Edited;
            // Квадрат 200×200: нижняя сторона на y = 300, а не на 160
            Assert.NotEqual(DemoPlatformPixel(b, 200, 160), b.GetPixel(200, 300));
        }

        static SKColor DemoPlatformPixel(SKBitmap b, int x, int y) { return b.GetPixel(x, y); }

        [AvaloniaFact]
        public void DoubleClickSelectsWindow()
        {
            var (session, w, v) = Open(Fresh());
            // Подсветка окна под курсором
            w.MouseMove(new Point(300, 200));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new PixelRect(160, 100, 640, 400), v.Hover);
            Snap(w, "05-hover");
            v.MouseDown(new PixelPoint(300, 200), 2, KeyModifiers.None);
            Assert.Equal(new PixelRect(160, 100, 640, 400), v.Selection);

            // Клавиша W: окно под курсором (второе окно сверху)
            v.ClearFromOther();
            v.MouseMove(new PixelPoint(1000, 600), KeyModifiers.None);
            v.HandleKey(new Combo(Key.W));
            Assert.Equal(new PixelRect(426, 266, 640, 400), v.Selection);

            // Ctrl/⌘ + A — весь экран
            v.HandleKey(session.Settings.Keymap[Act.Full]);
            Assert.Equal(new PixelRect(0, 0, 1280, 800), v.Selection);
        }

        [AvaloniaFact]
        public void StartModesPreselect()
        {
            var (s1, w1, v1) = Open(Fresh(), StartMode.Full);
            Assert.Equal(new PixelRect(0, 0, 1280, 800), v1.Selection);
            var (s2, w2, v2) = Open(Fresh(), StartMode.Window);
            Assert.Equal(new PixelRect(160, 100, 640, 400), v2.Selection);
            Snap(w2, "06-window-mode");
        }

        [AvaloniaFact]
        public void SaveWritesCroppedPng()
        {
            string dir = Path.Combine(Path.GetTempPath(), "scr-save-" + Guid.NewGuid().ToString("N"));
            try
            {
                Settings s = Fresh(dir);
                var (session, w, v) = Open(s);
                string saved = null;
                session.Saved = (path, png) => saved = path;
                Drag(w, new Point(10, 20), new Point(209, 119));
                v.HandleKey(new Combo(Key.P));
                Drag(w, new Point(20, 30), new Point(150, 100));
                v.Do(Act.Save);
                Dispatcher.UIThread.RunJobs();
                Assert.NotNull(saved);
                Assert.StartsWith(dir, saved);
                using (SKBitmap b = SKBitmap.Decode(saved))
                {
                    Assert.Equal(200, b.Width);
                    Assert.Equal(100, b.Height);
                }
                Assert.True(v.Closing);
            }
            finally { try { Directory.Delete(dir, true); } catch (Exception) { } }
        }

        [AvaloniaFact]
        public void SettingsWindowFindsConflicts()
        {
            L.Set("en");
            Anim.Enabled = false;
            Settings s = Fresh();
            string applied = null;
            SettingsWindow f = new SettingsWindow(s, () => { applied = "yes"; return null; }, null);
            f.Show();
            Dispatcher.UIThread.RunJobs();
            Snap(f, "10-settings-main");
            for (int i = 1; i < 4; i++) { f.ShowPage(i); Snap(f, "1" + i + "-settings-page" + i); }

            f.BoxFor(Act.Copy).Value = f.BoxFor(Act.Save).Value;
            Assert.NotNull(f.FindConflict());
            f.Commit();
            Assert.NotEqual("", f.Error);
            Assert.Null(applied);
            Snap(f, "14-settings-error");

            f.BoxFor(Act.Copy).Value = new Combo(Key.K, Mods.Ctrl | Mods.Alt);
            Assert.Null(f.FindConflict());
            f.Commit();
            Assert.Equal("yes", applied);
            Assert.Equal(new Combo(Key.K, Mods.Ctrl | Mods.Alt), s.Keymap[Act.Copy]);
        }

        [AvaloniaFact]
        public void SettingsRenderInEveryLanguage()
        {
            Anim.Enabled = false;
            foreach (string code in L.Codes)
            {
                L.Set(code);
                SettingsWindow f = new SettingsWindow(Fresh(), () => null, null);
                f.Show();
                Dispatcher.UIThread.RunJobs();
                if (code == "ru" || code == "ar" || code == "ja") Snap(f, "20-settings-" + code);
                f.Close();
            }
            L.Set("en");
        }

        [AvaloniaFact]
        public void ToastShows()
        {
            Anim.Enabled = false;
            L.Set("ru");
            byte[] png;
            using (SKBitmap b = DemoPlatform.Sample(320, 200))
            using (SKImage i = SKImage.FromBitmap(b))
            using (SKData d = i.Encode(SKEncodedImageFormat.Png, 100)) png = d.ToArray();
            Toast.Popup(L.T("app.Copied"), Tr.F("app.Paste", 320, 200), png);
            Dispatcher.UIThread.RunJobs();
            L.Set("en");
        }
    }
}
