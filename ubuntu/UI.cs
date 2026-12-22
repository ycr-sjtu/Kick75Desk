using Avalonia.Automation;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;

namespace KickDesk;

internal sealed class Modal : Window
{
    public bool DialogResult { set => Close(value); }
}

internal static class UI
{
    public const string Ink = "#172F32", Muted = "#54696B", Line = "#DBE3E2", Bg = "#F3F6F5",
        Paper = "#FFFFFF", Teal = "#006B5F", Mint = "#B1EFD9", Orange = "#FF7148";
    public static readonly FontFamily Typeface = new("Noto Sans CJK SC, Microsoft YaHei UI, WenQuanYi Micro Hei, sans-serif");
    public static SolidColorBrush B(string color) => new(Color.Parse(color));
    public static string Hex(byte[] values, int offset) => "#" + Convert.ToHexString(values, offset, 3);
    public static void Tip(Control c, string text) => ToolTip.SetTip(c, text);

    public static TextBlock Text(string s, double size = 15, string color = Ink, bool bold = false) =>
        new() { Text = s, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };

    public static TextBlock Glyph(string icon, double size, string color) =>
        Text(icon switch { "\uE73E" => "✓", "\uE765" => "⌨", _ => "◆" }, size, color, true);

    public static T At<T>(Canvas c, T item, double x, double y, double w = 0, double h = 0) where T : Control
    {
        Canvas.SetLeft(item, x);
        Canvas.SetTop(item, y);
        if (w > 0) item.Width = w;
        if (h > 0) item.Height = h;
        c.Children.Add(item);
        return item;
    }

    public static Border Box(string color, double radius, string line = null) =>
        new() { Background = B(color), CornerRadius = new(radius), BorderThickness = new(line == null ? 0 : 1),
            BorderBrush = B(line ?? color) };

    public static Canvas Card(Canvas parent, double x, double y, double w, double h, string bg = Paper)
    {
        var child = new Canvas();
        At(parent, Box(bg, 16, Line), x, y, w, h).Child = child;
        return child;
    }

    public static Button Btn(string title, Action action, string bg = Paper, string fg = Ink, string line = Line,
        string icon = null, double size = 14)
    {
        var b = new Button
        {
            Content = title, Background = B(bg), Foreground = B(fg), FontWeight = FontWeight.SemiBold,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            BorderThickness = new(line == null ? 0 : 1), BorderBrush = B(line ?? bg), FontSize = size,
            CornerRadius = new(9), Padding = new(2, 0), MinHeight = 0, MinWidth = 0, Cursor = new(StandardCursorType.Hand)
        };
        AutomationProperties.SetName(b, title);
        b.Click += (_, _) =>
        {
            try { action(); }
            catch (Exception ex) { if (TopLevel.GetTopLevel(b) is Window w) Alert(w, ex.Message); else throw; }
        };
        return b;
    }

    public static void Segments(Canvas c, double x, double y, double width, string[] captions, int selected,
        Action<int> onSelect, double height = 40)
    {
        At(c, Box("#E3EBE9", 10), x, y, width, height);
        double step = (width - 6) / captions.Length;
        for (int i = 0; i < captions.Length; i++)
        {
            int id = i;
            At(c, Btn(captions[i], () => onSelect(id), selected == i ? Paper : "#00FFFFFF",
                selected == i ? Teal : Muted, null), x + 3 + i * step, y + 3, step, height - 6);
        }
    }

    public static Modal Dialog(Window owner, string title, Canvas content, double width, double height)
    {
        content.Width = width;
        content.Height = height;
        var screen = owner.Screens.ScreenFromWindow(owner);
        double scale = screen == null ? 1 : Math.Min(1, Math.Min((screen.WorkingArea.Width / screen.Scaling - 32) / width,
            (screen.WorkingArea.Height / screen.Scaling - 78) / height));
        return new Modal
        {
            Title = title, Width = width * scale, Height = height * scale, CanResize = false, Background = B(Bg),
            WindowStartupLocation = WindowStartupLocation.CenterOwner, FontFamily = Typeface, ShowInTaskbar = false,
            Content = new Viewbox { Child = content }
        };
    }

    public static async Task<bool> Ask(Window owner, string title, string body, string confirm = "继续", bool cancel = true)
    {
        var c = new Canvas();
        var w = Dialog(owner, title, c, 536, 262);
        At(c, Text(title, 21, Ink, true), 24, 19, 480);
        var label = Text(body, 15, Muted);
        label.TextWrapping = TextWrapping.Wrap;
        At(c, new ScrollViewer { Content = label }, 25, 63, 486, 120);
        if (cancel) At(c, Btn("取消", () => w.Close(false)), 253, 198, 112, 42).IsCancel = true;
        At(c, Btn(confirm, () => w.Close(true), Teal, Paper, null), 378, 198, 134, 42);
        return await w.ShowDialog<bool>(owner);
    }

    public static void Alert(Window owner, string message) => _ = Ask(owner, "Kick75 Desk", message, "知道了", false);

    public static async void PickColor(Color current, Action<Color> apply)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime) return;
        var owner = lifetime.Windows.FirstOrDefault(w => w.IsActive) ?? lifetime.MainWindow;
        var picked = await ColorDialog(owner, current).ShowDialog<Color?>(owner);
        if (picked.HasValue) apply(picked.Value);
    }

    internal static Window ColorDialog(Window owner, Color current)
    {
        var c = new Canvas();
        var w = Dialog(owner, "选择颜色", c, 476, 337);
        At(c, Text("选择颜色", 21, Ink, true), 24, 17);
        string hex = $"#{current.R:X2}{current.G:X2}{current.B:X2}";
        var swatch = At(c, Box(hex, 12, Line), 24, 72, 125, 112);
        var entry = At(c, new TextBox { Text = hex, MaxLength = 7 }, 24, 198, 125, 40);
        var sliders = new Slider[3];
        bool syncing = false;
        for (int i = 0; i < 3; i++)
        {
            At(c, Text("RGB"[i].ToString(), 16, Muted, true), 173, 76 + i * 61);
            sliders[i] = At(c, new Slider { Minimum = 0, Maximum = 255, Value = new[] { current.R, current.G, current.B }[i],
                IsSnapToTickEnabled = true, TickFrequency = 1 }, 200, 71 + i * 61, 250, 35);
            sliders[i].ValueChanged += (_, _) =>
            {
                if (syncing) return;
                entry.Text = "#" + string.Concat(sliders.Select(x => ((byte)x.Value).ToString("X2")));
            };
        }
        entry.TextChanged += (_, _) =>
        {
            if (entry.Text?.Length != 7 || !entry.Text.StartsWith('#') || !Color.TryParse(entry.Text, out var color)) return;
            syncing = true;
            swatch.Background = new SolidColorBrush(color);
            sliders[0].Value = color.R; sliders[1].Value = color.G; sliders[2].Value = color.B;
            syncing = false;
        };
        At(c, Btn("取消", () => w.Close()), 206, 272, 108, 42).IsCancel = true;
        At(c, Btn("选择", () =>
        {
            if (entry.Text?.Length != 7 || !entry.Text.StartsWith('#') || !Color.TryParse(entry.Text, out var color))
            { Alert(w, "请输入 #RRGGBB 格式的颜色。"); return; }
            w.Close(color);
        }, Teal, Paper, null), 324, 272, 126, 42);
        return w;
    }
}
