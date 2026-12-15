using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using SkiaSharp;
using Tmds.DBus.Protocol;

namespace Screenshoter.Linux
{
    // Порталы xdg-desktop-portal: единственный честный способ снять экран и получить клавиши в Wayland
    delegate void BodyWriter(ref MessageWriter w);

    static class Portal
    {
        const string Dest = "org.freedesktop.portal.Desktop", ObjPath = "/org/freedesktop/portal/desktop";
        static Connection conn;
        static readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);

        public static async Task<Connection> Conn()
        {
            await gate.WaitAsync();
            try
            {
                if (conn == null)
                {
                    Connection c = new Connection(Environment.GetEnvironmentVariable("DBUS_SESSION_BUS_ADDRESS") ?? "");
                    await c.ConnectAsync();
                    conn = c;
                }
                return conn;
            }
            finally { gate.Release(); }
        }

        public static string NewToken() { return "screenshoter" + Guid.NewGuid().ToString("N").Substring(0, 12); }

        // Вызов портала с ответом через сигнал Request.Response
        public static async Task<(uint code, Dictionary<string, VariantValue> results)> Request(
            string iface, string method, string signature, string token, BodyWriter body, int timeoutMs)
        {
            Connection c = await Conn();
            string sender = c.UniqueName.TrimStart(':').Replace('.', '_');
            string path = ObjPath + "/request/" + sender + "/" + token;
            TaskCompletionSource<(uint, Dictionary<string, VariantValue>)> done =
                new TaskCompletionSource<(uint, Dictionary<string, VariantValue>)>(TaskCreationOptions.RunContinuationsAsynchronously);
            MatchRule rule = new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.portal.Request", Member = "Response", Path = path };
            // Подписываемся заранее, чтобы не пропустить быстрый ответ
            using (IDisposable sub = await c.AddMatchAsync(rule,
                (Message m, object s) =>
                {
                    Reader r = m.GetBodyReader();
                    uint code = r.ReadUInt32();
                    return (code, r.ReadDictionaryOfStringToVariantValue());
                },
                (Exception e, (uint, Dictionary<string, VariantValue>) v, object rs, object hs) =>
                {
                    if (e != null) done.TrySetException(e); else done.TrySetResult(v);
                }, null, null, false, ObserverFlags.None))
            {
                MessageBuffer msg;
                MessageWriter w = c.GetMessageWriter();
                try
                {
                    w.WriteMethodCallHeader(Dest, ObjPath, iface, method, signature, MessageFlags.None);
                    body(ref w);
                    msg = w.CreateMessage();
                }
                finally { w.Dispose(); }
                await c.CallMethodAsync(msg, (Message m, object s) => m.GetBodyReader().ReadObjectPathAsString(), null);
                Task finished = await Task.WhenAny(done.Task, Task.Delay(timeoutMs));
                if (finished != done.Task) throw new TimeoutException("xdg-desktop-portal: " + method);
                return await done.Task;
            }
        }

        public static void Options(ref MessageWriter w, string token, params (string key, object value)[] extra)
        {
            ArrayStart a = w.WriteDictionaryStart();
            w.WriteDictionaryEntryStart();
            w.WriteString("handle_token");
            w.WriteVariantString(token);
            foreach ((string key, object value) in extra)
            {
                w.WriteDictionaryEntryStart();
                w.WriteString(key);
                if (value is bool b) w.WriteVariantBool(b);
                else w.WriteVariantString((string)value);
            }
            w.WriteDictionaryEnd(a);
        }

        public static string Str(Dictionary<string, VariantValue> d, string key)
        {
            VariantValue v;
            if (d == null || !d.TryGetValue(key, out v)) return null;
            if (v.Type == VariantValueType.ObjectPath) return v.GetObjectPathAsString();
            if (v.Type == VariantValueType.String) return v.GetString();
            return null;
        }
    }

    class WaylandPlatform : PlatformBase
    {
        readonly WaylandHotkeys keys = new WaylandHotkeys();
        public override IHotkeys Hotkeys => keys;
        public override bool CanListWindows => false;

        public override async Task<Capture> CaptureAsync()
        {
            string token = Portal.NewToken();
            (uint code, Dictionary<string, VariantValue> res) = await Portal.Request("org.freedesktop.portal.Screenshot", "Screenshot", "sa{sv}", token,
                (ref MessageWriter w) => { w.WriteString(""); Portal.Options(ref w, token, ("interactive", false)); }, 60000);
            string uri = Portal.Str(res, "uri");
            if (code != 0 || string.IsNullOrEmpty(uri)) throw new OperationCanceledException("xdg-desktop-portal Screenshot: " + code);
            string file = new Uri(uri).LocalPath;
            SKBitmap all;
            try { all = SKBitmap.Decode(file); }
            finally { try { File.Delete(file); } catch (Exception) { } }   // файл сделан только для нас
            if (all == null) throw new InvalidDataException(file);
            if (all.ColorType != SKColorType.Bgra8888) { SKBitmap x = all.Copy(SKColorType.Bgra8888); all.Dispose(); all = x; }

            IList<PixelRect> screens = App.ScreenRects();
            Capture c = new Capture();
            using (all) c.Monitors = Split(all, Union(screens), screens);
            c.Cursor = CursorGuess();
            return c;
        }

        // В Wayland курсор вне наших окон не виден; XWayland знает хотя бы последнее положение
        static PixelPoint CursorGuess()
        {
            try
            {
                IntPtr d = X.XOpenDisplay(IntPtr.Zero);
                if (d == IntPtr.Zero) return default;
                try
                {
                    IntPtr root, child;
                    int rx, ry, wx, wy;
                    uint mask;
                    if (X.XQueryPointer(d, X.XDefaultRootWindow(d), out root, out child, out rx, out ry, out wx, out wy, out mask)) return new PixelPoint(rx, ry);
                }
                finally { X.XCloseDisplay(d); }
            }
            catch (Exception) { }
            return default;
        }
    }

    // Портал GlobalShortcuts (KDE Plasma 5.27+, GNOME 48+ и др.)
    class WaylandHotkeys : IHotkeys
    {
        public event Action<int> Pressed;
        public event Action<string> Failed;

        readonly Dictionary<int, Combo> wanted = new Dictionary<int, Combo>();
        string session;
        string bound;
        bool scheduled, subscribed;

        public string Register(int id, Combo c)
        {
            if (c.IsNone) return null;
            wanted[id] = c;
            if (!scheduled)
            {
                // Все сочетания отправляются одним запросом
                scheduled = true;
                Dispatcher.UIThread.Post(async () => { scheduled = false; await Bind(); }, DispatcherPriority.Background);
            }
            return null;
        }

        public void UnregisterAll() { wanted.Clear(); }

        static string Id(int id) { return id == 2 ? "full" : id == 3 ? "window" : "area"; }

        async Task Bind()
        {
            string key = string.Join(";", Ordered());
            if (wanted.Count == 0 || key == bound) return;
            try
            {
                Connection c = await Portal.Conn();
                if (session == null)
                {
                    string token = Portal.NewToken();
                    (uint code, Dictionary<string, VariantValue> res) = await Portal.Request("org.freedesktop.portal.GlobalShortcuts", "CreateSession", "a{sv}", token,
                        (ref MessageWriter w) => Portal.Options(ref w, token, ("session_handle_token", Portal.NewToken())), 30000);
                    session = Portal.Str(res, "session_handle");
                    if (code != 0 || session == null) throw new InvalidOperationException("CreateSession: " + code);
                }
                if (!subscribed)
                {
                    subscribed = true;
                    MatchRule rule = new MatchRule { Type = MessageType.Signal, Interface = "org.freedesktop.portal.GlobalShortcuts", Member = "Activated" };
                    await c.AddMatchAsync(rule,
                        (Message m, object s) => { Reader r = m.GetBodyReader(); r.ReadObjectPathAsString(); return r.ReadString(); },
                        (Exception e, string sid, object rs, object hs) =>
                        {
                            if (e != null) return;
                            int id = sid == "full" ? 2 : sid == "window" ? 3 : sid == "area" ? 1 : 0;
                            if (id != 0) Dispatcher.UIThread.Post(() => Pressed?.Invoke(id));
                        }, null, null, false, ObserverFlags.None);
                }
                string t2 = Portal.NewToken();
                (uint bc, _) = await Portal.Request("org.freedesktop.portal.GlobalShortcuts", "BindShortcuts", "oa(sa{sv})sa{sv}", t2, (ref MessageWriter w) =>
                {
                    w.WriteObjectPath(session);
                    ArrayStart arr = w.WriteArrayStart(DBusType.Struct);
                    foreach (KeyValuePair<int, Combo> p in wanted)
                    {
                        w.WriteStructureStart();
                        w.WriteString(Id(p.Key));
                        ArrayStart d = w.WriteDictionaryStart();
                        w.WriteDictionaryEntryStart();
                        w.WriteString("description");
                        w.WriteVariantString(p.Key == 2 ? L.T("main.Full") : p.Key == 3 ? L.T("main.Window") : L.T("main.Area"));
                        w.WriteDictionaryEntryStart();
                        w.WriteString("preferred_trigger");
                        w.WriteVariantString(Trigger(p.Value));
                        w.WriteDictionaryEnd(d);
                    }
                    w.WriteArrayEnd(arr);
                    w.WriteString("");
                    Portal.Options(ref w, t2);
                }, 120000);
                if (bc != 0) throw new OperationCanceledException("BindShortcuts: " + bc);
                bound = key;
            }
            catch (Exception ex)
            {
                Failed?.Invoke(ex.Message);
            }
        }

        IEnumerable<string> Ordered()
        {
            List<int> ids = new List<int>(wanted.Keys);
            ids.Sort();
            foreach (int i in ids) yield return i + "=" + wanted[i];
        }

        // Формат сочетаний из спецификации XDG: «CTRL+SHIFT+a»
        public static string Trigger(Combo c)
        {
            List<string> p = new List<string>();
            if ((c.Mods & Mods.Ctrl) != 0) p.Add("CTRL");
            if ((c.Mods & Mods.Alt) != 0) p.Add("ALT");
            if ((c.Mods & Mods.Shift) != 0) p.Add("SHIFT");
            if ((c.Mods & Mods.Meta) != 0) p.Add("LOGO");
            p.Add(KeyName(c.Key));
            return string.Join("+", p);
        }

        static string KeyName(Key k)
        {
            if (k >= Key.A && k <= Key.Z) return ((char)('a' + (k - Key.A))).ToString();
            if (k >= Key.D0 && k <= Key.D9) return ((char)('0' + (k - Key.D0))).ToString();
            if (k >= Key.F1 && k <= Key.F24) return "F" + (1 + (k - Key.F1));
            if (k >= Key.NumPad0 && k <= Key.NumPad9) return "KP_" + (k - Key.NumPad0);
            switch (k)
            {
                case Key.PrintScreen: return "Print";
                case Key.Pause: return "Pause";
                case Key.Scroll: return "Scroll_Lock";
                case Key.Insert: return "Insert";
                case Key.Delete: return "Delete";
                case Key.Home: return "Home";
                case Key.End: return "End";
                case Key.PageUp: return "Prior";
                case Key.PageDown: return "Next";
                case Key.Left: return "Left";
                case Key.Up: return "Up";
                case Key.Right: return "Right";
                case Key.Down: return "Down";
                case Key.Space: return "space";
                case Key.Escape: return "Escape";
                case Key.Enter: return "Return";
                case Key.Tab: return "Tab";
                case Key.Back: return "BackSpace";
                case Key.OemMinus: return "minus";
                case Key.OemPlus: return "equal";
                case Key.OemTilde: return "grave";
                case Key.OemComma: return "comma";
                case Key.OemPeriod: return "period";
                case Key.OemQuestion: return "slash";
                case Key.OemSemicolon: return "semicolon";
                case Key.OemQuotes: return "apostrophe";
                case Key.OemOpenBrackets: return "bracketleft";
                case Key.OemCloseBrackets: return "bracketright";
                case Key.OemPipe: return "backslash";
            }
            return k.ToString();
        }
    }
}
