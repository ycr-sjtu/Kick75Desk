using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace KickDesk
{
    internal partial class Desktop : Window
    {
        readonly Canvas shell = new Canvas { Width = 1060, Height = 748, ClipToBounds = true };
        readonly Canvas body = new Canvas { Width = 988, Height = 554 };
        readonly Canvas footer = new Canvas(), header = new Canvas();
        internal Board board;
        internal Profile draft;
        internal int page, mode = 1, layer;
        internal const int WirelessPage = 5;
        bool busy, online;
        string message = "";

        int Current
        {
            get {
                return mode * 4 + layer;
            }
        }

        int Count
        {
            get {
                return board == null ? 0 : board.Source.Changes(draft).Count();
            }
        }

        // An inactive colour palette is part of a saved draft, but is never sent to USB.
        bool InactivePaletteChanged
        {
            get {
                return board != null && draft.PixelMode < 0 && !draft.Pixels.SequenceEqual(board.Source.Pixels);
            }
        }

        static readonly string[] Tabs = { "键位", "灯光", "设置", "备份", "宏录制", "无线" };
        static readonly string[] Icons = { "\uE765", "\uE706", "\uE713", "\uE8B7", "\uE7C8", "\uE701" };
        readonly string backupDir;

        public Desktop(bool demo = false)
        {
            Title = "Kick75 Desk   ·   键盘控制台";
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            Background = UI.B(UI.Bg);
            var area = SystemParameters.WorkArea;
            double scale = Math.Min(1, Math.Min((area.Width - 32) / 1060, (area.Height - 58) / 748));
            Width = 1060 * scale + 16;
            Height = 748 * scale + 40;
            MinWidth = Math.Min(850, Width);
            MinHeight = Math.Min(630, Height);
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Content = new Viewbox { Child = shell };
            UI.At(shell, header, 0, 0, 1060, 80);
            UI.At(shell, body, 36, 104);
            UI.At(shell, footer, 0, 670, 1060, 78);
            // Test renders must never enumerate the real backup folder.
            backupDir = demo ? null : Apply.BackupDir;
            if (demo)
                return;
            PreviewKeyDown += (s, e) => MapPreview(e, true);
            PreviewKeyUp += (s, e) => MapPreview(e, false);
            Deactivated += delegate
            {
                if (map != null)
                {
                    map.Blur();
                    RefreshMap();
                }
            };
            Activated += delegate
            {
                if (map != null)
                {
                    ResumeMap();
                    RefreshMap();
                }
            };
            Closed += delegate
            {
                LeaveMap();
            };
            var watcher = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            bool detached = false;
            watcher.Tick += delegate
            {
                if (busy)
                    return;
                bool connected;
                bool hasReceiver;
                try
                {
                    connected = Hid.Paths().Length == 1;
                    hasReceiver = Hid.Paths(true).Length == 1;
                }
                catch
                {
                    return;
                }
                if (hasReceiver != receiver)
                {
                    receiver = hasReceiver;
                    radio = "";
                    DrawHeader();
                    if (page == WirelessPage)
                        Draw();
                }
                if (!connected)
                    detached = true;
                if (online && !connected)
                {
                    online = false;
                    message = "已转为离线编辑 · 接线后可核对草稿";
                    Draw();
                }
                else if (connected && detached && map == null && IsEnabled && OwnedWindows.Count == 0)
                {
                    detached = false;
                    if (Count > 0)
                    {
                        message = "数据线已接入 · 请点「核对草稿」保留修改";
                        DrawFooter();
                    }
                    else if (InactivePaletteChanged)
                    {
                        message = "数据线已接入 · 请先保存配色，再刷新";
                        DrawFooter();
                    }
                    else
                        Reload();
                }
            };
            Closed += delegate
            {
                watcher.Stop();
            };
            Loaded += delegate
            {
                Reload();
                watcher.Start();
            };
            Closing += (s, e) =>
            {
                if (busy)
                {
                    e.Cancel = true;
                    return;
                }
                if (!ConfirmDiscard("退出"))
                {
                    e.Cancel = true;
                    return;
                }
                if (rulesDirty && MessageBox.Show(this, "本机规则尚未导出。要放弃这些规则并退出吗？", "保留本机规则",
                                                  MessageBoxButton.YesNo, MessageBoxImage.Question,
                                                  MessageBoxResult.No) != MessageBoxResult.Yes)
                    e.Cancel = true;
            };
        }

        void DrawHeader()
        {
            Title = "Kick75 Desk " + AppInfo.Version + "   ·   " +
                    (busy     ? "正在通信"
                     : online ? "Kick75 IO   /   USB 已连接   /   " + Mapping.Modes[board.Mode] + " 模式   /   " +
                                    board.Firmware
                     : receiver ? "已检测到接收器   /   板载配置离线"
                                : "板载配置离线");
            var c = header;
            c.Children.Clear();
            UI.At(c, UI.Box(UI.Paper, 0), 0, 0, 1060, 80);
            UI.At(c, UI.Box(UI.Line, 0), 0, 79, 1060, 1);
            UI.At(c, UI.Box(UI.Ink, 12), 36, 17, 46, 46);
            UI.At(c, UI.Box("#529C8B", 5), 45, 28, 28, 25);
            UI.At(c, UI.Box(UI.Mint, 5), 45, 26, 28, 23);
            UI.At(c, UI.Text("K", 16, UI.Ink, true), 53, 26);
            UI.At(c, UI.Box(UI.Orange, 2), 68, 43, 7, 7);
            UI.At(c, UI.Text("Kick75", 23, UI.Ink, true), 95, 23);
            UI.At(c, UI.Text("Desk", 23, UI.Teal), 173, 23);
            // With no board or snapshot, only three actions are available.
            int[] order = board == null ? new[] { 0, WirelessPage, 3 } : new[] { 0, 4, 1, WirelessPage, 2, 3 };
            for (int i = 0; i < order.Length; i++)
            {
                int id = order[i];
                bool sel = id == page, standalone = board == null && id == 0;
                var b = UI.Btn(standalone ? "按键测试" : Tabs[id], () => {
                    if (map != null && id == 0)
                        return;
                    if (standalone)
                    {
                        StartMap();
                        return;
                    }
                    LeaveMap();
                    page = id;
                    message = "";
                    Draw();
                }, sel ? UI.Ink : UI.Paper, sel ? UI.Paper : UI.Muted, null, Icons[id], 14);
                int step = board == null ? 136 : 98;
                UI.At(c, b, 228 + i * step, 18, step - 2, 43);
                b.IsEnabled = !busy;
            }
            UI.At(c, UI.Box(busy ? "#F3AF4E" : online ? "#18A77F" : "#A1ADAE", 5), 826, 35, 10, 10);
            UI.At(c,
                  UI.Text(busy       ? "正在通信"
                          : online   ? "USB 已连接"
                          : receiver ? "接收器已插入"
                                     : "板载离线",
                          14, UI.Ink, true),
                  846, 29);
            var refresh = UI.Btn("", Reload, UI.Bg, UI.Ink, null, "\uE72C", 16);
            refresh.ToolTip = "从 USB 重新读取键盘";
            refresh.IsEnabled = !busy && map == null;
            System.Windows.Automation.AutomationProperties.SetName(refresh, "重新读取键盘");
            UI.At(c, refresh, 979, 19, 44, 41);
        }

        void DrawFooter()
        {
            var f = footer;
            f.Children.Clear();
            UI.At(f, UI.Box(UI.Paper, 0), 0, 0, 1060, 78);
            UI.At(f, UI.Box(UI.Line, 0), 0, 0, 1060, 1);
            if (map != null)
            {
                DrawMapFooter(f);
                return;
            }
            int n = Count;
            bool paletteOnly = n == 0 && InactivePaletteChanged;
            string state = message != "" ? message : n > 0 ? n + " 项改动尚未写入" : "已与键盘同步";
            if (!online && !busy && message == "")
                state = board == null ? "本机规则可用 · 读写键盘需要数据线" : "离线编辑  ·  " + n + " 项改动尚未写入";
            if (paletteOnly && !busy && message == "")
                state = "逐键配色未启用，可保存配色或导出草稿";
            UI.At(f,
                  UI.Glyph(busy      ? "\uE895"
                           : !online ? "\uE7BA"
                           : n > 0   ? "\uE70F"
                                     : "\uE73E",
                           18, online ? UI.Teal : UI.Muted),
                  36, 30);
            UI.At(f, UI.Text(state, 15, UI.Ink, true), 66, 26, 427);
            if (board != null)
            {
                UI.At(f,
                      UI.Text((online ? "设备  " : "快照  ") + Mapping.Modes[board.Mode] + "    ·    固件  " +
                                  board.Firmware,
                              14, UI.Muted),
                      508, 28, 240);
                if (n > 0 || paletteOnly)
                    UI.At(f, UI.Btn("撤销全部", () => {
                          if (ConfirmDiscard("撤销全部"))
                          {
                              draft = board.Source.Copy();
                              message = "";
                              ResetPaint();
                              Draw();
                          }
                      }), 758, 17, 108, 44).IsEnabled = !busy;
                if (online)
                    UI.At(f, UI.Btn("写入键盘", Commit, UI.Teal, UI.Paper, null, "\uE74E", 15), 878, 17, 146, 44)
                        .IsEnabled = n > 0 && !busy;
                else if (n > 0)
                    UI.At(f, UI.Btn("核对草稿", Reconnect, UI.Teal, UI.Paper, null), 878, 17, 146, 44).IsEnabled =
                        !busy;
            }
        }

        internal void Draw()
        {
            if (board == null && map == null && !busy && page != 3)
                page = WirelessPage;
            DrawHeader();
            DrawFooter();
            body.Children.Clear();
            body.IsEnabled = !busy;
            if (map != null)
            {
                DrawMap();
                return;
            }
            if (board == null && busy)
            {
                var c = UI.Card(body, 0, 0, 988, 538);
                UI.At(c, UI.Glyph("\uE765", 64, UI.Teal), 457, 123);
                var t = UI.At(c, UI.Text("正在读取 Kick75…", 26, UI.Ink, true), 0, 220, 986);
                t.TextAlignment = TextAlignment.Center;
                t = UI.At(c, UI.Text("正在核对键位与灯光数据", 15, UI.Muted), 0, 279, 986);
                t.TextAlignment = TextAlignment.Center;
                return;
            }
            if (page == WirelessPage)
            {
                DrawWireless();
                return;
            }
            if (page == 0)
                DrawKeys();
            if (page == 1)
                DrawLighting();
            if (page == 2)
                DrawSleep();
            if (page == 3)
                DrawFiles();
            if (page == 4)
                DrawMacros();
        }

        void Dirty()
        {
            message = "";
            DrawFooter();
        }

        void SetBusy(string msg)
        {
            busy = true;
            message = msg;
            body.IsEnabled = false;
            DrawHeader();
            DrawFooter();
            if (board == null)
                Draw();
        }

        void Report(Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Kick75 Desk", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        bool ConfirmDiscard(string action)
        {
            int n = Count;
            bool palette = InactivePaletteChanged;
            if (n == 0 && !palette)
                return true;
            string detail =
                n > 0 ? n + " 项未写入的改动" + (palette ? "和未启用的逐键配色" : "") : "未启用的逐键配色";
            return MessageBox.Show(this, action + "会丢弃" + detail + "，继续吗？", "保留草稿",
                                   MessageBoxButton.YesNo, MessageBoxImage.Question,
                                   MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        internal void Use(Board b)
        {
            if (board == null || board.Mode != b.Mode)
            {
                mode = b.Mode;
                layer = 0;
            }
            board = b;
            draft = b.Source.Copy();
            online = true;
            message = "";
            ResetPaint();
        }

        async void Reload()
        {
            if (busy || !ConfirmDiscard("重新读取"))
                return;
            bool first = board == null;
            SetBusy("正在读取键盘…");
            try
            {
                receiver = Hid.Paths(true).Length == 1;
                var b = await Task.Run(() => Board.Connect());
                Use(b);
            }
            catch (Exception ex)
            {
                message = "读取失败 · 请检查连接后重试";
                online = false;
                if (first && page != 3)
                    page = WirelessPage;
                if (first && ex is System.IO.IOException && ex.Message.StartsWith("未找到"))
                    message = "";
                if (!first || !(ex is System.IO.IOException && ex.Message.StartsWith("未找到")))
                    Report(ex);
            }
            finally
            {
                busy = false;
                Draw();
            }
        }

        async void Commit()
        {
            if (busy || !online || Count == 0)
                return;
            try
            {
                Apply.Validate(board, draft);
            }
            catch (Exception ex)
            {
                Report(ex);
                return;
            }
            try
            {
                if (!Review())
                    return;
            }
            catch (Exception ex)
            {
                Report(ex);
                return;
            }
            SetBusy("写入并校验中，请勿断开键盘…");
            try
            {
                var result = await Task.Run(() => {
                    using (var hid = new Hid()) return Apply.Run(new Protocol(hid.Exchange), board, draft,
                                                                 Apply.BackupDir);
                });
                Use(result);
                message = "写入成功，已从键盘读回并验证";
            }
            catch (Exception ex)
            {
                online = false;
                message = "写入未完成 · 请重新读取";
                Report(ex);
            }
            finally
            {
                busy = false;
                Draw();
            }
        }

        void ModeSelect(Canvas c, double x, double y)
        {
            UI.Segments(c, x, y, 194, new[] { "Windows", "Mac" }, 1 - mode, i => {
                mode = 1 - i;
                Draw();
            });
        }

        string Description(Edit e, Profile p)
        {
            if (e.Command == 0xb3)
                return Advanced.Summary(p, e.Offset / 736, p.Get(e.Offset / 184, e.Offset / 2 % 92));
            if (e.Command == 0xc3)
            {
                int m = e.Offset / 2048;
                var lens = Enumerable.Range(0, 32).Select(i => Macros.Get(p, m, i).Count).ToArray();
                return lens.Count(x => x > 0) + " 个宏   ·   " + lens.Sum() + " 个动作";
            }
            if (e.Command == 0xd8)
                return p.PixelMode < 0
                           ? "常规灯效"
                           : "80 个按键  ·  " +
                                 Enumerable.Range(0, 80).Select(i => UI.Hex(p.Pixels, i * 3)).Distinct().Count() +
                                 " 种颜色";
            if (e.Command == 0xe2)
            {
                int i = Extended.Settings + e.Mode * 4;
                return "防抖档 " + p.Extra[i] + "  ·  锁定 " +
                       string.Join(" ", new[] { "Win", "Alt+F4", "Alt+Tab" }
                                            .Where((x, k) => p.Extra[i + k + 1] == 1)
                                            .DefaultIfEmpty("无"));
            }
            if (e.Command == 0xb6 || e.Command == 0xb9 || e.Command == 0xbc)
            {
                int slot = e.Offset / e.Data.Length;
                return Advanced.Summary(p, slot / 32,
                                        (e.Command == 0xb6   ? 0x7f00
                                         : e.Command == 0xb9 ? 0x7f40
                                                             : 0x7f80) +
                                            slot % 32);
            }
            if (e.Command == 0xf5)
                return (p.Sleep[0] == 1 ? "开启" : "关闭") + "  ·  " + p.Sleep[1] + " / " + p.Sleep[2] + " 分钟";
            int a = e.Mode * 17 + (e.Offset >= 9 ? 9 : 0);
            var names = e.Offset >= 9 ? Mapping.SideEffects : Mapping.MainEffects;
            int r = a + (e.Offset >= 9 ? 5 : 6);
            byte[] l = p.Lights;
            return (l[a] < names.Length ? names[l[a]] : "自定义") + " " + l[a + 1] + "%  ·  速度 " + (5 - l[a + 2]) +
                   "  " + UI.Hex(l, r) + (l[r - 2] == 1 ? " RGB" : " 单色") +
                   (e.Offset < 9 ? (l[a + 3] == 1 ? " 反向" : " 正向") : "");
        }

        bool Review()
        {
            return ReviewWindow().ShowDialog() == true;
        }

        internal Window ReviewWindow()
        {
            var c = new Canvas();
            var dialog = UI.Dialog(this, "核对写入内容", c, 880, 532);
            UI.At(c, UI.Text("确认写入 " + Count + " 项改动", 24, UI.Ink, true), 25, 20);
            UI.At(c, UI.Text("将先备份键盘当前设置，再逐项写入并读回校验。请保持有线连接。", 14, UI.Muted), 26, 66);
            var rows = new StackPanel();
            foreach (var e in board.Source.Changes(draft))
            {
                string title = e.Command == 0xb3 ? Mapping.LayerName(e.Offset / 184) + "  /  " +
                                                       Mapping.Position(board, e.Offset / 2 % 92, e.Offset / 736)
                               : e.Command == 0xd6
                                   ? Mapping.Modes[e.Mode] + (e.Offset >= 9 ? "  /  侧灯" : "  /  主背光")
                                   : "自动休眠";
                if (e.Command == 0xc3)
                    title =
                        Mapping.Modes[e.Offset / 2048] + "  /  板载宏 · 修改槽位 " +
                        string.Join(
                            ", ",
                            Enumerable.Range(0, 32)
                                .Where(i => !Macros.Get(board.Source, e.Offset / 2048, i)
                                                 .Select(x => x.ToString())
                                                 .SequenceEqual(
                                                     Macros.Get(draft, e.Offset / 2048, i).Select(x => x.ToString())))
                                .Select(i => i + 1));
                if (e.Command == 0xd8)
                    title = Mapping.Modes[e.Mode] + "  /  逐键灯光";
                if (e.Command == 0xe2)
                    title = Mapping.Modes[e.Mode] + "  /  键盘设置";
                if (e.Command == 0xb6 || e.Command == 0xb9 || e.Command == 0xbc)
                    title = Mapping.Modes[e.Offset / e.Data.Length / 32] + "  /  " +
                            (e.Command == 0xb6   ? "互斥键"
                             : e.Command == 0xb9 ? "多击键"
                                                 : "切换键") +
                            " " + (1 + e.Offset / e.Data.Length % 32);
                var row = new Canvas { Height = 67 };
                UI.At(row, UI.Text(title, 14, UI.Teal, true), 15, 8);
                UI.At(row, UI.Text(Description(e, board.Source), 14, UI.Muted), 15, 34, 365);
                UI.At(row, UI.Text("→", 18), 390, 30);
                UI.At(row, UI.Text(Description(e, draft), 14, UI.Ink, true), 430, 34, 366);
                UI.At(row, UI.Box(UI.Line, 0), 15, 66, 780, 1);
                rows.Children.Add(row);
                if (e.Command == 0xc3)
                {
                    int m = e.Offset / 2048;
                    for (int i = 0; i < 32; i++)
                    {
                        var from = Macros.Get(board.Source, m, i).Select(x => x.Description(m));
                        var to = Macros.Get(draft, m, i).Select(x => x.Description(m));
                        if (from.SequenceEqual(to))
                            continue;
                        var detail =
                            UI.Text("宏 " + (i + 1) + "    " + string.Join("   /   ", to.DefaultIfEmpty("清空")), 13,
                                    UI.Muted);
                        detail.Width = 782;
                        detail.TextWrapping = TextWrapping.Wrap;
                        detail.TextTrimming = TextTrimming.None;
                        detail.Margin = new Thickness(14, 7, 14, 12);
                        rows.Children.Add(detail);
                    }
                }
            }
            UI.At(c,
                  new ScrollViewer { Content = rows, Background = UI.B(UI.Paper),
                                     VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                  26, 107, 828, 340);
            UI.At(c, UI.Btn("取消", () => dialog.DialogResult = false), 584, 468, 112, 40).IsCancel = true;
            UI.At(c, UI.Btn("确认写入", () => dialog.DialogResult = true, UI.Teal, UI.Paper, null), 708, 468, 146,
                  40);
            return dialog;
        }
    }
}
