using System;
using System.Linq;
using System.IO;

namespace KickDesk
{
    [Flags]
    internal enum Parts
    {
        MacKeys = 1,
        WinKeys = 2,
        MacMacros = 4,
        WinMacros = 8,
        MacSettings = 16,
        WinSettings = 32,
        Timers = 64,
        Light = 128,
        All = 255
    }
    internal static class Recovery
    {
        public static Profile Merge(Board b, Profile draft, Profile saved, Parts parts)
        {
            var p = draft.Copy();
            for (int m = 0; m < 2; m++)
            {
                if ((parts & (m == 0 ? Parts.MacKeys : Parts.WinKeys)) != 0)
                {
                    Array.Copy(saved.Keys, m * 736, p.Keys, m * 736, 736);
                    for (int i = 1; i <= 3; i++)
                    {
                        int n = Extended.Sizes[i] * 32, offset = Extended.Bases[i] + m * n;
                        Array.Copy(saved.Extra, offset, p.Extra, offset, n);
                    }
                }
                if ((parts & (m == 0 ? Parts.MacMacros : Parts.WinMacros)) != 0)
                    Array.Copy(saved.Extra, m * 2048, p.Extra, m * 2048, 2048);
                if ((parts & (m == 0 ? Parts.MacSettings : Parts.WinSettings)) != 0)
                    Array.Copy(saved.Extra, Extended.Settings + m * 4, p.Extra, Extended.Settings + m * 4, 4);
            }
            if ((parts & Parts.Timers) != 0)
                p.Sleep = saved.Sleep.ToArray();
            if ((parts & Parts.Light) != 0)
            {
                if (saved.LightingMode != b.Mode)
                    throw new InvalidDataException("灯光备份与硬件模式不一致。");
                Array.Copy(saved.Lights, b.Mode * 17, p.Lights, b.Mode * 17, 17);
                p.Pixels = saved.Pixels.ToArray();
                p.PixelMode = saved.PixelMode;
            }
            Apply.Validate(b, p);
            return p;
        }
    }
}
