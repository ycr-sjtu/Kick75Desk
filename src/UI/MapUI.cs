using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Collections.Generic;
using System.Windows.Automation;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal MapCheck map;
        MapInput rawMap;
        bool filterMap;
        int returnPage;
        Action updateMap;

        internal void StartMap()
        {
            returnPage = page;
            page = 0;
            map = new MapCheck(board);
            SetMapSource(true);
            Draw();
        }

        void SetMapSource(bool kick)
        {
            if (rawMap != null)
            {
                rawMap.Dispose();
                rawMap = null;
            }
            filterMap = kick;
            if (kick && IsVisible)
            {
                try
                {
                    rawMap = new MapInput(this, (k, d) => MapEvent(k, d, Environment.TickCount, false));
                }
                catch (Exception)
                {
                    filterMap = false;
                    map.Note = "设备筛选不可用，正在接收全部键盘";
                }
            }
        }

        internal void LeaveMap()
        {
            if (map == null)
                return;
            if (rawMap != null)
            {
                rawMap.Dispose();
                rawMap = null;
            }
            map = null;
            updateMap = null;
            page = returnPage;
        }

        void ResumeMap()
        {
            map.Resume(k => {
                int vk = NativeOutput.Vk(k);
                return vk != 0 && (NativeOutput.GetAsyncKeyState(vk) & 0x8000) != 0;
            });
        }

        internal void RefreshMap()
        {
            if (updateMap != null)
                updateMap();
        }

        internal void MapEvent(int code, bool down, int when, bool repeat)
        {
            if (map == null || map.Paused || IsVisible && (!IsActive || !IsEnabled))
                return;
            if (map.Input(code, down, when, repeat))
                RefreshMap();
        }

        void MapPreview(KeyEventArgs e, bool down)
        {
            if (map == null || map.Paused || !IsActive || !IsEnabled)
                return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            // Media keys can be delivered outside the raw keyboard collection.
            int code = MapCheck.FromKey(key);
            if (!filterMap || code >= 168 && code <= 174)
                MapEvent(code, down, e.Timestamp, e.IsRepeat);
        }

        void DrawMapFooter(Canvas f)
        {
            string fn = map.FnCheck ? "按 Fn + Del 验证 Fn" : "Fn 没有独立输出，请检查 Fn + Del 映射";
            string note = map.Hardware.Mode == 0 ? "Mac 模式   ·   F 区请按住 Fn 测试" : "测试期间请勿输入私密内容";
            UI.At(f, UI.Text(fn, 15, UI.Ink, true), 36, 13, 462);
            UI.At(f, UI.Text(note + "。系统快捷键可能会切走焦点。", 13, UI.Muted), 36, 41, 522);
            UI.At(f, UI.Text("输入来源", 14, UI.Muted), 565, 29);
            UI.Segments(f, 635, 19, 217, new[] { "Kick75", "全部键盘" }, filterMap ? 0 : 1, i => {
                if ((i == 0) == filterMap)
                    return;
                map.Blur();
                map.Note = "已切换输入来源";
                SetMapSource(i == 0);
                ResumeMap();
                Draw();
            }, 41);
            UI.At(f, UI.Btn("本次统计", () => StatsWindow(map.Counts).ShowDialog()), 869, 18, 155, 43);
        }

        void DrawMap()
        {
            var test = map;
            var heading = UI.At(body, UI.Text("按键测试", 21, UI.Ink, true), 0, 3, 109);
            var progress = UI.At(body, UI.Text("", 16, UI.Teal, true), 113, 9, 145);
            UI.At(body, UI.Box("#D7E5E2", 5), 248, 16, 200, 10);
            var bar = UI.At(body, UI.Box(UI.Teal, 5), 248, 16, 200, 10);
            var left = UI.At(body, UI.Text("", 14, UI.Muted), 465, 10, 103);
            UI.At(body, UI.Btn("未测清单", () => RemainingWindow(test).ShowDialog()), 566, 0, 113, 42);
            UI.At(body, UI.Btn("清空", () => {
                test.Reset();
                RefreshMap();
            }), 687, 0, 76, 42);
            UI.At(body, UI.Btn("结束测试", () => {
                LeaveMap();
                Draw();
            }, UI.Teal, UI.Paper, null, "\uE73E"), 849, 0, 139, 42);
            var pause = UI.At(body, UI.Btn("暂停", () => {
                test.Paused = !test.Paused;
                if (test.Paused)
                    test.Blur();
                else
                    ResumeMap();
                RefreshMap();
            }), 771, 0, 70, 42);
            var stage = KeyFrame();
            stage.Focusable = true;
            InputMethod.SetIsInputMethodEnabled(stage, false);
            stage.Loaded += delegate
            {
                if (map == test)
                    stage.Focus();
            };
            stage.MouseDown += delegate
            {
                stage.Focus();
            };
            var tiles = new Dictionary<int, Action<int>>();
            foreach (var key in Layout())
            {
                int p = key.Item1;
                bool knob = p == 74;
                double w = key.Item4 * 58 - 4;
                var face = new Grid { Width = w, Height = 54 };
                var bottom = UI.Box("#64787D", knob ? 28 : 8);
                var top = UI.Box("#E1E9E8", knob ? 26 : 7);
                top.Margin = new Thickness(1, 0, 1, 5);
                face.Children.Add(bottom);
                face.Children.Add(top);
                string name = test.Name(p), text = knob ? "旋钮" : name;
                if (p == 86)
                    text = "Fn";
                var label = UI.Text(text, text.Length == 1 ? 17 : 14, UI.Ink, true);
                face.Children.Add(new Viewbox { Child = label, StretchDirection = StretchDirection.DownOnly,
                                                Margin = new Thickness(5, 6, 5, 10) });
                var check = UI.Glyph("\uE73E", 10, UI.Paper);
                check.HorizontalAlignment = HorizontalAlignment.Right;
                check.VerticalAlignment = VerticalAlignment.Top;
                check.Margin = new Thickness(0, knob ? 5 : 3, knob ? 10 : 4, 0);
                face.Children.Add(check);
                var tile = UI.Btn("", () => {
                    stage.Focus();
                    if (test.Confirm(p))
                        RefreshMap();
                }, "#00000000", UI.Ink, null);
                tile.Focusable = false;
                tile.Content = face;
                tile.Cursor = Cursors.Arrow;
                string output =
                    p == 86 ? (test.FnCheck ? "Fn + Del → Ins" : "键盘内部切层") : Mapping.Label(test.Code(p), 4);
                tile.ToolTip = name + "   →   " + output;
                AutomationProperties.SetAutomationId(tile, "MapKey" + p);
                int last = -1;
                tiles[p] = state =>
                {
                    if (state == last)
                        return;
                    last = state;
                    bool down = state == 2, done = state == 1, candidate = state == 3;
                    top.Background = UI.B(down ? "#FF853B" : candidate ? "#FFE19B" : done ? "#087B66" : "#E5EBEA");
                    bottom.Background = UI.B(down ? "#C15017" : candidate ? "#B78323" : done ? "#045341" : "#8FA1A5");
                    label.Foreground = UI.B(done ? UI.Paper : UI.Ink);
                    check.Visibility = done ? Visibility.Visible : Visibility.Hidden;
                    face.RenderTransform = down ? new TranslateTransform(0, 3) : null;
                    tile.Cursor = candidate ? Cursors.Hand : Cursors.Arrow;
                    AutomationProperties.SetName(tile,
                                                 name + " · " + new[] { "未测", "已测试", "按下", "待确认" }[state]);
                };
                UI.At(stage, tile, 25 + key.Item2 * 58, 20 + key.Item3 * 58, w, 54);
            }
            var info = UI.At(body, UI.Text("", 15, UI.Ink, true), 0, 490, 616);
            var chord = UI.At(body, UI.Text("", 14, UI.Muted), 0, 520, 630);
            if (test.FactoryOnly)
            {
                UI.At(body, UI.Text("出厂布局", 14, UI.Muted), 656, 510);
                UI.Segments(body, 742, 499, 246, new[] { "Windows", "Mac" }, 1 - test.Hardware.Mode, i => {
                    if (1 - i == test.Hardware.Mode)
                        return;
                    map = new MapCheck(null, 1 - i);
                    Draw();
                });
            }
            else
            {
                string[] caption = { "未测", "按下", "已测" };
                string[] ink = { "#DCE5E4", "#FF853B", "#087B66" };
                for (int j = 0; j < 3; j++)
                {
                    UI.At(body, UI.Box(ink[j], 5, j == 0 ? "#94A4A8" : null), 690 + 99 * j, 508, 18, 18);
                    UI.At(body, UI.Text(caption[j], 14, UI.Muted), 717 + 99 * j, 505, 63);
                }
            }
            updateMap = () =>
            {
                bool inactive = IsVisible && !IsActive;
                heading.Text = inactive || test.Paused ? "已暂停" : "按键测试";
                pause.Content = UI.Text(test.Paused ? "继续" : "暂停", 14, UI.Ink, true);
                int n = test.Passed;
                progress.Text = "已测 " + n + " / " + ByLed.Length;
                bar.Width = 200.0 * n / ByLed.Length;
                left.Text = n == ByLed.Length ? "全部完成" : "剩余 " + (ByLed.Length - n) + " 键";
                foreach (var entry in tiles)
                {
                    int p = entry.Key;
                    entry.Value(test.Down.Contains(p)      ? 2
                                : test.Pending.Contains(p) ? 3
                                : test.Done.Contains(p)    ? 1
                                                           : 0);
                }
                var held = Layout().Where(t => test.Down.Contains(t.Item1)).Select(t => test.Name(t.Item1)).ToArray();
                info.Text = test.Paused               ? "测试已暂停，点「继续」恢复"
                            : inactive                ? "切回本窗口继续测试"
                            : test.Pending.Length > 0 ? "键值重复，请点击实际按下的黄色键帽"
                            : held.Length > 0         ? "按下    " + string.Join(" + ", held)
                                                      : test.Note;
                info.ToolTip = info.Text;
                chord.Text = (test.FactoryOnly ? "参考出厂"
                              : online         ? "已读取"
                                               : "快照") +
                             " " + Mapping.Modes[test.Hardware.Mode] + "   ·   同时按下最多 " + test.Peak +
                             " 键   ·   旋钮按压" + (test.Done.Contains(74) ? "已测" : "单独计数");
            };
            RefreshMap();
        }

        internal Window RemainingWindow(MapCheck test)
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "未测清单", c, 815, 474);
            var all = test.Remaining;
            UI.At(c, UI.Text("还剩 " + all.Length + " 个键位", 22, UI.Ink, true), 24, 19);
            UI.At(c, UI.Text("按键盘上的行排列。仅计入完整收到按下和松开的键位。", 14, UI.Muted), 25, 62, 745);
            var rows = Layout().Where(k => k.Item1 != 74).GroupBy(k => (int)k.Item3).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                var missing = rows[i].Where(k => all.Contains(k.Item1)).Select(k => test.Name(k.Item1)).ToArray();
                int y = 110 + i * 46;
                UI.At(c, UI.Box(UI.Paper, 7), 24, y, 765, 40);
                UI.At(c, UI.Text("第 " + (i + 1) + " 行", 14, UI.Muted, true), 39, y + 9);
                var line = UI.At(c,
                                 UI.Text(missing.Length == 0 ? "已测完" : string.Join("    ", missing), 14,
                                         missing.Length == 0 ? UI.Teal : UI.Ink, true),
                                 121, y + 9, 650);
                line.ToolTip = line.Text;
            }
            UI.At(c,
                  UI.Text((test.FnCheck ? "Fn 请按 Fn + Del。" : "Fn 不单独上报。") + "旋钮按压另计，" +
                              (test.Done.Contains(74) ? "已测试。" : "尚未测试。"),
                          14, UI.Muted),
                  25, 410, 572);
            UI.At(c, UI.Btn("返回测试", () => w.Close(), UI.Teal, UI.Paper, null), 638, 398, 151, 44).IsCancel = true;
            return w;
        }
    }
}
