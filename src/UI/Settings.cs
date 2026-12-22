using System;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
#endif

namespace KickDesk
{
    internal partial class Desktop
    {
        static Slider Range(Canvas c, string title, int x, int y, int w, int min, int max, int value, string suffix,
                            Action<int> update)
        {
            UI.At(c, UI.Text(title, 16, UI.Ink, true), x, y);
            var t = UI.At(c, UI.Text(value + suffix, 16, UI.Teal, true), x + w - 112, y, 112);
            t.TextAlignment = TextAlignment.Right;
            var s = UI.At(c,
                          new Slider { Minimum = min, Maximum = max, TickFrequency = 1, SmallChange = 1,
                                       LargeChange = 1, IsSnapToTickEnabled = true,
#if !AVALONIA
                                       IsMoveToPointEnabled = true,
#endif
                                       Value = value, Foreground = UI.B(UI.Teal) },
                          x, y + 37, w, 27);
            s.ValueChanged += delegate
            {
                int v = (int)Math.Round(s.Value);
                t.Text = v + suffix;
                update(v);
            };
            return s;
        }

        void DrawSleep()
        {
            UI.Segments(body, 0, 0, 288, new[] { "自动休眠", "防抖与锁定" }, settingsTab, i => {
                settingsTab = i;
                Draw();
            });
            if (settingsTab == 1)
            {
                DrawLocks();
                return;
            }
            UI.At(body, UI.Text("休眠设置由两个系统模式共用。", 14, UI.Muted), 0, 56);
            var c = UI.Card(body, 0, 95, 615, 437);
            var s = draft.Sleep;
            bool active = s[0] == 1;
            UI.At(c, UI.Text("休眠开关", 18, UI.Ink, true), 30, 34);
            UI.Segments(c, 366, 26, 214, new[] { "关闭", "开启" }, active ? 1 : 0, i => {
                s[0] = (byte)i;
                message = "";
                Draw();
            }, 42);
            UI.At(c, UI.Box(UI.Line, 1), 30, 91, 550, 1);
            var controls = UI.At(c, new Canvas(), 30, 126, 550, 260);
            controls.IsEnabled = active;
            controls.Opacity = active ? 1 : .5;
            Range(controls, "一级休眠", 0, 0, 550, 5, 127, s[1], " 分钟", n => {
                s[1] = (byte)n;
                Dirty();
            });
            Range(controls, "深度休眠", 0, 113, 550, 5, 127, s[2], " 分钟", n => {
                s[2] = (byte)n;
                Dirty();
            });
            UI.At(controls, UI.Text("可用方向键逐分钟调整，范围 5–127 分钟。", 14, UI.Muted), 0, 231);
            var device = UI.Card(body, 634, 95, 354, 437, UI.Ink);
            UI.At(device, UI.Glyph("\uE765", 45, UI.Mint), 30, 34);
            UI.At(device, UI.Text("Kick75 IO", 26, UI.Paper, true), 30, 94);
            UI.At(device, UI.Text("USB   /   19F5 : 1026", 14, UI.Mint), 31, 143);
            UI.At(device, UI.Box("#40575A", 0), 30, 196, 292, 1);
            string[] names = { "固件版本", "读取模式", "键位层数", "旋钮动作" };
            string[] vals = { board.Firmware, Mapping.Modes[board.Mode], "8 层", "按下 / 旋转" };
            for (int i = 0; i < 4; i++)
            {
                UI.At(device, UI.Text(names[i], 15, "#AFBFBE"), 30, 222 + 48 * i);
                UI.At(device, UI.Text(vals[i], 15, UI.Paper, true), 165, 222 + 48 * i, 150).TextAlignment =
                    TextAlignment.Right;
            }
        }
    }
}
