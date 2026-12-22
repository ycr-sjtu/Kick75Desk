using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

namespace KickDesk
{
    internal sealed class Stroke
    {
        public int Key, Delay;
        public bool Down;

        public Stroke(int k, bool down, int delay)
        {
            Key = k;
            Down = down;
            Delay = delay;
        }

        public string Label(int mode)
        {
            return Mapping.Label(Key, Key >= 224 ? mode * 4 : 4);
        }

        public string Description(int mode)
        {
            return (Down ? "↓  按下    " : "↑  释放    ") + Label(mode) + "    ·    等待 " + Delay + " ms";
        }

        public override string ToString()
        {
            return Description(1);
        }
    }
    internal sealed class MacroTake
    {
        readonly List<Stroke> actions;
        readonly List<int> held = new List<int>();
        readonly int capacity, delay;
        Stroke previous;
        long lastTime;

        public MacroTake(List<Stroke> list, int capacity = 496, int fixedDelay = -1)
        {
            if (fixedDelay < -1 || fixedDelay > 65535)
                throw new InvalidDataException("录制间隔应为 0–65535 毫秒。");
            actions = list;
            this.capacity = capacity;
            delay = fixedDelay;
        }

        public bool Full
        {
            get {
                return actions.Count + held.Count + 2 > capacity;
            }
        }

        public bool Record(int key, bool down, long time)
        {
            if (!Macros.IsKey(key) || down == held.Contains(key) || (down && Full))
                return false;
            if (down)
                held.Add(key);
            else
                held.Remove(key);
            // The board waits after each transition. A new take never retimes an older one.
            if (previous != null && delay < 0)
                previous.Delay = (int)Math.Max(1L, Math.Min(65535L, time - lastTime));
            previous = new Stroke(key, down, delay < 0 ? 10 : delay);
            actions.Add(previous);
            lastTime = time;
            return true;
        }

        public void Finish(long time)
        {
            while (held.Count > 0)
                Record(held[held.Count - 1], false, Math.Max(time, lastTime + 10));
        }
    }
    internal static class Macros
    {
        public static List<Stroke> Repeat(List<Stroke> sequence, int times, int between, int capacity = 496)
        {
            Check(sequence);
            if (sequence.Count == 0 || times < 1 || times > 496 || between < 0 || between > 65535)
                throw new InvalidDataException("请检查重复次数和轮次间隔。");
            if (sequence.Count * times > Math.Min(496, capacity))
                throw new InvalidDataException("展开后超过本组剩余容量，请减少重复次数。");
            var result = new List<Stroke>();
            for (int round = 0; round < times; round++)
            {
                foreach (var e in sequence)
                    result.Add(new Stroke(e.Key, e.Down, e.Delay));
                if (round + 1 < times)
                    result.Last().Delay = between;
            }
            return result;
        }

        public static void CopyToEmpty(Profile p, int sourceMode, int slot, int destMode, int destSlot)
        {
            var seq = Get(p, sourceMode, slot);
            if (seq.Count == 0 || Get(p, destMode, destSlot).Count > 0)
                throw new InvalidDataException("请选择有内容的宏和空闲的目标槽。");
            Put(p, destMode, destSlot, seq);
        }

        public static void Bind(Profile p, int layer, int pos, int slot, bool remove, byte[] factory)
        {
            if (layer < 0 || layer >= 8 || pos < 0 || pos >= 92 || Profile.Blanks.Contains(pos) ||
                Mapping.Protected(layer, pos) || slot < 0 || slot > 31)
                throw new InvalidDataException("该位置无法绑定宏。");
            int old = p.Get(layer, pos), binding = 0x7700 + slot;
            if (remove)
            {
                if (old != binding)
                    throw new InvalidDataException("该位置没有绑定此宏。");
                p.Set(layer, pos, Profile.Key(factory, layer, pos));
            }
            else
            {
                if (Advanced.IsSpecial(old) && old != binding)
                    throw new InvalidDataException("请先解除此位置的宏或高级键。");
                Advanced.Check(p, layer / 4, binding);
                p.Set(layer, pos, binding);
            }
        }

        public static bool IsKey(int k)
        {
            return (k >= 4 && k <= 115 || k >= 209 && k <= 220 || k >= 224 && k <= 231) &&
                   Mapping.Labels.ContainsKey(k);
        }

        public static List<Stroke> Get(Profile p, int mode, int slot)
        {
            int start = mode * 2048, off = BitConverter.ToUInt16(p.Extra, start + slot * 2);
            var list = new List<Stroke>();
            if (off == 0 || off == 65535 || off == 2048)
                return list;
            if (off < 64 || off % 4 != 0)
                throw new InvalidDataException("宏地址无效。");
            for (; off <= 2044; off += 4)
            {
                int a = off + start;
                byte flags = p.Extra[a + 2], key = p.Extra[a + 3];
                if (key == 0 && list.Count == 0 && (flags == 128 || flags == 0))
                    return list;
                if ((flags & 63) != 0 || !IsKey(key))
                    throw new InvalidDataException("宏包含不支持的动作，已保留原始数据。");
                list.Add(new Stroke(key, (flags & 64) != 0, BitConverter.ToUInt16(p.Extra, a)));
                if ((flags & 128) != 0)
                    return list;
            }
            throw new InvalidDataException("宏缺少结束标记。");
        }

        public static void Check(List<Stroke> actions)
        {
            var held = new HashSet<int>();
            foreach (var e in actions)
            {
                if (!IsKey(e.Key) || e.Delay < 0 || e.Delay > 65535 ||
                    !(e.Down ? held.Add(e.Key) : held.Remove(e.Key)))
                    throw new InvalidDataException("请检查动作顺序、按键和延时。每次按下需对应一次释放。");
            }
            if (held.Count != 0)
                throw new InvalidDataException("宏结束前请释放所有按键。");
        }

        public static void Put(Profile p, int mode, int slot, List<Stroke> actions)
        {
            Check(actions);
            var all = Enumerable.Range(0, 32).Select(i => Get(p, mode, i)).ToArray();
            all[slot] = actions;
            int end = 64 + 4 * all.Sum(x => x.Count);
            if (end > 2048)
                throw new InvalidDataException("该模式的宏空间已满，全部宏共可存放 496 个动作。");
            var raw = new byte[2048];
            if (end > 64)
            {
                int next = 64;
                for (int i = 0; i < 32; i++)
                {
                    int ptr = all[i].Count > 0 ? next : end == 2048 ? 65535 : end;
                    raw[2 * i] = (byte)ptr;
                    raw[2 * i + 1] = (byte)(ptr >> 8);
                    for (int j = 0; j < all[i].Count; j++)
                    {
                        Stroke e = all[i][j];
                        raw[next++] = (byte)e.Delay;
                        raw[next++] = (byte)(e.Delay >> 8);
                        raw[next++] = (byte)((e.Down ? 64 : 0) + (j == all[i].Count - 1 ? 128 : 0));
                        raw[next++] = (byte)e.Key;
                    }
                }
                if (end < 2048)
                    raw[end + 2] = 128;
            }
            raw.CopyTo(p.Extra, mode * 2048);
        }

        // Data first. Publish the new directory only after each changed data block verified.
        public static void Send(IDevice d, Edit edit)
        {
            try
            {
                SendDifferences(d, edit);
            }
            catch (Exception error)
            {
                try
                {
                    var now = new byte[2048];
                    for (int i = 0; i < 2048; i += 56)
                        d.Read(0xc2, edit.Offset + i, Math.Min(56, 2048 - i)).CopyTo(now, i);
                    // Restore only if no third-party bytes appeared in the bank.
                    for (int i = 0; i < 2048; i++)
                        if (now[i] != edit.Data[i] && now[i] != edit.Previous[i])
                            throw new IOException("检测到外部更改。");
                    var restore = new Edit(0xc3, edit.Offset, edit.Previous) { Previous = now };
                    SendDifferences(d, restore);
                }
                catch (Exception)
                {
                    throw new IOException("宏写入中断，无法确认自动恢复。请检查备份。", error);
                }
                throw new IOException("宏写入中断，该组宏已还原。", error);
            }
        }

        static void SendDifferences(IDevice d, Edit edit)
        {
            foreach (var region in new[] { new[] { 64, 2048 }, new[] { 0, 64 } })
            {
                for (int i = region[0]; i < region[1]; i += 56)
                {
                    int n = Math.Min(56, region[1] - i), first = 0;
                    while (first < n && edit.Data[i + first] == edit.Previous[i + first])
                        first++;
                    if (first == n)
                        continue;
                    while (n > first && edit.Data[i + n - 1] == edit.Previous[i + n - 1])
                        n--;
                    n = (n + 3) & ~3;
                    first &= ~3;
                    byte[] piece = edit.Data.Skip(i + first).Take(n - first).ToArray();
                    int offset = edit.Offset + i + first;
                    d.Write(0xc3, offset, piece);
                    System.Threading.Thread.Sleep(35);
                    if (!d.Read(0xc2, offset, piece.Length).SequenceEqual(piece))
                        throw new IOException("宏数据校验失败。");
                }
            }
        }
    }

    internal static class Advanced
    {
        public static bool IsSpecial(int code)
        {
            return code >= 0x7700 && code < 0x7720 || code >= 0x7f00 && code < 0x7f20 ||
                   code >= 0x7f40 && code < 0x7f60 || code >= 0x7f80 && code < 0x7fa0;
        }

        public static int Word(byte[] b, int a)
        {
            return b[a] * 256 + b[a + 1];
        }

        public static void Put(byte[] b, int a, int value)
        {
            b[a] = (byte)(value >> 8);
            b[a + 1] = (byte)value;
        }

        public static int Addr(int mode, int code)
        {
            int slot = mode * 32 + (code & 31);
            return code >= 0x7f80   ? Extended.Toggle + slot * 2
                   : code >= 0x7f40 ? Extended.Tap + slot * 8
                                    : Extended.Pair + slot * 4;
        }

        public static int Free(Profile p, int mode, int family, int except = -1)
        {
            var taken = new HashSet<int>();
            for (int layer = mode * 4; layer < mode * 4 + 4; layer++)
                for (int pos = 0; pos < 92; pos++)
                    taken.Add(p.Get(layer, pos));
            for (int i = 0; i < 32; i++)
                if (!taken.Contains(family + i) && family + i != except)
                    return family + i;
            throw new InvalidDataException("该模式没有空闲的高级键槽位。");
        }

        public static bool Simple(int code)
        {
            return code != 0 && code != 1 && Mapping.Allowed(code) && code < 0x7000;
        }

        public static int PairRule(Profile p, int layer, int code, int set = -1)
        {
            int m = layer / 4;
            if (code < 0x7f00 || code >= 0x7f20 || set < -1 || set > 3)
                throw new InvalidDataException("互斥键设置无效。");
            Check(p, m, code);
            int a = Addr(m, code), other = 0x7f00 + p.Extra[a + 2], b = Addr(m, other);
            Check(p, m, other);
            if (!Enumerable.Range(0, 92).Any(i => p.Get(layer, i) == code) ||
                !Enumerable.Range(0, 92).Any(i => p.Get(layer, i) == other))
                throw new InvalidDataException("本层缺少配对键。");
            if (set >= 0)
            {
                p.Extra[a + 3] = (byte)(set == 1 || set == 2 ? 1 : 0);
                p.Extra[b + 3] = (byte)(set == 1 || set == 3 ? 1 : 0);
            }
            return p.Extra[a + 3] == 1 ? (p.Extra[b + 3] == 1 ? 1 : 2) : (p.Extra[b + 3] == 1 ? 3 : 0);
        }

        public static void Check(Profile p, int mode, int code)
        {
            if (code < 0x7f00)
            {
                var list = Macros.Get(p, mode, code & 31);
                if (list.Count == 0)
                    throw new InvalidDataException("绑定的宏为空，请先录制或解除绑定。");
                Macros.Check(list);
                return;
            }
            int a = Addr(mode, code);
            var b = p.Extra;
            if (!Simple(Word(b, a)))
                throw new InvalidDataException("高级键的输出无效。");
            if (code >= 0x7f80)
                return;
            if (code >= 0x7f40)
            {
                int ms = Word(b, a + 6);
                if (ms < 10 || ms > 1000 || !Simple(Word(b, a + 2)) || !Simple(Word(b, a + 4)))
                    throw new InvalidDataException("多击键的动作或延时无效。");
            }
            else
            {
                int other = b[a + 2];
                if (other > 31 || other == (code & 31) || b[a + 3] > 1 ||
                    b[Addr(mode, 0x7f00 + other) + 2] != (code & 31))
                    throw new InvalidDataException("互斥键需要成对设置。");
            }
        }

        public static void Validate(Edit e, Profile p)
        {
            if (e.Command == 0xc3)
            {
                int m = e.Offset / 2048;
                for (int i = 0; i < 32; i++)
                    Macros.Check(Macros.Get(p, m, i));
            }
            else if (e.Command == 0xe2)
            {
                if (e.Data[0] < 1 || e.Data[0] > 3 || e.Data.Skip(1).Any(x => x > 1))
                    throw new InvalidDataException("按键防抖或快捷键锁定参数无效。");
            }
            else if (e.Command == 0xb6 || e.Command == 0xb9 || e.Command == 0xbc)
            {
                if (e.Data.All(x => x == 255) || e.Data.All(x => x == 0))
                    return;
                int slot = e.Offset / e.Data.Length;
                Check(p, slot / 32, (e.Command == 0xb6 ? 0x7f00 : e.Command == 0xb9 ? 0x7f40 : 0x7f80) + (slot % 32));
            }
            else if (e.Command != 0xd8)
                throw new InvalidDataException("未知设置。");
        }

        public static string Summary(Profile p, int mode, int code)
        {
            if (!IsSpecial(code))
                return Mapping.Label(code, mode * 4);
            if (code < 0x7f00)
            {
                var l = Macros.Get(p, mode, code & 31);
                return "宏 " + (1 + (code & 31)) + " · " + l.Count + " 动作";
            }
            var b = p.Extra;
            int a = Addr(mode, code);
            if (Word(b, a) == 65535 || Word(b, a) == 0)
                return "未使用";
            Func<int, string> key = i => Mapping.Label(Word(b, a + i), mode * 4);
            if (code >= 0x7f80)
                return "切换 " + key(0);
            if (code >= 0x7f40)
                return key(0) + " / " + key(2) + " / " + key(4) + "   " + Word(b, a + 6) + " ms";
            return key(0) + "  ·  与槽 " + (1 + b[a + 2]) + " 互斥  ·  优先位 " + b[a + 3];
        }
    }
}
