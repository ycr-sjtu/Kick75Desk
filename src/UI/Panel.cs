using System;
using System.Threading.Tasks;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
#endif

namespace KickDesk
{
    internal partial class Desktop
    {
        readonly SideLights statusLights = new SideLights();
        readonly DispatcherTimer panelTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        internal Battery batteryInfo = new Battery();
        SidePalette palette = new SidePalette();
        DateTime nextBattery, previewUntil;
        bool linked, updating, panelClosed, configuring;
        byte[] preview;
        string lightError = "";
        TextBlock statusLabel, previewLabel;
        Canvas batteryPanel, statusDots;
        internal readonly Connection connection = new Connection();
        TextBlock connectionLabel;
        Border connectionDot;

        internal void StartPanel()
        {
            try
            {
                palette = SidePalette.Load(CodexHooks.Folder);
                linked = CodexHooks.Installed(CodexHooks.Config, CodexHooks.Command);
            }
            catch (Exception ex) { lightError = ex.Message; }
            panelTimer.Tick += delegate { TickPanel(); };
            panelTimer.Start();
            Closed += delegate
            {
                panelClosed = true;
                panelTimer.Stop();
                try { statusLights.Release(); }
                catch (Exception ex)
                {
#if AVALONIA
                    Console.Error.WriteLine(ex.Message + " " + statusLights.Backup);
#else
                    MessageBox.Show(ex.Message + "\n请接回原键盘后从备份恢复灯光。\n" + statusLights.Backup,
                                    "未能确认侧灯恢复");
#endif
                }
            };
            TickPanel();
        }

        void DrawConnection(Canvas parent, int x)
        {
            connectionDot = UI.At(parent, UI.Box(UI.Muted, 5), x, 22, 10, 10);
            connectionLabel = UI.At(parent, UI.Text("", 14, UI.Ink, true), x + 20, 16, 112);
            RefreshConnection();
            batteryPanel = UI.At(parent, new Canvas(), x, 41, 131, 25);
            RefreshBattery();
        }

        internal void ObserveInput(Link source)
        {
            var previous = connection.Active;
            connection.Observe(source);
            if (previous != connection.Active)
                RefreshConnection();
        }

        void RefreshConnection()
        {
            if (connectionLabel == null)
                return;
            bool initialUsb = !connection.Known && online;
            var label = initialUsb ? "USB 有线" : connection.Label;
            var detail = initialUsb ? "已通过 USB 读取键盘。" : connection.Detail;
            detail += online ? "\n板载配置已连接。" : "\n读写板载配置需要 USB 数据线。";
            if (connectionLabel.Text == label && (string)connectionLabel.Tag == detail)
                return;
            connectionLabel.Text = label;
            connectionLabel.Tag = detail;
            connectionDot.Background = UI.B(initialUsb ? "#12A77A" : connection.Color);
            UI.Tip(connectionLabel, detail);
            UI.Tip(connectionDot, detail);
#if !AVALONIA
            UpdateTitle();
#endif
        }

        void RefreshBattery()
        {
            if (batteryPanel == null)
                return;
            batteryPanel.Children.Clear();
            var b = batteryInfo;
            string ink = b.Level < 0 || b.Cached ? UI.Muted : b.Level <= 20 ? "#B44920" : UI.Teal;
            UI.At(batteryPanel, UI.Box(UI.Paper, 3, ink), 0, 6, 21, 12);
            UI.At(batteryPanel, UI.Box(ink, 1), 22, 9, 2, 6);
            if (b.Level > 0)
                UI.At(batteryPanel, UI.Box(ink, 1), 2, 8, Math.Max(1, 17 * b.Level / 100.0), 8);
            UI.At(batteryPanel, UI.Text(b.Label, 13, ink, true), 30, 2, 100);
            UI.Tip(batteryPanel, b.Detail + "\n仅显示系统提供的键盘电量，每 30 秒刷新。");
        }

        async void TickPanel()
        {
            if (updating || panelClosed)
                return;
            updating = true;
            try
            {
#if AVALONIA
                await UpdateConnection();
                if (DateTime.UtcNow >= nextBattery)
                {
                    nextBattery = DateTime.UtcNow.AddSeconds(30);
                    batteryInfo = await Task.Run(() => Battery.Read());
                    RefreshBattery();
                }
#endif
                if (panelClosed || busy || configuring)
                    return;
                if (preview != null && DateTime.UtcNow >= previewUntil)
                    preview = null;
                TaskLight state = TaskLight.Idle;
                if (linked && lightError == "")
                    state = await Task.Run(() => CodexHooks.Current(CodexHooks.Folder, DateTime.UtcNow));
                if (panelClosed || busy || configuring)
                    return;
                if (!linked)
                    state = TaskLight.Idle;
                var frame = preview ?? palette.Frame(state);
                if (online && lightError == "" && (frame != null || statusLights.Active))
                {
                    int ticket = statusLights.Generation;
                    Board current = board;
                    await Task.Run(() => statusLights.Update(ticket, current, frame));
                }
                ShowStatus(state, frame);
            }
            catch (Exception ex)
            {
                lightError = ex.Message;
                preview = null;
                try { statusLights.Release(); }
                catch (Exception) { lightError += " 请从备份核对侧灯。"; }
                ShowStatus(TaskLight.Idle, null);
            }
            finally { updating = false; }
        }

        void ShowStatus(TaskLight state, byte[] frame)
        {
            string label = lightError != "" ? "已暂停 · " + lightError :
                           !online ? "等待 USB 连接" :
                           preview != null ? "正在预览 · 3 秒" :
                           !linked ? "未启用" : state == TaskLight.Idle ? "空闲 · 保留原灯效" : SidePalette.Labels[(int)state];
            foreach (var text in new[] { statusLabel, previewLabel })
            {
                if (text == null)
                    continue;
                text.Text = label;
                UI.Tip(text, label);
            }
            if (statusDots == null)
                return;
            string color = frame == null || !online || lightError != "" ? "#B9CECA" : UI.Hex(frame, 5);
            double opacity = frame == null ? 1 : frame[1] / 100.0;
            if ((string)statusDots.Tag == color && statusDots.Opacity == opacity)
                return;
            statusDots.Tag = color;
            statusDots.Opacity = opacity;
            statusDots.Children.Clear();
            for (int i = 0; i < 5; i++)
            {
                UI.At(statusDots, UI.Box(color, 4), i * 17, 1, 13, 13);
            }
        }

        void DrawLink(Canvas left)
        {
            var card = UI.Card(left, 23, 128, 498, 125, UI.Bg);
            UI.At(card, UI.Text("Codex 侧灯联动", 17, UI.Ink, true), 17, 13);
            statusDots = UI.At(card, new Canvas(), 159, 18, 90, 16);
            statusLabel = UI.At(card, UI.Text("", 14, UI.Teal, true), 17, 48, 305);
            UI.At(card, UI.Text("保持本程序运行，空闲后恢复原侧灯。", 13, UI.Muted), 17, 84, 305);
            UI.At(card, UI.Btn("联动设置", ShowLink, UI.Teal, UI.Paper, null), 351, 41, 128, 42);
            ShowStatus(TaskLight.Idle, preview);
        }

        void ShowLink()
        {
            var dialog = LinkWindow();
            dialog.Closed += delegate {
                previewLabel = null;
                preview = null;
                if (board == null && !panelClosed)
                    Draw();
                TickPanel();
            };
#if AVALONIA
            _ = dialog.ShowDialog(this);
#else
            dialog.ShowDialog();
#endif
        }

        internal Window LinkWindow()
        {
            var c = new Canvas();
            var dialog = UI.Dialog(this, "Codex 侧灯联动", c, 736, 575);
            dialog.Closing += (s, e) => { if (configuring) e.Cancel = true; };
            var edit = new SidePalette();
            Array.Copy(palette.Colors, edit.Colors, 5);
            Array.Copy(palette.Levels, edit.Levels, 5);
            UI.At(c, UI.Text("Codex 侧灯联动", 24, UI.Ink, true), 25, 18);
            previewLabel = UI.At(c, UI.Text("", 14, UI.Teal, true), 271, 27, 430);
            previewLabel.TextAlignment = TextAlignment.Right;
            UI.At(c, UI.Text("有线连接时，5 颗侧灯一起显示任务状态。完成保持 10 秒，随后恢复原灯效。", 14, UI.Muted), 26, 63);
            var rows = UI.Card(c, 24, 99, 686, 327);
            Action drawRows = null;
            drawRows = () => {
                rows.Children.Clear();
                var states = new[] { TaskLight.Running, TaskLight.Permission, TaskLight.Failure, TaskLight.Completed };
                for (int i = 0; i < states.Length; i++)
                {
                    TaskLight state = states[i];
                    int index = (int)state, y = i * 81;
                    if (i > 0)
                        UI.At(rows, UI.Box(UI.Line, 0), 18, y, 648, 1);
                    UI.At(rows, UI.Text(SidePalette.Labels[index], 16, UI.Ink, true), 18, y + 29);
                    var frame = edit.Frame(state);
                    UI.At(rows, UI.Box(edit.Colors[index], 6, UI.Line), 104, y + 24, 32, 32);
                    UI.At(rows, UI.Btn(edit.Colors[index], () => UI.PickColor(Color.FromRgb(frame[5], frame[6], frame[7]),
                        chosen => {
                            edit.Colors[index] = UI.Hex(new[] { chosen.R, chosen.G, chosen.B }, 0);
                            drawRows();
                        })), 145, y + 20, 104, 40);
                    Range(rows, "亮度", 277, y + 10, 249, 0, 100, edit.Levels[index], " %", n => edit.Levels[index] = n);
                    UI.At(rows, UI.Btn("预览 3 秒", () => {
                        if (!online || busy)
                            return;
                        lightError = "";
                        preview = edit.Frame(state);
                        previewUntil = DateTime.UtcNow.AddSeconds(3);
                        TickPanel();
                    }, UI.Bg, UI.Teal, null), 556, y + 20, 111, 40).IsEnabled = online && board.Firmware == "4.0.18.6";
                }
            };
            drawRows();
            ShowStatus(TaskLight.Idle, preview);
            UI.At(c, UI.Text("启用后在 Codex 的 /hooks 中审查并信任命令。仅处理本地事件，不保存对话内容。", 13,
                             UI.Muted), 26, 440, 685);
            UI.At(c, UI.Text("预览会临时点亮实物侧灯。请先固定程序位置，移动或卸载前停用联动。", 13,
                             UI.Muted), 26, 464, 685);
            UI.At(c, UI.Btn("恢复默认", () => { edit = new SidePalette(); drawRows(); }), 25, 501, 109, 44);
            UI.At(c, UI.Btn("保存配色", () => {
                try
                {
                    edit.Save(CodexHooks.Folder);
                    palette = edit;
                    dialog.Close();
                }
                catch (Exception e) { UI.Alert(dialog, e.Message); }
            }), 145, 501, 117, 44);
            UI.At(c, UI.Btn("重置状态", () => {
                try
                {
                    preview = null;
                    CodexHooks.Current(CodexHooks.Folder, DateTime.UtcNow, true);
                    statusLights.Release();
                    lightError = "";
                    TickPanel();
                }
                catch (Exception e) { UI.Alert(dialog, e.Message); }
            }), 273, 501, 115, 44);
            UI.At(c, UI.Btn("关闭", () => dialog.Close()), 464, 501, 92, 44).IsCancel = true;
            UI.At(c, UI.Btn(linked ? "停用联动" : "启用联动", async () => {
                try
                {
                    bool enable = !linked;
                    string note = enable ? "将备份并合并用户 hooks.json。Codex 会在任务事件发生时运行本程序。首次控制侧灯前自动备份键盘。请在 Codex 中信任命令并重新打开会话。"
                                         : "将移除本程序注册的 Codex Hooks，并恢复接管前的侧灯。";
#if AVALONIA
                    if (!await UI.Ask(dialog, "Codex 侧灯联动", note)) return;
#else
                    if (MessageBox.Show(dialog, note, "Codex 侧灯联动", MessageBoxButton.OKCancel,
                                        MessageBoxImage.Information) != MessageBoxResult.OK) return;
#endif
                    configuring = true;
                    c.IsEnabled = false;
                    preview = null;
                    await Task.Run(() => {
                        if (enable)
                        {
                            edit.Save(CodexHooks.Folder);
                            CodexHooks.Current(CodexHooks.Folder, DateTime.UtcNow, true);
                        }
                        CodexHooks.Configure(CodexHooks.Config, CodexHooks.Command, enable);
                    });
                    if (enable)
                        palette = edit;
                    linked = enable;
                    lightError = "";
                    if (!enable)
                    {
                        try
                        {
                            await Task.Run(() => {
                                statusLights.Release();
                                CodexHooks.Current(CodexHooks.Folder, DateTime.UtcNow, true);
                            });
                        }
                        catch (Exception ex) { lightError = ex.Message; }
                    }
                    configuring = false;
                    dialog.Close();
                }
                catch (Exception e)
                {
                    configuring = false;
                    c.IsEnabled = true;
                    UI.Alert(dialog, e.Message);
                }
            }, UI.Teal, UI.Paper, null), 568, 501, 142, 44);
            return dialog;
        }
    }
}
