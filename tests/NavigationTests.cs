using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

namespace KickDesk
{
    internal static partial class Tests
    {
        static IEnumerable<Button> Buttons(DependencyObject root, string name)
        {
            var button = root as Button;
            if (button != null)
            {
                if (System.Windows.Automation.AutomationProperties.GetName(button) == name)
                    yield return button;
                yield break;
            }
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
                foreach (var b in Buttons(child, name))
                    yield return b;
        }

        static void NavigationTests()
        {
            var view = new Desktop(true);
            var shell = ((Viewbox)view.Content).Child;
            Func<string, int> count = name => Buttons(shell, name).Count();
            Action<string> click = name =>
                Buttons(shell, name).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            view.Draw();
            Assert(view.page == Desktop.WirelessPage && count("按键测试") == 1 && count("管理本机规则") == 1 &&
                       count("读取无线状态") == 1,
                   "offline navigation");
            Assert(count("重新读取键盘") == 1 && count("接线重读") == 0 && count("打开离线快照") == 0,
                   "one offline reload and no file actions on wireless");
            click("备份");
            Assert(count("打开离线快照") == 1 && count("分项导入") == 0 && count("导出草稿") == 0,
                   "offline backup without baseline");
            click("按键测试");
            Assert(view.map != null && count("本次统计") == 1 && count("未测清单") == 1, "test without snapshot");
            click("结束测试");
            Assert(view.map == null && view.page == 3, "return from standalone key test");
            var board = Board.Read(new Fake { modeId = 1 });
            view.UseOffline(board);
            view.Draw();
            Assert(count("按键测试") == 1 && count("核对草稿") == 0 && count("重新读取键盘") == 1,
                   "snapshot uses key map directly");
            click("备份");
            Assert(count("打开离线快照") == 1 && count("分项导入") == 1 && count("导出原始快照") == 1 &&
                       count("导出草稿") == 0,
                   "offline backup with baseline");
            view.draft.Set(4, 13, view.draft.Get(4, 13) == 41 ? 40 : 41);
            view.Draw();
            Assert(count("核对草稿") == 1 && count("导出草稿") == 1 && count("撤销全部") == 1,
                   "retain distinct offline edits");
            view.Use(board);
            view.Draw();
            Assert(count("导出设备快照") == 1 && count("导出草稿") == 0 && count("打开离线快照") == 0 &&
                       count("撤销全部") == 0,
                   "one export of identical content");
            view.draft.Pixels[0] ^= 1;
            view.Draw();
            Assert(count("导出草稿") == 1, "retain palette export with inactive pixel mode");
            Assert(count("撤销全部") == 1 && !Buttons(shell, "写入键盘").Single().IsEnabled,
                   "inactive palette can be discarded without USB writes");
            view.draft.Pixels[0] ^= 1;
            view.Draw();
            Assert(count("撤销全部") == 0 && count("导出草稿") == 0, "no duplicate actions after restoring palette");
            click("设置");
            Assert(count("按键测试") == 0 && count("自动休眠") == 1 && count("防抖与锁定") == 1,
                   "no legacy settings tester");
            click("防抖与锁定");
            Assert(view.settingsTab == 1 && count("按键测试") == 0, "lock settings remain available");
            click("无线");
            Assert(count("按键测试") == 0 && count("分项导入") == 0 && count("导出设备快照") == 0 &&
                       count("管理本机规则") == 1,
                   "no duplicate wireless actions");
            click("键位");
            click("按键测试");
            Assert(view.map != null && count("结束测试") == 1 && count("本次统计") == 1,
                   "key map statistics remain available");
            click("结束测试");
            Assert(view.page == 0 && view.map == null && count("按键测试") == 1, "return to key map");
            int factory = Profile.Key(board.Factory, 4, 45);
            board.Source.Set(4, 45, factory);
            view.draft.Set(4, 45, 41);
            var picker = ((Viewbox)view.Picker(45).Content).Child;
            Assert(Buttons(picker, "恢复出厂键值").Count() == 1 && !Buttons(picker, "撤销这个键的改动").Any(),
                   "one reset for stock key");
            board.Source.Set(4, 45, factory == 42 ? 43 : 42);
            picker = ((Viewbox)view.Picker(45).Content).Child;
            Assert(Buttons(picker, "撤销这个键的改动").Single().IsEnabled, "keep undo for custom key");
        }

        static void LightingNavigationTests()
        {
            foreach (byte mode in new byte[] { 0, 1 })
            {
                var device = new Fake { modeId = mode };
                var board = Board.Read(device);
                var view = new Desktop(true);
                view.Use(board);
                view.Draw();
                var shell = ((Viewbox)view.Content).Child;
                Func<string, int> count = name => Buttons(shell, name).Count();
                Action<string> click = name =>
                    Buttons(shell, name).Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(count("灯光") == 1 && count("逐键灯") == 0, "one lighting tab on the top bar");
                click("灯光");
                Assert(count("主背光") == 1 && count("逐键灯") == 1 && count("侧灯") == 1 && count("波浪") == 1,
                       "three panels share lighting page");
                click("逐键灯");
                click("侧灯");
                click("主背光");
                click("逐键灯");
                Assert(!board.Source.Changes(view.draft).Any() &&
                           view.draft.Pixels.SequenceEqual(board.Source.Pixels),
                       "browsing lighting never activates an effect");
                Assert(view.page == 1 && count("游戏预设") == 1 && count("渐变") == 1 && count("保存") == 1 &&
                           count("打开") == 1,
                       "paint controls inside lighting");
                int offset = 17 * mode;
                click("使用此配色");
                Assert(view.draft.PixelMode == mode && view.draft.Lights[offset] == 21,
                       "activate existing palette explicitly");
                click("撤销");
                Assert(!board.Source.Changes(view.draft).Any(), "undo restores built-in effect");
                click("游戏预设");
                var colors = view.draft.Pixels.ToArray();
                click("侧灯");
                click("呼吸");
                Assert(view.draft.Lights[offset + 9] == 3 && view.draft.Lights[offset] == 21,
                       "independent side effect");
                click("主背光");
                Assert(count("自定义单色") == 0 && count("RGB 自动配色") == 0,
                       "palette preview replaces global colour controls for custom effect");
                click("逐键灯");
                Assert(view.draft.Pixels.SequenceEqual(colors) && view.draft.PixelMode == mode,
                       "switch panels without losing custom palette");
                click("撤销");
                Assert(view.draft.PixelMode < 0 && view.draft.Lights[offset + 9] == 3 &&
                           view.draft.Pixels.SequenceEqual(board.Source.Pixels),
                       "undo does not roll back side lighting");
                click("主背光");
                click("逐键灯");
                click("重做");
                Assert(view.draft.Pixels.SequenceEqual(colors) && view.draft.Lights[offset] == 21,
                       "redo after tab navigation");
                click("主背光");
                click("常亮");
                Assert(count("自定义单色") == 1 && count("RGB 自动配色") == 1,
                       "global colour controls return for a built-in effect");
                click("自定义单色");
                new byte[] { 64, 184, 255 }.CopyTo(view.draft.Lights, offset + 6);
                click("RGB 自动配色");
                Assert(view.draft.Lights[offset + 4] == 1 && view.draft.Lights[offset + 1] == 50 &&
                           Desktop.LightSwatches(view.draft.Lights, offset, true).All(s => s == "#40B8FF"),
                       "automatic static effect previews the base colour at the original brightness");
                click("波浪");
                Assert(Desktop.LightSwatches(view.draft.Lights, offset, true).Distinct().Count() > 1,
                       "automatic wave has a multicolour preview");
                click("常亮");
                click("逐键灯");
                Assert(view.draft.PixelMode < 0 && view.draft.Pixels.SequenceEqual(colors),
                       "built-in effect keeps palette for reuse");
                click("使用此配色");
                Apply.Validate(board, view.draft);
                Assert(device.writes == 0 && board.Source.Changes(view.draft).All(x => x.Mode == mode),
                       "no hardware writes or inactive-mode edits");
            }
        }
    }
}
