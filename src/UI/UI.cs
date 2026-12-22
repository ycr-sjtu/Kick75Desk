using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Input;
using Forms = System.Windows.Forms;

namespace KickDesk
{
    internal static class UI
    {
        internal static void Alert(Window owner, string message)
        {
            MessageBox.Show(owner, message);
        }

        internal static void Tip(FrameworkElement control, string text)
        {
            control.ToolTip = text;
        }

        public const string Ink = "#172F32", Muted = "#54696B", Line = "#DBE3E2", Bg = "#F3F6F5", Paper = "#FFFFFF",
                            Teal = "#006B5F", Mint = "#B1EFD9", Orange = "#FF7148";

        public static SolidColorBrush B(string color)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            b.Freeze();
            return b;
        }

        public static void PickColor(Color current, Action<Color> apply)
        {
            using (var dialog = new Forms.ColorDialog())
            {
                dialog.FullOpen = true;
                dialog.Color = System.Drawing.Color.FromArgb(current.R, current.G, current.B);
                if (dialog.ShowDialog() != Forms.DialogResult.OK)
                    return;
                apply(Color.FromRgb(dialog.Color.R, dialog.Color.G, dialog.Color.B));
            }
        }

        public static TextBlock Text(string s, double size = 15, string color = Ink, bool bold = false)
        {
            return new TextBlock { Text = s,
                                   Foreground = B(color),
                                   FontSize = size,
                                   FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                                   VerticalAlignment = VerticalAlignment.Center,
                                   TextTrimming = TextTrimming.CharacterEllipsis };
        }

        public static TextBlock Glyph(string s, double size = 17, string color = Ink)
        {
            var t = Text(s, size, color);
            t.FontFamily = new FontFamily("Segoe MDL2 Assets");
            return t;
        }

        public static T At<T>(Canvas c, T item, double x, double y, double w = 0, double h = 0)
            where T : FrameworkElement
        {
            Canvas.SetLeft(item, x);
            Canvas.SetTop(item, y);
            if (w > 0)
                item.Width = w;
            if (h > 0)
                item.Height = h;
            c.Children.Add(item);
            return item;
        }

        public static Border Box(string color, double radius, string line = null)
        {
            var b = new Border { Background = B(color), CornerRadius = new CornerRadius(radius) };
            if (line != null)
            {
                b.BorderBrush = B(line);
                b.BorderThickness = new Thickness(1);
            }
            return b;
        }

        public static Canvas Card(Canvas c, double x, double y, double w, double h, string bg = Paper)
        {
            var child = new Canvas();
            At(c, Box(bg, 16, Line), x, y, w, h).Child = child;
            return child;
        }

        public static readonly ControlTemplate ButtonFace = (ControlTemplate)XamlReader.Parse(@"
        <ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
          <Grid x:Name='body'>
            <Border CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
            <Border x:Name='shade' CornerRadius='8' Background='Transparent'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='shade' Property='Background' Value='#18009986'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='shade' Property='Background' Value='#30004942'/></Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='shade' Property='BorderBrush' Value='#138572'/><Setter TargetName='shade' Property='BorderThickness' Value='2'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter TargetName='body' Property='Opacity' Value='.41'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>");

        public static Button Btn(string title, Action action, string bg = Paper, string fg = Ink, string line = Line,
                                 string icon = null, double size = 14)
        {
            var b = new Button { Template = ButtonFace,
                                 Cursor = Cursors.Hand,
                                 Background = B(bg),
                                 Foreground = B(fg),
                                 BorderThickness = new Thickness(line == null ? 0 : 1),
                                 BorderBrush = B(line ?? bg),
                                 FontSize = size,
                                 FontWeight = FontWeights.SemiBold };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            if (icon != null)
            {
                var img = Glyph(icon, size + 2, fg);
                if (title != "")
                    img.Margin = new Thickness(0, 0, 8, 0);
                row.Children.Add(img);
            }
            if (title != "")
                row.Children.Add(Text(title, size, fg, true));
            b.Content = row;
            System.Windows.Automation.AutomationProperties.SetName(b, title);
            b.Click += delegate
            {
                action();
            };
            return b;
        }

        public static void Segments(Canvas c, double x, double y, double width, string[] captions, int selection,
                                    Action<int> onSelect, double height = 40)
        {
            At(c, Box("#E3EBE9", 10), x, y, width, height);
            double step = (width - 6) / captions.Length;
            for (int i = 0; i < captions.Length; i++)
            {
                int id = i;
                var b = Btn(captions[i], () => onSelect(id), selection == i ? Paper : "#00FFFFFF",
                            selection == i ? Teal : Muted, null);
                At(c, b, x + 3 + step * i, y + 3, step, height - 6);
            }
        }

        public static TextBlock Head(Canvas c, string title, string caption)
        {
            var h = At(c, Text(title, 25, Ink, true), 0, 4);
            At(c, Text(caption, 14, Muted), 0, 46);
            return h;
        }

        public static Window Dialog(Window parent, string title, Canvas content, double w, double h)
        {
            content.Width = w;
            content.Height = h;
            var area = SystemParameters.WorkArea;
            double scale = Math.Min(1, Math.Min((area.Width - 30) / w, (area.Height - 68) / h));
            return new Window { Owner = parent.IsVisible ? parent : null,
                                Title = title,
                                ResizeMode = ResizeMode.NoResize,
                                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                                Width = w * scale + 16,
                                Height = h * scale + 40,
                                Background = B(Bg),
                                FontFamily = parent.FontFamily,
                                ShowInTaskbar = false,
                                Content = new Viewbox { Child = content } };
        }

        public static string Hex(byte[] lights, int rgb)
        {
            return "#" + BitConverter.ToString(lights, rgb, 3).Replace("-", "");
        }
    }
}
