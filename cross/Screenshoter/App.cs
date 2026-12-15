using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace Screenshoter
{
    class App : Application
    {
        public static PlatformBase Platform;
        public static Settings Config;
        public static string StartCommand;     // команда из строки запуска
        public static Ipc Server;

        Settings s;
        TrayIcon tray;
        WindowIcon icon;
        OverlaySession overlay;
        SettingsWindow form;
        bool shooting;
        static Window helper;

        public override void Initialize()
        {
            Name = "Screenshoter";
            RequestedThemeVariant = ThemeVariant.Dark;
            Styles.Add(new FluentTheme());
            Styles.Add(new StyleInclude(new Uri("avares://screenshoter/")) { Source = new Uri("avares://Avalonia.Controls.ColorPicker/Themes/Fluent/Fluent.xaml") });
            Resources["SystemAccentColor"] = Look.Accent;
            Resources["SystemAccentColorLight1"] = Look.AccentHot;
            Resources["SystemAccentColorDark1"] = Look.Accent;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.Exit += delegate { Shutdown(); };
                Start();
            }
            base.OnFrameworkInitializationCompleted();
        }

        static Stream Asset(string name) { return AssetLoader.Open(new Uri("avares://screenshoter/Assets/" + name)); }

        void Start()
        {
            s = Config;
            Anim.Enabled = s.Animations;
            icon = new WindowIcon(Asset("icon-256.png"));

            Platform.Hotkeys.Pressed += id => Dispatcher.UIThread.Post(() =>
            {
                if (form != null) return;   // в настройках клавиши задаются нажатием
                Shoot(id == 2 ? StartMode.Full : id == 3 ? StartMode.Window : StartMode.Area);
            });
            if (Platform.Hotkeys is Linux.WaylandHotkeys wh)
                wh.Failed += msg => Dispatcher.UIThread.Post(() =>
                    Toast.Popup(L.T("app.HotkeyFail"), Tr.T("x.SysKeys") + "\n" + Program.CommandName + " --area", null, null, true));

            BuildTray();
            if (Server != null) Server.Command += cmd => Dispatcher.UIThread.Post(() => Handle(cmd));

            string error = RegisterKeys();
            if (s.FirstRun) { s.Save(); OpenSettings(); }
            else if (error != null) Toast.Popup(L.T("app.HotkeyFail"), error, null, null, true);
            if (StartCommand != null) Handle(StartCommand);
        }

        // Команда от второй копии или из строки запуска
        public void Handle(string cmd)
        {
            switch (cmd)
            {
                case "area": Later(StartMode.Area); break;
                case "full": Later(StartMode.Full); break;
                case "window": Later(StartMode.Window); break;
                case "settings": OpenSettings(); break;
                case "quit": Quit(); break;
            }
        }

        void BuildTray()
        {
            NativeMenu menu = new NativeMenu();
            Item(menu, L.T("main.Area"), () => Later(StartMode.Area));
            if (Platform.CanListWindows) Item(menu, L.T("mouse.WinHeader"), () => Later(StartMode.Window));
            Item(menu, L.T("bar.Full"), () => Later(StartMode.Full));
            menu.Items.Add(new NativeMenuItemSeparator());
            Item(menu, L.T("tray.OpenFolder"), OpenFolder);
            Item(menu, L.T("set.Settings"), OpenSettings);
            menu.Items.Add(new NativeMenuItemSeparator());
            Item(menu, L.T("tray.Exit"), Quit);

            if (tray == null)
            {
                tray = new TrayIcon { Icon = new WindowIcon(Asset(Os.IsMac ? "icon-32.png" : "icon-64.png")), IsVisible = true };
                tray.Clicked += delegate { if (!Os.IsMac) Later(StartMode.Area); };
                TrayIcon.SetIcons(this, new TrayIcons { tray });
            }
            tray.Menu = menu;
            tray.ToolTipText = L.T("app") + " — " + s.AreaKey.Display();
        }

        static void Item(NativeMenu m, string text, Action a)
        {
            NativeMenuItem i = new NativeMenuItem(text);
            i.Click += delegate { a(); };
            m.Items.Add(i);
        }

        // Даём меню в трее закрыться, чтобы оно не попало на снимок
        void Later(StartMode m)
        {
            DispatcherTimer.RunOnce(() => Shoot(m), TimeSpan.FromMilliseconds(250));
        }

        string RegisterKeys()
        {
            UnregisterKeys();
            List<string> bad = new List<string>();
            string e;
            if ((e = Platform.Hotkeys.Register(1, s.AreaKey)) != null) bad.Add(e);
            if ((e = Platform.Hotkeys.Register(2, s.FullKey)) != null) bad.Add(e);
            if (Platform.CanListWindows && (e = Platform.Hotkeys.Register(3, s.WindowKey)) != null) bad.Add(e);
            if (tray != null) tray.ToolTipText = L.T("app") + " — " + s.AreaKey.Display();
            return bad.Count == 0 ? null : L.F("app.Busy", string.Join(", ", bad));
        }

        void UnregisterKeys() { Platform.Hotkeys.UnregisterAll(); }

        // Прямоугольники мониторов в единицах рабочего стола
        public static IList<PixelRect> ScreenRects()
        {
            if (helper == null) helper = new Window();
            List<PixelRect> r = new List<PixelRect>();
            foreach (Screen sc in helper.Screens.All) r.Add(sc.Bounds);
            return r;
        }

        // Масштаб интерфейса на мониторе с такими границами
        public static double ScalingAt(PixelRect bounds)
        {
            if (helper == null) helper = new Window();
            foreach (Screen sc in helper.Screens.All)
                if (sc.Bounds.Position == bounds.Position) return sc.Scaling > 0 ? sc.Scaling : 1;
            Screen near = helper.Screens.ScreenFromPoint(Geo.Center(bounds));
            return near != null && near.Scaling > 0 ? near.Scaling : 1;
        }

        public async void Shoot(StartMode m)
        {
            if (overlay != null || shooting) return;
            shooting = true;
            try
            {
                string access = Platform.CheckAccess();
                if (access != null)
                {
                    int nl = access.IndexOf('\n');
                    Toast.Popup(access.Substring(0, nl), access.Substring(nl + 1), null, null, true);
                    return;
                }
                Capture c;
                try { c = await Platform.CaptureAsync(); }
                catch (Exception ex)
                {
                    Toast.Popup(L.T("app.ShotFail"), ex.Message, null, null, true);
                    return;
                }
                overlay = new OverlaySession(Platform, s, c, m);
                overlay.Saved = (path, png) =>
                {
                    if (s.Notify) Toast.Popup(L.T("app.Saved"), Path.GetFileName(path) + "\n" + L.T("app.ShowInFolder"), png, () => Os.Reveal(path));
                };
                overlay.Copied = (png, w, h) =>
                {
                    if (s.Notify) Toast.Popup(L.T("app.Copied"), Tr.F("app.Paste", w, h), png);
                };
                overlay.Closed += delegate { overlay = null; };
            }
            finally { shooting = false; }
        }

        public void OpenSettings()
        {
            if (form != null) { form.Activate(); return; }
            // Пока открыты настройки, клавиши свободны — иначе их не задать нажатием
            UnregisterKeys();
            form = new SettingsWindow(s, () =>
            {
                string error = RegisterKeys();
                if (error != null) UnregisterKeys();
                return error;
            }, icon);
            form.Closed += delegate { form = null; RegisterKeys(); BuildTray(); };
            form.Show();
            form.Activate();
        }

        void OpenFolder()
        {
            if (Directory.Exists(s.SaveFolder)) Os.OpenFolder(s.SaveFolder);
            else Toast.Popup(L.T("set.NoFolder"), s.SaveFolder, null, null, true);
        }

        void Quit()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.Shutdown();
        }

        void Shutdown()
        {
            UnregisterKeys();
            if (tray != null) tray.IsVisible = false;
            Server?.Dispose();
        }
    }
}
