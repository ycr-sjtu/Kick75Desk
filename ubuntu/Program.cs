global using Avalonia;
global using Avalonia.Controls;
global using Avalonia.Controls.Primitives;
global using Avalonia.Input;
global using Avalonia.Layout;
global using Avalonia.Media;
global using Avalonia.Platform.Storage;
global using Avalonia.Threading;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Ubuntu.Tests")]

namespace KickDesk;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsLinux())
        {
            if (Environment.UserName == "root")
            {
                Console.Error.WriteLine("请以普通桌面用户身份运行 Kick75 Desk。");
                return 1;
            }
            // Private snapshots can contain plaintext macro events.
            SetUmask(0x3f);
        }
        if (args is ["--codex-hook"])
        {
            CodexHooks.Receive();
            return 0;
        }
        if (args.Contains("--check-usb"))
        {
            try
            {
                var board = Board.Connect();
                Console.WriteLine($"Kick75 IO · USB 19f5:1026 · {Mapping.Modes[board.Mode]} · {board.Firmware}");
                Console.WriteLine(board.Firmware == "4.0.18.6" ? "读取成功，未修改配置。" : "读取成功，此固件仅支持读取。");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }
        return AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);
    }

    [System.Runtime.InteropServices.DllImport("libc", EntryPoint = "umask")]
    static extern uint SetUmask(uint mask);

    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Light;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new Desktop();
            desktop.MainWindow = window;
            if (desktop.Args?.Contains("--smoke-test") == true)
            {
                window.Opened += (_, _) => Dispatcher.UIThread.Post(() => window.Close());
            }
            else window.Opened += async (_, _) =>
            {
                window.StartPanel();
                await window.Connect();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
