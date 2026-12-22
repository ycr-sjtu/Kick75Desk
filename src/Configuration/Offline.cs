using System;
using System.IO;
using System.Linq;

namespace KickDesk
{
    internal static class Offline
    {
        // Factory positions read from a stock 4.0.18.6 board. No user settings here.
        internal static byte[] Factory()
        {
            var p = new Profile { Keys = new byte[1472] };
            var basic =
                ("29 3A 3B 3C 3D 3E 3F 40 41 42 43 44 45 4C 00 " + "35 1E 1F 20 21 22 23 24 25 26 27 2D 2E 2A 4A " +
                 "2B 14 1A 08 15 17 1C 18 0C 12 13 2F 30 31 4B " + "39 04 16 07 09 0A 0B 0D 0E 0F 33 34 00 28 4E " +
                 "E1 00 1D 1B 06 19 05 11 10 36 37 38 E5 52 A8 " +
                 "E0 E3 E2 00 00 00 2C 00 00 00 E6 5225 50 51 4F A9 AA")
                    .Split(' ');
            Action<int, string> set = (layer, words) =>
            {
                foreach (var pair in words.Split(' '))
                {
                    var a = pair.Split(':');
                    p.Set(layer, int.Parse(a[0]), Convert.ToInt32(a[1], 16));
                }
            };
            for (int m = 0; m < 2; m++)
            {
                int l = m * 4;
                for (int i = 0; i < 92; i++)
                {
                    int k = Convert.ToInt32(basic[i], 16);
                    p.Set(l, i, k);
                    for (int j = 1; j <= 3; j++)
                        p.Set(l + j, i, k == 0 ? 0 : 1);
                }
                for (int j = 1; j <= 3; j++)
                    set(l + j, "74:A8 90:A9 91:AA");
                for (int j = 1; j <= 12; j++)
                    p.Set(l + 1, j, 57 + j);
                set(l + 1,
                    "13:49 16:7E03 17:7E04 18:7E05 19:7E02 29:4D 30:7E18 40:7E3B 41:7E13 42:7E14 43:7E15 69:782A 70:7829 73:7827 87:7821 88:7828 89:7823");
                set(l + 2, "48:7E27 64:7E26 69:7E12 70:7E11 73:7E0D 87:7E0F 88:7E0E 89:7E10");
                set(l + 3, "33:7E44 49:7E3D 51:7E53 73:4B 81:7E54 87:4A 88:4E 89:4D");
                p.Set(l + 1, 63, 0x5223 + l);
                p.Set(l + 1, 68, 0x5222 + l);
                p.Set(l + 1, 86, 0x5221 + l);
                p.Set(l + 2, 86, 0x5222 + l);
            }
            set(0,
                "1:69 2:6A 3:7E06 4:7E07 5:7E08 6:7E16 7:AC 8:AE 9:AB 10:A8 11:AA 12:A9 76:E2 77:E3 85:E7 86:5221");
            set(5, "1:BE 2:BD 7:AC 8:AE 9:AB 10:A8 11:AA 12:A9 67:7E57");
            return p.Keys;
        }

        internal static Board Open(string file)
        {
            var version = new byte[] { 18, 0, 4, 170, 6, 0 };
            var p = Profile.Load(file, version);
            if (p.LightingMode < 0)
                throw new InvalidDataException("离线编辑需要带模式标记的 4.0.18.6 备份。");
            var b = new Board { Source = p, Version = version, Mode = p.LightingMode, Factory = Factory() };
            Apply.Validate(b, p);
            return b;
        }

        internal static Profile Reconnect(Board before, Profile edited, Board live)
        {
            if (before.Mode != live.Mode || !before.Version.SequenceEqual(live.Version) ||
                !before.Factory.SequenceEqual(live.Factory))
                throw new InvalidDataException("连接的键盘、固件或系统模式与编辑时不同。请核对开关，草稿已保留。");
            if (before.Source.Changes(live.Source).Any(e => e.Command != 0xd6 || e.Mode == live.Mode))
                throw new InvalidDataException("键盘配置与草稿的原始版本不同。请先导出草稿，再重读并分项导入。");
            var target = edited.Copy();
            int other = (1 - live.Mode) * 17;
            Array.Copy(live.Source.Lights, other, target.Lights, other, 17);
            Apply.Validate(live, target);
            return target;
        }
    }
}
