using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace KickDesk
{
    internal sealed class SidePalette
    {
        internal static readonly string[] Labels = { "空闲", "全部完成", "执行中", "等待授权", "工具失败" };
        internal readonly string[] Colors = { "", "#00FF00", "#FFB400", "#FF0000", "#FF0000" };
        internal readonly int[] Levels = { 0, 100, 100, 100, 100 };

        internal byte[] Frame(TaskLight status)
        {
            if (status == TaskLight.Idle)
                return null;
            int i = (int)status;
            return new byte[] { 2, (byte)Levels[i], 1, 0, 0, Convert.ToByte(Colors[i].Substring(1, 2), 16),
                                Convert.ToByte(Colors[i].Substring(3, 2), 16), Convert.ToByte(Colors[i].Substring(5), 16) };
        }

        internal void Save(string dir)
        {
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, "colors.txt");
            var tmp = target + ".tmp";
            File.WriteAllLines(tmp, Enumerable.Range(1, 4).Select(i => Colors[i] + " " + Levels[i]));
            if (File.Exists(target))
                File.Replace(tmp, target, null);
            else
                File.Move(tmp, target);
        }

        internal static SidePalette Load(string dir)
        {
            var result = new SidePalette();
            var path = Path.Combine(dir, "colors.txt");
            if (!File.Exists(path))
                return result;
            var lines = File.ReadAllLines(path);
            if (lines.Length != 4)
                return result;
            for (int i = 1; i <= 4; i++)
            {
                var parts = lines[i - 1].Split(' ');
                int level;
                if (parts.Length != 2 || parts[0].Length != 7 || parts[0][0] != '#' ||
                    !parts[0].Skip(1).All(Uri.IsHexDigit) || !int.TryParse(parts[1], out level) ||
                    level < 0 || level > 100)
                    return new SidePalette();
                result.Colors[i] = parts[0];
                result.Levels[i] = level;
            }
            return result;
        }
    }

    // Only the desktop owns this temporary overlay. The editor and its draft retain the real profile.
    internal sealed class SideLights
    {
        readonly object gate = new object();
        Board owner, backedUp;
        byte[] original, last, attempted;
        int generation;
        internal int Generation { get { return Volatile.Read(ref generation); } }
        internal bool Active { get { return original != null; } }
        internal string Backup { get; private set; }

        internal void Update(int ticket, Board board, byte[] frame)
        {
            lock (gate)
            {
                if (ticket != generation || (!Active && frame == null) ||
                    (frame != null && last != null && last.SequenceEqual(frame) && attempted == null))
                    return;
                using (var hid = new Hid())
                    Change(new Protocol(hid.Exchange), board, frame, Apply.BackupDir);
            }
        }

        // Cancel queued updates and finish any active write before reading or applying a profile.
        internal void Release()
        {
            lock (gate)
            {
                generation++;
                if (!Active)
                    return;
                using (var hid = new Hid())
                    Change(new Protocol(hid.Exchange), owner, null, Apply.BackupDir);
            }
        }

        internal void Change(IDevice device, Board board, byte[] frame, string folder)
        {
            if (!Active && frame == null)
                return;
            if (frame != null && (frame.Length != 8 || frame[0] != 2 || frame[1] > 100 || frame[3] != 0))
                throw new InvalidDataException("侧灯颜色格式无效。");
            var expected = owner ?? board;
            if (expected == null || expected.Firmware != "4.0.18.6")
                throw new IOException("联动需要有线 Kick75 IO 固件 4.0.18.6。");
            int mode = expected.Mode;
            var header = device.Read(0xa0, 0, 8);
            if (header[0] != mode || !header.Skip(1).Take(5).SequenceEqual(new byte[] { 8, 4, 6, 15, 130 }) ||
                !device.Read(0xa1, 0, 8).Take(6).SequenceEqual(expected.Version) ||
                device.Read(0xd1, 0, 1)[0] != 85)
                throw new IOException("设备或模式已改变，请接回原键盘并切回原模式。");
            var current = device.Read(0xd5, 0, 17, mode).Skip(9).ToArray();
            if (!Active)
            {
                if (!current.SequenceEqual(expected.Source.Lights.Skip(17 * mode + 9).Take(8)) ||
                    current[0] > 3 || current[1] > 100 || current[2] > 4 || current[3] > 1)
                    throw new IOException("侧灯配置已变化，请先刷新键盘。");
                if (backedUp != expected || !File.Exists(Backup))
                {
                    var live = Board.Read(device);
                    if (live.Mode != mode || !live.Version.SequenceEqual(expected.Version) ||
                        !live.Source.Lights.Skip(mode * 17 + 9).Take(8).SequenceEqual(current))
                        throw new IOException("备份期间侧灯发生变化，已暂停。");
                    Backup = Apply.SaveBackup(live, folder);
                    backedUp = expected;
                }
                original = current;
                owner = expected;
            }
            else if (!current.SequenceEqual(original) && (last == null || !current.SequenceEqual(last)) &&
                     (attempted == null || !current.SequenceEqual(attempted)))
            {
                // A third party took control. Do not overwrite its changes on exit.
                Clear();
                throw new IOException("侧灯已被外部修改，已停止接管。请刷新键盘。");
            }
            var target = frame ?? original;
            if (!current.SequenceEqual(target))
            {
                if (device.Read(0xa0, 0, 8)[0] != mode ||
                    !device.Read(0xd5, 0, 17, mode).Skip(9).SequenceEqual(current))
                    throw new IOException("写入前检测到模式或侧灯变化。");
                attempted = target;
                new Edit(0xd6, 9, target, mode).Apply(device);
                if (device.Read(0xa0, 0, 8)[0] != mode)
                    throw new IOException("写入期间键盘模式发生变化。");
            }
            last = frame;
            attempted = null;
            if (frame == null)
                Clear();
        }

        void Clear()
        {
            original = last = attempted = null;
            owner = null;
        }
    }
}
