using System;
using System.IO;
using System.Reflection;
using Avalonia;

namespace Screenshoter
{
    static class Program
    {
        public static string Version
        {
            get
            {
                Version v = Assembly.GetExecutingAssembly().GetName().Version;
                return v == null ? "2.0" : v.Major + "." + v.Minor + (v.Build > 0 ? "." + v.Build : "");
            }
        }

        // Как запустить программу из терминала или системного сочетания
        public static string CommandName
        {
            get
            {
                string p = Os.LaunchPath;
                if (p.StartsWith("/usr/bin/") || p.StartsWith("/opt/screenshoter/")) return "screenshoter";
                return p.Contains(' ') ? "\"" + p + "\"" : p;
            }
        }

        const string Help =
            "Screenshoter " + "{0}" + "\n\n" +
            "  screenshoter              start in the tray (or open settings of the running copy)\n" +
            "  screenshoter --area       select an area\n" +
            "  screenshoter --full       select the whole screen\n" +
            "  screenshoter --window     select the active window (not on Wayland)\n" +
            "  screenshoter --tray       start silently in the tray\n" +
            "  screenshoter --quit       quit the running copy\n" +
            "  screenshoter --settings-file <path>   use another settings file\n";

        [STAThread]
        public static int Main(string[] args)
        {
            string file = Settings.DefaultFile, command = null;
            bool trayOnly = false;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--settings-file": if (i + 1 < args.Length) file = args[++i]; break;
                    case "--settings": command = "settings"; break;
                    case "--tray": trayOnly = true; break;
                    case "--area": command = "area"; break;
                    case "--full": command = "full"; break;
                    case "--window": command = "window"; break;
                    case "--quit": command = "quit"; break;
                    case "--demo": if (i + 1 < args.Length) Environment.SetEnvironmentVariable("SCREENSHOTER_DEMO", args[++i]); break;
                    case "--version": Console.WriteLine(Version); return 0;
                    case "-h": case "--help": Console.WriteLine(string.Format(Help, Version)); return 0;
                }
            }

            // Уже запущено — передать команду работающей копии
            Ipc server = null;
            try { server = Ipc.Listen(); }
            catch (Exception ex) { Console.Error.WriteLine("IPC: " + ex.Message); }
            if (server == null && File.Exists(Ipc.SocketPath))
            {
                if (command == null && !trayOnly) command = "settings";
                if (command != null) Ipc.Send(command);
                return 0;
            }
            if (command == "quit") return 0;

            Settings settings = Settings.Load(file);
            Os.SetLanguage(settings.Language);
            App.Config = settings;
            App.Server = server;
            App.StartCommand = command == "settings" ? "settings" : command;
            App.Platform = PlatformBase.Create();
            try
            {
                return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, Avalonia.Controls.ShutdownMode.OnExplicitShutdown);
            }
            finally { server?.Dispose(); }
        }

        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .With(new MacOSPlatformOptions { ShowInDock = false })
                .With(new X11PlatformOptions { WmClass = "screenshoter" })
                .LogToTrace();
        }
    }
}
