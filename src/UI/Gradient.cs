using System;
using System.Linq;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
#endif
using System.IO;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal static byte[] MixPalette(Color start, Color end, int direction, int level)
        {
            if (direction < 0 || direction > 3 || level < 0 || level > 100)
                throw new InvalidDataException("渐变参数无效。");
            var layout = Layout().Where(p => p.Item1 != 74).ToArray();
            var values = layout
                             .Select(k => {
                                 double x = (k.Item2 + k.Item4 / 2.0 - .5) / 15.25, y = k.Item3 / 6.24;
                                 if (direction == 0)
                                     return x;
                                 if (direction == 1)
                                     return y;
                                 if (direction == 2)
                                     return (x + y) / 2;
                                 return Math.Sqrt((x - .5) * (x - .5) + (y - .5) * (y - .5));
                             })
                             .ToArray();
            double min = values.Min(), span = values.Max() - min;
            byte[] pixels = new byte[240];
            byte[] left = { start.R, start.G, start.B }, right = { end.R, end.G, end.B };
            for (int i = 0; i < layout.Length; i++)
            {
                double f = (values[i] - min) / span;
                int id = Array.IndexOf(ByLed, layout[i].Item1);
                for (int j = 0; j < 3; j++)
                    pixels[3 * id + j] = (byte)Math.Round((left[j] * (1 - f) + right[j] * f) * level / 100.0);
            }
            return pixels;
        }

        internal Window GradientWindow()
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "渐变配色", c, 794, 536);
            var ink = UI.B(brush).Color;
            var other = UI.B("#5954EC").Color;
            int direction = 0, level = 80;
            var mini = UI.At(c, new Canvas(), 20, 67, 754, 270);
            var cols = new Canvas();
            UI.At(mini, UI.Box(UI.Ink, 16), 0, 0, 754, 270).Child = cols;
            UI.At(c, UI.Text("渐变配色", 22, UI.Ink, true), 21, 14);
            var tabs = UI.At(c, new Canvas(), 294, 12, 479, 39);
            var picks = UI.At(c, new Canvas(), 21, 355, 379, 46);
            var presets = UI.At(c, new Canvas(), 20, 459, 478, 50);
            byte[] frame = null;
            Action paint = () =>
            {
                frame = MixPalette(ink, other, direction, level);
                cols.Children.Clear();
                foreach (var k in Layout())
                {
                    int led = Array.IndexOf(ByLed, k.Item1);
                    double px = 16 + 44.4 * k.Item2, py = 14 + 38.5 * k.Item3;
                    string hex = led < 0 ? "#486267" : UI.Hex(frame, led * 3);
                    var tile = UI.At(cols, UI.Box(hex, led < 0 ? 16 : 6, "#547174"), px, py, 44.4 * k.Item4 - 4, 34);
                    UI.Tip(tile, led < 0 ? "旋钮" : Mapping.Position(board, k.Item1) + "    " + hex);
                }
            };
            Action render = null;
            Action<bool> pick = first =>
            {
                Color now = first ? ink : other;
                UI.PickColor(now, color => {
                    if (first)
                        ink = color;
                    else
                        other = color;
                    render();
                });
            };
            render = () =>
            {
                tabs.Children.Clear();
                picks.Children.Clear();
                UI.Segments(tabs, 0, 0, 479, new[] { "横向", "纵向", "对角线", "从中心" }, direction, d => {
                    direction = d;
                    render();
                });
                Action<Color, bool> endpoint = (color, first) =>
                {
                    string hex = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                    var fg = color.R * .299 + color.G * .587 + color.B * .114 > 135 ? UI.Ink : UI.Paper;
                    UI.At(picks, UI.Btn((first ? "起点  " : "终点  ") + hex, () => pick(first), hex, fg, null),
                          first ? 0 : 212, 0, 150, 42);
                };
                endpoint(ink, true);
                endpoint(other, false);
                UI.Tip(UI.At(picks, UI.Btn("⇄", () => {
                      var swap = ink;
                      ink = other;
                      other = swap;
                      render();
                  }), 159, 0, 44, 42), "交换颜色");
                paint();
            };
            Range(c, "色值强度", 406, 350, 365, 1, 100, level, " %", n => {
                level = n;
                paint();
            });
            UI.At(c, UI.Text("预览仅改变逐键 RGB 色值。实际效果还受键盘主背光亮度影响。", 14, UI.Muted), 22, 415,
                  746);
            string[] names = { "海岸", "落日", "薄荷", "暮色" };
            string[] codes = { "#2069DA", "#19E3D4", "#FD543B", "#FFC952",
                               "#C3FFE1", "#208C8F", "#FF85A7", "#7055F5" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                UI.At(presets, UI.Btn(names[idx], () => {
                    ink = UI.B(codes[2 * idx]).Color;
                    other = UI.B(codes[2 * idx + 1]).Color;
                    render();
                }), idx * 92, 1, 83, 42);
            }
            UI.At(c, UI.Btn("取消", () => w.DialogResult = false), 509, 460, 105, 42).IsCancel = true;
            UI.At(c, UI.Btn("加入草稿", () => {
                SetPalette(frame);
                w.DialogResult = true;
            }, UI.Teal, UI.Paper, null), 626, 460, 147, 42);
            render();
            return w;
        }
    }
}
