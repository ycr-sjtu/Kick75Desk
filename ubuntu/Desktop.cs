using Avalonia.Interactivity;
using System.Reflection;
using static KickDesk.UI;

namespace KickDesk;

internal partial class Desktop : Window
{
    internal enum Page { Keys, Macros, Lighting, Settings, Files }
    readonly Canvas shell = new() { Width = 1060, Height = 748, ClipToBounds = true };
    readonly Canvas body = new() { Width = 988, Height = 554 };
    readonly Canvas footer = new() { Width = 1060, Height = 78 };
    internal Board board;
    internal Profile draft;
    internal Page page;
    internal int mode = 1, layer, macroSlot;
    internal int Current => mode * 4 + layer;
    bool online, busy, exiting, confirming;
    readonly LinuxLinks linuxLinks = new();
    DateTime nextConnection;

    async Task UpdateConnection()
    {
        if (DateTime.UtcNow < nextConnection) return;
        nextConnection = DateTime.UtcNow.AddSeconds(2);
        (Link Present, string Receiver) devices;
        try { devices = await Task.Run(() => LinuxLinks.Scan()); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        if (panelClosed) return;
        var radio = linuxLinks.Check(devices.Present == Link.Radio ? devices.Receiver : null);
        if (devices.Present != connection.Present) nextBattery = DateTime.MinValue;
        connection.CanConfirm = radio.Available;
        connection.Update(devices.Present);
        if (radio.Activity) connection.Observe(Link.Radio);
        if (online && !busy && !devices.Present.HasFlag(Link.Usb))
        {
            online = false;
            message = "USB 已断开 · 已保留当前草稿";
            Draw();
        }
        RefreshConnection();
    }
    string message = "";
    internal int Count => board?.Source.Changes(draft).Count() ?? 0;
    bool Different => Count > 0 || board != null && !board.Source.Pixels.SequenceEqual(draft.Pixels);

    internal Desktop()
    {
        Closed += (_, _) => linuxLinks.Dispose();
        Width = 1060;
        Height = 748;
        MinWidth = 760;
        MinHeight = 535;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = UI.Typeface;
        Background = B(Bg);
        using var icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("Kick75Desk.ico");
        Icon = new WindowIcon(icon);
        Content = new Viewbox { Child = shell };
        AddHandler(KeyDownEvent, (_, e) => TestKey(e, true), RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => TestKey(e, false), RoutingStrategies.Tunnel);
        Deactivated += (_, _) => { map?.Blur(); refreshMap?.Invoke(); };
        Activated += (_, _) => { map?.Resume(_ => false); refreshMap?.Invoke(); };
        Closing += (_, e) =>
        {
            if (exiting) return;
            if (busy || confirming) { e.Cancel = true; return; }
            if (!Different) return;
            e.Cancel = true;
            confirming = true;
            Dispatcher.UIThread.Post(async () =>
            {
                exiting = await Ask(this, "退出 Kick75 Desk", "还有未写入的草稿，退出将丢弃这些修改。", "放弃并退出");
                confirming = false;
                if (exiting) Close();
            });
        };
        Draw();
    }

    internal void LoadBoard(Board value, bool connected)
    {
        board = value;
        draft = value.Source.Copy();
        mode = value.Mode;
        layer = 0;
        online = connected;
        message = connected ? "" : "离线草稿 · 连接 USB 后可核对配置";
        ResetPaint();
        Draw();
    }

    internal async Task Connect(bool reconcile = false)
    {
        if (busy || map != null) return;
        if (!reconcile && Different && !await Ask(this, "重新读取键盘", "重新读取将丢弃当前草稿。", "重新读取")) return;
        busy = true;
        message = "正在通过 USB 读取键盘…";
        Draw();
        try
        {
            var live = await Task.Run(() => { statusLights.Release(); return Board.Connect(); });
            lightError = "";
            nextBattery = DateTime.MinValue;
            var pending = reconcile ? Offline.Reconnect(board, draft, live) : null;
            LoadBoard(live, true);
            if (pending != null)
            {
                draft = pending;
                message = "草稿已核对，请确认变更后写入";
            }
        }
        catch (Exception ex) { online = false; message = ex.Message; }
        finally { busy = false; Draw(); }
    }

    async void Commit()
    {
        if (busy || !online || Count == 0 || map != null) return;
        try
        {
            Apply.Validate(board, draft);
            if (!await ReviewWindow().ShowDialog<bool>(this)) return;
        }
        catch (Exception ex) { Alert(this, ex.Message); return; }
        busy = true;
        message = "正在备份、写入并读回，请勿拔线或拨动开关。";
        Draw();
        try
        {
            var result = await Task.Run(() =>
            {
                statusLights.Release();
                using var hid = new Hid();
                return Apply.Run(new Protocol(hid.Exchange), board, draft, Apply.BackupDir);
            });
            LoadBoard(result, true);
            message = "写入完成，已读回核对";
        }
        catch (Exception ex)
        {
            online = false;
            message = "写入未完成，请重新读取后核对键盘。";
            Alert(this, ex.Message + "\n" + message);
        }
        finally { busy = false; Draw(); }
    }

    void ModeSelect(Canvas c, double x, double y) =>
        Segments(c, x, y, 194, ["Windows", "Mac"], 1 - mode, i => { mode = 1 - i; Draw(); });

    internal static ComboBox Choice(IEnumerable<string> items, int selected)
    {
        var combo = new ComboBox { MaxDropDownHeight = 295, FontSize = 14, Padding = new(9, 5) };
        foreach (string item in items) combo.Items.Add(item);
        combo.SelectedIndex = selected;
        return combo;
    }

    internal void Navigate(Page target)
    {
        if (map != null && target == Page.Keys) return;
        if (board == null && target != Page.Keys && target != Page.Files) return;
        map = null; refreshMap = null;
        page = target;
        Draw();
    }

    internal void Draw()
    {
        Title = "Kick75 Desk  ·  Ubuntu 2.8.0 Preview" +
            (board == null ? "" : "   /   " + Mapping.Modes[board.Mode] + "   /   " + board.Firmware);
        shell.Children.Clear();
        body.Children.Clear();
        shell.IsEnabled = !busy;
        At(shell, Box(Paper, 0), 0, 0, 1060, 80);
        At(shell, Box(Line, 0), 0, 79, 1060, 1);
        At(shell, Box(Ink, 13), 36, 17, 46, 46);
        At(shell, Box(Mint, 6), 44, 25, 30, 27);
        At(shell, Text("K", 17, Ink, true), 53, 25);
        At(shell, Box(Orange, 2), 68, 43, 7, 7);
        At(shell, Text("Kick75", 23, Ink, true), 95, 23);
        At(shell, Text("Desk", 23, Teal), 174, 23);
        string[] names = ["键位", "宏录制", "灯光", "设置", "备份"];
        for (int i = 0; i < names.Length; i++)
        {
            var target = (Page)i;
            bool active = page == target;
            var nav = At(shell, Btn(names[i], () => Navigate(target), active ? Ink : Paper, active ? Paper : Muted, null, size: 15),
                257 + i * 99, 18, 94, 44);
            nav.IsEnabled = board != null || target is Page.Keys or Page.Files;
            if (!nav.IsEnabled) Tip(nav, "先连接 USB，或从备份页打开离线快照。");
        }
        DrawConnection(shell, 779);
        At(shell, Btn("读取键盘", async () => await Connect(), Bg, Ink, null), 914, 19, 110, 42).IsEnabled = !busy && map == null;
        At(shell, body, 36, 104);
        At(shell, footer, 0, 670);
        if (map != null) DrawMap();
        else if (page == Page.Keys) DrawKeys();
        else if (page == Page.Files) DrawFiles();
        else if (page == Page.Macros) DrawMacros();
        else if (page == Page.Lighting) DrawLighting();
        else if (page == Page.Settings) DrawSleep();
        DrawFooter();
    }

    void Dirty() { message = ""; DrawFooter(); }

    void DrawFooter()
    {
        footer.Children.Clear();
        At(footer, Box(Paper, 0), 0, 0, 1060, 78);
        At(footer, Box(Line, 0), 0, 0, 1060, 1);
        if (map != null)
        {
            At(footer, Text("仅接收前台窗口的键盘输入 · 系统快捷键可能被拦截" + (map.FnCheck ? " · 按 Fn + Del 测试 Fn" : ""), 14, Muted), 36, 28);
            At(footer, Btn("本次统计", () => ShowStats()), 865, 17, 159, 44);
            return;
        }
        int n = Count;
        string state = message != "" ? message : n > 0 ? $"{n} 项改动尚未写入" :
            Different ? "逐键配色尚未启用，可保存方案" : online ? "已与键盘同步" : "连接 USB 或打开快照后编辑板载配置";
        var info = At(footer, Text(state, 14, Ink, true), 36, 27, board == null ? 944 : 467);
        Tip(info, state);
        if (board == null)
        {
            if (linked) At(footer, Btn("Codex 侧灯", ShowLink), 878, 17, 146, 44);
            return;
        }
        At(footer, Text($"{Mapping.Modes[board.Mode]}   ·   固件 {board.Firmware}", 14, Muted), 515, 28, 221);
        if (Different)
            At(footer, Btn("撤销全部", async () =>
            {
                if (!await Ask(this, "撤销全部", "放弃本次编辑中的全部改动？", "撤销全部")) return;
                draft = board.Source.Copy(); ResetPaint(); message = ""; Draw();
            }), 752, 17, 116, 44);
        if (online && board.Firmware != "4.0.18.6")
            At(footer, Text("此固件只读", 15, Muted, true), 906, 26);
        else if (online) At(footer, Btn("写入键盘", Commit, Teal, Paper, null, size: 15), 878, 17, 146, 44).IsEnabled = n > 0;
        else if (Different) At(footer, Btn("核对草稿", async () => await Connect(true), Teal, Paper, null), 878, 17, 146, 44);
    }
}
