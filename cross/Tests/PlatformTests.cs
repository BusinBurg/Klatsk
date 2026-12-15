using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Input;
using Screenshoter;
using Xunit;

namespace Screenshoter.Tests
{
    // Проверки на настоящей системе. В CI включаются переменными окружения:
    //   SCREENSHOTER_X11_TESTS=1 — Linux с X-сервером (Xvfb + оконный менеджер, xdotool)
    //   SCREENSHOTER_MAC_TESTS=1 — macOS
    public class PlatformTests
    {
        static bool OnX11 => Environment.GetEnvironmentVariable("SCREENSHOTER_X11_TESTS") == "1";
        static bool OnMac => Environment.GetEnvironmentVariable("SCREENSHOTER_MAC_TESTS") == "1";

        static int Run(string exe, params string[] args)
        {
            ProcessStartInfo i = new ProcessStartInfo(exe) { UseShellExecute = false };
            foreach (string a in args) i.ArgumentList.Add(a);
            using (Process p = Process.Start(i)) { p.WaitForExit(10000); return p.ExitCode; }
        }

        [Fact]
        public void X11CaptureAndWindows()
        {
            if (!OnX11) return;
            Process eyes = Process.Start(new ProcessStartInfo("xmessage", "-geometry 300x120+200+150 screenshoter-test") { UseShellExecute = false });
            try
            {
                Thread.Sleep(1500);
                using (Capture c = Linux.X11Platform.Grab(new[] { new PixelRect(0, 0, 1280, 800) }))
                {
                    Assert.Single(c.Monitors);
                    Assert.Equal(1280, c.Monitors[0].Shot.Width);
                    Assert.Equal(800, c.Monitors[0].Shot.Height);
                    // Окно xmessage видно в списке, с рамкой оконного менеджера
                    WinInfo w = c.Windows.FirstOrDefault(x => x.Title.Contains("xmessage"));
                    Assert.NotNull(w);
                    Assert.InRange(w.Bounds.Width, 300, 360);
                    Assert.InRange(w.Bounds.X, 150, 210);
                    // Снимок не пустой: окно отличается от фона
                    Assert.NotEqual(c.Monitors[0].Shot.GetPixel(5, 5), c.Monitors[0].Shot.GetPixel(w.Bounds.X + 150, w.Bounds.Y + 70));
                }
            }
            finally { try { eyes.Kill(); } catch (Exception) { } }
        }

        [Fact]
        public void X11GlobalHotkeys()
        {
            if (!OnX11) return;
            Linux.X11Hotkeys a = new Linux.X11Hotkeys(), b = new Linux.X11Hotkeys();
            int got = 0;
            ManualResetEventSlim fired = new ManualResetEventSlim();
            a.Pressed += id => { got = id; fired.Set(); };
            Combo k = new Combo(Key.D7, Mods.Ctrl | Mods.Shift);
            Assert.Null(a.Register(5, k));
            // Второй раз то же сочетание взять нельзя — X-сервер отдаёт BadAccess
            Assert.NotNull(b.Register(6, k));
            Assert.Equal(0, Run("xdotool", "key", "ctrl+shift+7"));
            Assert.True(fired.Wait(5000), "hotkey did not fire");
            Assert.Equal(5, got);
            a.UnregisterAll();
            Assert.Null(b.Register(6, k));   // после освобождения — можно
            b.UnregisterAll();
        }

        [Fact]
        public void MacSystemCalls()
        {
            if (!OnMac) return;
            Assert.False(string.IsNullOrEmpty(Mac.Cf.PreferredLanguage()));
            Assert.True(Mac.MacHotkeys.KeyCode(Key.D1) == 0x12);
            uint[] ids = new uint[8];
            uint n;
            Assert.Equal(0, Mac.Cf.CGGetActiveDisplayList(8, ids, out n));
            Assert.True(n >= 1);
            Mac.CGRect r = Mac.Cf.CGDisplayBounds(Mac.Cf.CGMainDisplayID());
            Assert.True(r.W > 0 && r.H > 0);
            // Ключи словаря окон находятся в CoreGraphics
            Assert.NotEqual(IntPtr.Zero, Mac.Cf.Key("kCGWindowBounds"));
            IntPtr list = Mac.Cf.CGWindowListCopyWindowInfo(1, 0);
            if (list != IntPtr.Zero) Mac.Cf.CFRelease(list);
            // Разрешение на запись экрана в CI может отсутствовать — важно лишь, что вызов есть
            Mac.Cf.CGPreflightScreenCaptureAccess();
        }
    }
}
