using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace KickDesk
{
    internal class Profile
    {
        const int KeyBytes = 1472;
        internal static readonly int[] Blanks = { 14, 57, 61, 78, 79, 80, 82, 83, 84 };
        public byte[] Keys, Lights, Sleep;
        public byte[] Extra = new byte[Extended.Length];
        public byte[] Pixels = new byte[240];
        public int PixelMode = -1;
        public int LightingMode = -1;

        public Profile Copy()
        {
            return new Profile { Keys = Keys.ToArray(),      Lights = Lights.ToArray(), Sleep = Sleep.ToArray(),
                                 Extra = Extra.ToArray(),    Pixels = Pixels.ToArray(), PixelMode = PixelMode,
                                 LightingMode = LightingMode };
        }

        public static byte[] ReadKeys(IDevice d, int cmd)
        {
            var data = new byte[KeyBytes];
            for (int a = 0; a < KeyBytes; a += 56)
            {
                int n = Math.Min(56, KeyBytes - a);
                d.Read(cmd, a, n).CopyTo(data, a);
            }
            return data;
        }

        public static Profile Read(IDevice d)
        {
            return new Profile { Keys = ReadKeys(d, 0xb2),
                                 Lights = d.Read(0xd5, 0, 17, 0).Concat(d.Read(0xd5, 0, 17, 1)).ToArray(),
                                 Sleep = d.Read(0xf3, 0, 4), Extra = Extended.Read(d) };
        }

        public static int Key(byte[] keys, int layer, int pos)
        {
            int a = (layer * 92 + pos) * 2;
            return keys[a] * 256 + keys[a + 1];
        }

        public int Get(int layer, int pos)
        {
            return Key(Keys, layer, pos);
        }

        public void Set(int layer, int pos, int code)
        {
            int a = 2 * (layer * 92 + pos);
            Keys[a] = (byte)(code >> 8);
            Keys[a + 1] = (byte)code;
        }

        public IEnumerable<Edit> Changes(Profile target)
        {
            foreach (var change in Extended.Delta(Extra, target.Extra))
                yield return change;
            for (int i = 0; i < KeyBytes; i += 2)
            {
                if (Keys[i] != target.Keys[i] || Keys[i + 1] != target.Keys[i + 1])
                    yield return new Edit(0xb3, i, target.Keys.Skip(i).Take(2).ToArray());
            }
            foreach (int start in new[] { 0, 9, 17, 26 })
            {
                int n = start % 17 == 0 ? 9 : 8;
                var a = Lights.Skip(start).Take(n).ToArray();
                var b = target.Lights.Skip(start).Take(n).ToArray();
                if (a.SequenceEqual(b))
                    continue;
                if (start % 17 == 0 && a.Skip(1).SequenceEqual(b.Skip(1)))
                {
                    yield return new Edit(0xd6, 0, new[] { b[0] }, start / 17);
                    continue;
                }
                if (a.Where((x, i) => i != 1 && x != b[i]).Any())
                    yield return new Edit(0xd6, start % 17, b, start / 17);
                else
                    yield return new Edit(0xd6, start % 17 + 1, new[] { b[1] }, start / 17);
            }
            if (!Sleep.SequenceEqual(target.Sleep))
                yield return new Edit(0xf5, 0, target.Sleep.ToArray());
            if (target.PixelMode >= 0 && (PixelMode != target.PixelMode || !Pixels.SequenceEqual(target.Pixels)))
                yield return new Edit(0xd8, 0, target.Pixels.ToArray(), target.PixelMode);
        }

        static readonly byte[] Magic = Encoding.ASCII.GetBytes("Kick75Desk/19F5-1026/3\n");
        static readonly byte[] ModeMagic = Encoding.ASCII.GetBytes("Kick75Desk/19F5-1026/4\n");

        public void Save(string name, byte[] version)
        {
            if (LightingMode > 1 || LightingMode < 0)
                throw new InvalidDataException("备份没有当前硬件模式。");
            var body = ModeMagic.Concat(version)
                           .Concat(Keys)
                           .Concat(Lights)
                           .Concat(Sleep)
                           .Concat(Extra)
                           .Concat(new[] { (byte)(PixelMode + 1) })
                           .Concat(Pixels)
                           .Concat(new[] { (byte)LightingMode })
                           .ToArray();
            using (var digest = SHA256.Create())
            {
                File.WriteAllBytes(name, body.Concat(digest.ComputeHash(body)).ToArray());
            }
        }

        public static Profile Load(string name, byte[] version, Profile baseline = null)
        {
            const int payload = 6 + KeyBytes + 34 + 4;
            bool legacy = baseline != null && new FileInfo(name).Length == Magic.Length + payload + 32;
            int n = Magic.Length + payload + (legacy ? 0 : Extended.Length);
            bool tagged = !legacy && new FileInfo(name).Length == n + 242 + 32;
            bool rgb = tagged || !legacy && new FileInfo(name).Length == n + 241 + 32;
            if (rgb)
                n += 241;
            if (tagged)
                n++;
            if (new FileInfo(name).Length != n + 32)
                throw new InvalidDataException("配置文件大小不匹配。");
            var bytes = File.ReadAllBytes(name);
            using (var digest = SHA256.Create())
            {
                if (!bytes.Take(Magic.Length)
                         .SequenceEqual(legacy   ? Encoding.ASCII.GetBytes("Kick75Desk/19F5-1026/2\n")
                                        : tagged ? ModeMagic
                                                 : Magic) ||
                    !bytes.Skip(n).SequenceEqual(digest.ComputeHash(bytes, 0, n)))
                    throw new InvalidDataException("文件格式错误或内容损坏。");
            }
            if (!bytes.Skip(Magic.Length).Take(6).SequenceEqual(version))
                throw new InvalidDataException("配置与当前固件版本不同。");
            int k = Magic.Length + 6;
            if (tagged)
                n--;
            if (tagged && bytes[n] > 1)
                throw new InvalidDataException("备份中的硬件模式无效。");
            if (rgb && bytes[n - 241] > 2)
                throw new InvalidDataException("逐键灯光模式无效。");
            return new Profile { Keys = bytes.Skip(k).Take(KeyBytes).ToArray(),
                                 Lights = bytes.Skip(k + KeyBytes).Take(34).ToArray(),
                                 Sleep = bytes.Skip(k + KeyBytes + 34).Take(4).ToArray(),
                                 Extra = legacy ? baseline.Extra.ToArray()
                                                : bytes.Skip(Magic.Length + payload).Take(Extended.Length).ToArray(),
                                 PixelMode = rgb ? bytes[n - 241] - 1 : -1,
                                 LightingMode = tagged ? bytes[n] : -1,
                                 Pixels = rgb                ? bytes.Skip(n - 240).Take(240).ToArray()
                                          : baseline == null ? new byte[240]
                                                             : baseline.Pixels.ToArray() };
        }

        public bool PrepareImport(Board board, bool allowUntagged = false)
        {
            int active = board.Mode;
            bool same = LightingMode == active || LightingMode < 0 && allowUntagged;
            // Inactive lighting bytes may contain a scaled brightness or a live colour
            // from the opposite bank. Never use these bytes as a restore target.
            int other = (1 - active) * 17;
            Array.Copy(board.Source.Lights, other, Lights, other, 17);
            if (!same || (PixelMode >= 0 && PixelMode != active))
            {
                Lights = board.Source.Lights.ToArray();
                Pixels = board.Source.Pixels.ToArray();
                PixelMode = board.Source.PixelMode;
                same = false;
            }
            LightingMode = active;
            return same;
        }
    }

    internal class Edit
    {
        public readonly int Command, Offset, Mode;
        public readonly byte[] Data;
        public byte[] Previous;

        public Edit(int cmd, int at, byte[] bytes, int mode = 0)
        {
            Command = cmd;
            Offset = at;
            Data = bytes;
            Mode = mode;
        }

        public void Apply(IDevice d)
        {
            if (Command == 0xc3)
            {
                Macros.Send(d, this);
                return;
            }
            if (Command == 0xd8)
            {
                Extended.Paint(d, Mode, Data);
                return;
            }
            d.Write(Command, Offset, Data, Mode);
            // Kick75 IO 4.0.18.6 echoes the percentage in a full main-light
            // block, but drives the LEDs from RGB until it gets a level command.
            // Send it immediately, preserving the hue even when the level is 0.
            // A black swatch must stay off (a level command would turn it white).
            if (Command == 0xd6 && Offset == 0 && Data.Length == 9 && Data[0] != 21 &&
                Data[4] == 0 && (Data[6] | Data[7] | Data[8]) != 0)
            {
                if (d.Read(0xa0, 0, 8)[0] != Mode)
                    throw new IOException("硬件模式已改变，已停止写入。");
                d.Write(0xd6, 1, new[] { Data[1] }, Mode);
            }
            int read = Command == 0xf5 ? 0xf3 : Command - 1;
            System.Threading.Thread.Sleep(Command == 0xd6 ? 170 : 35);
            // Kick75 4.0.18.6 echoes a lighting offset but always returns bytes from 0.
            byte[] current = read == 0xd5 ? d.Read(read, 0, 17, Mode).Skip(Offset).Take(Data.Length).ToArray()
                                          : d.Read(read, Offset, Data.Length, Mode);
            if (!current.SequenceEqual(Data))
                throw new IOException("写入后读回的配置不一致，请重新读取键盘。");
        }
    }

    internal class Board
    {
        public Profile Source;
        public byte[] Factory, Version;
        public int Mode;

        public string Firmware
        {
            get {
                return Version[2] + "." + Version[1] + "." + Version[0] +
                       (Version[3] == 170 ? "." + (Version[4] + 256 * Version[5]) : "");
            }
        }

        public static Board Read(IDevice d)
        {
            var header = d.Read(0xa0, 0, 8);
            if (header[0] > 1 || !header.Skip(1).Take(5).SequenceEqual(new byte[] { 8, 4, 6, 15, 130 }))
                throw new IOException("该键盘的矩阵与 Kick75 IO 不匹配，已停止。");
            var b = new Board { Mode = header[0], Version = d.Read(0xa1, 0, 8).Take(6).ToArray(),
                                Factory = Profile.ReadKeys(d, 0xb1), Source = Profile.Read(d) };
            b.Source.Pixels = Extended.LedFrame(d).Take(240).ToArray();
            if (d.Read(0xa0, 0, 8)[0] != b.Mode)
                throw new IOException("读取期间系统开关改变，请保持当前模式并刷新。");
            b.Source.LightingMode = b.Mode;
            if (b.Source.Lights[b.Mode * 17] == 21)
                b.Source.PixelMode = b.Mode;
            if (Profile.Key(b.Factory, 4, 0) != 41 || Profile.Key(b.Factory, 4, 46) != 4 ||
                Profile.Key(b.Factory, 4, 86) != 0x5225 || Profile.Key(b.Factory, 4, 74) != 0xa8 ||
                Profile.Key(b.Factory, 4, 90) != 0xa9 || Profile.Key(b.Factory, 4, 91) != 0xaa)
                throw new IOException("出厂键位与已知布局不匹配，已停止。");
            return b;
        }

        public static Board Connect()
        {
            using (var hid = new Hid()) return Read(new Protocol(hid.Exchange));
        }
    }
}
