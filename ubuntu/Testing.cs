namespace KickDesk
{
    internal partial class Desktop
    {
        void DrawMap()
        {
            var test = map;
            var heading = UI.At(body, UI.Text("按键测试", 21, UI.Ink, true), 0, 3, 109);
            var progress = UI.At(body, UI.Text("", 16, UI.Teal, true), 113, 9, 145);
            UI.At(body, UI.Box("#D7E5E2", 5), 248, 16, 200, 10);
            var bar = UI.At(body, UI.Box(UI.Teal, 5), 248, 16, 200, 10);
            var left = UI.At(body, UI.Text("", 14, UI.Muted), 465, 10, 103);
            UI.At(body, UI.Btn("未测清单", async () => await RemainingWindow(test).ShowDialog(this)), 566, 0, 113, 42);
            UI.At(body, UI.Btn("清空", () => {
                test.Reset();
                test.Resume(_ => false);
                refreshMap?.Invoke();
            }), 687, 0, 76, 42);
            UI.At(body, UI.Btn("结束测试", () => {
                map = null; refreshMap = null;
                Draw();
            }, UI.Teal, UI.Paper, null, "\uE73E"), 849, 0, 139, 42);
            var pause = UI.At(body, UI.Btn("暂停", () => {
                test.Paused = !test.Paused;
                if (test.Paused)
                    test.Blur();
                else
                    test.Resume(_ => false);
                refreshMap?.Invoke();
            }), 771, 0, 70, 42);
            var stage = KeyFrame();
            stage.Focusable = true;
            stage.Loaded += delegate
            {
                if (map == test)
                    stage.Focus();
            };
            stage.PointerPressed += delegate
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
                        refreshMap?.Invoke();
                }, "#00000000", UI.Ink, null);
                tile.Focusable = false;
                tile.Padding = new Thickness(0);
                tile.Content = face;
                string output =
                    p == 86 ? (test.FnCheck ? "Fn + Del → Ins" : "键盘内部切层") : Mapping.Label(test.Code(p), 4);
                UI.Tip(tile, name + "   →   " + output);
                Avalonia.Automation.AutomationProperties.SetAutomationId(tile, "MapKey" + p);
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
                    check.IsVisible = done;
                    face.RenderTransform = down ? new TranslateTransform(0, 3) : null;
                    tile.Cursor = new Cursor(candidate ? StandardCursorType.Hand : StandardCursorType.Arrow);
                    Avalonia.Automation.AutomationProperties.SetName(tile,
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
                    mode = 1 - i;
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
            refreshMap = () =>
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
                UI.Tip(info, info.Text);
                chord.Text = (test.FactoryOnly ? "参考出厂"
                              : online         ? "已读取"
                                               : "快照") +
                             " " + Mapping.Modes[test.Hardware.Mode] + "   ·   同时按下最多 " + test.Peak +
                             " 键   ·   旋钮按压" + (test.Done.Contains(74) ? "已测" : "单独计数");
            };
            refreshMap?.Invoke();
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
                UI.Tip(line, line.Text);
            }
            UI.At(c,
                  UI.Text((test.FnCheck ? "Fn 请按 Fn + Del。" : "Fn 不单独上报。") + "旋钮按压另计，" +
                              (test.Done.Contains(74) ? "已测试。" : "尚未测试。"),
                          14, UI.Muted),
                  25, 410, 572);
            UI.At(c, UI.Btn("返回测试", () => w.Close(), UI.Teal, UI.Paper, null), 638, 398, 151, 44).IsCancel = true;
            return w;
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
                    UI.Tip(UI.At(line,
                          UI.Text(labels[i], 14,
                                  header                       ? UI.Muted
                                  : i == 3 && labels[i] != "0" ? "#B34927"
                                                               : UI.Ink,
                                  !header && i == 0),
                          x[i], 10, x[i + 1] - x[i] - 4), labels[i]);
            };
            row(area, new[] { "按键输出", "按下", "释放", "未配对", "最短 ms", "平均 ms", "最长 ms" }, true);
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
