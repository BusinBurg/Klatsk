using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Screenshoter
{
    // Всё, что можно сделать на экране выбора области.
    // Номера хранятся в настройках, поэтому новое добавляется только в конец.
    enum Act
    {
        None, Full, Copy, Save, SaveAs, Close, Undo, Redo,
        Area, Pen, Marker, Line, Arrow, Rect, Ellipse, Text, Blur,
        Reset,   // сбросить выделение (только для мыши)
        Window   // выделить окно под курсором
    }

    class ActInfo
    {
        public Act Act;
        public string Name { get { return L.T("act." + Act); } }
        public Keys Default;
        ActInfo(Act a, Keys d) { Act = a; Default = d; }

        public static readonly ActInfo[] Actions = {
            new ActInfo(Act.Full, Keys.Control | Keys.A),
            new ActInfo(Act.Window, Keys.W),
            new ActInfo(Act.Copy, Keys.Control | Keys.C),
            new ActInfo(Act.Save, Keys.Control | Keys.S),
            new ActInfo(Act.SaveAs, Keys.Control | Keys.Shift | Keys.S),
            new ActInfo(Act.Undo, Keys.Control | Keys.Z),
            new ActInfo(Act.Redo, Keys.Control | Keys.Y),
            new ActInfo(Act.Close, Keys.Escape)
        };
        public static readonly ActInfo[] Tools = {
            new ActInfo(Act.Area, Keys.V),
            new ActInfo(Act.Pen, Keys.P),
            new ActInfo(Act.Marker, Keys.M),
            new ActInfo(Act.Line, Keys.L),
            new ActInfo(Act.Arrow, Keys.A),
            new ActInfo(Act.Rect, Keys.R),
            new ActInfo(Act.Ellipse, Keys.O),
            new ActInfo(Act.Text, Keys.T),
            new ActInfo(Act.Blur, Keys.B)
        };
        public static IEnumerable<ActInfo> All
        {
            get
            {
                foreach (ActInfo a in Actions) yield return a;
                foreach (ActInfo a in Tools) yield return a;
            }
        }
        public static ActInfo Of(Act a)
        {
            foreach (ActInfo i in All) if (i.Act == a) return i;
            return null;
        }
        public static bool IsTool(Act a) { return a >= Act.Area && a <= Act.Blur; }
    }

    class Settings
    {
        public const Keys DefaultArea = Keys.PrintScreen;
        public const Keys DefaultFull = Keys.Control | Keys.PrintScreen;
        public const Keys DefaultWindow = Keys.Alt | Keys.PrintScreen;

        public Keys AreaKey = DefaultArea;
        public Keys FullKey = DefaultFull;
        public Keys WindowKey = DefaultWindow;
        public Dictionary<Act, Keys> Keymap = new Dictionary<Act, Keys>();
        public Act RightClick = Act.Reset;
        public Act DoubleClick = Act.Copy;
        public Color Color = Color.FromArgb(232, 38, 38);
        public int Level = 1;            // толщина: 0, 1, 2
        public string Folder = "";       // пусто = «Загрузки»
        public string LastSaveAs = "";
        public string Language = "";      // пусто = как в системе
        public bool Notify = true;
        public bool Animations = true;
        public bool FirstRun = true;
        string file;

        public Settings()
        {
            foreach (ActInfo a in ActInfo.All) Keymap[a.Act] = a.Default;
        }

        public static string DefaultFile
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Klatsk", "settings.ini"); }
        }

        public string SaveFolder { get { return Folder.Length > 0 ? Folder : Native.Downloads(); } }

        public Act ActFor(Keys k)
        {
            foreach (KeyValuePair<Act, Keys> p in Keymap) if (p.Value == k && k != Keys.None) return p.Key;
            return Act.None;
        }

        public static Settings Load(string file)
        {
            Settings s = new Settings();
            s.file = file;
            if (!File.Exists(file)) return s;
            s.FirstRun = false;
            try
            {
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim().TrimStart('﻿'), v = line.Substring(i + 1).Trim();
                    int n;
                    bool num = int.TryParse(v, out n);
                    if (k == "folder") s.Folder = v;
                    else if (k == "lastSaveAs") s.LastSaveAs = v;
                    else if (k == "lang") s.Language = v;
                    else if (!num) continue;
                    else if (k == "area") s.AreaKey = (Keys)n;
                    else if (k == "full") s.FullKey = (Keys)n;
                    else if (k == "window") s.WindowKey = (Keys)n;
                    else if (k == "notify") s.Notify = n != 0;
                    else if (k == "animations") s.Animations = n != 0;
                    else if (k == "color") s.Color = Color.FromArgb(255, Color.FromArgb(n));
                    else if (k == "level") s.Level = Math.Max(0, Math.Min(2, n));
                    else if (k == "rightClick" && Enum.IsDefined(typeof(Act), n)) s.RightClick = (Act)n;
                    else if (k == "doubleClick" && Enum.IsDefined(typeof(Act), n)) s.DoubleClick = (Act)n;
                    else if (k.StartsWith("key."))
                        foreach (ActInfo a in ActInfo.All)
                            if (k == "key." + a.Act) s.Keymap[a.Act] = (Keys)n;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
                List<string> l = new List<string>();
                l.Add("area=" + (int)AreaKey);
                l.Add("full=" + (int)FullKey);
                l.Add("window=" + (int)WindowKey);
                l.Add("folder=" + Folder);
                l.Add("lastSaveAs=" + LastSaveAs);
                l.Add("lang=" + Language);
                l.Add("notify=" + (Notify ? 1 : 0));
                l.Add("animations=" + (Animations ? 1 : 0));
                l.Add("color=" + Color.ToArgb());
                l.Add("level=" + Level);
                l.Add("rightClick=" + (int)RightClick);
                l.Add("doubleClick=" + (int)DoubleClick);
                foreach (KeyValuePair<Act, Keys> p in Keymap) l.Add("key." + p.Key + "=" + (int)p.Value);
                File.WriteAllLines(file, l.ToArray(), new UTF8Encoding(false));
                FirstRun = false;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // До версии 2.2 программа называлась Screenshoter: один раз забираем её настройки и автозапуск
        public static void MoveFromOldName()
        {
            string old = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Screenshoter", "settings.ini");
            try
            {
                if (!CopyOldSettings(old, DefaultFile)) return;
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null || k.GetValue("Screenshoter") == null) return;
                    AutoStart = true;
                    k.DeleteValue("Screenshoter", false);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
        }

        // Старый файл остаётся на месте; уже существующие новые настройки не трогаем
        public static bool CopyOldSettings(string old, string file)
        {
            if (File.Exists(file) || !File.Exists(old)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.Copy(old, file);
            return true;
        }

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static bool AutoStart
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue("Klatsk") != null;
            }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue("Klatsk", "\"" + Application.ExecutablePath + "\" --tray");
                    else k.DeleteValue("Klatsk", false);
                }
            }
        }
    }

    // ───────────────────────────── Страница настроек ─────────────────────────────

    // Карточки со строками «название — элемент справа», текст рисуется сам
    class Page : Control
    {
        public class Row { public string Title, Sub; public Rectangle Box; public int TextRight; public bool First; }

        float k;
        int y;
        bool inCard;
        int cardTop;
        List<KeyValuePair<string, int>> headers = new List<KeyValuePair<string, int>>();
        List<Rectangle> cards = new List<Rectangle>();
        List<Row> rows = new List<Row>();
        List<KeyValuePair<string, Rectangle>> notes = new List<KeyValuePair<string, Rectangle>>();

        public Page(float scale, int width, int height)
        {
            k = scale;
            Size = new Size(width, height);
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            y = S(28);
        }

        int S(float v) { return (int)Math.Round(v * k); }

        public void Title(string t, string sub)
        {
            headers.Add(new KeyValuePair<string, int>("#" + t + "\n" + sub, y));
            y += S(62);
        }

        public void Header(string t)
        {
            EndCard();
            headers.Add(new KeyValuePair<string, int>(t, y));
            y += S(28);
        }

        public Row Add(string title, string sub, params Control[] c)
        {
            if (!inCard) { inCard = true; cardTop = y; }
            int h = S(sub == null ? 46 : 60);
            Row r = new Row();
            r.Title = title; r.Sub = sub; r.Box = new Rectangle(0, y, Width, h);
            r.First = y == cardTop;
            int x = Width - S(16);
            for (int i = c.Length - 1; i >= 0; i--)
            {
                c[i].BackColor = Theme.Card;
                x -= c[i].Width;
                c[i].Location = new Point(x, y + (h - c[i].Height) / 2);
                Controls.Add(c[i]);
                x -= S(8);
            }
            r.TextRight = x;
            rows.Add(r);
            y += h;
            return r;
        }

        public void EndCard()
        {
            if (!inCard) return;
            cards.Add(new Rectangle(0, cardTop, Width - 1, y - cardTop));
            y += S(24);
            inCard = false;
        }

        public void Note(string text)
        {
            EndCard();
            using (Font f = Theme.Ui(13 * k))
            {
                int h = TextRenderer.MeasureText(text, f, new Size(Width - S(40), 1000), TextFormatFlags.WordBreak).Height + S(26);
                notes.Add(new KeyValuePair<string, Rectangle>(text, new Rectangle(0, y, Width - 1, h)));
                y += h + S(14);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Bg);
            using (Font big = Theme.Ui(24 * k, FontStyle.Bold))
            using (Font hf = Theme.Ui(12 * k, FontStyle.Bold))
            using (Font tf = Theme.Ui(14 * k))
            using (Font sf = Theme.Ui(12.5f * k))
            {
                foreach (KeyValuePair<string, int> h in headers)
                {
                    if (h.Key.StartsWith("#"))
                    {
                        string[] p = h.Key.Substring(1).Split('\n');
                        Theme.Draw(g, p[0], big, new Rectangle(0, h.Value, Width, S(34)), Theme.Text, Theme.Left);
                        Theme.Draw(g, p[1], sf, new Rectangle(0, h.Value + S(36), Width, S(20)), Theme.Sub, Theme.Left);
                    }
                    else Theme.Draw(g, h.Key.ToUpper(), hf, new Rectangle(S(4), h.Value, Width, S(20)), Theme.Sub, Theme.Left);
                }
                foreach (Rectangle c in cards)
                {
                    Theme.Fill(g, c, 10 * k, Theme.Card);
                    Theme.Stroke(g, new RectangleF(c.X + 0.5f, c.Y + 0.5f, c.Width - 1, c.Height - 1), 10 * k, Theme.Line, 1);
                }
                foreach (Row r in rows)
                {
                    if (!r.First)
                        using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, S(16), r.Box.Y, Width - S(16), r.Box.Y);
                    int tw = r.TextRight - S(28);
                    if (r.Sub == null)
                        Theme.Draw(g, r.Title, tf, new Rectangle(S(18), r.Box.Y, tw, r.Box.Height), Theme.Text, Theme.Left);
                    else
                    {
                        Theme.Draw(g, r.Title, tf, new Rectangle(S(18), r.Box.Y + S(10), tw, S(20)), Theme.Text, Theme.Left);
                        Theme.Draw(g, r.Sub, sf, new Rectangle(S(18), r.Box.Y + S(32), tw, S(18)), Theme.Sub,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.PathEllipsis);
                    }
                }
                foreach (KeyValuePair<string, Rectangle> n in notes)
                {
                    Theme.Fill(g, n.Value, 10 * k, Color.FromArgb(28, 47, 129, 247));
                    Theme.Fill(g, new RectangleF(n.Value.X, n.Value.Y, S(3), n.Value.Height), 1.5f * k, Theme.Accent);
                    Rectangle tr = Rectangle.Inflate(n.Value, -S(18), -S(13));
                    TextRenderer.DrawText(g, n.Key, sf, tr, Color.FromArgb(200, 210, 230), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | (L.Rtl ? TextFormatFlags.RightToLeft : 0));
                }
            }
        }
    }

    // ───────────────────────────── Окно настроек ─────────────────────────────

    class SettingsForm : Form
    {
        Settings s;
        float k;
        KeyBox area, full, window;
        Dictionary<Act, KeyBox> keys = new Dictionary<Act, KeyBox>();
        DropButton right = new DropButton(), dbl = new DropButton(), lang = new DropButton();
        Toggle auto = new Toggle(), notify = new Toggle(), anim = new Toggle();
        string folder;
        Page.Row folderRow;
        Page[] pages;
        SideNav nav;
        Func<string> apply;
        string error = "";
        Tween errorFx = new Tween();
        int footerY, contentX;
        Rectangle errorBox;

        public SettingsForm(Settings settings, Func<string> applyHotkeys, Icon icon)
        {
            s = settings;
            apply = applyHotkeys;
            AutoScaleMode = AutoScaleMode.None;
            k = Native.ScaleAt(Cursor.Position);
            Font = Theme.Ui(13 * k);
            Text = L.T("app") + " — " + L.T("set.Settings");
            if (icon != null) Icon = icon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            KeyPreview = true;
            ClientSize = new Size(S(860), S(700));

            int navW = S(220);
            contentX = navW + S(36);
            int cw = ClientSize.Width - contentX - S(36);
            footerY = ClientSize.Height - S(72);

            nav = new SideNav(new string[] { "", "", "", "" },
                new string[] { L.T("nav.Main"), L.T("nav.Keys"), L.T("nav.Tools"), L.T("nav.Mouse") }, icon);
            nav.SetBounds(0, 0, navW, ClientSize.Height);
            nav.Changed += ShowPage;
            Controls.Add(nav);

            pages = new Page[4];
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i] = new Page(k, cw, footerY);
                pages[i].Location = new Point(contentX, 0);
                pages[i].Visible = i == 0;
                Controls.Add(pages[i]);
            }
            BuildMain(pages[0]);
            BuildKeys(pages[1]);
            BuildTools(pages[2]);
            BuildMouse(pages[3]);

            int bh = S(38), by = footerY + (ClientSize.Height - footerY - bh) / 2;
            FlatButton save = Button(L.T("act.Save"), ButtonKind.Primary, null, delegate { Commit(); }, bh);
            FlatButton cancel = Button(L.T("btn.Cancel"), ButtonKind.Secondary, null, delegate { Close(); }, bh);
            FlatButton reset = Button(L.T("btn.Defaults"), ButtonKind.Ghost, "", delegate { Defaults(); }, bh);
            save.Width = Math.Max(save.Width, S(130));
            save.Location = new Point(ClientSize.Width - S(36) - save.Width, by);
            cancel.Location = new Point(save.Left - S(10) - cancel.Width, by);
            reset.Location = new Point(contentX - S(10), by);
            foreach (FlatButton b in new FlatButton[] { save, cancel, reset }) { b.BackColor = Theme.Bg; Controls.Add(b); }
            errorBox = Rectangle.FromLTRB(reset.Right + S(14), footerY, cancel.Left - S(14), ClientSize.Height);

            area.Value = s.AreaKey;
            full.Value = s.FullKey;
            window.Value = s.WindowKey;
            foreach (KeyValuePair<Act, KeyBox> p in keys) p.Value.Value = s.Keymap[p.Key];
            right.Selected = (int)s.RightClick;
            dbl.Selected = (int)s.DoubleClick;
            SetFolder(s.SaveFolder);
            auto.Init(Settings.AutoStart);
            notify.Init(s.Notify);
            anim.Init(s.Animations);
            lang.Selected = Array.IndexOf(L.Codes, s.Language);
            ClearError();
            foreach (KeyBox b in AllBoxes()) b.Changed += delegate { ClearError(); };
            ActiveControl = save;
        }

        int S(float v) { return (int)Math.Round(v * k); }

        protected override void OnHandleCreated(EventArgs e)
        {
            Theme.DarkTitle(Handle);
            base.OnHandleCreated(e);
        }

        FlatButton Button(string t, ButtonKind kind, string glyph, EventHandler h, int height)
        {
            FlatButton b = new FlatButton(t, kind, glyph).Fit(k, height);
            b.Click += h;
            return b;
        }

        KeyBox Key(string title, bool global)
        {
            KeyBox b = new KeyBox(title, global);
            b.Size = new Size(S(210), S(36));
            return b;
        }

        Toggle Switch(Toggle t)
        {
            t.Size = new Size(S(46), S(26));
            return t;
        }

        void BuildMain(Page p)
        {
            p.Title(L.T("nav.Main"), L.T("main.Sub"));
            p.Header(L.T("main.Launch"));
            area = Key(L.T("main.Area"), true);
            full = Key(L.T("main.Full"), true);
            window = Key(L.T("main.Window"), true);
            p.Add(L.T("main.Area"), null, area);
            p.Add(L.T("main.Full"), null, full);
            p.Add(L.T("main.Window"), null, window);
            p.Header(L.T("main.Saving"));
            folderRow = p.Add(L.T("main.Folder"), "", Button(L.T("main.Open"), ButtonKind.Secondary, null, delegate { OpenFolder(); }, S(34)),
                Button(L.T("main.Change"), ButtonKind.Secondary, null, delegate { PickFolder(); }, S(34)),
                Button(L.T("main.Downloads"), ButtonKind.Ghost, null, delegate { SetFolder(Native.Downloads()); }, S(34)));
            p.Header(L.T("main.System"));
            p.Add(L.T("main.Autostart"), null, Switch(auto));
            p.Add(L.T("main.Notify"), null, Switch(notify));
            p.Add(L.T("main.Anim"), null, Switch(anim));
            lang.Items.Add(new KeyValuePair<int, string>(-1, L.T("main.LangAuto")));
            for (int i = 0; i < L.Names.Length; i++) lang.Items.Add(new KeyValuePair<int, string>(i, L.Names[i]));
            lang.Size = new Size(S(210), S(36));
            p.Add(L.T("main.Lang"), null, lang);
            p.EndCard();
        }

        void BuildKeys(Page p)
        {
            p.Title(L.T("nav.Keys"), L.T("keys.Sub"));
            p.Header(L.T("keys.Header"));
            foreach (ActInfo a in ActInfo.Actions) { keys[a.Act] = Key(a.Name, false); p.Add(a.Name, null, keys[a.Act]); }
            p.EndCard();
        }

        void BuildTools(Page p)
        {
            p.Title(L.T("nav.Tools"), L.T("tools.Sub"));
            p.Header(L.T("tools.Header"));
            foreach (ActInfo a in ActInfo.Tools) { keys[a.Act] = Key(a.Name, false); p.Add(a.Name, null, keys[a.Act]); }
            p.EndCard();
        }

        void BuildMouse(Page p)
        {
            p.Title(L.T("nav.Mouse"), L.T("mouse.Sub"));
            p.Header(L.T("mouse.Header"));
            right.Items.Add(new KeyValuePair<int, string>((int)Act.Reset, L.T("mouse.Reset")));
            right.Items.Add(new KeyValuePair<int, string>((int)Act.Copy, L.T("act.Copy")));
            right.Items.Add(new KeyValuePair<int, string>((int)Act.Save, L.T("act.Save")));
            right.Items.Add(new KeyValuePair<int, string>((int)Act.Close, L.T("act.Close")));
            dbl.Items.Add(new KeyValuePair<int, string>((int)Act.Copy, L.T("act.Copy")));
            dbl.Items.Add(new KeyValuePair<int, string>((int)Act.Save, L.T("act.Save")));
            dbl.Items.Add(new KeyValuePair<int, string>((int)Act.None, L.T("mouse.Nothing")));
            right.Size = dbl.Size = new Size(S(210), S(36));
            p.Add(L.T("mouse.Right"), null, right);
            p.Add(L.T("mouse.Double"), null, dbl);
            p.Header(L.T("mouse.WinHeader"));
            p.Note(L.T("mouse.WinNote"));
            p.Header(L.T("mouse.TipsHeader"));
            p.Note(L.T("mouse.Tips"));
        }

        public void ShowPage(int i)
        {
            Page next = pages[i];
            foreach (Page p in pages) if (p != next) p.Visible = false;
            if (nav.Index != i) nav.Select(i);
            next.Left = contentX + S(26);
            next.Visible = true;
            int from = next.Left;
            Anim.Run(pages, 240, delegate(float t) { next.Left = from + (int)((contentX - from) * Anim.Out(t)); }, null);
        }

        void SetFolder(string f)
        {
            folder = f;
            folderRow.Sub = f;
            pages[0].Invalidate();
        }

        void OpenFolder()
        {
            if (Directory.Exists(folder)) Process.Start("explorer.exe", "\"" + folder + "\"");
            else ShowError(L.T("set.NoFolder") + ": " + folder);
        }

        void PickFolder()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = L.T("set.FolderDlg");
                d.SelectedPath = folder;
                if (d.ShowDialog(this) == DialogResult.OK) SetFolder(d.SelectedPath);
            }
        }

        void Defaults()
        {
            area.Value = Settings.DefaultArea;
            full.Value = Settings.DefaultFull;
            window.Value = Settings.DefaultWindow;
            foreach (ActInfo a in ActInfo.All) keys[a.Act].Value = a.Default;
            right.Selected = (int)Act.Reset;
            dbl.Selected = (int)Act.Copy;
        }

        List<KeyBox> AllBoxes()
        {
            List<KeyBox> all = new List<KeyBox>();
            all.Add(area);
            all.Add(full);
            all.Add(window);
            all.AddRange(keys.Values);
            return all;
        }

        // Описание одинаковых сочетаний или null
        public string FindConflict()
        {
            List<KeyBox> all = AllBoxes();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (all[i].Value != Keys.None && all[i].Value == all[j].Value)
                        return L.F("set.Conflict", HotkeyText.Format(all[i].Value), all[i].Title, all[j].Title);
            return null;
        }

        public KeyBox BoxFor(Act a) { return keys[a]; }
        public string Error { get { return error; } }

        void ShowError(string t)
        {
            error = t;
            errorFx.Set(0);
            errorFx.To(1, 300, delegate { Invalidate(new Rectangle(0, footerY, ClientSize.Width, ClientSize.Height - footerY)); });
        }

        void ClearError()
        {
            if (error.Length == 0) return;
            error = "";
            Invalidate();
        }

        public void Commit()
        {
            if (area.Value == Keys.None && full.Value == Keys.None && window.Value == Keys.None)
            {
                ShowError(L.T("set.NeedOne"));
                return;
            }
            string err = FindConflict();
            if (err != null) { ShowError(err); return; }

            Keys oldArea = s.AreaKey, oldFull = s.FullKey, oldWindow = s.WindowKey;
            s.AreaKey = area.Value;
            s.FullKey = full.Value;
            s.WindowKey = window.Value;
            err = apply();
            if (err != null)
            {
                s.AreaKey = oldArea;
                s.FullKey = oldFull;
                s.WindowKey = oldWindow;
                ShowPage(0);
                ShowError(err);
                return;
            }
            foreach (KeyValuePair<Act, KeyBox> p in keys) s.Keymap[p.Key] = p.Value.Value;
            s.RightClick = (Act)right.Selected;
            s.DoubleClick = (Act)dbl.Selected;
            s.Folder = string.Equals(folder, Native.Downloads(), StringComparison.OrdinalIgnoreCase) ? "" : folder;
            s.Notify = notify.Checked;
            s.Language = lang.Selected < 0 ? "" : L.Codes[lang.Selected];
            L.Set(s.Language);
            s.Animations = Anim.Enabled = anim.Checked;
            try { if (auto.Checked != Settings.AutoStart) Settings.AutoStart = auto.Checked; }
            catch (Exception ex) { ShowError(L.F("set.AutoFail", ex.Message)); return; }
            s.Save();
            Close();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (Pen p = new Pen(Theme.Line)) g.DrawLine(p, nav.Width, footerY, ClientSize.Width, footerY);
            if (error.Length == 0) return;
            float v = errorFx.Value;
            int shake = (int)(Math.Sin(v * Math.PI * 4) * (1 - v) * S(6));
            Rectangle r = errorBox;
            r.X += shake;
            using (Font gf = Theme.Icons(14 * k))
                Theme.Draw(g, "", gf, new Rectangle(r.X, r.Y, S(20), r.Height), Theme.Alpha(Theme.Danger, v), Theme.Center);
            using (Font f = Theme.Ui(12.5f * k))
                Theme.Draw(g, error, f, new Rectangle(r.X + S(26), r.Y, r.Width - S(26), r.Height), Theme.Alpha(Color.FromArgb(255, 140, 140), v),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { Anim.Stop(pages); Anim.Stop(errorFx); }
            base.Dispose(disposing);
        }
    }
}
