using System;
using System.Linq;
#if !AVALONIA
using System.Windows;
using System.Windows.Controls;
#endif

namespace KickDesk
{
    internal partial class Desktop
    {
        internal Window RestoreWindow(Profile source, bool lights, string name)
        {
            var c = new Canvas();
            var w = UI.Dialog(this, "选择要恢复的内容", c, 770, 522);
            UI.At(c, UI.Text("分项恢复", 23, UI.Ink, true), 24, 17);
            UI.Tip(UI.At(c, UI.Text(name, 14, UI.Muted), 155, 25, 584), name);
            UI.At(c, UI.Text("勾选项将替换相应草稿，其他改动保留。加入草稿后还需核对并写入键盘。", 14, UI.Muted), 25,
                  62, 721);
            Parts[] flags = { Parts.WinKeys,   Parts.WinMacros,   Parts.WinSettings, Parts.MacKeys,
                              Parts.MacMacros, Parts.MacSettings, Parts.Timers,      Parts.Light };
            string[] titles = { "键位、旋钮及高级键", "全部板载宏", "快捷键锁定和防抖" };
            var checks = new CheckBox[flags.Length];
            Action preview = null;
            var desc = UI.At(c, UI.Text("", 14, UI.Teal, true), 26, 379, 712);
            desc.TextWrapping = TextWrapping.Wrap;
            var commit = UI.At(c, UI.Btn("加入草稿", () => {
                try
                {
                    var p = Recovery.Merge(board, draft, source, Chosen(flags, checks));
                    if (!draft.Changes(p).Any())
                        return;
                    draft = p;
                    ResetPaint();
                    message = "已载入所选项目 · " + Count + " 项改动待核对";
                    w.DialogResult = true;
                }
                catch (Exception ex)
                {
                    UI.Alert(w, ex.Message);
                }
            }, UI.Teal, UI.Paper, null), 592, 452, 151, 44);
            for (int col = 0; col <= 1; col++)
            {
                var card = UI.Card(c, 24 + 369 * col, 104, 352, 190);
                UI.At(card, UI.Text(col == 0 ? "Windows" : "Mac", 19, UI.Ink, true), 17, 15);
                for (int j = 0; j < 3; j++)
                {
                    int idx = col * 3 + j;
                    checks[idx] = UI.At(card, PartBox(titles[j], true), 19, 59 + 41 * j, 307, 31);
                }
            }
            checks[6] = UI.At(c, PartBox("休眠开关和计时（共用）", true), 42, 318, 331, 32);
            checks[7] = UI.At(
                c,
                PartBox(lights ? Mapping.Modes[board.Mode] + " 灯光及逐键配色" : "保留当前灯光（备份模式未匹配）",
                        lights),
                411, 318, 334, 32);
            checks[7].IsEnabled = lights;
            preview = () =>
            {
                try
                {
                    var p = Recovery.Merge(board, draft, source, Chosen(flags, checks));
                    int n = draft.Changes(p).Count(), total = board.Source.Changes(p).Count();
                    desc.Foreground = UI.B(UI.Teal);
                    desc.Text = n == 0 ? "所选项目与草稿相同。"
                                       : "将替换草稿中的 " + n + " 项，合计 " + total +
                                             " 项与设备不同。请检查已有宏绑定是否仍指向预期内容。";
                    commit.IsEnabled = n > 0;
                }
                catch (Exception ex)
                {
                    desc.Foreground = UI.B("#A44321");
                    desc.Text = ex.Message + " 请核对键位与宏是否需一同载入。";
                    commit.IsEnabled = false;
                }
            };
            foreach (var chk in checks)
                chk.Click += delegate
                {
                    preview();
                };
            UI.At(c, UI.Btn("全选", () => {
                foreach (var chk in checks)
                    chk.IsChecked = chk.IsEnabled;
                preview();
            }), 24, 452, 98, 44);
            UI.At(c, UI.Btn("清空选择", () => {
                foreach (var chk in checks)
                    chk.IsChecked = false;
                preview();
            }), 134, 452, 112, 44);
            UI.At(c, UI.Btn("取消", () => w.DialogResult = false), 469, 452, 110, 44).IsCancel = true;
            preview();
            return w;
        }

        static CheckBox PartBox(string text, bool on)
        {
            return new CheckBox { Content = text, IsChecked = on, Foreground = UI.B(UI.Ink), FontSize = 15,
                                  VerticalContentAlignment = VerticalAlignment.Center };
        }

        static Parts Chosen(Parts[] flags, CheckBox[] checks)
        {
            Parts result = 0;
            for (int i = 0; i < flags.Length; i++)
                if (checks[i].IsChecked == true && checks[i].IsEnabled)
                    result |= flags[i];
            return result;
        }
    }
}
