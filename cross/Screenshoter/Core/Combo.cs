using System;
using System.Collections.Generic;
using Avalonia.Input;

namespace Screenshoter
{
    [Flags]
    enum Mods { None = 0, Ctrl = 1, Shift = 2, Alt = 4, Meta = 8 }

    // Сочетание клавиш: клавиша и модификаторы. В настройках хранится как «Ctrl+Shift+S».
    readonly struct Combo : IEquatable<Combo>
    {
        public readonly Key Key;
        public readonly Mods Mods;

        public Combo(Key key, Mods mods = Mods.None)
        {
            Key = Normalize(key);
            Mods = Key == Key.None ? Mods.None : mods;
        }

        public static readonly Combo None = new Combo(Key.None);
        public bool IsNone => Key == Key.None;

        // Ctrl на Linux, ⌘ на Mac
        public static Mods Primary => Os.IsMac ? Mods.Meta : Mods.Ctrl;

        public static Combo From(KeyEventArgs e) { return new Combo(e.Key, FromModifiers(e.KeyModifiers)); }

        public static Mods FromModifiers(KeyModifiers m)
        {
            Mods r = Mods.None;
            if ((m & KeyModifiers.Control) != 0) r |= Mods.Ctrl;
            if ((m & KeyModifiers.Shift) != 0) r |= Mods.Shift;
            if ((m & KeyModifiers.Alt) != 0) r |= Mods.Alt;
            if ((m & KeyModifiers.Meta) != 0) r |= Mods.Meta;
            return r;
        }

        static Key Normalize(Key k)
        {
            // У некоторых клавиш в Avalonia два имени
            if (k == Key.Snapshot) return Key.PrintScreen;
            if (k == Key.Return) return Key.Enter;
            return k;
        }

        public Combo Without(Mods m) { return new Combo(Key, Mods & ~m); }

        // ---------- хранение ----------

        public override string ToString()
        {
            if (IsNone) return "";
            List<string> p = new List<string>();
            if ((Mods & Mods.Ctrl) != 0) p.Add("Ctrl");
            if ((Mods & Mods.Shift) != 0) p.Add("Shift");
            if ((Mods & Mods.Alt) != 0) p.Add("Alt");
            if ((Mods & Mods.Meta) != 0) p.Add("Meta");
            p.Add(Key == Key.PrintScreen ? "PrintScreen" : Key.ToString());
            return string.Join("+", p);
        }

        public static Combo Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return None;
            Mods m = Mods.None;
            Key key = Key.None;
            foreach (string raw in s.Split('+'))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                switch (part.ToLowerInvariant())
                {
                    case "ctrl": case "control": m |= Mods.Ctrl; continue;
                    case "shift": m |= Mods.Shift; continue;
                    case "alt": case "option": m |= Mods.Alt; continue;
                    case "meta": case "cmd": case "super": case "win": m |= Mods.Meta; continue;
                }
                Key k;
                if (!Enum.TryParse(part, true, out k)) return None;
                key = k;
            }
            return new Combo(key, m);
        }

        // ---------- показ ----------

        public string Display()
        {
            if (IsNone) return L.T("key.None");
            return Os.IsMac ? string.Concat(Parts()) : string.Join(" + ", Parts());
        }

        public string[] Parts()
        {
            List<string> p = new List<string>();
            if (Os.IsMac)
            {
                // Порядок значков как в меню macOS
                if ((Mods & Mods.Ctrl) != 0) p.Add("⌃");
                if ((Mods & Mods.Alt) != 0) p.Add("⌥");
                if ((Mods & Mods.Shift) != 0) p.Add("⇧");
                if ((Mods & Mods.Meta) != 0) p.Add("⌘");
            }
            else
            {
                if ((Mods & Mods.Ctrl) != 0) p.Add("Ctrl");
                if ((Mods & Mods.Shift) != 0) p.Add("Shift");
                if ((Mods & Mods.Alt) != 0) p.Add("Alt");
                if ((Mods & Mods.Meta) != 0) p.Add("Super");
            }
            p.Add(KeyName(Key));
            return p.ToArray();
        }

        public static string KeyName(Key c)
        {
            if (c >= Key.D0 && c <= Key.D9) return ((char)('0' + (c - Key.D0))).ToString();
            if (c >= Key.NumPad0 && c <= Key.NumPad9) return "Num " + (char)('0' + (c - Key.NumPad0));
            switch (c)
            {
                case Key.PrintScreen: return "Print Screen";
                case Key.Escape: return "Esc";
                case Key.Enter: return Os.IsMac ? "↩" : "Enter";
                case Key.Space: return L.T("key.Space");
                case Key.Delete: return "Del";
                case Key.Back: return Os.IsMac ? "⌫" : "Backspace";
                case Key.Insert: return "Ins";
                case Key.PageDown: return "PgDn";
                case Key.PageUp: return "PgUp";
                case Key.Left: return "←";
                case Key.Right: return "→";
                case Key.Up: return "↑";
                case Key.Down: return "↓";
                case Key.OemTilde: return "`";
                case Key.OemMinus: return "-";
                case Key.OemPlus: return "=";
                case Key.OemComma: return ",";
                case Key.OemPeriod: return ".";
                case Key.OemQuestion: return "/";
                case Key.OemSemicolon: return ";";
                case Key.OemQuotes: return "'";
                case Key.OemOpenBrackets: return "[";
                case Key.OemCloseBrackets: return "]";
                case Key.OemPipe: return "\\";
                case Key.Scroll: return "Scroll Lock";
            }
            return c.ToString();
        }

        // ---------- проверки ----------

        // Настоящая клавиша, а не отдельный модификатор
        public static bool IsKey(Key c)
        {
            switch (c)
            {
                case Key.None: case Key.LeftCtrl: case Key.RightCtrl: case Key.LeftShift: case Key.RightShift:
                case Key.LeftAlt: case Key.RightAlt: case Key.LWin: case Key.RWin: case Key.CapsLock: case Key.NumLock:
                case Key.FnLeftArrow: case Key.FnRightArrow: case Key.FnUpArrow: case Key.FnDownArrow:
                    return false;
            }
            return true;
        }

        // Для глобального сочетания без модификатора годятся только клавиши, не нужные для набора текста
        public bool IsValidGlobal
        {
            get
            {
                if (!IsKey(Key)) return false;
                if (Key == Key.PrintScreen || Key == Key.Pause || Key == Key.Scroll || Key == Key.Insert ||
                    (Key >= Key.F1 && Key <= Key.F24)) return true;
                return (Mods & (Mods.Ctrl | Mods.Alt | Mods.Meta)) != 0;
            }
        }

        public bool Equals(Combo o) { return Key == o.Key && Mods == o.Mods; }
        public override bool Equals(object o) { return o is Combo c && Equals(c); }
        public override int GetHashCode() { return ((int)Key << 4) ^ (int)Mods; }
        public static bool operator ==(Combo a, Combo b) { return a.Equals(b); }
        public static bool operator !=(Combo a, Combo b) { return !a.Equals(b); }
    }
}
