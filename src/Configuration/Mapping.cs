using System.Linq;
using System.Collections.Generic;

namespace KickDesk
{
    internal static class Mapping
    {
        public static readonly string[] Groups = { "常用键", "字母与数字", "符号与功能键", "多媒体", "键盘功能" };
        public static readonly string[] Layers = { "基础", "Fn", "Fn + M", "Fn + X" };
        public static readonly string[] Modes = { "Mac", "Windows" };
        public static readonly string[] MainEffects = { "自定义", "射线",     "阶梯", "常亮",  "呼吸", "繁花",
                                                        "波浪",   "纵向波浪", "喷泉", "星河",  "旋转", "涟漪",
                                                        "单点",   "网格",     "流光", "雨滴",  "波段", "游戏",
                                                        "识别",   "风车",     "斜线", "逐键灯" };
        public static readonly string[] SideEffects = { "流光", "霓虹", "常亮", "呼吸" };
        public static readonly Dictionary<int, string> Labels = new Dictionary<int, string>();
        public static readonly List<int>[] Items = Groups.Select(g => new List<int>()).ToArray();

        static void Add(int g, int id, string label)
        {
            Labels[id] = label;
            if (g >= 0)
                Items[g].Add(id);
        }

        static void Series(int g, int id, string names)
        {
            foreach (var name in names.Split(' '))
                Add(g, id++, name);
        }

        static Mapping()
        {
            Series(0, 40, "Enter Esc Backspace Tab Space");
            Add(0, 57, "CapsLock");
            Series(0, 70, "PrtSc ScrollLock Pause Ins Home PgUp Del End PgDn → ← ↓ ↑");
            Series(0, 224, "左Ctrl 左Shift 左Alt 左Win 右Ctrl 右Shift 右Alt 右Win");
            Add(0, 101, "菜单");
            Series(
                1, 83,
                "NumLock 小键盘/ 小键盘* 小键盘- 小键盘+ 小键盘回车 小键盘1 小键盘2 小键盘3 小键盘4 小键盘5 小键盘6 小键盘7 小键盘8 小键盘9 小键盘0 小键盘.");
            Series(3, 209, "鼠标左键 鼠标右键 鼠标中键 鼠标后退 鼠标前进");
            Series(3, 217, "滚轮向上 滚轮向下 滚轮向左 滚轮向右");
            for (int i = 0; i < 32; i++)
            {
                Add(-1, 0x7700 + i, "宏 " + (i + 1));
                Add(-1, 0x7f40 + i, "多击 " + (i + 1));
                Add(-1, 0x7f80 + i, "切换 " + (i + 1));
                Add(-1, 0x7f00 + i, "互斥 " + (i + 1));
            }
            for (int i = 0; i < 26; i++)
                Add(1, i + 4, ((char)(i + 65)).ToString());
            for (int i = 0; i < 10; i++)
                Add(1, i + 30, ((i + 1) % 10).ToString());
            Series(2, 45, "- = [ ] \\");
            Series(2, 51, "; ' " + (char)96 + " , . /");
            for (int i = 0; i < 12; i++)
            {
                Add(2, 58 + i, "F" + (i + 1));
                Add(2, 104 + i, "F" + (i + 13));
            }
            Items[2].Sort();
            Series(3, 168, "静音 音量＋ 音量－ 下一曲 上一曲 停止 播放/暂停");
            Add(3, 176, "弹出媒体");
            Series(3, 177, "邮件 计算器 此电脑 搜索 主页 后退 前进 停止加载 刷新 收藏夹");
            Series(3, 189, "屏幕亮度＋ 屏幕亮度－");
            Series(4, 0x7e06, "调度中心 聚焦搜索 Siri 启动台 全屏截图 区域截图");
            Add(4, 0x7e16, "勿扰模式");
            Add(4, 0x7e44, "表情");
            Add(4, 0x7821, "切换灯效");
            Add(4, 0x7823, "切换灯色");
            Series(4, 0x7827, "背光＋ 背光－ 灯速＋ 灯速－");
            Series(4, 0x7e0d, "侧灯＋ 侧灯－ 侧灯模式 侧灯颜色 侧灯加速 侧灯减速");
            Series(4, 0x7e02, "2.4G 蓝牙1 蓝牙2 蓝牙3");
            Add(-1, 0x7e13, "整机重置");
            Add(4, 0x7e14, "休眠开关");
            Add(4, 0x7e15, "显示电量");
            Add(4, 0x7e18, "背光开关");
            Add(4, 0x7e3b, "大写指示");
            Add(4, 0x7e3d, "F键反转");
            Add(4, 0x7e53, "显示桌面");
            Add(4, 0x7e54, "输入法");
            Add(-1, 0x7e26, "工厂测试");
            Add(-1, 0x7e27, "调试状态");
            for (int i = 0; i < 8; i++)
                Add(-1, 0x5220 + i, i % 4 == 1 ? "Fn" : "层 " + i);
            Add(4, 1, "穿透");
            Add(4, 0, "禁用");
        }

        public static bool Allowed(int id)
        {
            if (Items.Any(g => g.Contains(id)))
                return true;
            int code = id & 255;
            return id >= 0x100 && id <= 0xfff && code >= 4 && code <= 115 && Labels.ContainsKey(code);
        }

        public static string Label(int code, int layer)
        {
            if (layer < 4)
            {
                if (code == 0xe3 || code == 0xe7)
                    return code == 0xe3 ? "左Cmd" : "右Cmd";
                if (code == 0xe2 || code == 0xe6)
                    return code == 0xe2 ? "左Opt" : "右Opt";
                if (code == 105)
                    return "亮度－";
                if (code == 106)
                    return "亮度＋";
            }
            if (Labels.ContainsKey(code))
                return Labels[code];
            if (code >= 256 && Allowed(code))
            {
                string s = "";
                if ((code & 256) != 0)
                    s += "Ctrl+";
                if ((code & 512) != 0)
                    s += "Shift+";
                if ((code & 1024) != 0)
                    s += layer >= 4 ? "Alt+" : "Opt+";
                if ((code & 2048) != 0)
                    s += layer >= 4 ? "Win+" : "Cmd+";
                return s + Labels[code & 255];
            }
            return "0x" + code.ToString("X4");
        }

        public static string Position(Board b, int pos, int mode = -1)
        {
            if (pos == 74)
                return "旋钮按下";
            if (pos == 90)
                return "旋钮顺时针";
            if (pos == 91)
                return "旋钮逆时针";
            // Keep the physical F row labels. The bottom row changes with the profile.
            if (mode < 0)
                mode = b.Mode;
            int layer = pos >= 75 ? mode * 4 : 4;
            return Label(Profile.Key(b.Factory, layer, pos), layer);
        }

        public static string LayerName(int layer)
        {
            return Modes[layer / 4] + " · " + Layers[layer % 4];
        }

        public static bool Protected(int layer, int pos)
        {
            return layer % 4 == 0 && pos == 86;
        }
    }
}
