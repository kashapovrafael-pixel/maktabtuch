using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Maktabtuch
{
    /// <summary>Крупные диалоги, удобные для пальца, с подписями на выбранном языке.</summary>
    public static class Dialog
    {
        public static int Ask(Window owner, string message, params string[] buttons)
        {
            int result = buttons.Length - 1;
            var win = new Window
            {
                Owner = owner,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                SizeToContent = SizeToContent.WidthAndHeight,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2F, 0x38)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x45, 0x4D, 0x5C)),
                BorderThickness = new Thickness(1),
                Topmost = owner.Topmost
            };
            var root = new StackPanel { Margin = new Thickness(32), MaxWidth = 640 };
            root.Children.Add(new TextBlock
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 22,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 24)
            });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            for (int i = 0; i < buttons.Length; i++)
            {
                int index = i;
                var b = new Button
                {
                    Style = (Style)Application.Current.FindResource("ToolButton"),
                    MinWidth = 130,
                    Height = 60,
                    Margin = new Thickness(8, 0, 0, 0),
                    Background = new SolidColorBrush(i == 0 ? Color.FromRgb(0x16, 0x65, 0xC0) : Color.FromRgb(0x3A, 0x42, 0x50)),
                    Content = new TextBlock { Text = buttons[i], FontSize = 19, Margin = new Thickness(12, 0, 12, 0) }
                };
                b.Click += (_, _) => { result = index; win.Close(); };
                row.Children.Add(b);
            }
            root.Children.Add(row);
            win.Content = root;
            win.ShowDialog();
            return result;
        }

        public static bool Confirm(Window owner, string message) =>
            Ask(owner, message, Loc.T("yes"), Loc.T("cancel")) == 0;

        public static void Info(Window owner, string message) => Ask(owner, message, "OK");
    }
}
