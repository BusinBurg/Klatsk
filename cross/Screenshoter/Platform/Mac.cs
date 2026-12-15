using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform;
using SkiaSharp;

namespace Screenshoter.Mac
{
    [StructLayout(LayoutKind.Sequential)]
    struct CGPoint { public double X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct CGRect { public double X, Y, W, H; }

    // CoreFoundation и CoreGraphics
    static unsafe class Cf
    {
        const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

        [DllImport(CF)] public static extern void CFRelease(IntPtr o);
        [DllImport(CF)] public static extern long CFArrayGetCount(IntPtr a);
        [DllImport(CF)] public static extern IntPtr CFArrayGetValueAtIndex(IntPtr a, long i);
        [DllImport(CF)] public static extern IntPtr CFDictionaryGetValue(IntPtr d, IntPtr key);
        [DllImport(CF)] public static extern long CFStringGetLength(IntPtr s);
        [DllImport(CF)] public static extern void CFStringGetCharacters(IntPtr s, long loc, long len, char* buf);
        [DllImport(CF)] public static extern bool CFNumberGetValue(IntPtr n, int type, out long v);
        [DllImport(CF)] public static extern bool CFNumberGetValue(IntPtr n, int type, out double v);
        [DllImport(CF)] public static extern IntPtr CFLocaleCopyPreferredLanguages();

        [DllImport(CG)] public static extern int CGGetActiveDisplayList(uint max, uint[] ids, out uint count);
        [DllImport(CG)] public static extern CGRect CGDisplayBounds(uint id);
        [DllImport(CG)] public static extern uint CGMainDisplayID();
        [DllImport(CG)] public static extern IntPtr CGWindowListCopyWindowInfo(uint option, uint relativeTo);
        [DllImport(CG)] public static extern bool CGRectMakeWithDictionaryRepresentation(IntPtr dict, out CGRect r);
        [DllImport(CG)] public static extern IntPtr CGEventCreate(IntPtr source);
        [DllImport(CG)] public static extern CGPoint CGEventGetLocation(IntPtr ev);
        [DllImport(CG)] public static extern bool CGPreflightScreenCaptureAccess();
        [DllImport(CG)] public static extern bool CGRequestScreenCaptureAccess();

        static IntPtr cg;
        // Глобальные константы-ключи вроде kCGWindowBounds
        public static IntPtr Key(string name)
        {
            if (cg == IntPtr.Zero) cg = NativeLibrary.Load(CG);
            return *(IntPtr*)NativeLibrary.GetExport(cg, name);
        }

        public static string Str(IntPtr s)
        {
            if (s == IntPtr.Zero) return null;
            long n = CFStringGetLength(s);
            char[] buf = new char[n];
            fixed (char* p = buf) CFStringGetCharacters(s, 0, n, p);
            return new string(buf);
        }

        public static long Long(IntPtr n)
        {
            long v;
            return n != IntPtr.Zero && CFNumberGetValue(n, 4 /* kCFNumberSInt64Type */, out v) ? v : 0;
        }

        public static double Double(IntPtr n)
        {
            double v;
            return n != IntPtr.Zero && CFNumberGetValue(n, 13 /* kCFNumberDoubleType */, out v) ? v : 0;
        }

        public static string PreferredLanguage()
        {
            IntPtr a = CFLocaleCopyPreferredLanguages();
            if (a == IntPtr.Zero) return null;
            try { return CFArrayGetCount(a) > 0 ? Str(CFArrayGetValueAtIndex(a, 0)) : null; }
            finally { CFRelease(a); }
        }
    }

    // Objective-C: уровень окна выбора поверх строки меню и Dock
    static class Objc
    {
        const string Lib = "/usr/lib/libobjc.A.dylib";
        [DllImport(Lib)] public static extern IntPtr objc_getClass(string name);
        [DllImport(Lib)] public static extern IntPtr sel_registerName(string name);
        [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern IntPtr Send(IntPtr o, IntPtr sel);
        [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void Send(IntPtr o, IntPtr sel, long v);
        [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void Send(IntPtr o, IntPtr sel, bool v);
        [DllImport(Lib, EntryPoint = "objc_msgSend")] public static extern void Send(IntPtr o, IntPtr sel, CGRect r, bool display);

        public static void Activate()
        {
            IntPtr app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
            Send(app, sel_registerName("activateIgnoringOtherApps:"), true);
        }
    }

    class MacPlatform : PlatformBase
    {
        readonly MacHotkeys keys = new MacHotkeys();
        public override IHotkeys Hotkeys => keys;

        public override string CheckAccess()
        {
            try
            {
                if (Cf.CGPreflightScreenCaptureAccess()) return null;
                Cf.CGRequestScreenCaptureAccess();   // система сама покажет запрос
                return Tr.T("x.MacPermTitle") + "\n" + Tr.T("x.MacPerm");
            }
            catch (EntryPointNotFoundException) { return null; }   // старые macOS спрашивают сами
        }

        static List<(uint id, PixelRect r)> Displays()
        {
            uint[] ids = new uint[16];
            uint n;
            Cf.CGGetActiveDisplayList((uint)ids.Length, ids, out n);
            List<(uint, PixelRect)> list = new List<(uint, PixelRect)>();
            for (int i = 0; i < n; i++)
            {
                CGRect b = Cf.CGDisplayBounds(ids[i]);
                list.Add((ids[i], new PixelRect((int)b.X, (int)b.Y, (int)b.W, (int)b.H)));
            }
            return list;
        }

        public override async Task<Capture> CaptureAsync()
        {
            Capture c = new Capture();
            IntPtr ev = Cf.CGEventCreate(IntPtr.Zero);
            CGPoint p = Cf.CGEventGetLocation(ev);
            Cf.CFRelease(ev);
            c.Cursor = new PixelPoint((int)p.X, (int)p.Y);
            c.Windows = Windows(out c.Foreground);

            // Системная утилита снимает каждый монитор в его настоящем разрешении
            string dir = Path.Combine(Path.GetTempPath(), "screenshoter-" + Environment.ProcessId);
            Directory.CreateDirectory(dir);
            try
            {
                List<(uint id, PixelRect r)> displays = Displays();
                Task<Monitor>[] jobs = new Task<Monitor>[displays.Count];
                for (int i = 0; i < displays.Count; i++)
                {
                    PixelRect r = displays[i].r;
                    string file = Path.Combine(dir, i + ".png");
                    jobs[i] = Task.Run(() =>
                    {
                        if (File.Exists(file)) File.Delete(file);
                        Os.RunWait("/usr/sbin/screencapture", new[] { "-x", "-t", "png", "-R" + r.X + "," + r.Y + "," + r.Width + "," + r.Height, file }, 15000);
                        SKBitmap b = File.Exists(file) ? SKBitmap.Decode(file) : null;
                        if (b == null) return null;
                        if (b.ColorType != SKColorType.Bgra8888) { SKBitmap x = b.Copy(SKColorType.Bgra8888); b.Dispose(); b = x; }
                        return new Monitor { Bounds = r, Shot = b };
                    });
                }
                List<Monitor> ms = new List<Monitor>();
                foreach (Task<Monitor> t in jobs) { Monitor m = await t; if (m != null) ms.Add(m); }
                if (ms.Count == 0) throw new InvalidOperationException("screencapture failed");
                c.Monitors = ms.ToArray();
                return c;
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (Exception) { }
            }
        }

        // Обычные окна (слой 0) сверху вниз; без разрешения на запись экрана заголовков нет — берём имя программы
        static WinInfo[] Windows(out long front)
        {
            front = 0;
            List<WinInfo> list = new List<WinInfo>();
            IntPtr arr = Cf.CGWindowListCopyWindowInfo(1 | 16 /* OnScreenOnly | ExcludeDesktopElements */, 0);
            if (arr == IntPtr.Zero) return new WinInfo[0];
            try
            {
                IntPtr kLayer = Cf.Key("kCGWindowLayer"), kBounds = Cf.Key("kCGWindowBounds"), kPid = Cf.Key("kCGWindowOwnerPID"),
                    kName = Cf.Key("kCGWindowName"), kOwner = Cf.Key("kCGWindowOwnerName"), kNumber = Cf.Key("kCGWindowNumber"),
                    kAlpha = Cf.Key("kCGWindowAlpha");
                long me = Environment.ProcessId;
                long n = Cf.CFArrayGetCount(arr);
                for (long i = 0; i < n; i++)
                {
                    IntPtr d = Cf.CFArrayGetValueAtIndex(arr, i);
                    long layer = Cf.Long(Cf.CFDictionaryGetValue(d, kLayer));
                    if (Cf.Long(Cf.CFDictionaryGetValue(d, kPid)) == me) continue;
                    if (Cf.Double(Cf.CFDictionaryGetValue(d, kAlpha)) <= 0) continue;
                    string owner = Cf.Str(Cf.CFDictionaryGetValue(d, kOwner)) ?? "";
                    if (layer != 0 && owner != "Dock") continue;
                    CGRect r;
                    if (!Cf.CGRectMakeWithDictionaryRepresentation(Cf.CFDictionaryGetValue(d, kBounds), out r)) continue;
                    if (r.W < 24 || r.H < 24) continue;
                    string name = Cf.Str(Cf.CFDictionaryGetValue(d, kName));
                    string title = string.IsNullOrEmpty(name) ? owner : owner.Length > 0 && !name.Contains(owner) ? name + " — " + owner : name;
                    if (layer != 0) title = L.T("ov.Taskbar");
                    if (string.IsNullOrEmpty(title)) continue;
                    long id = Cf.Long(Cf.CFDictionaryGetValue(d, kNumber));
                    if (front == 0 && layer == 0) front = id;
                    list.Add(new WinInfo(id, new PixelRect((int)r.X, (int)r.Y, (int)r.W, (int)r.H), title));
                }
            }
            finally { Cf.CFRelease(arr); }
            return list.ToArray();
        }

        public override void PlaceOverlay(Window w, Monitor m)
        {
            w.Position = m.Bounds.Position;
            w.Width = m.Bounds.Width;
            w.Height = m.Bounds.Height;
            w.Opened += delegate { Raise(w, m); };
        }

        // Поверх строки меню, на точном месте монитора и на всех рабочих столах
        static void Raise(Window w, Monitor m)
        {
            try
            {
                IntPtr ns = IntPtr.Zero;
                IPlatformHandle h = w.TryGetPlatformHandle();
                if (h is IMacOSTopLevelPlatformHandle mh) ns = mh.NSWindow;
                else if (h != null && h.HandleDescriptor == "NSWindow") ns = h.Handle;
                if (ns == IntPtr.Zero) return;
                Objc.Send(ns, Objc.sel_registerName("setLevel:"), 1000L);   // NSScreenSaverWindowLevel
                Objc.Send(ns, Objc.sel_registerName("setCollectionBehavior:"), 1L | 16L | 256L);
                // У Cocoa начало координат внизу основного экрана
                double mainH = Cf.CGDisplayBounds(Cf.CGMainDisplayID()).H;
                CGRect frame = new CGRect { X = m.Bounds.X, Y = mainH - m.Bounds.Bottom, W = m.Bounds.Width, H = m.Bounds.Height };
                Objc.Send(ns, Objc.sel_registerName("setFrame:display:"), frame, true);
                Objc.Activate();
            }
            catch (Exception) { }
        }
    }

    // Глобальные клавиши через Carbon: работают без разрешения «Универсальный доступ»
    unsafe class MacHotkeys : IHotkeys
    {
        const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

        [StructLayout(LayoutKind.Sequential)] struct HotKeyId { public uint Signature; public uint Id; }
        [StructLayout(LayoutKind.Sequential)] struct EventTypeSpec { public uint Class; public uint Kind; }

        [DllImport(Carbon)] static extern IntPtr GetApplicationEventTarget();
        [DllImport(Carbon)] static extern int RegisterEventHotKey(uint code, uint mods, HotKeyId id, IntPtr target, uint options, out IntPtr reference);
        [DllImport(Carbon)] static extern int UnregisterEventHotKey(IntPtr reference);
        [DllImport(Carbon)] static extern int InstallEventHandler(IntPtr target, IntPtr handler, uint count, EventTypeSpec[] types, IntPtr data, out IntPtr reference);
        [DllImport(Carbon)] static extern int GetEventParameter(IntPtr ev, uint name, uint type, IntPtr outType, ulong size, IntPtr outSize, out HotKeyId data);

        const uint Sig = 0x53435254;   // 'SCRT'
        static MacHotkeys current;
        readonly List<IntPtr> refs = new List<IntPtr>();
        bool installed;

        public event Action<int> Pressed;

        static uint Fourcc(string s) { return (uint)(s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3]); }

        public string Register(int id, Combo c)
        {
            if (c.IsNone) return null;
            int code = KeyCode(c.Key);
            if (code < 0) return c.Display();
            if (!installed)
            {
                current = this;
                EventTypeSpec[] spec = { new EventTypeSpec { Class = Fourcc("keyb"), Kind = 5 /* kEventHotKeyPressed */ } };
                IntPtr h;
                InstallEventHandler(GetApplicationEventTarget(), (IntPtr)(delegate* unmanaged<IntPtr, IntPtr, IntPtr, int>)&OnHotKey, 1, spec, IntPtr.Zero, out h);
                installed = true;
            }
            uint mods = 0;
            if ((c.Mods & Mods.Meta) != 0) mods |= 0x100;
            if ((c.Mods & Mods.Shift) != 0) mods |= 0x200;
            if ((c.Mods & Mods.Alt) != 0) mods |= 0x800;
            if ((c.Mods & Mods.Ctrl) != 0) mods |= 0x1000;
            IntPtr r;
            int err = RegisterEventHotKey((uint)code, mods, new HotKeyId { Signature = Sig, Id = (uint)id }, GetApplicationEventTarget(), 0, out r);
            if (err != 0) return c.Display();
            refs.Add(r);
            return null;
        }

        public void UnregisterAll()
        {
            foreach (IntPtr r in refs) UnregisterEventHotKey(r);
            refs.Clear();
        }

        [UnmanagedCallersOnly]
        static int OnHotKey(IntPtr next, IntPtr ev, IntPtr data)
        {
            HotKeyId id;
            if (GetEventParameter(ev, Fourcc("----"), Fourcc("hkid"), IntPtr.Zero, (ulong)sizeof(HotKeyId), IntPtr.Zero, out id) == 0 && id.Signature == Sig)
                current?.Pressed?.Invoke((int)id.Id);
            return 0;
        }

        // Виртуальные коды клавиш macOS (раскладка ANSI)
        public static int KeyCode(Key k)
        {
            switch (k)
            {
                case Key.A: return 0x00; case Key.S: return 0x01; case Key.D: return 0x02; case Key.F: return 0x03;
                case Key.H: return 0x04; case Key.G: return 0x05; case Key.Z: return 0x06; case Key.X: return 0x07;
                case Key.C: return 0x08; case Key.V: return 0x09; case Key.B: return 0x0B; case Key.Q: return 0x0C;
                case Key.W: return 0x0D; case Key.E: return 0x0E; case Key.R: return 0x0F; case Key.Y: return 0x10;
                case Key.T: return 0x11; case Key.D1: return 0x12; case Key.D2: return 0x13; case Key.D3: return 0x14;
                case Key.D4: return 0x15; case Key.D6: return 0x16; case Key.D5: return 0x17; case Key.OemPlus: return 0x18;
                case Key.D9: return 0x19; case Key.D7: return 0x1A; case Key.OemMinus: return 0x1B; case Key.D8: return 0x1C;
                case Key.D0: return 0x1D; case Key.OemCloseBrackets: return 0x1E; case Key.O: return 0x1F; case Key.U: return 0x20;
                case Key.OemOpenBrackets: return 0x21; case Key.I: return 0x22; case Key.P: return 0x23; case Key.Enter: return 0x24;
                case Key.L: return 0x25; case Key.J: return 0x26; case Key.OemQuotes: return 0x27; case Key.K: return 0x28;
                case Key.OemSemicolon: return 0x29; case Key.OemPipe: return 0x2A; case Key.OemComma: return 0x2B;
                case Key.OemQuestion: return 0x2C; case Key.N: return 0x2D; case Key.M: return 0x2E; case Key.OemPeriod: return 0x2F;
                case Key.Tab: return 0x30; case Key.Space: return 0x31; case Key.OemTilde: return 0x32; case Key.Back: return 0x33;
                case Key.Escape: return 0x35;
                case Key.F1: return 0x7A; case Key.F2: return 0x78; case Key.F3: return 0x63; case Key.F4: return 0x76;
                case Key.F5: return 0x60; case Key.F6: return 0x61; case Key.F7: return 0x62; case Key.F8: return 0x64;
                case Key.F9: return 0x65; case Key.F10: return 0x6D; case Key.F11: return 0x67; case Key.F12: return 0x6F;
                case Key.F13: case Key.PrintScreen: return 0x69; case Key.F14: case Key.Scroll: return 0x6B;
                case Key.F15: case Key.Pause: return 0x71; case Key.F16: return 0x6A; case Key.F17: return 0x40;
                case Key.F18: return 0x4F; case Key.F19: return 0x50; case Key.F20: return 0x5A;
                case Key.Home: return 0x73; case Key.PageUp: return 0x74; case Key.Delete: return 0x75; case Key.End: return 0x77;
                case Key.PageDown: return 0x79; case Key.Left: return 0x7B; case Key.Right: return 0x7C; case Key.Down: return 0x7D;
                case Key.Up: return 0x7E; case Key.Insert: return 0x72;
                case Key.NumPad0: return 0x52; case Key.NumPad1: return 0x53; case Key.NumPad2: return 0x54; case Key.NumPad3: return 0x55;
                case Key.NumPad4: return 0x56; case Key.NumPad5: return 0x57; case Key.NumPad6: return 0x58; case Key.NumPad7: return 0x59;
                case Key.NumPad8: return 0x5B; case Key.NumPad9: return 0x5C;
            }
            return -1;
        }
    }
}
