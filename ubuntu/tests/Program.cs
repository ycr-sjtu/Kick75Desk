using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using P = Avalonia.Input.PhysicalKey;

namespace KickDesk;

internal static class Program
{
    static int checks, screens;
    static string output;

    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("Failed: " + name);
        checks++;
    }

    static void Frame(Window view, string name)
    {
        Dispatcher.UIThread.RunJobs();
        view.UpdateLayout();
        using var image = (Avalonia.Media.Imaging.Bitmap)view.CaptureRenderedFrame() ?? RenderAfterLayout(view);
        Check(image != null && image.PixelSize.Width > 200, $"{name} size={image?.PixelSize} visible={view.IsVisible}");
        if (output != null) image.Save(Path.Combine(output, name + ".png"));
        screens++;
    }

    static Avalonia.Media.Imaging.RenderTargetBitmap RenderAfterLayout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(PixelSize.FromSize(window.ClientSize, 1));
        bitmap.Render(window);
        return bitmap;
    }

    static void Click(Window view, string caption)
    {
        Dispatcher.UIThread.RunJobs();
        var button = view.GetVisualDescendants().OfType<Button>().First(b =>
            b.IsEffectivelyVisible && (b.Content as string == caption || (b.Content as TextBlock)?.Text == caption));
        Check(button.IsEffectivelyEnabled, caption);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    static void Dialog(Desktop view, Window w, string name)
    {
        var task = w.ShowDialog<bool>(view);
        Frame(w, name);
        w.Close(false);
        Dispatcher.UIThread.RunJobs();
        Check(task.IsCompletedSuccessfully && !task.Result, "cancel " + name);
    }

    static void Transport(string temp)
    {
        string battery = Directory.CreateDirectory(Path.Combine(temp, "battery")).FullName;
        File.WriteAllText(Path.Combine(battery, "model_name"), "Laptop Battery");
        File.WriteAllText(Path.Combine(battery, "capacity"), "71");
        Check(Battery.Linux(temp).Level < 0, "ignore non-keyboard battery");
        File.WriteAllText(Path.Combine(battery, "model_name"), "Kick75 IO-1\n");
        Check(Battery.Linux(temp).Level == 71, "keyboard battery in sysfs");
        var input = Path.Combine(temp, "event22", "device");
        Directory.CreateDirectory(Path.Combine(input, "id"));
        Directory.CreateDirectory(Path.Combine(input, "capabilities"));
        void Attr(string file, string value) => File.WriteAllText(Path.Combine(input, file), value + "\n");
        Attr("id/bustype", "0005");
        Attr("name", "Kick75 IO-3");
        Check(LinuxLinks.Scan(temp).Present == Link.Bluetooth3, "live Bluetooth channel independent of battery");
        Attr("name", "Other Keyboard");
        Check(LinuxLinks.Scan(temp).Present == Link.None, "reject unrelated Bluetooth");
        Attr("id/bustype", "0003");
        Attr("id/vendor", "19f5");
        Attr("id/product", "2620");
        Attr("capabilities/key", "0");
        Check(LinuxLinks.Scan(temp) == (Link.Radio, null), "receiver presence without keyboard interface");
        Attr("capabilities/key", "0 40000000");
        Check(LinuxLinks.Scan(temp) == (Link.Radio, "/dev/input/event22"), "receiver keyboard interface");
        Attr("id/product", "1026");
        Check(LinuxLinks.Scan(temp) == (Link.Usb, null), "USB keyboard");
        string config = Path.Combine(temp, "hooks.json");
        CodexHooks.Configure(config, "'/opt/kick75desk/Kick75Desk' --codex-hook", true);
        Check(CodexHooks.Installed(config, "'/opt/kick75desk/Kick75Desk' --codex-hook"), "Linux hooks");
        var data = new byte[64];
        data[0] = 0x55;
        data[1] = 0xa0;
        data[63] = 12;
        var frame = Hid.Output(data);
        Check(frame.Length == 65 && frame[0] == 0 && frame.Skip(1).SequenceEqual(data), "output");
        data[0] = 0xaa;
        Check(Hid.MatchingReply(data, 64, 0xa0), "reply");
        Check(!Hid.MatchingReply(data, 65, 0xa0) && !Hid.MatchingReply(data, 64, 0xd5), "reject stale");
        Check(Hid.Candidates(temp).Length == 0, "empty sysfs");
        var usb = Directory.CreateDirectory(Path.Combine(temp, "usb")).FullName;
        var raw = Directory.CreateDirectory(Path.Combine(temp, "hidraw1")).FullName;
        var hid = Directory.CreateDirectory(Path.Combine(usb, "device")).FullName;
        if (OperatingSystem.IsLinux()) Directory.CreateSymbolicLink(Path.Combine(raw, "device"), hid);
        bool Matches() => Hid.MatchesInterface(new DirectoryInfo(hid));
        Check(!Matches(), "missing device files");
        string id = Path.Combine(hid, "uevent"), iface = Path.Combine(usb, "bInterfaceNumber");
        File.WriteAllText(id, "HID_ID=0003:000019F5:00001026\n");
        File.WriteAllText(iface, "03\n");
        Check(Matches(), "configuration interface");
        if (OperatingSystem.IsLinux())
            Check(Hid.Candidates(temp).SequenceEqual(["/dev/hidraw1"]), "sysfs device link");
        File.WriteAllText(iface, "01\n");
        Check(!Matches() && Hid.Candidates(temp).Length == 0, "keyboard interface");
        File.WriteAllText(iface, "03\n");
        File.WriteAllText(id, "HID_ID=0003:000019F5:00002620\n");
        Check(!Matches() && Hid.Candidates(temp).Length == 0, "receiver");
        File.WriteAllText(id, "HID_ID=0005:000019F5:00001026\n");
        Check(!Matches(), "Bluetooth");
    }

    static void Workflows(string temp)
    {
        foreach (byte mode in new byte[] { 0, 1 })
        {
            var device = new Fake { modeId = mode };
            var original = Board.Read(device);
            string folder = Path.Combine(temp, mode.ToString());
            var target = original.Source.Copy();
            target.Lights[mode * 17 + 1] = 49;
            target.Set(mode * 4, 31, 5);
            target.Sleep[1] = 7;
            target.Extra[Extended.Settings + 4 * mode] = 3;
            target.Extra[Extended.Settings + 4 * mode + 1] = 1;
            Macros.Put(target, mode, 0, [new Stroke(4, true, 12), new Stroke(4, false, 0)]);
            // Exercise the optional firmware behaviour on a brightness-only edit.
            device.deriveRgbOnLevel = true;
            var after = Apply.Run(device, original, target, folder);
            device.deriveRgbOnLevel = false;
            target.Lights[mode * 17 + 6] = 125;
            Check(!target.Changes(after.Source).Any(), "readback");
            var file = Directory.GetFiles(folder, "*.k75").Single();
            var snapshot = Offline.Open(file);
            Check(snapshot.Mode == mode && !original.Source.Changes(snapshot.Source).Any(), "backup");
            var damaged = File.ReadAllBytes(file);
            damaged[500] ^= 1;
            string bad = Path.Combine(folder, "damaged.k75");
            File.WriteAllBytes(bad, damaged);
            try { Offline.Open(bad); throw new Exception("damaged snapshot accepted"); }
            catch (InvalidDataException) { checks++; }
            var restored = Apply.Run(device, after, snapshot.Source, Path.Combine(folder, "restore"));
            Check(!original.Source.Changes(restored.Source).Any(), "restore");
            var live = Board.Read(device);
            live.Factory = snapshot.Factory.ToArray();
            var pending = Offline.Reconnect(snapshot, target, live);
            Check(!target.Changes(pending).Any(), "offline reconcile");
            live.Mode = 1 - mode;
            try { Offline.Reconnect(snapshot, target, live); throw new Exception("mode change accepted"); }
            catch (InvalidDataException) { checks++; }
            var colour = restored.Source.Copy();
            new byte[] { 0, 0, 255, 89, 61 }.CopyTo(colour.Lights, mode * 17 + 4);
            var changed = Apply.Run(device, restored, colour, Path.Combine(folder, "colour"));
            Check(device.mainOutput == 100 && changed.Source.Lights[mode * 17 + 1] == 50,
                  "changing colour preserves half brightness on the LEDs");
            var automatic = changed.Source.Copy();
            automatic.Lights[mode * 17 + 4] = 1;
            var rgb = Apply.Run(device, changed, automatic, Path.Combine(folder, "automatic"));
            Check(device.mainOutput == 100 && !rgb.Source.Changes(automatic).Any(),
                  "switching to automatic colour preserves half brightness and stored RGB");
            var wave = rgb.Source.Copy();
            wave.Lights[mode * 17] = 6;
            wave.Lights[mode * 17 + 1] = 35;
            wave.Lights[mode * 17 + 2] = 1;
            var animated = Apply.Run(device, rgb, wave, Path.Combine(folder, "wave"));
            Check(device.mainOutput == 70 && !animated.Source.Changes(wave).Any(),
                  "automatic wave speed and brightness");
        }
        foreach (var broken in new[] { new Fake { ignore = true }, new Fake { flipOnWrite = true },
                     new Fake { mirrorSide = true, flipOnFrame = true } })
        {
            var device = new Fake();
            var board = Board.Read(device);
            var target = board.Source.Copy();
            target.Set(0, 31, 5);
            try
            {
                Apply.Run(broken, board, target, Path.Combine(temp, "fail", Guid.NewGuid().ToString()));
                throw new Exception("fault missed");
            }
            catch (IOException) { checks++; }
        }
    }

    static void Interface()
    {
        Check(Desktop.InputCode(P.AltLeft) == 226 && Desktop.InputCode(P.MetaLeft) == 227 &&
              Desktop.InputCode(P.AltRight) == 230 && Desktop.InputCode(P.MetaRight) == 231, "left/right modifiers");
        Check(Desktop.InputCode(P.A, Key.Q) == 4 && Desktop.InputCode(P.Z) == 29 &&
              Desktop.InputCode(P.Digit9) == 38 && Desktop.InputCode(P.F12) == 69 &&
              Desktop.InputCode(P.None, Key.Space) == 44, "physical before logical");
        var view = new Desktop();
        view.Show();
        Frame(view, "offline");
        Click(view, "按键测试");
        view.KeyPressQwerty(P.ShiftLeft, 0);
        view.KeyPressQwerty(P.W, RawInputModifiers.Shift);
        view.KeyPressQwerty(P.W, RawInputModifiers.Shift);
        Frame(view, "pressed");
        Check(view.map.Down.Count == 2 && view.map.Passed == 0, "two keys down");
        view.KeyReleaseQwerty(P.W, RawInputModifiers.Shift);
        view.KeyReleaseQwerty(P.ShiftLeft, 0);
        view.KeyPressQwerty(P.Insert, 0);
        view.KeyReleaseQwerty(P.Insert, 0);
        Check(view.map.Passed == 3 && view.map.Done.Contains(86) && view.map.Remaining.Length == 77, "release and Fn");
        Check(view.map.Counts[26].Downs == 1, "no autorepeat");
        Frame(view, "tested");
        Dialog(view, view.RemainingWindow(view.map), "remaining");
        Dialog(view, view.StatsWindow(view.map.Counts), "stats");
        Click(view, "结束测试");
        Check(view.map == null, "end test");
        var device = new Fake { modeId = 1 };
        var board = Board.Read(device);
        view.LoadBoard(board, true);
        foreach (var page in Enum.GetValues<Desktop.Page>())
        {
            view.Navigate(page);
            Frame(view, page.ToString());
            Check(view.Count == 0, "navigation is read-only " + page);
        }
        Click(view, "键位");
        Click(view, "Mac");
        Frame(view, "mac");
        Click(view, "Windows");
        Dialog(view, view.Picker(31), "picker");
        Dialog(view, view.AdvancedWindow(view, 31), "advanced");
        var picker = view.Picker(31);
        var chosen = picker.ShowDialog<bool>(view);
        Click(picker, "Enter");
        Check(chosen.IsCompletedSuccessfully && chosen.Result && view.draft.Get(4, 31) == 40 && view.Count == 1, "change Q to Enter");
        view.LoadBoard(board, true);
        Click(view, "设置");
        Click(view, "关闭");
        Check(view.draft.Sleep[0] == 0, "sleep off");
        Click(view, "开启");
        Check(view.Count == 0, "sleep restored");
        Click(view, "防抖与锁定");
        Frame(view, "locks");
        Click(view, "高 · 3 档");
        Click(view, "锁定");
        Check(view.draft.Extra[Extended.Settings + 4] == 3 && view.draft.Extra[Extended.Settings + 5] == 1,
            "debounce and lock");
        view.LoadBoard(board, true);
        Click(view, "灯光");
        Click(view, "自定义单色");
        Click(view, "RGB 自动配色");
        Check(view.Count == 0 && Desktop.LightSwatches(view.draft.Lights, 17, true).Distinct().Count() == 1,
              "automatic static colour preview");
        Click(view, "波浪");
        Check(Desktop.LightSwatches(view.draft.Lights, 17, true).Distinct().Count() > 1,
              "automatic wave preview");
        Click(view, "常亮");
        var color = UI.ColorDialog(view, Colors.White);
        var selected = color.ShowDialog<Color?>(view);
        Frame(color, "color");
        var entry = color.GetVisualDescendants().OfType<TextBox>().Single();
        Check(entry.Text == "#FFFFFF", "white");
        entry.Text = "#3185C6";
        Click(color, "选择");
        Check(selected.IsCompletedSuccessfully && selected.Result == Color.FromRgb(49, 133, 198), "RGB picker");
        Click(view, "侧灯");
        Frame(view, "side");
        Dialog(view, view.LinkWindow(), "link");
        Click(view, "逐键灯");
        Frame(view, "painting");
        view.MouseMove(new Point(85, 261), 0);
        view.MouseDown(new Point(85, 261), MouseButton.Left, 0);
        Check(UI.Hex(view.draft.Pixels, 0) == "#FF693C", "paint Esc");
        view.MouseMove(new Point(160, 261), RawInputModifiers.LeftMouseButton);
        view.MouseUp(new Point(160, 261), MouseButton.Left, 0);
        Check(UI.Hex(view.draft.Pixels, 0) == "#FF693C" && UI.Hex(view.draft.Pixels, 3) == "#FF693C",
            "drag to paint Esc and F1");
        Click(view, "撤销");
        Check(view.Count == 0, "drag is one undo");
        Frame(view, "erase");
        view.MouseDown(new Point(85, 261), MouseButton.Right, 0);
        view.MouseUp(new Point(85, 261), MouseButton.Right, 0);
        Check(UI.Hex(view.draft.Pixels, 0) == "#000000", "right click extinguishes Esc");
        Click(view, "撤销");
        Click(view, "彩虹");
        Frame(view, "pixels");
        Check(view.draft.PixelMode == board.Mode && view.draft.Pixels.Distinct().Count() > 3, "palette");
        Click(view, "撤销");
        Check(view.Count == 0, "undo");
        Click(view, "重做");
        Check(view.Count > 0, "redo");
        Dialog(view, view.GradientWindow(), "gradient");
        Dialog(view, view.ReviewWindow(), "review");
        Dialog(view, view.RestoreWindow(board.Source, true, "sample.k75"), "restore");
        Click(view, "宏录制");
        var editor = view.MacroEditor([]);
        var saved = editor.ShowDialog<bool>(view);
        Frame(editor, "editor");
        Click(editor, "开始录制");
        editor.KeyPressQwerty(P.A, 0);
        editor.KeyReleaseQwerty(P.A, 0);
        Click(editor, "停止录制");
        Frame(editor, "recorded");
        Click(editor, "加入草稿");
        Check(saved.IsCompletedSuccessfully && saved.Result, "save recording");
        var seq = Macros.Get(view.draft, 1, 0);
        Check(seq.Count == 2 && seq[0].Key == 4 && seq[0].Down && !seq[1].Down, "recorded strokes");
        Dialog(view, view.MacroBindings(), "bindings");
        Dialog(view, view.MacroSequence(seq), "sequence");
        var restore = view.RestoreWindow(board.Source, true, "sample.k75");
        var restored = restore.ShowDialog<bool>(view);
        Click(restore, "加入草稿");
        Check(restored.IsCompletedSuccessfully && restored.Result && view.Count == 0, "restore original draft");
        Check(device.writes == 0, "editing never writes");
        view.LoadBoard(board, false);
        view.Close();
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length != 0) output = Directory.CreateDirectory(args[0]).FullName;
        var tmp = Directory.CreateTempSubdirectory("kick75-tests-");
        try
        {
            Transport(tmp.FullName);
            Workflows(tmp.FullName);
            AppBuilder.Configure<App>().UseSkia()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
                .SetupWithoutStarting();
            Interface();
            Console.WriteLine($"{checks} checks passed, rendered {screens} screens");
        }
        finally { tmp.Delete(true); }
    }
}
