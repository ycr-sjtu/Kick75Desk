using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;

namespace KickDesk
{
    internal partial class Desktop
    {
        List<LocalRule> localRules = new List<LocalRule>();
        bool rulesDirty;
        string ble = "", radio = "";

        void DrawWireless()
        {
            UI.Head(body, "无线与本机控制",
                    "本机规则适用于有线、2.4G 和蓝牙。" + (online ? "可在「备份」中导出设备快照，供离线编辑。"
                                                                  : "要离线编辑键盘配置，请在「备份」中打开快照。"));
            var left = UI.Card(body, 0, 100, 482, 275);
            var right = UI.Card(body, 502, 100, 486, 275);
            UI.At(left, UI.Text("本机改键与无限循环", 20, UI.Ink, true), 23, 22);
            UI.At(left, UI.Text("仅在这台电脑上生效，日常改键可直接用「键位」。", 15, UI.Muted), 23, 69, 438);
            UI.At(left, UI.Text("例如，可设置按住 F9 循环播放宏，松开即停。", 15, UI.Muted), 23, 103, 438);
            UI.At(left, UI.Text("紧急停止     Ctrl + Alt + F11", 16, UI.Teal, true), 23, 154, 438);
            UI.At(left, UI.Btn("管理本机规则", () => ShowLocal(null), UI.Teal, UI.Paper, null, "\uE768"), 23, 207,
                  194, 44);
            UI.At(left, UI.Text("退出规则窗口即停用", 14, UI.Muted), 235, 218, 232);
            UI.At(right, UI.Text("切换无线通道", 20, UI.Ink, true), 23, 22);
            UI.At(right, UI.Text("将键盘拨到无线模式，短按对应组合键。", 15, UI.Muted), 23, 69, 442);
            UI.At(right, UI.Text("2.4G 接收器", 16, UI.Ink, true), 23, 129);
            UI.At(right, UI.Text("Fn + 4", 16, UI.Teal, true), 253, 129);
            UI.At(right, UI.Box(UI.Line, 0), 23, 176, 438, 1);
            UI.At(right, UI.Text("蓝牙通道 1、2、3", 16, UI.Ink, true), 23, 204);
            UI.At(right, UI.Text("Fn + 1  /  2  /  3", 16, UI.Teal, true), 253, 204);
            var status = UI.Card(body, 0, 392, 988, 148, UI.Ink);
            UI.At(status, UI.Text("2.4G 接收器", 14, UI.Mint, true), 23, 19);
            UI.At(status, UI.Text("蓝牙配对及上次电量", 14, UI.Mint, true), 393, 19);
            var dongle = UI.At(status, UI.Text("", 17, UI.Paper, true), 23, 49, 340);
            var battery = UI.At(status, UI.Text("", 17, UI.Paper, true), 393, 49, 393);
            Action refresh = () =>
            {
                if (receiver)
                {
                    try
                    {
                        radio = "Kick75 IO Dongle   /   " + Hid.ReceiverVersion();
                    }
                    catch (Exception e)
                    {
                        radio = e.Message;
                    }
                }
                else
                    radio = "未检测到接收器";
                try
                {
                    ble = BluetoothInfo.Read();
                    batteryInfo = Battery.Read();
                    RefreshBattery();
                }
                catch
                {
                    ble = "暂时无法获取蓝牙电量";
                }
                dongle.Text = radio;
                dongle.ToolTip = radio;
                battery.Text = ble;
                battery.ToolTip = ble;
            };
            dongle.Text = receiver ? string.IsNullOrEmpty(radio) ? "已插入接收器" : radio : "未检测到接收器";
            battery.Text = string.IsNullOrEmpty(ble) ? "点右侧按钮读取" : ble;
            UI.At(status, UI.Btn("读取无线状态", refresh, UI.Mint, UI.Ink, null), 793, 32, 170, 44);
            UI.At(status,
                  UI.Text("使用 2.4G 打字后，右上角会从「接收器已插入」切换为「2.4G 无线」。读写板载配置需要 USB。", 14,
                          "#BFD3D0"),
                  23, 101, 947);
        }

        void ShowLocal(List<Stroke> initial)
        {
            LocalWindow(initial).ShowDialog();
        }

        internal Window LocalWindow(List<Stroke> initial)
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "Kick75 Desk   ·   本机改键与循环", c, 946, 651);
            w.ResizeMode = ResizeMode.CanMinimize;
            w.ShowInTaskbar = true;
            UI.At(c, UI.Text("本机改键与循环", 24, UI.Ink, true), 24, 17);
            UI.At(
                c,
                UI.Text("启用后，所选热键对这台电脑的所有键盘生效。最小化可继续运行，关闭此窗即停用。", 14, UI.Muted),
                25, 62, 908);
            var cards = UI.At(c, new Canvas(), 23, 104, 901, 417);
            var left = UI.Card(cards, 0, 0, 330, 417);
            var right = UI.Card(cards, 346, 0, 555, 417);
            UI.At(left, UI.Text("本机规则", 18, UI.Ink, true), 17, 15);
            var list =
                UI.At(left, new ListBox { FontSize = 14, Padding = new Thickness(5), BorderBrush = UI.B(UI.Line) },
                      17, 60, 296, 226);
            var state = UI.At(c, UI.Text("尚未启用   ·   请先添加规则", 15, UI.Ink, true), 25, 538, 892);
            UI.At(c, UI.Text("切换目标窗口会停止播放。紧急停止用 Ctrl + Alt + F11。", 14, UI.Teal, true), 25, 594,
                  553);
            var triggers = LocalRule.Keys;
            UI.At(right, UI.Text("触发键", 14, UI.Muted), 19, 16);
            UI.At(right, UI.Text("播放方式", 14, UI.Muted), 177, 16);
            UI.At(right, UI.Text("轮间等待（ms）", 14, UI.Muted), 363, 16);
            var key = UI.At(right, Choice(triggers.Select(k => Mapping.Label(k, 4)), 7), 19, 45, 145, 39);
            var style = UI.At(right, Choice(LocalRule.Styles, initial == null ? 0 : 1), 177, 45, 170, 39);
            var gap =
                UI.At(right,
                      new TextBox { Text = "200", FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center,
                                    Padding = new Thickness(9, 0, 0, 0) },
                      363, 45, 172, 39);
            gap.IsEnabled = style.SelectedIndex != 0;
            style.SelectionChanged += delegate
            {
                gap.IsEnabled = style.SelectedIndex != 0;
            };
            var outputCodes = Mapping.Labels.Keys.Where(k => Macros.IsKey(k) && k != 68).OrderBy(k => k).ToArray();
            var output =
                UI.At(right, Choice(outputCodes.Select(k => Mapping.Label(k, 4)), Array.IndexOf(outputCodes, 107)),
                      19, 104, 162, 40);
            var detail =
                UI.At(right, new ListBox { FontSize = 14, Padding = new Thickness(7), BorderBrush = UI.B(UI.Line) },
                      19, 162, 515, 153);
            List<Stroke> events = initial == null ? new List<Stroke>() : initial.ToList();
            Action preview = () =>
            {
                detail.ItemsSource =
                    events.Select((v, i) => (i + 1).ToString("D2") + "    " + v.Description(1)).ToArray();
            };
            Action change = () =>
            {
                list.SelectedIndex = -1;
                preview();
                state.Text = "请点「加入规则」保存到左侧列表，启用前核对所有动作。";
            };
            UI.At(right, UI.Btn("使用单键", () => {
                int k = outputCodes[output.SelectedIndex];
                events = new List<Stroke> { new Stroke(k, true, 50), new Stroke(k, false, 10) };
                change();
            }), 191, 104, 127, 40);
            UI.At(right, UI.Btn("录制、编辑或导入宏", () => {
                if (MacroEditor(events, l => events = l, w).ShowDialog() == true)
                    change();
            }, UI.Mint, UI.Ink, null), 328, 104, 206, 40);
            UI.At(right, UI.Text("轮间等待替代最后一个动作的延时。范围 20–65535 毫秒。", 13, UI.Muted), 19, 323, 515);
            UI.At(right, UI.Btn("加入规则", () => {
                try
                {
                    int delay = 200;
                    if (style.SelectedIndex != 0 && !int.TryParse(gap.Text, out delay))
                        throw new InvalidDataException("请输入有效的轮间等待。");
                    var rule = new LocalRule(triggers[key.SelectedIndex], style.SelectedIndex, delay, events);
                    var next = localRules.ToList();
                    int at = next.FindIndex(r => r.Trigger == rule.Trigger);
                    if (at < 0)
                    {
                        at = next.Count;
                        next.Add(rule);
                    }
                    else
                    {
                        if (MessageBox.Show(w, "替换 " + Mapping.Label(rule.Trigger, 4) + " 的现有规则？", "本机规则",
                                            MessageBoxButton.YesNo, MessageBoxImage.Question,
                                            MessageBoxResult.No) != MessageBoxResult.Yes)
                            return;
                        next[at] = rule;
                    }
                    LocalRule.Check(next);
                    localRules = next;
                    rulesDirty = true;
                    list.ItemsSource = localRules.Select(r => r.Summary()).ToArray();
                    list.SelectedIndex = at;
                    state.Text = "已加入列表   ·   点击「启用规则」后在目标窗口触发";
                }
                catch (Exception e)
                {
                    MessageBox.Show(w, e.Message);
                }
            }, UI.Ink, UI.Paper, null), 369, 359, 165, 40);
            UI.At(right, UI.Text("再次加入相同触发键时，会提示替换。", 13, UI.Muted), 19, 369, 341);
            list.SelectionChanged += delegate
            {
                if (list.SelectedIndex < 0 || list.SelectedIndex >= localRules.Count)
                    return;
                var rule = localRules[list.SelectedIndex];
                key.SelectedIndex = Array.IndexOf(triggers, rule.Trigger);
                gap.Text = rule.Gap.ToString();
                style.SelectedIndex = rule.Style;
                events = rule.Events.ToList();
                preview();
                if (events.Count == 2)
                    output.SelectedIndex = Array.IndexOf(outputCodes, events[0].Key);
            };
            Action populate = () =>
            {
                list.ItemsSource = localRules.Select(r => r.Summary()).ToArray();
                if (localRules.Count > 0)
                    list.SelectedIndex = 0;
            };
            UI.At(left, UI.Btn("移除所选", () => {
                int i = list.SelectedIndex;
                if (i < 0)
                    return;
                localRules.RemoveAt(i);
                rulesDirty = localRules.Count > 0;
                populate();
                state.Text = "已移除所选规则   ·   当前共 " + localRules.Count + " 条";
            }), 17, 298, 296, 39);
            UI.At(left, UI.Btn("打开方案", () => {
                var of = new OpenFileDialog { Filter = LocalFiles.Filter };
                if (of.ShowDialog(w) != true)
                    return;
                try
                {
                    var loaded = LocalFiles.Load(of.FileName);
                    if (rulesDirty &&
                        MessageBox.Show(w, "替换本次未导出的规则？", "打开方案", MessageBoxButton.YesNo,
                                        MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                        return;
                    localRules = loaded;
                    rulesDirty = false;
                    populate();
                    state.Text = "方案已载入，尚未启用。请逐条核对宏动作。";
                }
                catch (Exception e)
                {
                    MessageBox.Show(w, e.Message);
                }
            }), 17, 358, 141, 40);
            UI.At(left, UI.Btn("导出方案", () => {
                var sf = new SaveFileDialog { Filter = LocalFiles.Filter, FileName = "Kick75-本机规则.k75local" };
                if (localRules.Count == 0)
                {
                    MessageBox.Show(w, "请先加入规则。");
                    return;
                }
                if (sf.ShowDialog(w) != true)
                    return;
                try
                {
                    LocalFiles.Save(sf.FileName, localRules);
                    rulesDirty = false;
                    state.Text = "本机方案已导出，文件包含明文按键动作，请妥善保管。";
                }
                catch (Exception e)
                {
                    MessageBox.Show(w, e.Message);
                }
            }), 170, 358, 143, 40);
            LocalPlayer player = null;
            Button enable = null;
            Action disable = () =>
            {
                if (player != null)
                {
                    player.Dispose();
                    player = null;
                }
                cards.IsEnabled = true;
                enable.Content = UI.Text("启用规则", 15, UI.Paper, true);
            };
            UI.At(c, UI.Btn("停止播放", () => {
                if (player != null)
                    player.Stop("手动停止");
            }), 612, 579, 131, 45);
            enable = UI.At(c, UI.Btn("启用规则", () => {
                if (player != null)
                {
                    disable();
                    return;
                }
                try
                {
                    LocalRule.Check(localRules);
                    string shortList = string.Join("、", localRules.Select(r => Mapping.Label(r.Trigger, 4)));
                    if (MessageBox.Show(
                            w,
                            "将占用 " + shortList +
                                "，原键功能暂时不可用。\n只运行左侧列表中的规则。请确认所有动作均可信。\n在目标窗口按触发键开始，Ctrl + Alt + F11 停止。",
                            "启用本机规则", MessageBoxButton.OKCancel, MessageBoxImage.Question,
                            MessageBoxResult.Cancel) != MessageBoxResult.OK)
                        return;
                    IntPtr mine = new WindowInteropHelper(w).Handle, main = new WindowInteropHelper(this).Handle;
                    player = new LocalPlayer(w, s => state.Text = s, h => h != mine && h != main);
                    player.Enable(localRules);
                    cards.IsEnabled = false;
                    enable.Content = UI.Text("停用并释放热键", 15, UI.Paper, true);
                }
                catch (Exception e)
                {
                    disable();
                    MessageBox.Show(w, e.Message);
                }
            }, UI.Teal, UI.Paper, null), 756, 579, 166, 45);
            w.Closing += delegate
            {
                disable();
            };
            w.Activated += delegate
            {
                if (player != null && player.Active)
                    player.Stop("窗口改变，已停止");
            };
            populate();
            if (initial != null)
            {
                events = initial.ToList();
                style.SelectedIndex = 1;
                change();
            }
            else if (localRules.Count == 0)
                preview();
            else
                state.Text = "共 " + localRules.Count + " 条本机规则，尚未启用。修改后请点「加入规则」。";
            return w;
        }
    }
}
