using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Клацк")]
[assembly: AssemblyProduct("Клацк")]
[assembly: AssemblyVersion("2.2.0.0")]

namespace Screenshoter
{
    static class Native
    {
        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr mon, int type, out uint x, out uint y);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr h, StringBuilder s, int max);
        [DllImport("user32.dll")]
        static extern int GetWindowLong(IntPtr h, int index);
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("dwmapi.dll")]
        static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")]
        static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);

        [StructLayout(LayoutKind.Sequential)]
        struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int L, T, R, B; }

        public const int WM_HOTKEY = 0x0312;
        public static readonly int ShowSettingsMessage = RegisterWindowMessage("Klatsk.ShowSettings");

        public static float ScaleAt(Point screenPoint)
        {
            try
            {
                POINT p; p.X = screenPoint.X; p.Y = screenPoint.Y;
                uint x, y;
                if (GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out x, out y) == 0) return x / 96f;
            }
            catch (Exception) { }
            return 1f;
        }

        public static string Downloads()
        {
            IntPtr p;
            if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E476B"), 0, IntPtr.Zero, out p) == 0)
            {
                string s = Marshal.PtrToStringUni(p);
                Marshal.FreeCoTaskMem(p);
                return s;
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        // Видимые окна сверху вниз, в координатах экрана выбора (рабочий стол начинается в 0,0)
        public static WinInfo[] VisibleWindows(Rectangle virt)
        {
            List<WinInfo> list = new List<WinInfo>();
            uint me = (uint)Process.GetCurrentProcess().Id;
            StringBuilder sb = new StringBuilder(256);
            EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                int cloaked;
                if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;   // скрытые окна других рабочих столов
                int ex = GetWindowLong(h, -20);
                if ((ex & 0x20) != 0) return true;                                                     // прозрачные для мыши
                sb.Length = 0;
                GetClassName(h, sb, sb.Capacity);
                string cls = sb.ToString();
                if (cls == "Progman" || cls == "WorkerW") return true;                                 // рабочий стол
                uint pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == me && (ex & 0x80) != 0) return true;                                        // свои уведомления
                sb.Length = 0;
                GetWindowText(h, sb, sb.Capacity);
                string title = sb.ToString();
                if (cls == "Shell_TrayWnd" && title.Length == 0) title = L.T("ov.Taskbar");
                if (title.Length == 0) return true;
                RECT r;
                if (DwmGetWindowAttribute(h, 9, out r, 16) != 0) GetWindowRect(h, out r);             // рамка без невидимой тени
                Rectangle b = Rectangle.Intersect(Rectangle.FromLTRB(r.L, r.T, r.R, r.B), virt);
                if (b.Width < 24 || b.Height < 24) return true;
                b.Offset(-virt.X, -virt.Y);
                list.Add(new WinInfo(h, b, title));
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list.ToArray();
        }
    }

    static class HotkeyText
    {
        public static string Format(Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.None) return L.T("key.None");
            return string.Join(" + ", Parts(k));
        }

        public static string[] Parts(Keys k)
        {
            List<string> p = new List<string>();
            if ((k & Keys.Control) != 0) p.Add("Ctrl");
            if ((k & Keys.Shift) != 0) p.Add("Shift");
            if ((k & Keys.Alt) != 0) p.Add("Alt");
            p.Add(Name(k & Keys.KeyCode));
            return p.ToArray();
        }

        static string Name(Keys c)
        {
            if (c >= Keys.D0 && c <= Keys.D9) return ((char)('0' + (c - Keys.D0))).ToString();
            switch (c)
            {
                case Keys.PrintScreen: return "Print Screen";
                case Keys.Escape: return "Esc";
                case Keys.Return: return "Enter";
                case Keys.Space: return L.T("key.Space");
                case Keys.Delete: return "Del";
                case Keys.Insert: return "Ins";
                case Keys.Next: return "PgDn";
                case Keys.Prior: return "PgUp";
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.Oemtilde: return "~";
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
            }
            return c.ToString();
        }

        // Настоящая клавиша, а не отдельный Ctrl, Shift, Alt или Win
        public static bool IsKey(Keys k)
        {
            Keys c = k & Keys.KeyCode;
            return c != Keys.None && c != Keys.ControlKey && c != Keys.ShiftKey && c != Keys.Menu && c != Keys.LWin && c != Keys.RWin;
        }

        // Без модификатора годятся только клавиши, которые не нужны для набора текста.
        public static bool IsValid(Keys k)
        {
            Keys c = k & Keys.KeyCode;
            if (!IsKey(c)) return false;
            if (c == Keys.PrintScreen || c == Keys.Pause || c == Keys.Scroll || c == Keys.Insert ||
                (c >= Keys.F1 && c <= Keys.F24)) return true;
            return (k & (Keys.Control | Keys.Alt)) != 0;
        }
    }

    // ───────────────────────────── Программа ─────────────────────────────

    class App : ApplicationContext
    {
        class Window : NativeWindow
        {
            App app;
            public Window(App a) { app = a; CreateHandle(new CreateParams()); }
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == Native.WM_HOTKEY)
                {
                    int id = (int)m.WParam;
                    app.Shoot(id == 2 ? StartMode.Full : id == 3 ? StartMode.Window : StartMode.Area);
                }
                else if (m.Msg == Native.ShowSettingsMessage) app.OpenSettings();
                else base.WndProc(ref m);
            }
        }

        Settings s;
        Window win;
        NotifyIcon tray = new NotifyIcon();
        Icon icon;
        OverlayForm overlay;
        SettingsForm form;

        public App(Settings settings)
        {
            s = settings;
            Anim.Enabled = s.Animations;
            win = new Window(this);
            icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            tray.Icon = icon;
            BuildMenu();
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Later(StartMode.Area); };
            tray.Visible = true;

            string error = RegisterKeys();
            if (s.FirstRun) { s.Save(); OpenSettings(); }
            else if (error != null) Toast.Popup(L.T("app.HotkeyFail"), error, null, null, true);
        }

        // Меню в трее; пересобирается при смене языка
        void BuildMenu()
        {
            float k = Native.ScaleAt(Cursor.Position);
            ContextMenuStrip menu = Theme.Menu(k);
            Theme.Item(menu, L.T("main.Area"), k, delegate { Later(StartMode.Area); });
            Theme.Item(menu, L.T("mouse.WinHeader"), k, delegate { Later(StartMode.Window); });
            Theme.Item(menu, L.T("bar.Full"), k, delegate { Later(StartMode.Full); });
            menu.Items.Add(new ToolStripSeparator());
            Theme.Item(menu, L.T("tray.OpenFolder"), k, delegate { OpenFolder(); });
            Theme.Item(menu, L.T("set.Settings"), k, delegate { OpenSettings(); });
            menu.Items.Add(new ToolStripSeparator());
            Theme.Item(menu, L.T("tray.Exit"), k, delegate { ExitThread(); });
            ContextMenuStrip old = tray.ContextMenuStrip;
            tray.ContextMenuStrip = menu;
            if (old != null) old.Dispose();
        }

        // Даём меню в трее закрыться, чтобы оно не попало на снимок
        void Later(StartMode m)
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 250;
            t.Tick += delegate { t.Stop(); t.Dispose(); Shoot(m); };
            t.Start();
        }

        string RegisterKeys()
        {
            UnregisterKeys();
            List<string> bad = new List<string>();
            if (!Reg(1, s.AreaKey)) bad.Add(HotkeyText.Format(s.AreaKey));
            if (!Reg(2, s.FullKey)) bad.Add(HotkeyText.Format(s.FullKey));
            if (!Reg(3, s.WindowKey)) bad.Add(HotkeyText.Format(s.WindowKey));
            string t = L.T("app") + " — " + HotkeyText.Format(s.AreaKey);
            tray.Text = t.Length > 63 ? t.Substring(0, 63) : t;
            return bad.Count == 0 ? null : L.F("app.Busy", string.Join(", ", bad.ToArray()));
        }

        bool Reg(int id, Keys k)
        {
            if ((k & Keys.KeyCode) == Keys.None) return true;
            uint m = 0x4000;   // не повторять при удержании
            if ((k & Keys.Alt) != 0) m |= 1;
            if ((k & Keys.Control) != 0) m |= 2;
            if ((k & Keys.Shift) != 0) m |= 4;
            return Native.RegisterHotKey(win.Handle, id, m, (uint)(k & Keys.KeyCode));
        }

        void UnregisterKeys()
        {
            for (int i = 1; i <= 3; i++) Native.UnregisterHotKey(win.Handle, i);
        }

        public void Shoot(StartMode m)
        {
            if (overlay != null) return;
            try { overlay = OverlayForm.TakeShot(s, m); }
            catch (Exception ex)
            {
                Toast.Popup(L.T("app.ShotFail"), ex.Message, null, null, true);
                return;
            }
            overlay.Saved = delegate(string p, Bitmap b)
            {
                if (s.Notify) Toast.Popup(L.T("app.Saved"), Path.GetFileName(p) + "\n" + L.T("app.ShowInFolder"), b, p, false);
            };
            overlay.Copied = delegate(Bitmap b)
            {
                if (s.Notify) Toast.Popup(L.T("app.Copied"), L.F("app.Paste", b.Width, b.Height), b, null, false);
            };
            overlay.FormClosed += delegate { overlay = null; };
            overlay.Show();
        }

        public void OpenSettings()
        {
            if (form != null) { form.Activate(); return; }
            // Пока открыты настройки, клавиши свободны — иначе их не задать нажатием
            UnregisterKeys();
            form = new SettingsForm(s, delegate
            {
                string error = RegisterKeys();
                if (error != null) UnregisterKeys();
                return error;
            }, icon);
            form.FormClosed += delegate { form = null; RegisterKeys(); BuildMenu(); };
            form.Show();
            form.Activate();
        }

        void OpenFolder()
        {
            if (Directory.Exists(s.SaveFolder)) Process.Start("explorer.exe", "\"" + s.SaveFolder + "\"");
            else Toast.Popup(L.T("set.NoFolder"), s.SaveFolder, null, null, true);
        }

        protected override void ExitThreadCore()
        {
            UnregisterKeys();
            tray.Visible = false;
            tray.Dispose();
            base.ExitThreadCore();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string file = Settings.DefaultFile;
            bool trayOnly = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--settings" && i + 1 < args.Length) file = args[++i];
                else if (args[i] == "--tray") trayOnly = true;
            }
            bool created;
            using (Mutex m = new Mutex(true, "Local\\Klatsk.SingleInstance", out created))
            {
                if (!created)
                {
                    // Уже запущено — показать настройки работающей копии
                    if (!trayOnly) Native.PostMessage((IntPtr)0xFFFF, Native.ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (file == Settings.DefaultFile) Settings.MoveFromOldName();
                Settings settings = Settings.Load(file);
                L.Set(settings.Language);
                Application.Run(new App(settings));
                GC.KeepAlive(m);
            }
        }
    }
}
