using System;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal static int TestCode(Board hardware, int pos)
        {
            int layer = hardware.Mode * 4;
            int code = hardware.Source.Get(layer, pos);
            // The stock Mac function row sends standard F keys while Fn is held.
            if (layer == 0 && pos >= 1 && pos <= 12 && code == Profile.Key(hardware.Factory, 0, pos) &&
                hardware.Source.Get(1, pos) == 57 + pos)
                return 57 + pos;
            return code;
        }

        internal Window StatsWindow(Dictionary<int, TestKeyCounts> counts)
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "本次按键统计", c, 790, 519);
            UI.At(c, UI.Text("本次按键统计", 23, UI.Ink, true), 24, 19);
            UI.At(c,
                  UI.Text(counts.Count + " 种键值    ·    按下 " + counts.Values.Sum(v => v.Downs) +
                              " 次    ·    释放 " + counts.Values.Sum(v => v.Ups) + " 次",
                          15, UI.Teal, true),
                  238, 26, 520);
            UI.At(c, UI.Text("按收到的键值计数，过滤系统自动重复。结束测试后清空，不保存输入顺序。", 14, UI.Muted),
                  25, 66, 740);
            var area = UI.Card(c, 24, 107, 742, 313);
            int[] x = { 19, 157, 240, 320, 408, 516, 624, 716 };
            Action<Canvas, string[], bool> row = (line, labels, header) =>
            {
                for (int i = 0; i < labels.Length; i++)
                    UI.At(line,
                          UI.Text(labels[i], 14,
                                  header                       ? UI.Muted
                                  : i == 3 && labels[i] != "0" ? "#B34927"
                                                               : UI.Ink,
                                  !header && i == 0),
                          x[i], 10, x[i + 1] - x[i] - 4)
                        .ToolTip = labels[i];
            };
            row(area, new[] { "Windows 键值", "按下", "释放", "未配对", "最短 ms", "平均 ms", "最长 ms" }, true);
            var stack = new StackPanel();
            foreach (var key in counts.Keys.OrderBy(k => k))
            {
                var t = counts[key];
                var line = new Canvas { Height = 42 };
                if (stack.Children.Count % 2 == 0)
                    UI.At(line, UI.Box(UI.Bg, 6), 8, 0, 709, 40);
                row(line,
                    new[] { Mapping.Label(key, 4), t.Downs.ToString(), t.Ups.ToString(), (t.Downs - t.Ups).ToString(),
                            t.Ups == 0 ? "—" : t.Min.ToString(),
                            t.Ups == 0 ? "—" : ((double)t.Total / t.Ups).ToString("0.#"),
                            t.Ups == 0 ? "—" : t.Max.ToString() },
                    false);
                stack.Children.Add(line);
            }
            UI.At(area, new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                  0, 43, 741, 259);
            if (counts.Count == 0)
                UI.At(area, UI.Text("返回主键位图按下实体键后，在这里查看统计。", 16, UI.Muted), 192, 154);
            UI.At(c, UI.Text("时长按成对事件计算。失焦可能漏收释放事件，时长不能用于测量轴体防抖。", 14, UI.Muted),
                  24, 459, 592);
            UI.At(c, UI.Btn("关闭", () => w.Close(), UI.Teal, UI.Paper, null), 625, 445, 140, 44).IsCancel = true;
            return w;
        }
    }
}
