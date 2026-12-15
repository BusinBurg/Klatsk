using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace Screenshoter
{
    // Уведомление в углу экрана: миниатюра, заголовок и текст; щелчок — действие
    class Toast : Window
    {
        static Toast current;
        readonly Action click;
        IDisposable life;

        Toast(string title, string text, byte[] png, Action onClick, bool error)
        {
            click = onClick;
            SystemDecorations = SystemDecorations.None;
            CanResize = false;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            Background = Brushes.Transparent;
            TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent, WindowTransparencyLevel.None };
            Cursor = onClick != null ? Cursors.Get(StandardCursorType.Hand) : null;
            Opacity = 0;

            StackPanel words = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 300 };
            words.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Look.B(error ? Color.FromRgb(255, 150, 150) : Look.Text), TextWrapping = TextWrapping.Wrap });
            words.Children.Add(new TextBlock { Text = text, FontSize = 12.5, Foreground = Look.B(Look.Sub), TextWrapping = TextWrapping.Wrap });

            Grid g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            if (png != null)
            {
                try
                {
                    Bitmap b = new Bitmap(new MemoryStream(png));
                    Border pic = new Border
                    {
                        Width = 72, Height = 72, CornerRadius = new CornerRadius(6), ClipToBounds = true, Margin = new Thickness(0, 0, 14, 0),
                        Background = Look.B(Look.Field),
                        Child = new Image { Source = b, Stretch = Stretch.Uniform }
                    };
                    g.Children.Add(pic);
                }
                catch (Exception) { }
            }
            Grid.SetColumn(words, 1);
            g.Children.Add(words);

            Content = new Border
            {
                Background = Look.B(Look.Card),
                BorderBrush = Look.B(Look.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14),
                MinWidth = 280,
                Child = g
            };
            PointerPressed += delegate
            {
                click?.Invoke();
                Hide(true);
            };
        }

        public static void Popup(string title, string text, byte[] png = null, Action onClick = null, bool error = false)
        {
            current?.Hide(false);
            Toast t = new Toast(title, text, png, onClick, error);
            current = t;
            t.Opened += delegate { t.PlaceAndFade(); };
            t.Show();
            t.life = DispatcherTimer.RunOnce(() => t.Hide(true), TimeSpan.FromSeconds(error ? 9 : 5));
        }

        void PlaceAndFade()
        {
            Screen s = Screens.Primary ?? (Screens.All.Count > 0 ? Screens.All[0] : null);
            if (s != null)
            {
                PixelRect wa = s.WorkingArea;
                double k = s.Scaling;
                PixelSize size = PixelSize.FromSize(Bounds.Size, k);
                int margin = (int)(16 * k);
                // На Mac верхний правый угол привычнее: там же системные уведомления
                int y = Os.IsMac ? wa.Y + margin : wa.Bottom - size.Height - margin;
                Position = new PixelPoint(wa.Right - size.Width - margin, y);
            }
            Anim.Run(this, 180, t => Opacity = Anim.Out(t), null);
        }

        void Hide(bool animate)
        {
            life?.Dispose();
            if (current == this) current = null;
            if (!animate || !Anim.Enabled) { Close(); return; }
            double from = Opacity;
            Anim.Run(this, 200, t => Opacity = from * (1 - t), Close);
        }
    }

    // Простое сообщение с кнопкой «OK»
    static class MessageWindow
    {
        public static async Task Show(Window owner, string text)
        {
            Window w = Dialog(L.T("app"), 420);
            Button ok = Buttons.Primary("OK");
            ok.Click += delegate { w.Close(); };
            StackPanel p = new StackPanel { Spacing = 18, Margin = new Thickness(24) };
            Grid head = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            head.Children.Add(new IconBox("Warn", Look.Danger, 22) { Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top });
            TextBlock t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = Look.B(Look.Text), FontSize = 13.5 };
            Grid.SetColumn(t, 1);
            head.Children.Add(t);
            p.Children.Add(head);
            ok.HorizontalAlignment = HorizontalAlignment.Right;
            p.Children.Add(ok);
            w.Content = p;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.Enter) w.Close(); };
            if (owner != null && owner.IsVisible) await w.ShowDialog(owner);
            else { TaskCompletionSource<bool> done = new TaskCompletionSource<bool>(); w.Closed += delegate { done.TrySetResult(true); }; w.Show(); await done.Task; }
        }

        public static Window Dialog(string title, double width)
        {
            return new Window
            {
                Title = title,
                Width = width,
                SizeToContent = SizeToContent.Height,
                CanResize = false,
                ShowInTaskbar = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = Look.B(Look.Bg)
            };
        }
    }

    // Свой цвет
    static class ColorDialog
    {
        public static async Task<SKColor?> Ask(Window owner, SKColor start)
        {
            Window w = MessageWindow.Dialog(L.T("bar.MoreColors"), 360);
            ColorView view = new ColorView
            {
                Color = Color.FromRgb(start.Red, start.Green, start.Blue),
                IsAlphaEnabled = false,
                IsAlphaVisible = false,
                IsColorPaletteVisible = false,
                Margin = new Thickness(12)
            };
            SKColor? result = null;
            Button ok = Buttons.Primary("OK"), cancel = Buttons.Secondary(L.T("btn.Cancel"));
            ok.Click += delegate { Color c = view.Color; result = new SKColor(c.R, c.G, c.B); w.Close(); };
            cancel.Click += delegate { w.Close(); };
            StackPanel buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 0, 16, 16) };
            buttons.Children.Add(cancel);
            buttons.Children.Add(ok);
            StackPanel p = new StackPanel();
            p.Children.Add(view);
            p.Children.Add(buttons);
            w.Content = p;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
            if (owner != null) await w.ShowDialog(owner);
            else { TaskCompletionSource<bool> done = new TaskCompletionSource<bool>(); w.Closed += delegate { done.TrySetResult(true); }; w.Show(); await done.Task; }
            return result;
        }
    }

    // Значок-контур как элемент интерфейса
    class IconBox : Control
    {
        readonly string name;
        readonly Color color;
        readonly double size;
        public IconBox(string icon, Color c, double s) { name = icon; color = c; size = s; Width = s; Height = s; }
        public override void Render(DrawingContext g) { Icons.Draw(g, name, new Point(size / 2, size / 2), size, color); }
    }

    // Кнопки в стиле Windows-версии
    static class Buttons
    {
        static Button Make(string text, Color bg, Color hover, Color fg)
        {
            Button b = new Button
            {
                Content = text,
                Padding = new Thickness(18, 8),
                MinHeight = 36,
                CornerRadius = new CornerRadius(8),
                Background = Look.B(bg),
                Foreground = Look.B(fg),
                BorderThickness = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 13.5
            };
            b.Resources["ButtonBackgroundPointerOver"] = Look.B(hover);
            b.Resources["ButtonBackgroundPressed"] = Look.B(bg);
            b.Resources["ButtonForegroundPointerOver"] = Look.B(fg);
            b.Resources["ButtonForegroundPressed"] = Look.B(fg);
            return b;
        }

        public static Button Primary(string text) { return Make(text, Look.Accent, Look.AccentHot, Colors.White); }
        public static Button Secondary(string text) { return Make(text, Look.Card, Look.Hover, Look.Text); }
        public static Button Ghost(string text) { return Make(text, Colors.Transparent, Look.Hover, Look.Sub); }
    }
}
