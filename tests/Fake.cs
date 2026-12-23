using System;
using System.IO;
using System.Linq;

namespace KickDesk
{
    // Simulates the two lighting banks and byte addressing without opening a USB device.
    internal class Fake : IDevice
    {
        static readonly string[] Base = { "29 3A 3B 3C 3D 3E 3F 40 41 42 43 44 45 4C 00",
                                          "35 1E 1F 20 21 22 23 24 25 26 27 2D 2E 2A 4A",
                                          "2B 14 1A 08 15 17 1C 18 0C 12 13 2F 30 31 4B",
                                          "39 04 16 07 09 0A 0B 0D 0E 0F 33 34 00 28 4E",
                                          "E1 00 1D 1B 06 19 05 11 10 36 37 38 E5 52 A8",
                                          "E0 E3 E2 00 00 00 2C 00 00 00 E6 5225 50 51 4F",
                                          "A9 AA" };
        public Profile p =
            new Profile { Keys = new byte[1472],
                          Lights = new byte[] { 3, 50, 2, 0, 1, 0, 128, 128, 128, 0, 60,  2, 1, 0,   255, 0,   0,
                                                3, 50, 2, 0, 1, 1, 128, 128, 128, 0, 100, 2, 0, 115, 0,   128, 0 },
                          Sleep = new byte[] { 1, 6, 24, 4 } };
        public int writes;
        // Firmware 4.0.18.6 reports the selected percentage even when a whole
        // colour block has set a different intensity on the LEDs.
        public int mainOutput;
        public bool deriveRgbOnLevel;
        public byte modeId;
        public bool mirrorSide;
        public bool flipOnWrite;
        public bool flipOnFrame;
        public int breakAt = -1;
        public bool ignore;
        readonly byte[] factory;

        public Fake()
        {
            p.Extra[4992] = p.Extra[4996] = 2;
            for (int i = 4096; i < 4992; i++)
                p.Extra[i] = 255;
            p.Pixels = Enumerable.Repeat((byte)128, 240).ToArray();
            var ids = String.Join(" ", Base).Split(' ').Select(x => Convert.ToInt32(x, 16)).ToList();
            for (int l = 0; l < 8; l++)
                for (int i = 0; i < 92; i++)
                    p.Set(l, i, l % 4 == 0 ? ids[i] : ids[i] == 0 ? 0 : 1);
            int[] mac = { 41, 105, 106, 0x7e06, 0x7e07, 0x7e08, 0x7e16, 172, 174, 171, 168, 170, 169 };
            for (int i = 0; i < mac.Length; i++)
                p.Set(0, i, mac[i]);
            p.Set(0, 86, 0x5221);
            p.Set(0, 76, 226);
            p.Set(0, 77, 227);
            p.Set(0, 85, 231);
            factory = p.Keys.ToArray();
        }

        public byte[] Read(int cmd, int offset, int n, int mode = 0)
        {
            int k = Array.IndexOf(Extended.Commands, cmd + 1);
            if (k >= 0)
                return p.Extra.Skip(Extended.Bases[k] + offset + 4 * mode).Take(n).ToArray();
            switch (cmd)
            {
                case 0xd1:
                    if (flipOnFrame)
                        modeId = (byte)(1 - modeId);
                    return new byte[] { 85 };
                case 0xd2:
                    return p.Pixels.Concat(new byte[15]).Skip(offset).Take(n).ToArray();
                case 0xa0:
                    return new byte[] { modeId, 8, 4, 6, 15, 130, 0, 0 };
                case 0xa1:
                    return new byte[] { 18, 0, 4, 170, 6, 0, 0, 0 };
                case 0xf3:
                    return p.Sleep.ToArray();
                case 0xb1:
                    return factory.Skip(offset).Take(n).ToArray();
                case 0xb2:
                    return p.Keys.Skip(offset).Take(n).ToArray();
                case 0xd5:
                    if (offset != 0 || n != 17)
                        throw new Exception("partial light read");
                    return p.Lights.Skip(mode * 17).Take(n).ToArray();
                default:
                    throw new Exception("unknown command");
            }
        }

        public void Write(int cmd, int offset, byte[] data, int mode = 0)
        {
            writes++;
            if (flipOnWrite)
                modeId = 1;
            if (writes == breakAt)
                throw new IOException("simulated interruption");
            if (ignore)
                return;
            int k = Array.IndexOf(Extended.Commands, cmd);
            if (k >= 0)
            {
                data.CopyTo(p.Extra, Extended.Bases[k] + offset + 4 * mode);
                return;
            }
            if (cmd == 0xd8)
            {
                if (mode != 0 || p.Lights[0] != 21)
                    throw new Exception("wrong pixel bank");
                for (int i = 0; i < data.Length; i += 4)
                {
                    if (data[i] != (offset + i) / 4)
                        throw new Exception("LED order");
                    Array.Copy(data, i + 1, p.Pixels, data[i] * 3, 3);
                }
                return;
            }
            if (cmd == 0xd6)
            {
                if (mode != modeId)
                    throw new Exception("write to inactive lighting");
                data.CopyTo(p.Lights, 17 * mode + offset);
                if (offset == 0 && data.Length == 9 && data[0] != 21)
                    mainOutput = data.Skip(6).Max() * 200 / 255;
                if (offset == 1)
                {
                    mainOutput = data[0] * 2;
                    if (deriveRgbOnLevel)
                        p.Lights[mode * 17 + 6] = (byte)Math.Round(data[0] * 2.55);
                }
                if (mirrorSide)
                    Array.Copy(p.Lights, 17 * mode + 14, p.Lights, 17 * (1 - mode) + 14, 3);
            }
            else if (cmd == 0xb3)
                data.CopyTo(p.Keys, offset);
            else if (cmd == 0xf5)
                data.CopyTo(p.Sleep, offset);
            else
                throw new Exception("unknown write");
        }
    }
}
