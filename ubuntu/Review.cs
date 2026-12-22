namespace KickDesk
{
    internal partial class Desktop
    {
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
