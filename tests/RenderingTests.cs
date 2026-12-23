using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace KickDesk
{
    internal static partial class Tests
    {
        const int Screens = 41;

        static void Draw()
        {
            var view = new Desktop(true);
            view.Use(Board.Read(new Fake()));
            var shell = (Canvas)((Viewbox)view.Content).Child;
            shell.Background = UI.B(UI.Bg);
            for (int i = 0; i < Screens; i++)
            {
                view.page = i == 4 ? 0 : i == 5 ? 1 : i;
                view.mode = i == 4 ? 0 : 1;
                view.lightPanel = i == 5 ? Desktop.LightPanel.Side : Desktop.LightPanel.Main;
                if (i == 8)
                {
                    view.page = 0;
                    view.layer = 1;
                }
                if (i == 9)
                {
                    view.page = 4;
                    Macros.Put(view.draft, 1, 0, Sample());
                }
                if (i == 10)
                {
                    view.page = 1;
                    view.lightPanel = Desktop.LightPanel.PerKey;
                    view.draft.Lights[0] = 21;
                    view.draft.PixelMode = 0;
                    for (int j = 0; j < 240; j++)
                        view.draft.Pixels[j] = (byte)((j * 5) % 255);
                }
                if (i == 13)
                {
                    view.page = 2;
                    view.settingsTab = 1;
                }
                if (i == 15)
                    view.page = 3;
                if (i == 18)
                {
                    view.Use(Board.Read(new Fake { modeId = 1 }));
                    view.page = 2;
                    view.settingsTab = 1;
                }
                if (i >= 19)
                    view.page = 4;
                if (i == 25)
                {
                    view.Use(Board.Read(new Fake { modeId = 1 }));
                    view.page = 1;
                    view.lightPanel = Desktop.LightPanel.PerKey;
                    view.SetPalette(Desktop.MixPalette(Colors.Coral, Colors.DarkSlateBlue, 3, 90));
                }
                if (i == 26)
                    view.page = Desktop.WirelessPage;
                if (i == 27)
                    view.UseOffline(Board.Read(new Fake { modeId = 1 }));
                if (i == 28)
                {
                    view.page = 3;
                    view.draft.Set(4, 13, 41);
                }
                if (i == 31)
                {
                    var keyboard = new Fake { modeId = 1 };
                    keyboard.p.Set(5, 13, 73);
                    view.Use(Board.Read(keyboard));
                    view.page = 0;
                    view.layer = 0;
                }
                if (i == 32)
                {
                    view.page = 0;
                    view.StartMap();
                    foreach (int k in new[] { 4, 22, 7, 41, 44, 230, 73 })
                    {
                        view.MapEvent(k, true, 1, false);
                        view.MapEvent(k, false, 5, false);
                    }
                    foreach (int k in new[] { 225, 26 })
                        view.MapEvent(k, true, 9, false);
                }
                if (i == 33)
                    view.page = 0;
                if (i == 34)
                {
                    view.LeaveMap();
                    view = new Desktop(true);
                    shell = (Canvas)((Viewbox)view.Content).Child;
                    view.page = Desktop.WirelessPage;
                    view.StartMap();
                }
                if (i == 35)
                {
                    view.LeaveMap();
                    view.page = Desktop.WirelessPage;
                    view.connection.Update(Link.Radio | Link.Bluetooth1);
                    view.batteryInfo = new Battery { Level = 100 };
                }
                if (i == 36)
                {
                    view.page = 3;
                    view.connection.Update(Link.Radio);
                    view.ObserveInput(Link.Radio);
                    view.batteryInfo = new Battery { Level = 100, Cached = true };
                }
                if (i == 37)
                {
                    view.connection.Update(Link.Usb | Link.Radio);
                    view.Use(Board.Read(new Fake { modeId = 1 }));
                    view.page = 1;
                    view.lightPanel = Desktop.LightPanel.PerKey;
                }
                if (i == 38)
                {
                    view.page = 1;
                    view.SetPalette(Desktop.MixPalette(Colors.Coral, Colors.DarkSlateBlue, 3, 90));
                }
                if (i >= 39)
                {
                    view.page = 1;
                    view.lightPanel = Desktop.LightPanel.Side;
                    view.batteryInfo = new Battery { Level = 76 };
                }
                view.Draw();
                var target = shell;
                if (i == 40)
                    target = (Canvas)((Viewbox)view.LinkWindow().Content).Child;
                if (i == 33)
                    target = (Canvas)((Viewbox)view.RemainingWindow(view.map).Content).Child;
                if (i == 29)
                    target = (Canvas)((Viewbox)view.LocalWindow(Sample()).Content).Child;
                if (i == 30)
                    target = (Canvas)((Viewbox)view.MacroEditor(Sample(), x => {}).Content).Child;
                if (i == 19)
                    target = (Canvas)((Viewbox)view.GradientWindow().Content).Child;
                if (i == 20)
                    target = (Canvas)((Viewbox)view.MacroSequence(Sample()).Content).Child;
                if (i == 21)
                {
                    Macros.Put(view.draft, 1, 0, Sample());
                    view.draft.Set(4, 13, 0x7700);
                    target = (Canvas)((Viewbox)view.MacroBindings().Content).Child;
                }
                if (i == 22)
                    target =
                        (Canvas)((Viewbox)view.RestoreWindow(view.board.Source, true, "Kick75-Windows.k75").Content)
                            .Child;
                if (i == 23)
                {
                    SetPair(view.draft);
                    view.layer = 0;
                    view.mode = 1;
                    target = (Canvas)((Viewbox)view.AdvancedWindow(view, 44).Content).Child;
                }
                if (i == 24)
                {
                    var results = new Dictionary<int, TestKeyCounts>();
                    for (int k = 4; k < 13; k++)
                    {
                        var entry = new TestKeyCounts();
                        entry.Accept(true, false, 50);
                        entry.Accept(false, false, k * 22);
                        if (k == 7)
                            entry.Accept(true, false, 250);
                        results[k] = entry;
                    }
                    target = (Canvas)((Viewbox)view.StatsWindow(results).Content).Child;
                }
                if (i == 6)
                    target = (Canvas)((Viewbox)view.Picker(45).Content).Child;
                if (i == 11)
                    target = (Canvas)((Viewbox)view.MacroEditor(Sample()).Content).Child;
                if (i == 12)
                    target = (Canvas)((Viewbox)view.AdvancedWindow(view, 45).Content).Child;
                if (i == 14)
                    target = (Canvas)((Viewbox)view.ReviewWindow().Content).Child;
                if (i == 16)
                {
                    view.draft.Set(5, 45, 0x7f40);
                    new byte[] { 0, 4, 0, 5, 0, 6, 0, 200 }.CopyTo(view.draft.Extra, 4096 + 256);
                    target = (Canvas)((Viewbox)view.AdvancedWindow(view, 45).Content).Child;
                }
                if (i == 17)
                {
                    target = (Canvas)((Viewbox)view.MacroEditor(Sample()).Content).Child;
                    var buttons = target.Children.OfType<Button>().ToList();
                    buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert(buttons[1].Visibility == Visibility.Visible && buttons[0].Visibility != Visibility.Visible,
                           "record state");
                }
                if (i == 7)
                {
                    view.draft.Set(4, 45, 41);
                    view.draft.Set(5, 10, 0x305);
                    view.draft.Lights[18] = 49;
                    view.draft.Lights[26] = 3;
                    view.draft.Sleep[1] = 15;
                    target = (Canvas)((Viewbox)view.ReviewWindow().Content).Child;
                }
                target.Background = UI.B(UI.Bg);
                target.Measure(new Size(target.Width, target.Height));
                target.Arrange(new Rect(0, 0, target.Width, target.Height));
                target.UpdateLayout();
                var shot =
                    new RenderTargetBitmap((int)target.Width, (int)target.Height, 96, 96, PixelFormats.Pbgra32);
                shot.Render(target);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(shot));
                using (var fs = File.Create("build/page" + i + ".png")) encoder.Save(fs);
            }
        }
    }
}
