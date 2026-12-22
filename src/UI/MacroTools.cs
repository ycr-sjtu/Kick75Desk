using System;
using System.IO;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
#endif
using System.Linq;
using System.Collections.Generic;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal Window MacroSequence(List<Stroke> seq)
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "重复与复制", c, 718, 451);
            UI.At(c,
                  UI.Text(Mapping.Modes[mode] + "    /    宏 " + (macroSlot + 1).ToString("00") + "    ·    " +
                              seq.Count + " 个动作",
                          21, UI.Ink, true),
                  25, 17);
            var card = UI.Card(c, 24, 68, 670, 307);
            var tabs = UI.At(card, new Canvas(), 20, 18, 630, 42);
            var options = UI.At(card, new Canvas(), 20, 81, 630, 205);
            int group = 0;
            Action render = null, accept = null;
            render = () =>
            {
                tabs.Children.Clear();
                options.Children.Clear();
                UI.Segments(tabs, 0, 0, 630, new[] { "固定次数重复", "复制到空闲槽" }, group, i => {
                    group = i;
                    render();
                });
                if (group == 0)
                {
                    int free =
                        496 -
                        Enumerable.Range(0, 32).Where(i => i != macroSlot).Sum(i => Macros.Get(draft, mode, i).Count);
                    int max = free / seq.Count;
                    UI.At(options, UI.Text("总播放次数", 14, UI.Muted), 0, 0);
                    UI.At(options, UI.Text("两轮之间等待（毫秒）", 14, UI.Muted), 310, 0);
                    var times = UI.At(
                        options,
                        Choice(Enumerable.Range(2, Math.Max(0, max - 1)).Select(i => i + " 次"), max < 2 ? -1 : 0), 0,
                        29, 288, 41);
                    var gap =
                        UI.At(options,
                              new TextBox { Text = seq.Last().Delay.ToString(), Padding = new Thickness(9, 0, 0, 0),
                                            VerticalContentAlignment = VerticalAlignment.Center, FontSize = 15 },
                              310, 29, 320, 41);
                    var stat = UI.At(options, UI.Text("", 16, UI.Teal, true), 0, 97, 624);
                    Action refresh = () =>
                    {
                        int delay;
                        int n = times.SelectedIndex + 2;
                        stat.Text =
                            max < 2 ? "剩余容量不足。请先减少动作或清理其他宏。"
                            : !int.TryParse(gap.Text, out delay) || delay < 0 || delay > 65535
                                ? "请输入 0–65535 毫秒"
                                : "展开后 " + (seq.Count * n) + " / " + free + " 个动作    ·    总延时 " +
                                      ((long)seq.Sum(x => x.Delay) * n + (n - 1) * (delay - seq.Last().Delay)) +
                                      " ms";
                    };
                    times.SelectionChanged += delegate
                    {
                        refresh();
                    };
                    gap.TextChanged += delegate
                    {
                        refresh();
                    };
                    refresh();
                    UI.At(options,
                          UI.Text("按一次完整播放。重复会展开到当前宏里，替换每轮末尾的等待，最后一轮保持原值。", 14,
                                  UI.Muted),
                          0, 154, 627);
                    accept = () =>
                    {
                        int delay;
                        if (times.SelectedIndex < 0 || !int.TryParse(gap.Text, out delay))
                            throw new InvalidDataException("请检查剩余容量、次数和间隔。");
                        Macros.Put(draft, mode, macroSlot, Macros.Repeat(seq, times.SelectedIndex + 2, delay, free));
                    };
                }
                else
                {
                    UI.At(options, UI.Text("目标模式", 14, UI.Muted), 0, 0);
                    UI.At(options, UI.Text("空闲槽位", 14, UI.Muted), 310, 0);
                    var dest = UI.At(options, Choice(Mapping.Modes, 1 - mode), 0, 29, 288, 41);
                    var pick = UI.At(options, Choice(new string[0], -1), 310, 29, 320, 41);
                    var note = UI.At(options, UI.Text("", 16, UI.Teal, true), 0, 96, 625);
                    int[] slots = null;
                    Action refresh = () =>
                    {
                        int m = dest.SelectedIndex;
                        pick.Items.Clear();
                        slots = new int[0];
                        try
                        {
                            var counts = Enumerable.Range(0, 32).Select(i => Macros.Get(draft, m, i).Count).ToArray();
                            slots = Enumerable.Range(0, 32).Where(i => counts[i] == 0).ToArray();
                            foreach (int i in slots)
                                pick.Items.Add("宏 " + (1 + i).ToString("00"));
                            if (slots.Length > 0)
                                pick.SelectedIndex = 0;
                            note.Text =
                                "剩余 " + slots.Length + " 个空槽    ·    " + (496 - counts.Sum()) + " 个动作可用";
                        }
                        catch (InvalidDataException ex)
                        {
                            note.Text = ex.Message;
                        }
                    };
                    dest.SelectionChanged += delegate
                    {
                        refresh();
                    };
                    refresh();
                    UI.At(options,
                          UI.Text("仅复制动作和延时，组合键保留原始键码。请在目标模式中确认 Ctrl、Cmd 和 Win。", 14,
                                  UI.Muted),
                          0, 154, 625);
                    accept = () =>
                    {
                        if (pick.SelectedIndex < 0)
                            throw new InvalidDataException("没有可用的目标槽。");
                        int slot = slots[pick.SelectedIndex];
                        Macros.CopyToEmpty(draft, mode, macroSlot, dest.SelectedIndex, slot);
                        mode = dest.SelectedIndex;
                        macroSlot = slot;
                    };
                }
            };
            render();
            UI.At(c, UI.Btn("取消", () => w.DialogResult = false), 424, 391, 108, 40).IsCancel = true;
            UI.At(c, UI.Btn("加入草稿", () => {
                try
                {
                    accept();
                    w.DialogResult = true;
                }
                catch (Exception e)
                {
                    UI.Alert(w, e.Message);
                }
            }, UI.Teal, UI.Paper, null), 545, 391, 149, 40);
            return w;
        }

        internal Window MacroBindings()
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "管理宏绑定", c, 736, 476);
            var temp = draft.Copy();
            int selected = 0;
            UI.At(c,
                  UI.Text(Mapping.Modes[mode] + "   /   宏 " + (macroSlot + 1).ToString("00") + "   ·   管理绑定", 22,
                          UI.Ink, true),
                  24, 18);
            var tabs = UI.At(c, new Canvas(), 24, 73, 689, 42);
            var list =
                UI.At(c, new ListBox { FontSize = 15, Padding = new Thickness(8), BorderBrush = UI.B(UI.Line) }, 24,
                      137, 435, 259);
            var note = UI.At(c, UI.Text("", 15, UI.Teal, true), 480, 143, 222);
            var hint = UI.At(c, UI.Text("绑定会替换这个键的输出。解除绑定时恢复该位置的出厂键值。", 14, UI.Muted),
                             480, 193, 218);
            hint.TextWrapping = TextWrapping.Wrap;
            var positions = Layout().Select(t => t.Item1).Concat(new[] { 90, 91 }).ToArray();
            Action render = null;
            Action<bool> update = remove =>
            {
                if (list.SelectedIndex < 0)
                    return;
                int pos = positions[list.SelectedIndex];
                try
                {
                    Macros.Bind(temp, 4 * mode + selected, pos, macroSlot, remove, board.Factory);
                    render();
                }
                catch (Exception e)
                {
                    UI.Alert(w, e.Message);
                }
            };
            var bind = UI.At(c, UI.Btn("绑定所选键", () => update(false), UI.Ink, UI.Paper, null), 480, 294, 232, 42);
            var unbind = UI.At(c, UI.Btn("解除所选绑定", () => update(true)), 480, 351, 232, 42);
            Action sync = () =>
            {
                int l = 4 * mode + selected;
                int p = list.SelectedIndex < 0 ? -1 : positions[list.SelectedIndex];
                int code = p < 0 ? -1 : temp.Get(l, p);
                bind.IsEnabled = p >= 0 && !Mapping.Protected(l, p) && !Advanced.IsSpecial(code);
                unbind.IsEnabled = code == 0x7700 + macroSlot;
            };
            list.SelectionChanged += delegate
            {
                sync();
            };
            render = () =>
            {
                int previous = list.SelectedIndex;
                tabs.Children.Clear();
                list.Items.Clear();
                UI.Segments(tabs, 0, 0, 689, Mapping.Layers, selected, i => {
                    selected = i;
                    render();
                });
                foreach (int p in positions)
                {
                    int l = 4 * mode + selected, code = temp.Get(l, p);
                    list.Items.Add((code == 0x7700 + macroSlot ? "●   " : "      ") +
                                   Mapping.Position(board, p, mode) + "      →      " + Mapping.Label(code, l));
                }
                int count = Enumerable.Range(mode * 4, 4)
                                .Sum(l => positions.Count(p => temp.Get(l, p) == 0x7700 + macroSlot));
                note.Text = "此模式共绑定 " + count + " 个位置";
                int first = Array.FindIndex(positions, p => temp.Get(mode * 4 + selected, p) == 0x7700 + macroSlot);
                list.SelectedIndex = previous < 0 ? Math.Max(0, first) : previous;
                list.ScrollIntoView(list.SelectedItem);
                sync();
            };
            render();
            list.Loaded += delegate
            {
                if (list.SelectedItem != null)
                    list.ScrollIntoView(list.SelectedItem);
            };
            UI.At(c, UI.Btn("取消", () => w.DialogResult = false), 442, 415, 114, 40).IsCancel = true;
            UI.At(c, UI.Btn("加入草稿", () => {
                draft = temp;
                w.DialogResult = true;
            }, UI.Teal, UI.Paper, null), 570, 415, 142, 40);
            return w;
        }
    }
}
