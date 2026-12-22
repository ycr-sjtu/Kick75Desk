using System;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal int settingsTab;

        void DrawLocks()
        {
            ModeSelect(body, 788, 0);
            int start = Extended.Settings + mode * 4;
            var data = draft.Extra;
            UI.At(body,
                  UI.Text("单独保存到 " + Mapping.Modes[mode] + " 模式。" +
                              (mode == 0 ? "出厂布局中，Cmd 对应 Win，Opt 对应 Alt，Fn + F4 发出标准 F4。" : ""),
                          14, UI.Muted),
                  0, 56);
            var left = UI.Card(body, 0, 103, 527, 415);
            UI.At(left, UI.Text("快捷键锁定", 21, UI.Ink, true), 26, 23);
            UI.At(left, UI.Text("锁定后，这些按键或组合将由键盘拦截。", 14, UI.Muted), 26, 65);
            for (int i = 0; i < 3; i++)
            {
                int field = start + 1 + i;
                UI.At(left, UI.Text(new[] { "Windows 键", "Alt + F4", "Alt + Tab" }[i], 17, UI.Ink, true), 28,
                      137 + 86 * i);
                UI.Segments(left, 279, 129 + 86 * i, 213, new[] { "正常", "锁定" }, data[field], v => {
                    data[field] = (byte)v;
                    message = "";
                    Draw();
                });
            }
            var right = UI.Card(body, 548, 103, 440, 415);
            UI.At(right, UI.Text("按键防抖", 21, UI.Ink, true), 24, 23);
            UI.At(right, UI.Text("如果按一次出现多次输入，可尝试更高档位。", 14, UI.Muted), 24, 65);
            UI.Segments(right, 24, 129, 388, new[] { "低 · 1 档", "中 · 2 档", "高 · 3 档" }, data[start] - 1, i => {
                data[start] = (byte)(i + 1);
                message = "";
                Draw();
            }, 48);
            UI.At(right, UI.Text("当前草稿", 14, UI.Muted), 24, 238);
            UI.At(right, UI.Text("0" + data[start], 52, UI.Teal, true), 24, 264);
            for (int j = 0; j < 3; j++)
                UI.At(right, UI.Box(j < data[start] ? UI.Teal : UI.Line, 6), 121 + 94 * j, 287, 84, 20);
        }

        internal Window AdvancedWindow(Window parent, int pos)
        {
            var c = new Canvas();
            var w = UI.Dialog(parent, "宏与高级键", c, 766, 504);
            int existing = draft.Get(Current, pos);
            int selected = existing >= 0x7f80 && existing < 0x7fa0   ? 2
                           : existing >= 0x7f40 && existing < 0x7f60 ? 1
                           : existing >= 0x7f00 && existing < 0x7f20 ? 3
                                                                     : 0;
            UI.At(c,
                  UI.Text(Mapping.Position(board, pos, mode) + "    /    " + Mapping.LayerName(Current), 22, UI.Ink,
                          true),
                  25, 20);
            var tabs = UI.At(c, new Canvas(), 24, 73, 715, 44);
            var panel = UI.Card(c, 24, 132, 716, 282);
            Action save = null;
            Action render = null;
            var keys = Mapping.Labels.Keys.Where(Advanced.Simple).OrderBy(k => k).ToList();
            int original = Profile.Key(board.Factory, Current, pos);
            if (!Advanced.Simple(original))
                original = Profile.Key(board.Factory, 4, pos);
            if (!Advanced.Simple(original))
                original = 4;
            render = () =>
            {
                tabs.Children.Clear();
                panel.Children.Clear();
                UI.Segments(tabs, 0, 0, 716, new[] { "绑定宏", "多击键", "切换键", "双键互斥" }, selected, s => {
                    selected = s;
                    render();
                });
                var group = selected;
                UI.At(panel, UI.Text(new[] {
                    "按下时播放所选宏一次", "为单击、双击和长按分别设置动作", "按一次持续按下，再按一次释放",
                        "为同层两个普通键设置互斥规则"
                }[group], 18, UI.Ink, true), 22, 18);
                if (group == 0)
                {
                    var choices = new List<string>();
                    for (int i = 0; i < 32; i++)
                    {
                        try
                        {
                            var seq = Macros.Get(draft, mode, i);
                            choices.Add("宏 " + (i + 1).ToString("00") + "      " +
                                        (seq.Count == 0
                                             ? "空闲"
                                             : seq.Count + " 个动作    ·    " + seq.Sum(x => x.Delay) + " ms"));
                        }
                        catch (InvalidDataException)
                        {
                            choices.Add("不支持的宏");
                        }
                    }
                    var pick = UI.At(
                        panel, Choice(choices, existing >= 0x7700 && existing <= 0x771f ? existing & 31 : macroSlot),
                        23, 81, 663, 44);
                    UI.At(panel, UI.Text("若没有可用的宏，请先到「宏录制」页添加动作。", 14, UI.Muted), 24, 172);
                    save = () =>
                    {
                        int code = 0x7700 + pick.SelectedIndex;
                        Advanced.Check(draft, mode, code);
                        macroSlot = pick.SelectedIndex;
                        Assign(pos, code);
                    };
                    return;
                }
                int family = group == 1 ? 0x7f40 : group == 2 ? 0x7f80 : 0x7f00;
                bool reuse = existing >= family && existing < family + 32;
                int address = reuse ? Advanced.Addr(mode, existing) : 0;
                Func<string, int, int, ComboBox> keyBox = (label, i, value) =>
                {
                    UI.At(panel, UI.Text(label, 14, UI.Muted), 22 + 223 * i, 76);
                    return UI.At(
                        panel, Choice(keys.Select(k => Mapping.Label(k, Current)), Math.Max(0, keys.IndexOf(value))),
                        22 + 223 * i, 106, 208, 40);
                };
                if (group == 3)
                {
                    if (reuse)
                    {
                        int rule;
                        try
                        {
                            rule = Advanced.PairRule(draft, Current, existing);
                        }
                        catch (InvalidDataException error)
                        {
                            UI.At(panel, UI.Text(error.Message + "  请先用键位页检查两个键的映射。", 15, UI.Muted),
                                  22, 90, 660);
                            save = () =>
                            { throw new InvalidDataException("请先检查配对键的映射。"); };
                            return;
                        }
                        int other = 0x7f00 + draft.Extra[address + 2];
                        int pairPos = Enumerable.Range(0, 92).First(i => draft.Get(Current, i) == other);
                        string pairName = Mapping.Position(board, pairPos, mode);
                        int firstOut = Advanced.Word(draft.Extra, address);
                        UI.At(panel,
                              UI.Text("当前配对    " + Mapping.Position(board, pos, mode) + "   ↔   " + pairName, 16,
                                      UI.Teal, true),
                              22, 69, 660);
                        var update = UI.At(panel,
                                           Choice(new[] { "双方抵消", "后按键优先", "当前键优先", "配对键优先",
                                                          "解除互斥，保留两个输出" },
                                                  rule),
                                           22, 111, 662, 44);
                        UI.At(panel, UI.Text("可直接更改规则。更换配对键前，请先解除当前配对。", 14, UI.Muted), 22,
                              191);
                        save = () =>
                        {
                            if (update.SelectedIndex == 4)
                                Assign(pos, firstOut);
                            else
                                Advanced.PairRule(draft, Current, existing, update.SelectedIndex);
                        };
                        return;
                    }
                    var others = ByLed
                                     .Where(p => p != pos && !Mapping.Protected(Current, p) &&
                                                 Advanced.Simple(draft.Get(Current, p)))
                                     .ToList();
                    var second =
                        UI.At(panel,
                              Choice(others.Select(p => Mapping.Position(board, p, mode) + "    →    " + Binding(p)),
                                     others.Count > 0 ? 0 : -1),
                              22, 98, 312, 44);
                    var priority =
                        UI.At(panel, Choice(new[] { "双方抵消", "后按键优先", "当前键优先", "配对键优先" }, 0), 350,
                              98, 338, 44);
                    UI.At(panel, UI.Text("保留两个键的当前输出。改回普通键时，另一键也会解除互斥。", 14, UI.Muted),
                          22, 188);
                    save = () =>
                    {
                        if (!Advanced.Simple(existing) || second.SelectedIndex < 0)
                            throw new InvalidDataException("请先给两个键分配普通键值。");
                        int pair = others[second.SelectedIndex], x = Advanced.Free(draft, mode, family),
                            y = Advanced.Free(draft, mode, family, x);
                        int a = Advanced.Addr(mode, x), b = Advanced.Addr(mode, y);
                        Advanced.Put(draft.Extra, a, existing);
                        Advanced.Put(draft.Extra, b, draft.Get(Current, pair));
                        draft.Extra[a + 2] = (byte)(y & 31);
                        draft.Extra[b + 2] = (byte)(x & 31);
                        draft.Extra[a + 3] = draft.Extra[b + 3] = 0;
                        draft.Set(Current, pos, x);
                        draft.Set(Current, pair, y);
                        Advanced.PairRule(draft, Current, x, priority.SelectedIndex);
                    };
                    return;
                }
                var first = keyBox(group == 1 ? "单击" : "切换输出", 0,
                                   reuse ? Advanced.Word(draft.Extra, address) : original);
                ComboBox twice = null, hold = null;
                int delay = reuse && group == 1 ? Advanced.Word(draft.Extra, address + 6) : 200;
                if (group == 1)
                {
                    twice = keyBox("双击", 1, reuse ? Advanced.Word(draft.Extra, address + 2) : 41);
                    hold = keyBox("长按", 2, reuse ? Advanced.Word(draft.Extra, address + 4) : 224);
                    Range(panel, "判定时间", 22, 178, 652, 10, 1000, delay, " ms", ms => delay = ms);
                }
                else
                    UI.At(panel, UI.Text("建议先用普通字母测试。切换状态下，输出会持续到下一次按下。", 14, UI.Muted),
                          22, 190);
                save = () =>
                {
                    int id = reuse ? existing : Advanced.Free(draft, mode, family);
                    int a = Advanced.Addr(mode, id);
                    Advanced.Put(draft.Extra, a, keys[first.SelectedIndex]);
                    if (group == 1)
                    {
                        Advanced.Put(draft.Extra, a + 2, keys[twice.SelectedIndex]);
                        Advanced.Put(draft.Extra, a + 4, keys[hold.SelectedIndex]);
                        Advanced.Put(draft.Extra, a + 6, delay);
                    }
                    Assign(pos, id);
                };
            };
            render();
            UI.At(c, UI.Btn("取消", () => w.DialogResult = false), 463, 437, 113, 43).IsCancel = true;
            UI.At(c, UI.Btn("加入草稿", () => {
                try
                {
                    save();
                    w.DialogResult = true;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(w, ex.Message);
                }
            }, UI.Teal, UI.Paper, null), 590, 437, 150, 43);
            return w;
        }

        void Assign(int pos, int code)
        {
            int old = draft.Get(Current, pos);
            if (old >= 0x7f00 && old <= 0x7f1f && old != code)
            {
                int partner = draft.Extra[Advanced.Addr(mode, old) + 2];
                if (partner < 32 && partner != (old & 31))
                {
                    int other = 0x7f00 + partner, addr = Advanced.Addr(mode, other);
                    if (draft.Extra[addr + 2] == (old & 31) && Advanced.Simple(Advanced.Word(draft.Extra, addr)))
                        for (int i = 0; i < 92; i++)
                            if (draft.Get(Current, i) == other)
                                draft.Set(Current, i, Advanced.Word(draft.Extra, addr));
                }
            }
            draft.Set(Current, pos, code);
        }
    }
}
