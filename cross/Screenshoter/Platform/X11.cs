using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using SkiaSharp;

namespace Screenshoter.Linux
{
    static unsafe class X
    {
        const string Lib = "libX11.so.6";

        [DllImport(Lib)] public static extern IntPtr XOpenDisplay(IntPtr name);
        [DllImport(Lib)] public static extern int XCloseDisplay(IntPtr d);
        [DllImport(Lib)] public static extern IntPtr XDefaultRootWindow(IntPtr d);
        [DllImport(Lib)] public static extern int XDisplayWidth(IntPtr d, int screen);
        [DllImport(Lib)] public static extern int XDisplayHeight(IntPtr d, int screen);
        [DllImport(Lib)] public static extern int XDefaultScreen(IntPtr d);
        [DllImport(Lib)] public static extern IntPtr XGetImage(IntPtr d, IntPtr w, int x, int y, uint width, uint height, ulong planes, int format);
        [DllImport(Lib)] public static extern int XFree(IntPtr p);
        [DllImport(Lib)] public static extern IntPtr XInternAtom(IntPtr d, string name, bool onlyIfExists);
        [DllImport(Lib)] public static extern int XGetWindowProperty(IntPtr d, IntPtr w, IntPtr prop, long offset, long length, bool delete,
            IntPtr reqType, out IntPtr actualType, out int actualFormat, out ulong nitems, out ulong bytesAfter, out IntPtr data);
        [DllImport(Lib)] public static extern int XGetGeometry(IntPtr d, IntPtr w, out IntPtr root, out int x, out int y,
            out uint width, out uint height, out uint border, out uint depth);
        [DllImport(Lib)] public static extern bool XTranslateCoordinates(IntPtr d, IntPtr src, IntPtr dst, int x, int y,
            out int dx, out int dy, out IntPtr child);
        [DllImport(Lib)] public static extern bool XQueryPointer(IntPtr d, IntPtr w, out IntPtr root, out IntPtr child,
            out int rx, out int ry, out int wx, out int wy, out uint mask);
        [DllImport(Lib)] public static extern int XFetchName(IntPtr d, IntPtr w, out IntPtr name);
        [DllImport(Lib)] public static extern int XSync(IntPtr d, bool discard);
        [DllImport(Lib)] public static extern int XGrabKey(IntPtr d, int keycode, uint modifiers, IntPtr grabWindow, bool ownerEvents, int pointerMode, int keyboardMode);
        [DllImport(Lib)] public static extern int XUngrabKey(IntPtr d, int keycode, uint modifiers, IntPtr grabWindow);
        [DllImport(Lib)] public static extern byte XKeysymToKeycode(IntPtr d, IntPtr keysym);
        [DllImport(Lib)] public static extern int XPending(IntPtr d);
        [DllImport(Lib)] public static extern int XNextEvent(IntPtr d, IntPtr ev);
        [DllImport(Lib)] public static extern int XSelectInput(IntPtr d, IntPtr w, long mask);
        [DllImport(Lib)] public static extern int XConnectionNumber(IntPtr d);
        [DllImport(Lib)] public static extern IntPtr XSetErrorHandler(IntPtr handler);

        [StructLayout(LayoutKind.Sequential)]
        public struct XErrorEvent
        {
            public int type;
            public IntPtr display;
            public IntPtr resourceid;
            public ulong serial;
            public byte error_code;
            public byte request_code;
            public byte minor_code;
        }

        // Ошибки X11 (окно успело закрыться, клавиша занята) не должны ронять программу.
        // Обработчик общий на процесс: свои ошибки запоминаем, чужие передаём прежнему.
        static IntPtr previous;
        static readonly ConcurrentDictionary<IntPtr, int> lastError = new ConcurrentDictionary<IntPtr, int>();
        static bool installed;
        static readonly object gate = new object();

        public static void Watch(IntPtr display)
        {
            lock (gate)
            {
                lastError[display] = 0;
                if (installed) return;
                installed = true;
                previous = XSetErrorHandler((IntPtr)(delegate* unmanaged<IntPtr, XErrorEvent*, int>)&OnError);
            }
        }

        public static void Forget(IntPtr display) { lastError.TryRemove(display, out _); }

        public static int TakeError(IntPtr display)
        {
            int e;
            lastError.TryGetValue(display, out e);
            lastError[display] = 0;
            return e;
        }

        [UnmanagedCallersOnly]
        static int OnError(IntPtr display, XErrorEvent* e)
        {
            if (lastError.ContainsKey(display)) { lastError[display] = e->error_code; return 0; }
            if (previous != IntPtr.Zero) return ((delegate* unmanaged<IntPtr, XErrorEvent*, int>)previous)(display, e);
            return 0;
        }

        public static IntPtr Atom(IntPtr d, string name) { return XInternAtom(d, name, false); }

        // Свойство из 32-битных значений (в памяти это long)
        public static long[] Longs(IntPtr d, IntPtr w, IntPtr prop)
        {
            IntPtr type, data;
            int format;
            ulong n, after;
            if (XGetWindowProperty(d, w, prop, 0, 4096, false, IntPtr.Zero, out type, out format, out n, out after, out data) != 0 || data == IntPtr.Zero)
                return new long[0];
            try
            {
                if (format != 32) return new long[0];
                long[] r = new long[n];
                for (ulong i = 0; i < n; i++) r[i] = ((long*)data)[i];
                return r;
            }
            finally { XFree(data); }
        }

        public static string Utf8(IntPtr d, IntPtr w, IntPtr prop)
        {
            IntPtr type, data;
            int format;
            ulong n, after;
            if (XGetWindowProperty(d, w, prop, 0, 1024, false, IntPtr.Zero, out type, out format, out n, out after, out data) != 0 || data == IntPtr.Zero)
                return null;
            try { return format == 8 && n > 0 ? Encoding.UTF8.GetString((byte*)data, (int)n) : null; }
            finally { XFree(data); }
        }

        // Кодовое имя клавиши X11 (keysym) для клавиши Avalonia
        public static long Keysym(Key k)
        {
            if (k >= Key.A && k <= Key.Z) return 0x61 + (k - Key.A);
            if (k >= Key.D0 && k <= Key.D9) return 0x30 + (k - Key.D0);
            if (k >= Key.F1 && k <= Key.F24) return 0xffbe + (k - Key.F1);
            if (k >= Key.NumPad0 && k <= Key.NumPad9) return 0xffb0 + (k - Key.NumPad0);
            switch (k)
            {
                case Key.PrintScreen: return 0xff61;
                case Key.Pause: return 0xff13;
                case Key.Scroll: return 0xff14;
                case Key.Insert: return 0xff63;
                case Key.Delete: return 0xffff;
                case Key.Home: return 0xff50;
                case Key.End: return 0xff57;
                case Key.PageUp: return 0xff55;
                case Key.PageDown: return 0xff56;
                case Key.Left: return 0xff51;
                case Key.Up: return 0xff52;
                case Key.Right: return 0xff53;
                case Key.Down: return 0xff54;
                case Key.Space: return 0x20;
                case Key.Escape: return 0xff1b;
                case Key.Enter: return 0xff0d;
                case Key.Tab: return 0xff09;
                case Key.Back: return 0xff08;
                case Key.OemMinus: return 0x2d;
                case Key.OemPlus: return 0x3d;
                case Key.OemTilde: return 0x60;
                case Key.OemComma: return 0x2c;
                case Key.OemPeriod: return 0x2e;
                case Key.OemQuestion: return 0x2f;
                case Key.OemSemicolon: return 0x3b;
                case Key.OemQuotes: return 0x27;
                case Key.OemOpenBrackets: return 0x5b;
                case Key.OemCloseBrackets: return 0x5d;
                case Key.OemPipe: return 0x5c;
            }
            return 0;
        }

        public const uint ShiftMask = 1, LockMask = 2, ControlMask = 4, Mod1Mask = 8, Mod2Mask = 16, Mod4Mask = 64;

        public static uint Mask(Mods m)
        {
            uint r = 0;
            if ((m & Mods.Shift) != 0) r |= ShiftMask;
            if ((m & Mods.Ctrl) != 0) r |= ControlMask;
            if ((m & Mods.Alt) != 0) r |= Mod1Mask;
            if ((m & Mods.Meta) != 0) r |= Mod4Mask;
            return r;
        }
    }

    // Обычный сеанс X11: всё делается напрямую через Xlib
    class X11Platform : PlatformBase
    {
        readonly X11Hotkeys keys = new X11Hotkeys();
        public override IHotkeys Hotkeys => keys;

        public override Task<Capture> CaptureAsync()
        {
            IList<PixelRect> rects = App.ScreenRects();   // только из потока интерфейса
            return Task.Run(() => Grab(rects));
        }

        public static unsafe Capture Grab(IList<PixelRect> screens)
        {
            IntPtr d = X.XOpenDisplay(IntPtr.Zero);
            if (d == IntPtr.Zero) throw new InvalidOperationException("Cannot open X display");
            X.Watch(d);
            try
            {
                IntPtr root = X.XDefaultRootWindow(d);
                int scr = X.XDefaultScreen(d);
                int w = X.XDisplayWidth(d, scr), h = X.XDisplayHeight(d, scr);
                PixelRect all = new PixelRect(0, 0, w, h);

                Capture c = new Capture();
                IntPtr rr, child;
                int rx, ry, wx, wy;
                uint mask;
                if (X.XQueryPointer(d, root, out rr, out child, out rx, out ry, out wx, out wy, out mask)) c.Cursor = new PixelPoint(rx, ry);
                c.Windows = Windows(d, root, all, out c.Foreground);

                IntPtr img = X.XGetImage(d, root, 0, 0, (uint)w, (uint)h, ulong.MaxValue, 2 /* ZPixmap */);
                if (img == IntPtr.Zero) throw new InvalidOperationException("XGetImage failed");
                SKBitmap bmp;
                try { bmp = FromXImage(img); }
                finally
                {
                    IntPtr data = *(IntPtr*)((byte*)img + 16);
                    if (data != IntPtr.Zero) X.XFree(data);
                    X.XFree(img);
                }
                using (bmp)
                {
                    List<PixelRect> list = new List<PixelRect>();
                    foreach (PixelRect s in screens) { PixelRect i = Geo.Intersect(s, all); if (!Geo.IsEmpty(i)) list.Add(i); }
                    if (list.Count == 0) list.Add(all);
                    c.Monitors = Split(bmp, all, list);
                }
                return c;
            }
            finally
            {
                X.Forget(d);
                X.XCloseDisplay(d);
            }
        }

        // XImage (ZPixmap, 24/32 бита) → BGRA
        static unsafe SKBitmap FromXImage(IntPtr img)
        {
            byte* p = (byte*)img;
            int width = *(int*)(p + 0), height = *(int*)(p + 4);
            byte* data = *(byte**)(p + 16);
            int byteOrder = *(int*)(p + 24), bpl = *(int*)(p + 44), bpp = *(int*)(p + 48);
            ulong red = *(ulong*)(p + 56), blue = *(ulong*)(p + 72);
            if (bpp != 32) throw new NotSupportedException("Unsupported X11 pixel format: " + bpp + " bpp");
            bool bgr = red == 0xff0000 && blue == 0xff && byteOrder == 0;
            SKBitmap b = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
            byte* dst = (byte*)b.GetPixels();
            int dstride = b.RowBytes;
            for (int y = 0; y < height; y++)
            {
                uint* s = (uint*)(data + (long)y * bpl);
                uint* t = (uint*)(dst + (long)y * dstride);
                if (bgr) for (int x = 0; x < width; x++) t[x] = s[x] | 0xff000000u;
                else
                    for (int x = 0; x < width; x++)
                    {
                        uint v = s[x];
                        // RGB в обратном порядке: переставляем каналы
                        t[x] = 0xff000000u | ((v & 0xff) << 16) | (v & 0xff00) | ((v >> 16) & 0xff);
                    }
            }
            return b;
        }

        // Видимые окна текущего рабочего стола сверху вниз
        static WinInfo[] Windows(IntPtr d, IntPtr root, PixelRect all, out long active)
        {
            active = 0;
            List<WinInfo> list = new List<WinInfo>();
            long[] stack = X.Longs(d, root, X.Atom(d, "_NET_CLIENT_LIST_STACKING"));
            if (stack.Length == 0) stack = X.Longs(d, root, X.Atom(d, "_NET_CLIENT_LIST"));
            long[] act = X.Longs(d, root, X.Atom(d, "_NET_ACTIVE_WINDOW"));
            if (act.Length > 0) active = act[0];
            long[] curDesk = X.Longs(d, root, X.Atom(d, "_NET_CURRENT_DESKTOP"));
            IntPtr aName = X.Atom(d, "_NET_WM_NAME"), aDesk = X.Atom(d, "_NET_WM_DESKTOP"), aState = X.Atom(d, "_NET_WM_STATE"),
                aHidden = X.Atom(d, "_NET_WM_STATE_HIDDEN"), aType = X.Atom(d, "_NET_WM_WINDOW_TYPE"),
                aTypeDesktop = X.Atom(d, "_NET_WM_WINDOW_TYPE_DESKTOP"), aTypeDock = X.Atom(d, "_NET_WM_WINDOW_TYPE_DOCK"),
                aFrame = X.Atom(d, "_NET_FRAME_EXTENTS"), aPid = X.Atom(d, "_NET_WM_PID");
            int me = Environment.ProcessId;

            for (int i = stack.Length - 1; i >= 0; i--)
            {
                IntPtr w = (IntPtr)stack[i];
                long[] desk = X.Longs(d, w, aDesk);
                if (desk.Length > 0 && curDesk.Length > 0 && desk[0] != curDesk[0] && desk[0] != 0xFFFFFFFF) continue;
                if (Array.IndexOf(X.Longs(d, w, aState), (long)aHidden) >= 0) continue;
                long[] type = X.Longs(d, w, aType);
                if (Array.IndexOf(type, (long)aTypeDesktop) >= 0) continue;
                bool dock = Array.IndexOf(type, (long)aTypeDock) >= 0;
                long[] pid = X.Longs(d, w, aPid);
                if (pid.Length > 0 && pid[0] == me) continue;

                IntPtr r, child;
                int gx, gy, ax, ay;
                uint gw, gh, border, depth;
                if (X.XGetGeometry(d, w, out r, out gx, out gy, out gw, out gh, out border, out depth) == 0) continue;
                if (!X.XTranslateCoordinates(d, w, root, 0, 0, out ax, out ay, out child)) continue;
                if (X.TakeError(d) != 0) continue;
                int l = ax, t = ay, rr = ax + (int)gw, b = ay + (int)gh;
                long[] fr = X.Longs(d, w, aFrame);   // рамка, которую рисует оконный менеджер
                if (fr.Length == 4) { l -= (int)fr[0]; rr += (int)fr[1]; t -= (int)fr[2]; b += (int)fr[3]; }
                PixelRect box = Geo.Intersect(new PixelRect(l, t, rr - l, b - t), all);
                if (box.Width < 24 || box.Height < 24) continue;

                string title = X.Utf8(d, w, aName);
                if (string.IsNullOrEmpty(title))
                {
                    IntPtr n;
                    if (X.XFetchName(d, w, out n) != 0 && n != IntPtr.Zero) { title = Marshal.PtrToStringUTF8(n); X.XFree(n); }
                }
                if (dock && string.IsNullOrEmpty(title)) title = L.T("ov.Taskbar");
                if (string.IsNullOrEmpty(title)) continue;
                list.Add(new WinInfo((long)w, box, title));
            }
            X.TakeError(d);
            return list.ToArray();
        }
    }

    // Глобальные клавиши через XGrabKey. Всё общение с X — в своём потоке и своём соединении.
    class X11Hotkeys : IHotkeys
    {
        public event Action<int> Pressed;

        class Grab { public int Id; public int Code; public uint Mask; }

        readonly BlockingCollection<Func<IntPtr, IntPtr, object>> jobs = new BlockingCollection<Func<IntPtr, IntPtr, object>>();
        readonly List<Grab> grabs = new List<Grab>();
        Thread thread;
        bool failed;

        // Num Lock и Caps Lock не должны мешать сочетанию
        static readonly uint[] Extra = { 0, X.LockMask, X.Mod2Mask, X.LockMask | X.Mod2Mask };

        void Start()
        {
            if (thread != null || failed) return;
            thread = new Thread(Loop) { IsBackground = true, Name = "X11 hotkeys" };
            thread.Start();
        }

        object Do(Func<IntPtr, IntPtr, object> job)
        {
            Start();
            if (failed) return "X11";
            TaskCompletionSource<object> done = new TaskCompletionSource<object>();
            jobs.Add((d, root) => { try { done.SetResult(job(d, root)); } catch (Exception e) { done.SetResult(e.Message); } return null; });
            return done.Task.Wait(2000) ? done.Task.Result : "timeout";
        }

        public string Register(int id, Combo c)
        {
            if (c.IsNone) return null;
            object r = Do((d, root) =>
            {
                long sym = X.Keysym(c.Key);
                int code = sym == 0 ? 0 : X.XKeysymToKeycode(d, (IntPtr)sym);
                if (code == 0) return c.Display();
                uint mask = X.Mask(c.Mods);
                X.TakeError(d);
                foreach (uint e in Extra) X.XGrabKey(d, code, mask | e, root, false, 1, 1);
                X.XSync(d, false);
                if (X.TakeError(d) != 0)
                {
                    // Сочетание уже занято другой программой
                    foreach (uint e in Extra) X.XUngrabKey(d, code, mask | e, root);
                    X.XSync(d, false);
                    X.TakeError(d);
                    return c.Display();
                }
                lock (grabs) grabs.Add(new Grab { Id = id, Code = code, Mask = mask });
                return null;
            });
            return r as string;
        }

        public void UnregisterAll()
        {
            if (thread == null) return;
            Do((d, root) =>
            {
                lock (grabs)
                {
                    foreach (Grab g in grabs)
                        foreach (uint e in Extra) X.XUngrabKey(d, g.Code, g.Mask | e, root);
                    grabs.Clear();
                }
                X.XSync(d, false);
                X.TakeError(d);
                return null;
            });
        }

        unsafe void Loop()
        {
            IntPtr d = X.XOpenDisplay(IntPtr.Zero);
            if (d == IntPtr.Zero) { failed = true; return; }
            X.Watch(d);
            IntPtr root = X.XDefaultRootWindow(d);
            X.XSelectInput(d, root, 1 /* KeyPressMask */);
            IntPtr ev = Marshal.AllocHGlobal(256);
            while (true)
            {
                Func<IntPtr, IntPtr, object> job;
                while (jobs.TryTake(out job)) job(d, root);
                bool any = false;
                while (X.XPending(d) > 0)
                {
                    any = true;
                    X.XNextEvent(d, ev);
                    int type = *(int*)ev;
                    if (type != 2 /* KeyPress */) continue;
                    uint state = *(uint*)((byte*)ev + 80) & ~(X.LockMask | X.Mod2Mask);
                    uint code = *(uint*)((byte*)ev + 84);
                    int hit = 0;
                    lock (grabs)
                        foreach (Grab g in grabs)
                            if (g.Code == code && (g.Mask & 0xff) == (state & 0xff)) hit = g.Id;
                    if (hit != 0) Pressed?.Invoke(hit);
                }
                if (!any && jobs.TryTake(out job, 25)) job(d, root);
            }
        }
    }
}
