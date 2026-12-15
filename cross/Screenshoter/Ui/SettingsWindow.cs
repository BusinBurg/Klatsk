using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Screenshoter
{
    // Поле для сочетания клавиш: щёлкнуть и нажать
    class KeyBox : Border
    {
        public readonly string Title;
        readonly bool global;
        Combo value;
        readonly TextBlock text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 13.5, FlowDirection = FlowDirection.LeftToRight };
        readonly Button clear;
        public event Action Changed;

        public KeyBox(string title, bool isGlobal)
        {
            Title = title;
            global = isGlobal;
            Focusable = true;
            Width = 210;
            Height = 36;
            CornerRadius = new CornerRadius(8);
            Background = Look.B(Look.Field);
            BorderBrush = Look.B(Look.Border);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(12, 0, 4, 0);
            Cursor = Cursors.Get(StandardCursorType.Hand);
            clear = new Button
            {
                Content = "×", FontSize = 16, Padding = new Thickness(8, 0), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = Look.B(Look.Sub), VerticalAlignment = VerticalAlignment.Center, Focusable = false
            };
            clear.Resources["ButtonBackgroundPointerOver"] = Look.B(Look.Hover);
            clear.Click += delegate { Value = Combo.None; Changed?.Invoke(); };
            DockPanel d = new DockPanel();
            DockPanel.SetDock(clear, Dock.Right);
            d.Children.Add(clear);
            d.Children.Add(text);
            Child = d;
            AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
            Show();
        }

        public Combo Value
        {
            get { return value; }
            set { this.value = value; Show(); }
        }

        void Show()
        {
            bool focus = IsFocused;
            text.Text = focus ? L.T("key.Press") : value.Display();
            text.Foreground = Look.B(focus ? Look.AccentHot : value.IsNone ? Look.Sub : Look.Text);
            BorderBrush = Look.B(focus ? Look.Accent : Look.Border);
            clear.IsVisible = !value.IsNone && !focus;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            Focus();
            e.Handled = true;
        }

        protected override void OnGotFocus(GotFocusEventArgs e) { base.OnGotFocus(e); Show(); }
        protected override void OnLostFocus(RoutedEventArgs e) { base.OnLostFocus(e); Show(); }

        void OnKey(object sender, KeyEventArgs e)
        {
            Combo c = Combo.From(e);
            if (c.Mods == Mods.None && c.Key == Key.Tab) return;
            e.Handled = true;
            if (c.Mods == Mods.None && (c.Key == Key.Back || c.Key == Key.Delete)) { Value = Combo.None; Changed?.Invoke(); return; }
            if (global && c.Mods == Mods.None && c.Key == Key.Escape) { TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus(); return; }
            if (!Combo.IsKey(c.Key)) return;
            if (global && !c.IsValidGlobal) return;
            value = c;
            TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus();
            Show();
            Changed?.Invoke();
        }
    }

    class SettingsWindow : Window
    {
        readonly Settings s;
        readonly Func<string> apply;
        KeyBox area, full, window;
        readonly Dictionary<Act, KeyBox> keys = new Dictionary<Act, KeyBox>();
        readonly ComboBox right = Combo(), dbl = Combo(), lang = Combo();
        readonly ToggleSwitch auto = Switch(), notify = Switch(), anim = Switch();
        string folder;
        TextBlock folderSub;
        readonly Control[] pages = new Control[4];
        readonly Border[] navItems = new Border[4];
        readonly ContentControl host = new ContentControl();
        readonly TextBlock error = new TextBlock { Foreground = Look.B(Color.FromRgb(255, 140, 140)), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 };
        int page = -1;

        public string Error => error.Text ?? "";
        public KeyBox BoxFor(Act a) { return keys[a]; }

        public SettingsWindow(Settings settings, Func<string> applyHotkeys, WindowIcon icon)
        {
            s = settings;
            apply = applyHotkeys;
            Title = L.T("app") + " — " + L.T("set.Settings");
            if (icon != null) Icon = icon;
            Width = 880;
            Height = 700;
            CanResize = false;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Look.B(Look.Bg);
            FlowDirection = L.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            pages[0] = BuildMain();
            pages[1] = BuildKeys(ActInfo.Actions, "nav.Keys", "keys.Sub", "keys.Header");
            pages[2] = BuildKeys(ActInfo.Tools, "nav.Tools", "tools.Sub", "tools.Header");
            pages[3] = BuildMouse();

            Grid root = new Grid { ColumnDefinitions = new ColumnDefinitions("220,*"), RowDefinitions = new RowDefinitions("*,72") };
            Control nav = BuildNav(icon);
            Grid.SetRowSpan(nav, 2);
            root.Children.Add(nav);

            ScrollViewer scroll = new ScrollViewer { Content = host, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            Grid.SetColumn(scroll, 1);
            root.Children.Add(scroll);

            Grid foot = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"), Margin = new Thickness(26, 0, 36, 0) };
            Button reset = Buttons.Ghost(L.T("btn.Defaults")), cancel = Buttons.Secondary(L.T("btn.Cancel")), save = Buttons.Primary(L.T("act.Save"));
            save.MinWidth = 130;
            reset.Click += delegate { Defaults(); };
            cancel.Click += delegate { Close(); };
            save.Click += delegate { Commit(); };
            foreach (Button b in new[] { reset, cancel, save }) b.VerticalAlignment = VerticalAlignment.Center;
            error.Margin = new Thickness(14, 0);
            Grid.SetColumn(error, 1);
            Grid.SetColumn(cancel, 2);
            Grid.SetColumn(save, 3);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            foot.Children.Add(reset);
            foot.Children.Add(error);
            foot.Children.Add(cancel);
            foot.Children.Add(save);
            Border footer = new Border { BorderBrush = Look.B(Look.Line), BorderThickness = new Thickness(0, 1, 0, 0), Child = foot };
            Grid.SetColumn(footer, 1);
            Grid.SetRow(footer, 1);
            root.Children.Add(footer);
            Content = root;

            area.Value = s.AreaKey;
            full.Value = s.FullKey;
            window.Value = s.WindowKey;
            foreach (KeyValuePair<Act, KeyBox> p in keys) p.Value.Value = s.Keymap[p.Key];
            Select(right, (int)s.RightClick);
            Select(dbl, (int)s.DoubleClick);
            Select(lang, Array.IndexOf(L.Codes, s.Language));
            SetFolder(s.SaveFolder);
            auto.IsChecked = Os.AutoStart;
            notify.IsChecked = s.Notify;
            anim.IsChecked = s.Animations;
            foreach (KeyBox b in AllBoxes()) b.Changed += delegate { error.Text = ""; };
            KeyDown += (o, e) => { if (e.Key == Key.Escape && !e.Handled) Close(); };
            ShowPage(0);
        }

        // ---------- построение ----------

        static ComboBox Combo() { return new ComboBox { Width = 210, MinHeight = 36, CornerRadius = new CornerRadius(8) }; }
        static ToggleSwitch Switch() { return new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0 }; }

        static void Add(ComboBox c, int value, string text) { c.Items.Add(new ComboBoxItem { Content = text, Tag = value }); }
        static void Select(ComboBox c, int value)
        {
            foreach (object o in c.Items) if (o is ComboBoxItem i && (int)i.Tag == value) { c.SelectedItem = i; return; }
            if (c.Items.Count > 0) c.SelectedIndex = 0;
        }
        static int Selected(ComboBox c) { return c.SelectedItem is ComboBoxItem i ? (int)i.Tag : -1; }

        Control BuildNav(WindowIcon icon)
        {
            StackPanel p = new StackPanel { Spacing = 4, Margin = new Thickness(14, 22, 14, 14) };
            StackPanel head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(8, 0, 0, 22) };
            if (icon != null)
            {
                MemoryStream ms = new MemoryStream();
                icon.Save(ms);
                ms.Position = 0;
                head.Children.Add(new Image { Source = new Avalonia.Media.Imaging.Bitmap(ms), Width = 30, Height = 30 });
            }
            StackPanel name = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            name.Children.Add(new TextBlock { Text = L.T("app"), FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Look.B(Look.Text) });
            name.Children.Add(new TextBlock { Text = L.F("set.Version", Program.Version), FontSize = 11.5, Foreground = Look.B(Look.Sub) });
            head.Children.Add(name);
            p.Children.Add(head);

            string[] icons = { "Settings", "Keyboard", "Tools", "Mouse" };
            string[] titles = { L.T("nav.Main"), L.T("nav.Keys"), L.T("nav.Tools"), L.T("nav.Mouse") };
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
                row.Children.Add(new IconBox(icons[i], Look.Text, 18) { VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(new TextBlock { Text = titles[i], FontSize = 13.5, Foreground = Look.B(Look.Text), VerticalAlignment = VerticalAlignment.Center });
                Border b = new Border { Child = row, Padding = new Thickness(12, 9), CornerRadius = new CornerRadius(8), Cursor = Cursors.Get(StandardCursorType.Hand), Background = Brushes.Transparent };
                b.PointerPressed += delegate { ShowPage(n); };
                b.PointerEntered += delegate { if (page != n) b.Background = Look.B(Look.Hover); };
                b.PointerExited += delegate { if (page != n) b.Background = Brushes.Transparent; };
                navItems[i] = b;
                p.Children.Add(b);
            }
            return new Border { Background = Look.B(Look.Side), Child = p };
        }

        class PageBuilder
        {
            public readonly StackPanel Root = new StackPanel { Margin = new Thickness(36, 28, 36, 28), Spacing = 0 };
            StackPanel card;

            public PageBuilder(string title, string sub)
            {
                Root.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Look.B(Look.Text) });
                Root.Children.Add(new TextBlock { Text = sub, FontSize = 13, Foreground = Look.B(Look.Sub), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
            }

            public void Header(string t)
            {
                card = null;
                Root.Children.Add(new TextBlock { Text = t, FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = Look.B(Look.Sub), Margin = new Thickness(4, 24, 0, 8) });
            }

            public TextBlock Add(string title, string sub, params Control[] right)
            {
                if (card == null)
                {
                    card = new StackPanel();
                    Root.Children.Add(new Border { Background = Look.B(Look.Card), CornerRadius = new CornerRadius(10), Child = card });
                }
                Grid row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), MinHeight = sub == null ? 56 : 64 };
                StackPanel words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 8, 12, 8) };
                words.Children.Add(new TextBlock { Text = title, FontSize = 13.5, Foreground = Look.B(Look.Text), TextWrapping = TextWrapping.Wrap });
                TextBlock subText = null;
                if (sub != null)
                {
                    subText = new TextBlock { Text = sub, FontSize = 12, Foreground = Look.B(Look.Sub), TextTrimming = TextTrimming.PrefixCharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) };
                    words.Children.Add(subText);
                }
                row.Children.Add(words);
                StackPanel ctl = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 16, 8) };
                foreach (Control c in right) ctl.Children.Add(c);
                Grid.SetColumn(ctl, 1);
                row.Children.Add(ctl);
                card.Children.Add(new Border
                {
                    BorderBrush = Look.B(Look.Line),
                    BorderThickness = new Thickness(0, card.Children.Count == 0 ? 0 : 1, 0, 0),
                    Child = row
                });
                return subText;
            }

            public void Note(string t, bool mono = false)
            {
                card = null;
                Root.Children.Add(new Border
                {
                    Background = Look.B(Color.FromArgb(28, 47, 129, 247)),
                    BorderBrush = Look.B(Look.Accent),
                    BorderThickness = new Thickness(3, 0, 0, 0),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(18, 13),
                    Child = new SelectableTextBlock
                    {
                        Text = t, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 19,
                        Foreground = Look.B(Color.FromRgb(200, 210, 230)),
                        FontFamily = mono ? new FontFamily("monospace") : FontFamily.Default
                    }
                });
            }
        }

        Control BuildMain()
        {
            PageBuilder p = new PageBuilder(L.T("nav.Main"), L.T("main.Sub"));
            p.Header(L.T("main.Launch"));
            area = new KeyBox(L.T("main.Area"), true);
            full = new KeyBox(L.T("main.Full"), true);
            window = new KeyBox(L.T("main.Window"), true);
            p.Add(L.T("main.Area"), null, area);
            p.Add(L.T("main.Full"), null, full);
            p.Add(L.T("main.Window"), null, window);

            p.Header(L.T("main.Saving"));
            Button open = Buttons.Secondary(L.T("main.Open")), change = Buttons.Secondary(L.T("main.Change")), dl = Buttons.Ghost(L.T("main.Downloads"));
            foreach (Button b in new[] { open, change, dl }) { b.MinHeight = 34; b.Padding = new Thickness(14, 6); }
            open.Click += delegate { OpenFolder(); };
            change.Click += delegate { PickFolder(); };
            dl.Click += delegate { SetFolder(Os.Downloads); };
            folderSub = p.Add(L.T("main.Folder"), "", open, change, dl);

            p.Header(L.T("main.System"));
            if (!Os.IsWindows) p.Add(Tr.T("main.Autostart"), null, auto);
            p.Add(L.T("main.Notify"), null, notify);
            p.Add(L.T("main.Anim"), null, anim);
            Add(lang, -1, L.T("main.LangAuto"));
            for (int i = 0; i < L.Names.Length; i++) Add(lang, i, L.Names[i]);
            p.Add(L.T("main.Lang"), null, lang);

            if (Os.IsLinux)
            {
                // Системные сочетания — единственный путь для многих сеансов Wayland
                p.Header(Tr.T("x.CmdHeader"));
                string exe = Program.CommandName;
                p.Note(Tr.T("x.CmdNote") + "\n\n" + L.T("main.Area") + ":  " + exe + " --area\n" + L.T("main.Full") + ":  " + exe + " --full" +
                       (App.Platform.CanListWindows ? "\n" + L.T("main.Window") + ":  " + exe + " --window" : ""));
            }
            return p.Root;
        }

        Control BuildKeys(ActInfo[] list, string title, string sub, string header)
        {
            PageBuilder p = new PageBuilder(L.T(title), L.T(sub));
            p.Header(L.T(header));
            foreach (ActInfo a in list)
            {
                if (a.Act == Act.Window && !App.Platform.CanListWindows) continue;
                keys[a.Act] = new KeyBox(a.Name, false);
                p.Add(a.Name, null, keys[a.Act]);
            }
            return p.Root;
        }

        Control BuildMouse()
        {
            PageBuilder p = new PageBuilder(L.T("nav.Mouse"), L.T("mouse.Sub"));
            p.Header(L.T("mouse.Header"));
            Add(right, (int)Act.Reset, L.T("mouse.Reset"));
            Add(right, (int)Act.Copy, L.T("act.Copy"));
            Add(right, (int)Act.Save, L.T("act.Save"));
            Add(right, (int)Act.Close, L.T("act.Close"));
            Add(dbl, (int)Act.Copy, L.T("act.Copy"));
            Add(dbl, (int)Act.Save, L.T("act.Save"));
            Add(dbl, (int)Act.None, L.T("mouse.Nothing"));
            p.Add(L.T("mouse.Right"), null, right);
            p.Add(L.T("mouse.Double"), null, dbl);
            p.Header(L.T("mouse.WinHeader"));
            p.Note(App.Platform.CanListWindows ? L.T("mouse.WinNote") : Tr.T("x.NoWindows"));
            p.Header(L.T("mouse.TipsHeader"));
            p.Note(L.T("mouse.Tips"));
            return p.Root;
        }

        // ---------- поведение ----------

        public void ShowPage(int i)
        {
            if (page == i) return;
            page = i;
            for (int n = 0; n < 4; n++) navItems[n].Background = n == i ? Look.B(Look.Hover) : Brushes.Transparent;
            Control next = pages[i];
            host.Content = next;
            next.RenderTransform = new TranslateTransform(26, 0);
            next.Opacity = 0;
            Anim.Run(pages, 240, t =>
            {
                float e = Anim.Out(t);
                next.RenderTransform = new TranslateTransform(26 * (1 - e), 0);
                next.Opacity = e;
            }, null);
        }

        void SetFolder(string f)
        {
            folder = f;
            if (folderSub != null) folderSub.Text = f;
        }

        void OpenFolder()
        {
            if (Directory.Exists(folder)) Os.OpenFolder(folder);
            else ShowError(L.T("set.NoFolder") + ": " + folder);
        }

        async void PickFolder()
        {
            try
            {
                IStorageFolder start = Directory.Exists(folder) ? await StorageProvider.TryGetFolderFromPathAsync(folder) : null;
                IReadOnlyList<IStorageFolder> r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
                {
                    Title = L.T("set.FolderDlg"),
                    SuggestedStartLocation = start,
                    AllowMultiple = false
                });
                string path = r.Count > 0 ? r[0].TryGetLocalPath() : null;
                if (path != null) SetFolder(path);
            }
            catch (Exception ex) { ShowError(ex.Message); }
        }

        void Defaults()
        {
            area.Value = Settings.DefaultArea;
            full.Value = Settings.DefaultFull;
            window.Value = Settings.DefaultWindow;
            foreach (ActInfo a in ActInfo.All) if (keys.ContainsKey(a.Act)) keys[a.Act].Value = a.Default;
            Select(right, (int)Act.Reset);
            Select(dbl, (int)Act.Copy);
        }

        List<KeyBox> AllBoxes()
        {
            List<KeyBox> all = new List<KeyBox> { area, full, window };
            all.AddRange(keys.Values);
            return all;
        }

        // Описание одинаковых сочетаний или null
        public string FindConflict()
        {
            List<KeyBox> all = AllBoxes();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if (!all[i].Value.IsNone && all[i].Value == all[j].Value)
                        return L.F("set.Conflict", all[i].Value.Display(), all[i].Title, all[j].Title);
            return null;
        }

        void ShowError(string t)
        {
            error.Text = t;
            Anim.Run(error, 300, x => error.RenderTransform = new TranslateTransform(Math.Sin(x * Math.PI * 4) * (1 - x) * 6, 0), null);
        }

        public void Commit()
        {
            if (area.Value.IsNone && full.Value.IsNone && window.Value.IsNone)
            {
                ShowError(L.T("set.NeedOne"));
                return;
            }
            string err = FindConflict();
            if (err != null) { ShowError(err); return; }

            Combo oldArea = s.AreaKey, oldFull = s.FullKey, oldWindow = s.WindowKey;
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
            s.RightClick = (Act)Selected(right);
            s.DoubleClick = (Act)Selected(dbl);
            s.Folder = string.Equals(folder, Os.Downloads, StringComparison.Ordinal) ? "" : folder;
            s.Notify = notify.IsChecked == true;
            int li = Selected(lang);
            s.Language = li < 0 ? "" : L.Codes[li];
            Os.SetLanguage(s.Language);
            s.Animations = Anim.Enabled = anim.IsChecked == true;
            try { if (!Os.IsWindows && (auto.IsChecked == true) != Os.AutoStart) Os.AutoStart = auto.IsChecked == true; }
            catch (Exception ex) { ShowError(L.F("set.AutoFail", ex.Message)); return; }
            s.Save();
            Close();
        }
    }
}
