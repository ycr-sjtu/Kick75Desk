using System;
using System.Collections.Generic;
using System.Linq;

namespace KickDesk
{
    // Shared geometry, assignment and review rules. Both frontends own their own controls.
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

        internal static readonly int[] ByLed = Layout().Select(x => x.Item1).Where(p => p != 74).ToArray();

        internal static int TestCode(Board hardware, int pos)
        {
            int layer = hardware.Mode * 4;
            int code = hardware.Source.Get(layer, pos);
            // The stock Mac function row sends standard F keys while Fn is held.
            if (layer == 0 && pos >= 1 && pos <= 12 && code == Profile.Key(hardware.Factory, 0, pos) &&
                hardware.Source.Get(1, pos) == 57 + pos)
                return 57 + pos;
            return code;
        }

        void Assign(int pos, int code)
        {
            int old = draft.Get(Current, pos);
            if (old >= 0x7f00 && old <= 0x7f1f && old != code)
            {
                int partner = draft.Extra[Advanced.Addr(mode, old) + 2];
                if (partner < 32 && partner != (old & 31))
                {
                    int other = 0x7f00 + partner, addr = Advanced.Addr(mode, other);
                    if (draft.Extra[addr + 2] == (old & 31) && Advanced.Simple(Advanced.Word(draft.Extra, addr)))
                        for (int i = 0; i < 92; i++)
                            if (draft.Get(Current, i) == other)
                                draft.Set(Current, i, Advanced.Word(draft.Extra, addr));
                }
            }
            draft.Set(Current, pos, code);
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
                   "  " + UI.Hex(l, r) + (l[r - 2] == 1 ? " 自动配色" : " 单色") +
                   (e.Offset < 9 ? (l[a + 3] == 1 ? " 反向" : " 正向") : "");
        }

        List<string> Bound(int slot)
        {
            var bindings = new List<string>();
            for (int l = mode * 4; l < mode * 4 + 4; l++)
                for (int i = 0; i < 92; i++)
                    if (draft.Get(l, i) == 0x7700 + slot)
                        bindings.Add(Mapping.Layers[l % 4] + " / " + Mapping.Position(board, i, mode));
            return bindings;
        }
    }
}
