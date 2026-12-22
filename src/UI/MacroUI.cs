using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Microsoft.Win32;

namespace KickDesk
{
    internal partial class Desktop
    {
        int macroSlot;

        internal static ComboBox Choice(IEnumerable<string> items, int selected)
        {
            var box = new ComboBox { FontSize = 14, Padding = new Thickness(8, 6, 8, 6),
                                     VerticalContentAlignment = VerticalAlignment.Center, MaxDropDownHeight = 290 };
            foreach (var item in items)
                box.Items.Add(item);
            box.SelectedIndex = selected;
            return box;
        }

        List<string> Bound(int slot)
        {
            var bindings = new List<string>();
            for (int l = mode * 4; l < mode * 4 + 4; l++)
                for (int i = 0; i < 92; i++)
                    if (draft.Get(l, i) == 0x7700 + slot)
                        bindings.Add(Mapping.Layers[l % 4] + " / " + Mapping.Position(board, i, mode));
            return bindings;
        }

        void DrawMacros()
        {
            ModeSelect(body, 0, 0);
            UI.At(body, UI.Text("可绑定多个按键或旋钮。复制到另一系统时只复制动作，保留两边原有键位。", 14, UI.Muted),
                  225, 10);
            var left = UI.Card(body, 0, 62, 244, 478);
            var right = UI.Card(body, 261, 62, 727, 478);
            try
            {
                var slots = Enumerable.Range(0, 32).Select(i => Macros.Get(draft, mode, i)).ToArray();
                var list = slots[macroSlot];
                UI.At(left, UI.Text("板载宏", 19, UI.Ink, true), 18, 18);
                UI.At(left, UI.Text(slots.Sum(l => l.Count) + " / 496 动作", 13, UI.Muted), 128, 24);
                var tiles = new StackPanel();
                var sc = UI.At(
                    left,
                    new ScrollViewer { Content = tiles, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 13,
                    62, 220, 400);
                for (int i = 0; i < 32; i++)
                {
                    int id = i;
                    bool sel = macroSlot == i;
                    string label = "宏 " + (id + 1).ToString("00") + "      " +
                                   (slots[i].Count == 0 ? "空闲" : slots[i].Count + " 动作");
                    var button = UI.Btn(label, () => {
                        macroSlot = id;
                        Draw();
                    }, sel ? UI.Ink : UI.Bg, sel ? UI.Paper : UI.Muted, null);
                    button.Height = 42;
                    button.Margin = new Thickness(0, 0, 5, 6);
                    tiles.Children.Add(button);
                }
                sc.Loaded += delegate
                {
                    sc.ScrollToVerticalOffset(Math.Max(0, macroSlot - 4) * 48);
                };
                UI.At(right, UI.Text("宏 " + (macroSlot + 1).ToString("00"), 23, UI.Ink, true), 23, 17);
                UI.At(right, UI.Text(list.Count + " 个动作    /    " + list.Sum(x => x.Delay) + " ms", 14, UI.Muted),
                      120, 25);
                var bindings = Bound(macroSlot);
                string desc = bindings.Count == 0 ? "未绑定键位" : string.Join("，", bindings);
                UI.At(right, UI.Text(desc, 14, UI.Teal), 24, 66, 667).ToolTip = desc;
                Action edit = () =>
                {
                    if (MacroEditor(list).ShowDialog() == true)
                    {
                        message = "";
                        Draw();
                    }
                };
                UI.At(right, UI.Btn("录制与编辑", edit, UI.Teal, UI.Paper, null, "\uE7C8"), 547, 17, 152, 40);
                var stack = new StackPanel();
                if (list.Count == 0)
                {
                    UI.At(right, UI.Glyph("\uE765", 50, UI.Teal), 337, 177);
                    UI.At(right, UI.Text("选择「录制与编辑」添加按键序列", 16, UI.Ink, true), 236, 250);
                    UI.At(right, UI.Text("可手动插入鼠标动作，逐项修改延时。", 14, UI.Muted), 232, 290);
                }
                foreach (var e in list)
                {
                    var row = new Canvas { Height = 42 };
                    UI.At(row, UI.Box(UI.Bg, 7), 0, 0, 654, 38);
                    UI.At(row, UI.Text((1 + stack.Children.Count).ToString("D2"), 13, UI.Muted), 17, 9);
                    UI.At(row, UI.Text(e.Down ? "↓   按下" : "↑   释放", 14, e.Down ? UI.Teal : UI.Muted, true), 101,
                          8);
                    UI.At(row, UI.Text(e.Label(mode), 15, UI.Ink, true), 262, 8);
                    UI.At(row, UI.Text("随后等待 " + e.Delay + " ms", 14, UI.Muted), 492, 8);
                    stack.Children.Add(row);
                }
                UI.At(right,
                      new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                      24, 106, 675, 286);
                UI.At(right, UI.Btn("清空宏", () => {
                      if (bindings.Count > 0)
                      {
                          MessageBox.Show(this, "请先在「管理绑定」中解除所有绑定。");
                          return;
                      }
                      if (MessageBox.Show(this, "将宏内容清空并加入草稿？", "清空宏", MessageBoxButton.YesNo) !=
                          MessageBoxResult.Yes)
                          return;
                      Macros.Put(draft, mode, macroSlot, new List<Stroke>());
                      message = "";
                      Draw();
                  }), 24, 416, 104, 40).IsEnabled = list.Count > 0;
                UI.At(right, UI.Btn("导出 JSON", () => {
                      var file = new SaveFileDialog { Filter = "宏文件 (*.json)|*.json",
                                                      FileName = "Macro-" + (1 + macroSlot) + ".json" };
                      try
                      {
                          if (file.ShowDialog(this) == true)
                              Recording.Save(file.FileName, macroSlot, list);
                      }
                      catch (Exception ex)
                      {
                          Report(ex);
                      }
                  }), 141, 416, 125, 40).IsEnabled = list.Count > 0;
                var loop = UI.At(right, UI.Btn("用此宏循环", () => ShowLocal(list)), 274, 416, 101, 40);
                loop.IsEnabled = list.Count > 0;
                loop.ToolTip = "复制这段动作到本机规则，在这台电脑上设置循环";
                UI.At(right, UI.Btn("重复与复制", () => {
                      if (MacroSequence(list).ShowDialog() == true)
                      {
                          message = "";
                          Draw();
                      }
                  }), 382, 416, 143, 40).IsEnabled = list.Count > 0;
                UI.At(right,
                      UI.Btn("管理绑定",
                             () => {
                                 if (MacroBindings().ShowDialog() == true)
                                 {
                                     message = "";
                                     Draw();
                                 }
                             },
                             UI.Teal, UI.Paper, null, "\uE765"),
                      538, 416, 161, 40)
                    .IsEnabled = list.Count > 0 || bindings.Count > 0;
            }
            catch (InvalidDataException ex)
            {
                UI.At(right, UI.Text(ex.Message, 15, UI.Ink), 28, 30);
            }
        }

        internal Window MacroEditor(List<Stroke> initial, Action<List<Stroke>> localSave = null, Window parent = null)
        {
            var c = new Canvas();
            bool local = localSave != null;
            string heading = local ? "本机宏" : "宏 " + (macroSlot + 1) + "    ·    " + Mapping.Modes[mode];
            var dialog = UI.Dialog(parent ?? this, heading + " · 录制与编辑", c, 870, 584);
            var list = initial.Select(x => new Stroke(x.Key, x.Down, x.Delay)).ToList();
            int capacity = local ? 496
                                 : 496 - Enumerable.Range(0, 32)
                                             .Where(i => i != macroSlot)
                                             .Sum(i => Macros.Get(draft, mode, i).Count);
            var watch = new Stopwatch();
            MacroTake take = null;
            bool recording = false;
            var title = UI.At(c, UI.Text(heading, 23, UI.Ink, true), 24, 19);
            var tip = UI.At(c, UI.Text("仅在此窗口录制，失焦自动停止。请勿输入密码。", 14, UI.Muted), 25, 63, 808);
            var controls = UI.At(c, new Canvas(), 0, 95, 870, 478);
            var box = UI.At(controls,
                            new ListBox { FontSize = 16, Padding = new Thickness(6), BorderBrush = UI.B(UI.Line) },
                            24, 0, 422, 376);
            var codes = Mapping.Labels.Keys.Where(Macros.IsKey).OrderBy(k => k).ToArray();
            var key = UI.At(controls, Choice(codes.Select(k => Mapping.Label(k, k >= 224 ? mode * 4 : 4)), 0), 470,
                            37, 221, 40);
            var action = UI.At(controls, Choice(new[] { "按下", "释放", "按下并释放" }, 2), 699, 37, 146, 40);
            UI.At(controls, UI.Text("按键或鼠标动作", 16, UI.Ink, true), 470, 0);
            UI.At(controls, UI.Text("动作后 (ms)", 14, UI.Muted), 470, 102);
            var delay =
                UI.At(controls,
                      new TextBox { Text = "50", FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center,
                                    Padding = new Thickness(8, 0, 0, 0) },
                      564, 94, 105, 39);
            Func<int> duration = () =>
            {
                int value;
                if (!int.TryParse(delay.Text, out value) || value < 0 || value > 65535)
                    throw new InvalidDataException("延时应为 0–65535 毫秒。");
                return value;
            };
            Action<int> show = index =>
            {
                box.ItemsSource = null;
                box.ItemsSource = list.Select(item => item.Description(mode)).ToArray();
                if (index >= 0 && index < list.Count)
                {
                    box.SelectedIndex = index;
                    box.ScrollIntoView(box.SelectedItem);
                }
                title.Text = heading + "    /    " + list.Count + " 个动作";
            };
            box.SelectionChanged += delegate
            {
                if (box.SelectedIndex < 0 || recording)
                    return;
                var entry = list[box.SelectedIndex];
                key.SelectedIndex = Array.IndexOf(codes, entry.Key);
                action.SelectedIndex = entry.Down ? 0 : 1;
                delay.Text = entry.Delay.ToString();
            };
            Action<Action> safe = op =>
            {
                try
                {
                    op();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(dialog, ex.Message, "宏编辑");
                }
            };
            Action<bool> insert = replace => safe(() => {
                int i = box.SelectedIndex;
                if (replace && i < 0)
                    return;
                int k = codes[key.SelectedIndex], a = action.SelectedIndex, ms = duration();
                if (list.Count + (a == 2 ? 2 : 1) - (replace ? 1 : 0) > capacity)
                    throw new InvalidDataException("动作数超出剩余容量。");
                if (replace)
                    list.RemoveAt(i);
                else
                    i = i < 0 ? list.Count : i + 1;
                list.Insert(i, new Stroke(k, a != 1, ms));
                if (a == 2)
                    list.Insert(++i, new Stroke(k, false, ms));
                show(i);
            });
            UI.At(controls, UI.Btn("统一所有延时", () => safe(() => {
                                                       int ms = duration();
                                                       foreach (var x in list)
                                                           x.Delay = ms;
                                                       show(-1);
                                                   })),
                  681, 94, 164, 39);
            UI.At(controls, UI.Btn("插入动作", () => insert(false), UI.Ink, UI.Paper, null), 470, 156, 181, 41);
            UI.At(controls, UI.Btn("替换所选", () => insert(true)), 661, 156, 184, 41);
            for (int j = 0; j < 3; j++)
            {
                int delta = j - 1;
                UI.At(controls,
                      UI.Btn(new[] { "上移", "删除", "下移" }[j],
                             () => {
                                 int i = box.SelectedIndex;
                                 if (i < 0 || i + delta < 0 || i + delta >= list.Count)
                                     return;
                                 var old = list[i];
                                 list.RemoveAt(i);
                                 if (delta != 0)
                                     list.Insert(i + delta, old);
                                 show(Math.Min(i + delta, list.Count - 1));
                             }),
                      470 + 128 * j, 211, 119, 39);
            }
            UI.At(controls,
                  UI.Btn("导入 JSON", () => safe(() => {
                                          var of = new OpenFileDialog { Filter = "宏文件 (*.json)|*.json" };
                                          if (of.ShowDialog(dialog) != true)
                                              return;
                                          var imported = Recording.Open(of.FileName);
                                          if (imported.Count > capacity)
                                              throw new InvalidDataException("该宏超出剩余容量，仍保留原列表。");
                                          list = imported;
                                          show(-1);
                                      })),
                  470, 271, 181, 40);
            UI.At(controls, UI.Btn("清空列表", () => {
                list.Clear();
                show(-1);
            }), 661, 271, 184, 40);
            UI.At(controls, UI.Text("录制追加到末尾。当前宏最多可存 " + capacity + " 个动作。", 14, UI.Muted), 470,
                  344);
            UI.At(controls, UI.Text("录制间隔", 15, UI.Ink, true), 24, 422);
            var timing = UI.At(controls, Choice(new[] { "实时间隔", "固定间隔", "无间隔" }, 0), 111, 412, 151, 42);
            var msBox = UI.At(controls,
                              new TextBox { Text = "50", IsEnabled = false, FontSize = 15,
                                            VerticalContentAlignment = VerticalAlignment.Center,
                                            Padding = new Thickness(8, 0, 0, 0) },
                              274, 412, 112, 42);
            UI.At(controls, UI.Text("ms", 14, UI.Muted), 397, 423);
            timing.SelectionChanged += delegate
            {
                msBox.IsEnabled = timing.SelectedIndex == 1;
            };
            UI.At(controls, UI.Btn("取消", () => dialog.DialogResult = false), 539, 412, 119, 43).IsCancel = true;
            UI.At(controls,
                  UI.Btn(local ? "使用此序列" : "加入草稿",
                         () => safe(() => {
                             if (local)
                             {
                                 if (list.Count == 0)
                                     throw new InvalidDataException("请先添加动作。");
                                 Macros.Check(list);
                                 localSave(list);
                                 dialog.DialogResult = true;
                                 return;
                             }
                             if (list.Count == 0 && Bound(macroSlot).Count != 0)
                                 throw new InvalidDataException("请先解除该宏的键位绑定。");
                             Macros.Put(draft, mode, macroSlot, list);
                             dialog.DialogResult = true;
                         }),
                         UI.Teal, UI.Paper, null),
                  671, 412, 174, 43);
            Button start = null, stop = null;
            var pad = UI.At(c, UI.Box(UI.Ink, 14), 469, 95, 377, 372);
            pad.Visibility = Visibility.Collapsed;
            var padLabel =
                UI.Text("鼠标录制区\n\n在这里点击鼠标或滚动滚轮\n其他位置的点击不会录入", 16, UI.Mint, true);
            padLabel.TextAlignment = TextAlignment.Center;
            pad.Child = padLabel;
            InputMethod.SetIsInputMethodEnabled(pad, false);
            Action finish = () =>
            {
                if (!recording)
                    return;
                recording = false;
                watch.Stop();
                take.Finish(watch.ElapsedMilliseconds);
                pad.ReleaseMouseCapture();
                pad.Visibility = Visibility.Collapsed;
                controls.IsEnabled = true;
                start.Visibility = Visibility.Visible;
                stop.Visibility = Visibility.Collapsed;
                tip.Text = "录制已停止。检查按下和释放的顺序，选择动作可以修改延时。";
                show(list.Count - 1);
            };
            start = UI.At(c, UI.Btn("开始录制", () => {
                int interval = timing.SelectedIndex == 2 ? 0 : -1;
                if (timing.SelectedIndex == 1 &&
                    (!int.TryParse(msBox.Text, out interval) || interval < 0 || interval > 65535))
                {
                    tip.Text = "请输入 0–65535 毫秒的固定间隔。";
                    return;
                }
                take = new MacroTake(list, capacity, interval);
                if (take.Full)
                {
                    tip.Text = "剩余空间不足。";
                    return;
                }
                tip.Text = "● 正在追加录制    用鼠标点击“停止录制”，切换窗口会自动结束。";
                start.Visibility = Visibility.Collapsed;
                stop.Visibility = Visibility.Visible;
                controls.IsEnabled = false;
                pad.Visibility = Visibility.Visible;
                stop.Focus();
                recording = true;
                watch.Restart();
            }, UI.Teal, UI.Paper, null, "\uE7C8"), 689, 18, 155, 42);
            stop = UI.At(c, UI.Btn("停止录制", finish, "#AA3A20", UI.Paper, null), 689, 18, 155, 42);
            InputMethod.SetIsInputMethodEnabled(stop, false);
            stop.Visibility = Visibility.Collapsed;
            Action<int, bool> record = (k, down) =>
            {
                if (!recording)
                    return;
                if (!take.Record(k, down, watch.ElapsedMilliseconds))
                    return;
                if (list.Count == capacity)
                {
                    finish();
                    tip.Text = "本组宏空间已满，录制已停止。";
                    return;
                }
                show(list.Count - 1);
            };
            Action<KeyEventArgs, bool> capture = (e, down) =>
            {
                if (!recording)
                    return;
                e.Handled = true;
                record(Recording.Code(e.Key == Key.System         ? e.SystemKey
                                      : e.Key == Key.ImeProcessed ? e.ImeProcessedKey
                                                                  : e.Key),
                       down);
            };
            Func<MouseButton, int> button = m => m == MouseButton.Left       ? 209
                                                 : m == MouseButton.Right    ? 210
                                                 : m == MouseButton.Middle   ? 211
                                                 : m == MouseButton.XButton1 ? 212
                                                                             : 213;
            pad.MouseDown += (s, e) =>
            {
                e.Handled = true;
                Mouse.Capture(pad);
                record(button(e.ChangedButton), true);
            };
            pad.MouseUp += (s, e) =>
            {
                e.Handled = true;
                record(button(e.ChangedButton), false);
                pad.ReleaseMouseCapture();
            };
            pad.MouseWheel += (s, e) =>
            {
                e.Handled = true;
                int k = e.Delta > 0 ? 217 : 218;
                record(k, true);
                record(k, false);
            };
            dialog.PreviewKeyDown += (s, e) => capture(e, true);
            dialog.PreviewKeyUp += (s, e) => capture(e, false);
            dialog.Deactivated += delegate
            {
                finish();
            };
            dialog.Closed += delegate
            {
                recording = false;
                watch.Stop();
            };
            show(-1);
            return dialog;
        }
    }
}
