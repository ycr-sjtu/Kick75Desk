using System;
using System.Linq;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#endif

namespace KickDesk
{
    internal partial class Desktop
    {
        internal enum LightPanel
        {
            Main,
            PerKey,
            Side
        }

        internal LightPanel lightPanel;

        internal static string[] LightSwatches(byte[] lights, int start, bool main)
        {
            int flag = start + (main ? 4 : 3), rgb = flag + 2;
            bool automatic = lights[flag] != 0;
            // Main effect 3 keeps the base hue even in automatic mode.
            if (automatic && (!main || lights[start] != 3))
                return new[] { "#FF674B", "#FF995B", "#FFD65E", "#A2E25F", "#58E8BD",
                               "#52DBFF", "#5885FF", "#9B73F0", "#DA69EA", "#FF638D" };
            string colour = UI.Hex(lights, rgb);
            if (main)
            {
                // Firmware uses the hue at the selected level. The slider
                // controls opacity separately, so don't dim muted RGB twice.
                var channels = lights.Skip(rgb).Take(3).ToArray();
                int peak = channels.Max();
                if (peak > 0)
                    colour = UI.Hex(channels.Select(c => (byte)(c * 255 / peak)).ToArray(), 0);
                else if (automatic)
                    colour = "#FFFFFF";
            }
            return Enumerable.Repeat(colour, 10).ToArray();
        }

        void DrawLighting()
        {
            UI.At(body, UI.Text("灯光   /   " + Mapping.Modes[board.Mode], 20, UI.Ink, true), 0, 5);
            UI.Segments(body, 191, 0, 332, new[] { "主背光", "逐键灯", "侧灯" }, (int)lightPanel, i => {
                if (i == (int)lightPanel)
                    return;
                dropper = false;
                lightPanel = (LightPanel)i;
                Draw();
            });
            var hint =
                UI.At(body, UI.Text("仅编辑当前硬件模式的灯光。拨动系统开关后请刷新。", 14, UI.Muted), 533, 9, 455);
            hint.TextAlignment = TextAlignment.Right;
            if (lightPanel == LightPanel.PerKey)
            {
                DrawPixels(hint);
                return;
            }
            bool main = lightPanel == LightPanel.Main;
            int a = board.Mode * 17 + (main ? 0 : 9), flag = a + (main ? 4 : 3), rgb = flag + 2;
            var colors = draft.Lights;
            var effects = main ? Mapping.MainEffects : Mapping.SideEffects;
            var left = UI.Card(body, 0, 63, 546, 476);
            UI.At(left, UI.Text("灯光效果", 19, UI.Ink, true), 23, 19);
            bool custom = main && draft.PixelMode == board.Mode;
            if (custom)
                UI.At(left, UI.Text("当前为逐键灯，选内置效果可切换", 13, UI.Teal), 289, 24);
            int first = main ? 1 : 0;
            for (int i = first; i < effects.Length && i < 21; i++)
            {
                int id = i, j = i - first;
                bool chosen = id == colors[a];
                var b = UI.Btn(effects[id], () => {
                    if (main && draft.PixelMode == board.Mode)
                        draft.PixelMode = -1;
                    if (main)
                        ResetPaint();
                    colors[a] = (byte)id;
                    if (main && id >= 17 && id <= 19)
                        colors[flag] = 0;
                    if (main && (id == 5 || id == 16 || id == 20) || !main && id == 1)
                        colors[flag] = 1;
                    message = "";
                    Draw();
                }, chosen ? UI.Ink : UI.Bg, chosen ? UI.Paper : UI.Muted, null);
                UI.At(left, b, 23 + j % 5 * 102, 64 + j / 5 * 49, 94, 41);
            }
            if (!main)
                DrawLink(left);
            UI.At(left, UI.Box(UI.Line, 1), 24, 276, 496, 1);
            bool hasSpeed = main ? !(new[] { 2, 3 }).Contains((int)colors[a]) : colors[a] <= 1;
            bool canColor = main ? !(new[] { 5, 16, 20 }).Contains((int)colors[a]) : colors[a] != 1;
            bool canRGB = !main || colors[a] < 17 || colors[a] > 19;
            Action updateSwatch = null;
            Range(left, "亮度", 24, 299, 493, 0, 100, colors[a + 1], " %", n => {
                colors[a + 1] = (byte)n;
                Dirty();
                updateSwatch();
            });
            var speed = Range(left, "速度", 24, 386, 493, 1, 5, 5 - colors[a + 2], " 档", n => {
                colors[a + 2] = (byte)(5 - n);
                Dirty();
            });
            speed.IsEnabled = hasSpeed;
            if (!hasSpeed)
                UI.At(left, UI.Text("该效果不使用速度", 13, UI.Muted), 99, 388);
            var right = UI.Card(body, 564, 63, 424, 476);
            if (custom)
            {
                updateSwatch = PalettePreview(right, a);
                return;
            }
            UI.At(right, UI.Text("灯光颜色", 19, UI.Ink, true), 24, 19);
            bool automatic = colors[flag] != 0;
            var swatches = LightSwatches(colors, a, main);
            var bar = UI.At(right, UI.Box(UI.Ink, 13), 24, 66, 374, 107);
            var sample = new Canvas();
            bar.Child = sample;
            updateSwatch = () =>
            {
                sample.Children.Clear();
                for (int i = 0; i < swatches.Length; i++)
                {
                    var s = UI.Box(swatches[i], 5);
                    s.Opacity = colors[a + 1] / 100.0;
                    UI.At(sample, s, 21 + i * 34, 26, 26, 54);
                }
            };
            updateSwatch();
            var colorRow = UI.At(right, new Canvas(), 24, 194, 374, 40);
            UI.Segments(colorRow, 0, 0, 374, new[] { "RGB 自动配色", "自定义单色" }, automatic ? 0 : 1, i => {
                colors[flag] = (byte)(1 - i);
                message = "";
                Draw();
            });
            colorRow.IsEnabled = canColor && canRGB;
            colorRow.Opacity = colorRow.IsEnabled ? 1 : .58;
            Action<Color> select = chosen =>
            {
                colors[flag] = 0;
                colors[flag + 1] = 0;
                colors[rgb] = chosen.R;
                colors[rgb + 1] = chosen.G;
                colors[rgb + 2] = chosen.B;
                message = "";
                Draw();
            };
            string[] palette = { "#FF593D", "#FF9E3B", "#FFE155", "#62E77E", "#24D9C0", "#40B8FF",
                                 "#5575FF", "#9C6ADF", "#EA82F6", "#FF658E", "#FFE0BE", "#FFFFFF" };
            for (int i = 0; i < palette.Length; i++)
            {
                string hex = palette[i];
                var b = UI.Btn("", () => select(UI.B(hex).Color), hex, UI.Ink,
                               hex == UI.Hex(colors, rgb) && !automatic ? UI.Ink : UI.Line);
                UI.Tip(b, hex);
                UI.At(right, b, 24 + i % 6 * 64, 255 + i / 6 * 54, 53, 43).IsEnabled = canColor;
            }
            UI.At(right, UI.Btn(UI.Hex(colors, rgb) + "    选择颜色", () => {
                  UI.PickColor(Color.FromRgb(colors[rgb], colors[rgb + 1], colors[rgb + 2]), select);
              }), 24, 371, 218, 42).IsEnabled = canColor;
            if (main && new[] { 6, 7, 8, 10 }.Contains((int)colors[a]))
            {
                UI.At(right, UI.Btn(colors[a + 3] == 0 ? "方向 · 正向" : "方向 · 反向", () => {
                    colors[a + 3] = (byte)(1 - colors[a + 3]);
                    message = "";
                    Draw();
                }), 255, 371, 143, 42);
            }
            string tip = !canColor ? "该灯效使用内置配色，亮度可单独调节。"
                         : !automatic ? "使用所选颜色，亮度由左侧滑块控制。"
                         : main && colors[a] == 3 ? "常亮保留当前颜色。选择「波浪」可看到多色变化。"
                         : "键盘根据灯效自动配色，亮度由左侧滑块控制。";
            UI.At(right, UI.Text(tip, 13, UI.Muted), 24, 431);
        }
    }
}
