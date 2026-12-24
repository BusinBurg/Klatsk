using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Screenshoter
{
    // Сведения о системе и мелкие системные действия
    static class Os
    {
        public static readonly bool IsMac = RuntimeInformation.IsOSPlatform(OSPlatform.OSX);
        public static readonly bool IsLinux = RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
        public static readonly bool IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

        // Сеанс Wayland: Avalonia работает через XWayland, но экран и клавиши — только через порталы
        public static bool IsWayland
        {
            get
            {
                if (!IsLinux) return false;
                string forced = Environment.GetEnvironmentVariable("KLATSK_SESSION");
                if (!string.IsNullOrEmpty(forced)) return forced == "wayland";
                return Environment.GetEnvironmentVariable("XDG_SESSION_TYPE") == "wayland" ||
                       !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
            }
        }

        static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        public static string ConfigDir
        {
            get
            {
                if (IsMac) return Path.Combine(Home, "Library", "Application Support", "Klatsk");
                if (IsWindows) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Klatsk");
                string x = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                return Path.Combine(string.IsNullOrEmpty(x) ? Path.Combine(Home, ".config") : x, "Klatsk");
            }
        }

        // Папка «Загрузки» на языке системы (на Linux её имя хранится в user-dirs.dirs)
        public static string Downloads
        {
            get
            {
                if (IsLinux)
                {
                    string dir = UserDir("XDG_DOWNLOAD_DIR");
                    if (dir != null) return dir;
                }
                return Path.Combine(Home, "Downloads");
            }
        }

        static string UserDir(string name)
        {
            try
            {
                string x = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
                string f = Path.Combine(string.IsNullOrEmpty(x) ? Path.Combine(Home, ".config") : x, "user-dirs.dirs");
                if (!File.Exists(f)) return null;
                foreach (string line in File.ReadAllLines(f))
                {
                    string l = line.Trim();
                    if (!l.StartsWith(name + "=")) continue;
                    string v = l.Substring(name.Length + 1).Trim('"').Replace("$HOME", Home);
                    return v.Length > 0 && v != Home ? v : null;
                }
            }
            catch (Exception) { }
            return null;
        }

        // Код языка системы. Глобализация выключена ради размера, поэтому читаем сами.
        public static string Language
        {
            get
            {
                try
                {
                    if (IsMac)
                    {
                        string mac = Mac.Cf.PreferredLanguage();
                        if (!string.IsNullOrEmpty(mac)) return Code(mac);
                    }
                    foreach (string v in new[] { "LANGUAGE", "LC_ALL", "LC_MESSAGES", "LANG" })
                    {
                        string s = Environment.GetEnvironmentVariable(v);
                        if (string.IsNullOrEmpty(s) || s == "C" || s.StartsWith("C.") || s == "POSIX") continue;
                        return Code(s.Split(':')[0]);
                    }
                    if (IsWindows) return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                }
                catch (Exception) { }
                return "en";
            }
        }

        // «pt_BR.UTF-8», «zh-Hans-CN» → «pt», «zh»
        public static string Code(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return "en";
            int i = locale.IndexOfAny(new[] { '_', '-', '.', '@' });
            return (i > 0 ? locale.Substring(0, i) : locale).ToLowerInvariant();
        }

        public static void SetLanguage(string code)
        {
            L.Set(string.IsNullOrEmpty(code) ? Language : code);
        }

        // ---------- открыть папку или файл ----------

        public static void OpenFolder(string dir)
        {
            if (IsMac) Run("open", dir);
            else if (IsWindows) Run("explorer.exe", dir);
            else Run("xdg-open", dir);
        }

        // Показать файл в Finder или в файловом менеджере
        public static void Reveal(string file)
        {
            if (IsMac) { Run("open", "-R", file); return; }
            if (IsWindows) { Run("explorer.exe", "/select," + file); return; }
            // Стандартный способ freedesktop; если не вышло — просто открыть папку
            if (!Run("dbus-send", "--session", "--dest=org.freedesktop.FileManager1", "--type=method_call",
                    "/org/freedesktop/FileManager1", "org.freedesktop.FileManager1.ShowItems",
                    "array:string:" + new Uri(file).AbsoluteUri, "string:"))
                OpenFolder(Path.GetDirectoryName(file));
        }

        public static bool Run(string exe, params string[] args)
        {
            try
            {
                ProcessStartInfo i = new ProcessStartInfo(exe) { UseShellExecute = false };
                foreach (string a in args) i.ArgumentList.Add(a);
                using (Process p = Process.Start(i)) return p != null;
            }
            catch (Exception) { return false; }
        }

        // Запустить и дождаться; вернуть код выхода или -1
        public static int RunWait(string exe, string[] args, int timeoutMs, Stream stdin = null)
        {
            try
            {
                ProcessStartInfo i = new ProcessStartInfo(exe)
                {
                    UseShellExecute = false,
                    RedirectStandardInput = stdin != null,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                foreach (string a in args) i.ArgumentList.Add(a);
                using (Process p = Process.Start(i))
                {
                    if (p == null) return -1;
                    p.OutputDataReceived += delegate { };
                    p.ErrorDataReceived += delegate { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (stdin != null)
                    {
                        stdin.CopyTo(p.StandardInput.BaseStream);
                        p.StandardInput.Close();
                    }
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch (Exception) { } return -1; }
                    return p.ExitCode;
                }
            }
            catch (Exception) { return -1; }
        }

        public static bool HasCommand(string name)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string d in path.Split(Path.PathSeparator))
                if (d.Length > 0 && File.Exists(Path.Combine(d, name))) return true;
            return false;
        }

        // ---------- запуск вместе с системой ----------

        // Путь, по которому программу можно запустить снова (для AppImage — сам файл AppImage)
        public static string LaunchPath
        {
            get
            {
                string appimage = Environment.GetEnvironmentVariable("APPIMAGE");
                if (!string.IsNullOrEmpty(appimage)) return appimage;
                return Environment.ProcessPath ?? "klatsk";
            }
        }

        static string AutostartFile => AutostartPath("klatsk");

        static string AutostartPath(string name)
        {
            if (IsMac) return Path.Combine(Home, "Library", "LaunchAgents", "io.github.businburg." + name + ".plist");
            string x = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            return Path.Combine(string.IsNullOrEmpty(x) ? Path.Combine(Home, ".config") : x, "autostart", name + ".desktop");
        }

        // До версии 2.2 программа называлась Screenshoter: один раз забираем её настройки и автозапуск
        public static void MoveFromOldName()
        {
            if (IsWindows) return;   // там настройки другого формата, их переносит Windows-версия
            try
            {
                string old = Path.Combine(Path.GetDirectoryName(ConfigDir), "Screenshoter", "settings.ini");
                if (!CopyOldSettings(old, Settings.DefaultFile)) return;
                string start = AutostartPath("screenshoter");
                if (!File.Exists(start)) return;
                AutoStart = true;
                File.Delete(start);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Старый файл остаётся на месте; уже существующие новые настройки не трогаем
        public static bool CopyOldSettings(string old, string file)
        {
            if (File.Exists(file) || !File.Exists(old)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.Copy(old, file);
            return true;
        }

        public static bool AutoStart
        {
            get { return !IsWindows && File.Exists(AutostartFile); }
            set
            {
                if (IsWindows) return;
                string f = AutostartFile;
                if (!value) { if (File.Exists(f)) File.Delete(f); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f, AutostartText(LaunchPath), new UTF8Encoding(false));
            }
        }

        public static string AutostartText(string exe)
        {
            if (IsMac)
            {
                string esc = System.Security.SecurityElement.Escape(exe);
                return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" +
                    "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n" +
                    "<plist version=\"1.0\"><dict>\n" +
                    "  <key>Label</key><string>io.github.businburg.klatsk</string>\n" +
                    "  <key>ProgramArguments</key><array><string>" + esc + "</string><string>--tray</string></array>\n" +
                    "  <key>RunAtLoad</key><true/>\n" +
                    "</dict></plist>\n";
            }
            return "[Desktop Entry]\nType=Application\nName=Klatsk\nExec=\"" + exe.Replace("\"", "\\\"") + "\" --tray\n" +
                   "Icon=klatsk\nX-GNOME-Autostart-enabled=true\nTerminal=false\n";
        }
    }
}
