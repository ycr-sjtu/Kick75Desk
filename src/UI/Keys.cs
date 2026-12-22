using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;

namespace KickDesk
{
    internal partial class Desktop
    {
        internal static IEnumerable<Tuple<int, double, double, double>> Layout()
        {
            for (int i = 0; i < 14; i++)
                yield return Tuple.Create(i, i + Math.Ceiling(i / 4.0) * 0.25, 0.0, 1.0);
            yield return Tuple.Create(74, 15.25, 0.0, 1.0);
            int[][] rows = { new[] { 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 },
                             new[] { 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44 },
                             new[] { 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 58, 59 },
                             new[] { 60, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73 },
                             new[] { 75, 76, 77, 81, 85, 86, 87, 88, 89 } };
            var sizes =
                new Dictionary<int, double> { { 28, 2 },    { 30, 1.5 },  { 43, 1.5 },  { 45, 1.75 }, { 58, 2.25 },
                                              { 60, 2.25 }, { 72, 1.75 }, { 75, 1.25 }, { 76, 1.25 }, { 77, 1.25 },
                                              { 81, 6.25 }, { 85, 1.25 }, { 86, 1.25 } };
            for (int j = 0; j < rows.Length; j++)
            {
                double x = 0;
                foreach (int p in rows[j])
                {
                    if (p == 29 || p == 44 || p == 59)
                        x = 15.25;
                    if (p == 73)
                        x = 14.25;
                    if (p == 87)
                        x = 13.25;
                    double w = sizes.ContainsKey(p) ? sizes[p] : 1;
                    yield return Tuple.Create(p, x, j + 1.24 + (p == 73 || p >= 87 ? .09 : 0), w);
                    x += w;
                }
            }
        }

        string Binding(int p)
        {
            return Mapping.Label(draft.Get(Current, p), Current);
        }

        bool Changed(int p)
        {
            return draft.Get(Current, p) != board.Source.Get(Current, p);
        }

        void DrawKeys()
        {
            ModeSelect(body, 0, 0);
            UI.Segments(body, 210, 0, 380, Mapping.Layers, layer, i => {
                layer = i;
                Draw();
            });
            for (int i = 0; i < 2; i++)
            {
                int p = i == 0 ? 91 : 90;
                string label = i == 0 ? "↺  逆时针" : "↻  顺时针";
                string value = Binding(p);
                if (value.Length > 10)
                    value = value.Substring(0, 9) + "…";
                var btn = UI.Btn(label + "   " + value, () => Pick(p), Changed(p) ? UI.Mint : UI.Paper, UI.Ink,
                                 UI.Line, null, 13);
                btn.ToolTip = Mapping.Position(board, p, mode) + "  ·  " + Binding(p);
                UI.At(body, btn, 616 + 190 * i, 0, 182, 40);
            }
            var stage = KeyFrame();
            UI.At(body, UI.Btn("按键测试", () => StartMap(), UI.Teal, UI.Paper, null, "\uE765"), 0, 501, 145, 42);
            var hint = UI.At(body, UI.Text("", 14, UI.Muted), 160, 513, 633);
            string help = mode == board.Mode ? "硬件为 " + Mapping.Modes[board.Mode] +
                                                   " 模式。切换系统请拨动键盘上的 Mac / Win 开关，再点右上角刷新。"
                                             : "仅在编辑 " + Mapping.Modes[mode] + " 配置，硬件仍为 " +
                                                   Mapping.Modes[board.Mode] + " 模式。切换请拨动键盘开关并刷新。";
            if (layer != 0)
                help = "带虚线的键沿用下层动作。点击键帽即可指定新动作。";
            else if (mode == 0 && board.Mode == 0)
                help = "Mac 空格两侧默认为 Cmd，在 Windows 中发出 Win。需要 Alt 请拨到 Win 并刷新。";
            if (!online)
                help = "离线编辑 " + Mapping.LayerName(Current) + "。接线后请核对草稿，即时改键请打开「无线」。";
            hint.Text = help;
            UI.At(body, UI.Btn("本层恢复出厂键位", ResetLayer, UI.Paper, UI.Muted, UI.Line, "\uE777"), 803, 502, 185,
                  41);
            DrawKeyButtons(stage, hint, help);
        }

        Canvas KeyFrame()
        {
            var stage = new Canvas();
            UI.At(body, UI.Box("#BAC4C3", 23), 3, 71, 982, 407);
            UI.At(body, UI.Box("#13272A", 23), 0, 62, 988, 410);
            UI.At(body, UI.Box("#344648", 22), 0, 62, 988, 403).Child = stage;
            UI.At(stage, UI.Box("#1D3033", 15), 14, 14, 960, 375);
            UI.At(stage, UI.Box("#5B7070", 3), 917, 282, 28, 6);
            UI.At(stage, UI.Box("#A5E6D7", 3), 918, 282, 26, 5);
            for (int i = 0; i < 4; i++)
            {
                double x = i % 2 == 0 ? 9 : 973, y = i < 2 ? 8 : 389;
                UI.At(stage, UI.Box("#203033", 3), x, y, 6, 6);
                UI.At(stage, UI.Box("#697B7B", 1), x + 1, y + 2, 4, 1);
            }
            return stage;
        }

        void DrawKeyButtons(Canvas stage, TextBlock hint, string help)
        {
            foreach (var key in Layout())
            {
                int p = key.Item1;
                double w = key.Item4 * 58 - 4;
                bool knob = p == 74, alt = p < 15 || p == 28 || p == 29 || p == 30 || p == 43 || p == 44 || p == 45 ||
                                           p == 59 || p == 60 || p == 72 || p >= 75 && p != 81;
                bool changed = Changed(p), transparent = draft.Get(Current, p) == 1;
                string color = changed          ? UI.Mint
                               : p == 0 || knob ? UI.Orange
                               : p == 58        ? "#FBD378"
                               : p == 81        ? "#BAE5DC"
                               : alt            ? "#B9C8CB"
                                                : "#F6F6EF";
                string rim = changed          ? "#5FAE9E"
                             : p == 0 || knob ? "#B04A32"
                             : p == 58        ? "#BC9144"
                             : p == 81        ? "#7EADA5"
                             : alt            ? "#84999C"
                                              : "#B0B9B7";
                var face = new Grid { Width = w, Height = 54 };
                var lower = UI.Box(rim, knob ? 28 : 8);
                var top = UI.Box(color, knob ? 26 : 7);
                top.Margin = new Thickness(1, 0, 1, 5);
                face.Children.Add(lower);
                face.Children.Add(top);
                if (knob)
                {
                    var inner = UI.Box("#FF885F", 22, "#DC5A35");
                    inner.Margin = new Thickness(5, 4, 5, 9);
                    face.Children.Add(inner);
                    var notch = UI.Box(UI.Ink, 1);
                    notch.Width = 3;
                    notch.Height = 8;
                    notch.VerticalAlignment = VerticalAlignment.Top;
                    notch.Margin = new Thickness(0, 3, 0, 0);
                    face.Children.Add(notch);
                }
                string text = Binding(p);
                if (transparent)
                {
                    int source = Current;
                    while (source > mode * 4 && draft.Get(source, p) == 1)
                        source = source % 4 >= 2 ? mode * 4 + 1 : mode * 4;
                    text = Mapping.Label(draft.Get(source, p), source);
                }
                if (text.StartsWith("0x"))
                    text = text.Substring(2);
                if (text == "播放/暂停")
                    text = "播放";
                if (text == "穿透")
                    text = "▽";
                if (text == "左Shift" || text == "右Shift")
                    text = "Shift";
                if (text == "左Ctrl")
                    text = "Ctrl";
                if (text == "左Alt" || text == "右Alt")
                    text = "Alt";
                if (text == "左Win")
                    text = "Win";
                if (text == "左Cmd" || text == "右Cmd")
                    text = "Cmd";
                if (text == "左Opt")
                    text = "Opt";
                if (text == "Space")
                    text = "—";
                var label = UI.Text(text, text.Length == 1 ? 17 : 14, transparent ? "#67797A" : UI.Ink, true);
                var fit = new Viewbox { Child = label, StretchDirection = StretchDirection.DownOnly,
                                        Margin = new Thickness(5, 4, 5, knob ? 5 : 9) };
                face.Children.Add(fit);
                if (transparent)
                {
                    var track = new Line { X1 = 0,
                                           X2 = 17,
                                           Y1 = 0,
                                           Y2 = 0,
                                           Stroke = UI.B(UI.Muted),
                                           StrokeDashArray = new DoubleCollection { 2, 2 },
                                           HorizontalAlignment = HorizontalAlignment.Center,
                                           VerticalAlignment = VerticalAlignment.Bottom,
                                           Margin = new Thickness(0, 0, 0, 14) };
                    face.Children.Add(track);
                }
                if (changed || p == 45)
                {
                    var mark = UI.Box(changed ? UI.Teal : "#728687", 3);
                    mark.HorizontalAlignment = HorizontalAlignment.Right;
                    mark.VerticalAlignment = VerticalAlignment.Top;
                    mark.Width = 6;
                    mark.Height = 6;
                    mark.Margin = new Thickness(0, 5, 6, 0);
                    face.Children.Add(mark);
                }
                var b = UI.Btn("", () => Pick(p), "#00000000", UI.Ink, null);
                b.Content = face;
                string desc = Mapping.Position(board, p, mode) + "    →    " + Binding(p) + "     ·     出厂  " +
                              Mapping.Label(Profile.Key(board.Factory, Current, p), Current);
                System.Windows.Automation.AutomationProperties.SetName(b, desc);
                b.MouseEnter += delegate
                {
                    hint.Text = desc;
                    face.RenderTransform = new TranslateTransform(0, -2);
                };
                b.MouseLeave += delegate
                {
                    hint.Text = help;
                    face.RenderTransform = null;
                };
                UI.At(stage, b, 25 + key.Item2 * 58, 20 + key.Item3 * 58, w, 54);
            }
        }

        void ResetLayer()
        {
            if (MessageBox.Show(this,
                                "将 " + Mapping.LayerName(Current) +
                                    " 的所有键位和旋钮恢复为出厂值？\n点击“写入键盘”前可撤销。",
                                "恢复本层", MessageBoxButton.YesNo, MessageBoxImage.Question,
                                MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            Array.Copy(board.Factory, Current * 184, draft.Keys, Current * 184, 184);
            message = "";
            Draw();
        }

        void Pick(int p)
        {
            if (Mapping.Protected(Current, p))
            {
                if (draft.Get(Current, p) != Profile.Key(board.Factory, Current, p) &&
                    MessageBox.Show(this, "恢复原有 Fn 功能吗？", "保留 Fn 键", MessageBoxButton.YesNo) ==
                        MessageBoxResult.Yes)
                {
                    draft.Set(Current, p, Profile.Key(board.Factory, Current, p));
                    Dirty();
                    Draw();
                }
                else
                    MessageBox.Show(this, "基础层保留 Fn 键，以便随时进入其他层。", "Fn 键");
                return;
            }
            if (Picker(p).ShowDialog() == true)
                Draw();
        }

        internal Window Picker(int p)
        {
            var c = new Canvas();
            var dialog = UI.Dialog(this, "选择按键功能", c, 808, 554);
            int selected = draft.Get(Current, p), factory = Profile.Key(board.Factory, Current, p);
            string title = Mapping.Position(board, p, mode);
            UI.At(c, UI.Text("更改  " + title, 24, UI.Ink, true), 24, 18);
            UI.At(c,
                  UI.Text(Mapping.LayerName(Current) + "     ·     当前  " + Binding(p) + "     ·     出厂  " +
                              Mapping.Label(factory, Current),
                          14, UI.Muted),
                  25, 62, 750);
            var search = UI.At(c,
                               new TextBox { FontSize = 15, Padding = new Thickness(10, 5, 5, 4),
                                             VerticalContentAlignment = VerticalAlignment.Center,
                                             BorderBrush = UI.B(UI.Line) },
                               24, 102, 235, 38);
            search.ToolTip = "输入键名搜索，例如 Esc 或 音量";
            var placeholder = UI.At(c, UI.Text("搜索键名或功能", 14, UI.Muted), 36, 110);
            placeholder.IsHitTestVisible = false;
            var groupBar = UI.At(c, new Canvas(), 269, 102, 520, 40);
            var options = new WrapPanel { Width = 753 };
            var scroll = UI.At(
                c, new ScrollViewer { Content = options, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 24,
                161, 762, 253);
            int group = 0;
            Action<int> choose = code =>
            {
                Assign(p, code);
                message = "";
                dialog.DialogResult = true;
            };
            var mods = new CheckBox[4];
            string[] captions = { "Ctrl", "Shift", mode == 0 ? "Opt" : "Alt", mode == 0 ? "Cmd" : "Win" };
            UI.At(c, UI.Text("组合键修饰符", 14, UI.Muted), 25, 422);
            for (int i = 0; i < 4; i++)
            {
                mods[i] = UI.At(c,
                                new CheckBox { Content = captions[i], FontSize = 14,
                                               VerticalContentAlignment = VerticalAlignment.Center,
                                               Foreground = UI.B(UI.Ink) },
                                146 + 82 * i, 421, 76, 25);
            }
            UI.At(c, UI.Text("选择键值后加入草稿", 13, UI.Muted), 647, 423);
            Action render = null;
            render = () =>
            {
                options.Children.Clear();
                groupBar.Children.Clear();
                scroll.ScrollToTop();
                string term = search.Text.Trim();
                placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                for (int i = 0; i < Mapping.Groups.Length; i++)
                {
                    int id = i;
                    bool on = term == "" && i == group;
                    var tab = UI.Btn(Mapping.Groups[i], () => {
                        group = id;
                        search.Text = "";
                        render();
                    }, on ? UI.Ink : UI.Paper, on ? UI.Paper : UI.Muted, null, null, 13);
                    UI.At(groupBar, tab, i * 104, 0, 99, 38);
                }
                var codes = term == "" ? Mapping.Items[group].AsEnumerable()
                                       : Mapping.Items.SelectMany(xs => xs).Where(
                                             code => (Mapping.Label(code, Current) + " " + Mapping.Labels[code] +
                                                      (code == 176 ? " Eject" : ""))
                                                         .IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0);
                foreach (int id in codes)
                {
                    int code = id;
                    if (code == 1 && layer == 0)
                        continue;
                    string name = Mapping.Label(code, Current);
                    bool modifiable = code >= 4 && code <= 115;
                    var b = UI.Btn(name, () => {
                        int comb = 0;
                        for (int m = 0; m < 4; m++)
                            if (mods[m].IsChecked == true)
                                comb |= 256 << m;
                        if (comb != 0 && !modifiable)
                        {
                            MessageBox.Show(dialog, "该键值不支持修饰符，请先取消勾选。");
                            return;
                        }
                        choose(comb | code);
                    }, code == selected ? UI.Mint : UI.Paper, UI.Ink, UI.Line, null, 13);
                    b.Margin = new Thickness(0, 0, 7, 7);
                    b.Width = 100;
                    b.Height = 43;
                    options.Children.Add(b);
                }
                if (options.Children.Count == 0)
                    options.Children.Add(UI.Text("没有匹配的键值，请更换关键词。", 14, UI.Muted));
            };
            search.TextChanged += delegate
            {
                render();
            };
            render();
            UI.At(c, UI.Box(UI.Line, 0), 24, 466, 760, 1);
            int original = board.Source.Get(Current, p);
            UI.At(c, UI.Btn("恢复出厂键值", () => choose(factory)), 24, 487, 152, 42).IsEnabled = selected != factory;
            if (original != factory && selected != original)
                UI.At(c, UI.Btn("撤销这个键的改动", () => choose(original)), 188, 487, 174, 42);
            UI.At(c, UI.Btn("宏与高级键", () => {
                if (AdvancedWindow(dialog, p).ShowDialog() == true)
                {
                    message = "";
                    dialog.DialogResult = true;
                }
            }, UI.Teal, UI.Paper, null, "\uE713"), 470, 487, 176, 42);
            UI.At(c, UI.Btn("取消", () => dialog.DialogResult = false, UI.Ink, UI.Paper, null), 662, 487, 120, 42)
                .IsCancel = true;
            dialog.Loaded += delegate
            {
                search.Focus();
            };
            return dialog;
        }
    }
}
