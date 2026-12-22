using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace KickDesk
{
    internal partial class Desktop
    {
        const string Filter = "Kick75 配置 (*.k75)|*.k75";

        void Export(bool editing)
        {
            var d = new SaveFileDialog { FileName = "Kick75-" +
                                                    (editing  ? "草稿"
                                                     : online ? "设备"
                                                              : "快照") +
                                                    "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".k75",
                                         Filter = Filter };
            if (d.ShowDialog(this) != true)
                return;
            try
            {
                (editing ? draft : board.Source).Save(d.FileName, board.Version);
                message = "已保存到 " + System.IO.Path.GetFileName(d.FileName);
                DrawFooter();
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        void Import(string file)
        {
            if (file == null)
            {
                var d = new OpenFileDialog { Filter = Filter };
                if (d.ShowDialog(this) != true)
                    return;
                file = d.FileName;
            }
            try
            {
                var saved = Profile.Load(file, board.Version, draft);
                bool includeOld =
                    saved.LightingMode < 0 &&
                    MessageBox.Show(this,
                                    "这份旧备份未标记物理开关位置。仅当备份时也处于 " + Mapping.Modes[board.Mode] +
                                        " 模式，才建议载入灯光。\n是否载入当前模式的灯光？选择“否”将保留现有灯光。",
                                    "导入旧备份", MessageBoxButton.YesNo, MessageBoxImage.Question,
                                    MessageBoxResult.No) == MessageBoxResult.Yes;
                bool lights = saved.PrepareImport(board, includeOld);
                if (RestoreWindow(saved, lights, System.IO.Path.GetFileName(file)).ShowDialog() == true)
                    Draw();
            }
            catch (Exception ex)
            {
                Report(ex);
            }
        }

        void DrawFiles()
        {
            UI.Head(body, "配置备份", "包含两组键位、宏、高级设置和当前模式灯光。宏以明文保存，请妥善保管。");
            if (!online)
                UI.At(body,
                      UI.Btn("打开离线快照", () => OfflineFile(), board == null ? UI.Teal : UI.Paper,
                             board == null ? UI.Paper : UI.Ink, UI.Line, "\uE8E5"),
                      board == null ? 812 : 652, 11, 176, 44)
                    .ToolTip = "用快照替换当前编辑起点，接线后可核对草稿";
            var card = UI.Card(body, 0, 95, 988, 113);
            if (board == null)
            {
                UI.At(card, UI.Text("从备份开始离线编辑", 18, UI.Ink, true), 24, 23);
                UI.At(
                    card,
                    UI.Text(
                        "打开 .k75 文件或选择下方的自动备份。需要带系统模式标记的 4.0.18.6 快照，接线并确认后才能写入。",
                        14, UI.Muted),
                    24, 62, 935);
            }
            else
            {
                UI.At(body, UI.Btn("分项导入", () => Import(null), UI.Teal, UI.Paper, null, "\uE8E5"), 844, 11, 144,
                      44)
                    .ToolTip = "将文件中选定的项目合并到当前草稿";
                int n = Count;
                bool distinct = n > 0 || InactivePaletteChanged;
                string desc = n > 0      ? "草稿有 " + n + " 项改动，导出快照只保存原始配置。"
                              : distinct ? "草稿还保留了未启用的逐键灯配色。"
                                         : "草稿与快照一致，导出一份即可。";
                UI.At(card,
                      UI.Text(Mapping.Modes[board.Mode] + (online ? "  ·  设备快照" : "  ·  离线快照"), 18, UI.Ink,
                              true),
                      24, 23);
                UI.At(card, UI.Text(desc, 14, UI.Muted), 24, 62, 565);
                UI.At(card,
                      UI.Btn(online ? "导出设备快照" : "导出原始快照", () => Export(false), UI.Bg, UI.Teal, null,
                             "\uE74E"),
                      distinct ? 629 : 785, 34, 178, 44);
                if (distinct)
                    UI.At(card, UI.Btn("导出草稿", () => Export(true), UI.Ink, UI.Paper, null, "\uE74E"), 819, 34,
                          144, 44);
            }
            var list = UI.Card(body, 0, 228, 988, 313);
            UI.At(list, UI.Text("写入前自动备份", 18, UI.Ink, true), 24, 19);
            var backupLabel = backupDir ?? @"%LOCALAPPDATA%\Kick75Desk\Backups";
            var folder = UI.At(list, UI.Text(backupLabel, 13, UI.Muted), 227, 23, 731);
            folder.ToolTip = backupLabel;
            var stack = new StackPanel();
            UI.At(list, new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto },
                  22, 63, 944, 228);
            try
            {
                var files = Directory.Exists(backupDir) ? new DirectoryInfo(backupDir)
                                                              .GetFiles("*.k75")
                                                              .OrderByDescending(x => x.LastWriteTime)
                                                              .ToArray()
                                                        : new FileInfo[0];
                if (files.Length == 0)
                {
                    UI.At(list, UI.Glyph("\uE8B7", 38, "#809795"), 472, 132);
                    UI.At(list, UI.Text("首次写入前，客户端会在这里保留原配置。", 15, UI.Muted), 341, 192);
                }
                foreach (var fi in files)
                {
                    var file = fi;
                    var row = new Canvas { Height = 55 };
                    UI.At(row, UI.Box(UI.Line, 0), 0, 0, 916, 1);
                    UI.At(row, UI.Text(file.LastWriteTime.ToString("yyyy-MM-dd   HH:mm:ss"), 15, UI.Ink, true), 4,
                          15);
                    UI.At(row, UI.Text(file.Name, 14, UI.Muted), 245, 16, 516);
                    UI.At(row, UI.Btn(board == null ? "打开快照" : "分项恢复", () => {
                        if (board == null)
                            OfflineFile(file.FullName);
                        else
                            Import(file.FullName);
                    }, UI.Bg, UI.Teal, null), 804, 9, 112, 36);
                    stack.Children.Add(row);
                }
            }
            catch (IOException ex)
            {
                stack.Children.Add(UI.Text(ex.Message));
            }
            catch (UnauthorizedAccessException ex)
            {
                stack.Children.Add(UI.Text(ex.Message));
            }
        }
    }
}
