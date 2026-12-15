using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Screenshoter
{
    // Окно выбора на одном мониторе
    class OverlayWindow : Window
    {
        public readonly OverlayView View;

        public OverlayWindow(OverlayView v)
        {
            View = v;
            Title = L.T("app");
            SystemDecorations = SystemDecorations.None;
            CanResize = false;
            ShowInTaskbar = false;
            Topmost = true;
            Background = Brushes.Black;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.None };
            WindowStartupLocation = WindowStartupLocation.Manual;
            ExtendClientAreaToDecorationsHint = false;
            Content = v;
            Opened += delegate
            {
                Activate();
                v.Opened();
            };
        }
    }

    // Снимок открыт на всех мониторах сразу; выделение бывает только на одном
    class OverlaySession
    {
        public readonly Settings Settings;
        public readonly bool CanListWindows;
        readonly List<OverlayWindow> windows = new List<OverlayWindow>();
        bool closing;

        public event Action Closed;
        public Action<string, byte[]> Saved;          // путь, PNG для миниатюры
        public Action<byte[], int, int> Copied;       // PNG, ширина, высота

        public IReadOnlyList<OverlayWindow> Windows => windows;

        public OverlaySession(PlatformBase platform, Settings s, Capture c, StartMode mode, bool show = true)
        {
            Settings = s;
            CanListWindows = platform.CanListWindows;

            // Где начинаем: монитор активного окна или монитор под курсором
            Monitor active = c.MonitorAt(c.Cursor);
            if (mode == StartMode.Window)
                foreach (WinInfo w in c.Windows)
                    if (w.Id == c.Foreground) { active = c.MonitorAt(Geo.Center(w.Bounds)); break; }

            OverlayWindow first = null;
            foreach (Monitor m in c.Monitors)
            {
                OverlayView v = new OverlayView(this, m, CanListWindows ? c.Windows : new WinInfo[0], c.Foreground, c.Cursor, mode, m == active);
                OverlayWindow win = new OverlayWindow(v);
                platform.PlaceOverlay(win, m);
                windows.Add(win);
                if (m == active) first = win;
            }
            if (!show) return;
            // Активный монитор показываем последним, чтобы клавиатура досталась ему
            foreach (OverlayWindow w in windows) if (w != first) w.Show();
            first?.Show();
        }

        public OverlayView ViewAt(int i) { return windows[i].View; }

        public void Selecting(OverlayView v)
        {
            foreach (OverlayWindow w in windows) if (w.View != v) w.View.ClearFromOther();
        }

        // Пока открыт системный диалог, окна выбора не должны его закрывать собой
        public void Lower(bool lower)
        {
            foreach (OverlayWindow w in windows) w.Topmost = !lower;
        }

        public void OnCopied(OverlayView v, byte[] png, int w, int h) { Copied?.Invoke(png, w, h); }
        public void OnSaved(OverlayView v, string path)
        {
            byte[] png = null;
            try { png = v.Encode(false); } catch (Exception) { }
            Saved?.Invoke(path, png);
        }

        public void Close(bool flash)
        {
            if (closing) return;
            closing = true;
            int left = windows.Count;
            foreach (OverlayWindow w in windows)
            {
                OverlayWindow win = w;
                win.View.CloseAnimated(flash, () =>
                {
                    win.View.Release();
                    win.Close();
                    if (--left == 0) Closed?.Invoke();
                });
            }
            if (windows.Count == 0) Closed?.Invoke();
        }

    }
}
