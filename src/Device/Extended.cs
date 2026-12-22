using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KickDesk
{
    internal static class Extended
    {
        public const int Length = 5000;
        public const int Macro = 0, Tap = 4096, Toggle = 4608, Pair = 4736, Settings = 4992;
        public static readonly int[] Bases = { Macro, Tap, Toggle, Pair, Settings };
        public static readonly int[] Sizes = { 2048, 8, 2, 4, 4 };
        public static readonly int[] Commands = { 0xc3, 0xb9, 0xbc, 0xb6, 0xe2 };

        public static byte[] Read(IDevice d)
        {
            var raw = new byte[Length];
            for (int k = 0; k < 4; k++)
            {
                int size = Bases[k + 1] - Bases[k];
                for (int off = 0; off < size; off += 56)
                    d.Read(Commands[k] - 1, off, Math.Min(56, size - off)).CopyTo(raw, Bases[k] + off);
            }
            for (int i = 0; i < 2; i++)
                d.Read(0xe1, 0, 4, i).CopyTo(raw, Settings + 4 * i);
            return raw;
        }

        public static IEnumerable<Edit> Delta(byte[] source, byte[] target)
        {
            for (int k = 0; k < 5; k++)
            {
                int size = Sizes[k], limit = k == 4 ? Length : Bases[k + 1];
                for (int i = Bases[k]; i < limit; i += size)
                {
                    bool diff = false;
                    for (int j = 0; j < size; j++)
                        if (source[i + j] != target[i + j])
                        {
                            diff = true;
                            break;
                        }
                    if (!diff)
                        continue;
                    int pos = i - Bases[k];
                    var change = new Edit(Commands[k], k == 4 ? 0 : pos, target.Skip(i).Take(size).ToArray(),
                                          k == 4 ? pos / 4 : 0);
                    if (k == 0)
                        change.Previous = source.Skip(i).Take(size).ToArray();
                    yield return change;
                }
            }
        }

        public static byte[] LedFrame(IDevice d)
        {
            if (d.Read(0xd1, 0, 1)[0] != 85)
                throw new IOException("灯珠数量与 Kick75 不符。");
            var frame = new byte[255];
            for (int i = 0; i < 255; i += 54)
                d.Read(0xd2, i, Math.Min(54, 255 - i)).CopyTo(frame, i);
            return frame;
        }

        public static void Paint(IDevice d, int mode, byte[] pixels)
        {
            if (mode != d.Read(0xa0, 0, 8)[0] || d.Read(0xd1, 0, 1)[0] != 85 || d.Read(0xd5, 0, 17, mode)[0] != 21 ||
                pixels.Length != 240)
                throw new IOException("请确认设备模式和逐键灯效后重读。");
            for (int first = 0; first < 80; first += 14)
            {
                if (first > 0 && d.Read(0xa0, 0, 8)[0] != mode)
                    throw new IOException("硬件模式已改变，停止发送逐键灯光。");
                var part = new byte[4 * Math.Min(14, 80 - first)];
                for (int j = 0; j < part.Length; j += 4)
                {
                    int led = first + j / 4;
                    part[j] = (byte)led;
                    Array.Copy(pixels, led * 3, part, j + 1, 3);
                }
                d.Write(0xd8, 4 * first, part, mode);
            }
            System.Threading.Thread.Sleep(130);
            if (!LedFrame(d).Take(240).SequenceEqual(pixels))
                throw new IOException("逐键灯色读回不一致。");
        }
    }
}
