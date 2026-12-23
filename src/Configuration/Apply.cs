using System;
using System.IO;
using System.Linq;

namespace KickDesk
{
    internal static class Apply
    {
        static bool Differs(Board current, Profile expected)
        {
            // Reading the inactive LED channel can return the active side colour,
            // a derived brightness and volatile palette bytes on firmware 4.0.18.6.
            return current.Source.Changes(expected).Any(e => e.Command != 0xd6 || e.Mode == current.Mode);
        }

        public static string BackupDir
        {
            get {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                                                        Environment.SpecialFolderOption.DoNotVerify);
                if (string.IsNullOrEmpty(root))
                    throw new IOException("无法定位当前用户的数据目录。");
                return Path.Combine(root, "Kick75Desk", "Backups");
            }
        }

        public static void Validate(Board board, Profile target)
        {
            if (board.Firmware != "4.0.18.6")
                throw new InvalidDataException("此版本仅支持读取该固件。");
            if (target.PixelMode >= 0 && target.PixelMode != board.Mode ||
                (target.Lights[board.Mode * 17] == 21) != (target.PixelMode == board.Mode))
                throw new InvalidDataException("逐键灯光只能应用于当前硬件模式。请切换键盘开关并重新读取。");
            for (int layer = 0; layer < 8; layer++)
                for (int p = 0; p < 92; p++)
                {
                    int code = target.Get(layer, p);
                    if (Advanced.IsSpecial(code))
                    {
                        Advanced.Check(target, layer / 4, code);
                        if (code >= 0x7f00 && code < 0x7f20)
                        {
                            int paired = 0x7f00 + target.Extra[Advanced.Addr(layer / 4, code) + 2];
                            if (!Enumerable.Range(0, 92).Any(x => target.Get(layer, x) == paired))
                                throw new InvalidDataException("请同时解除同一层的两个互斥键，或恢复本层。");
                        }
                    }
                }
            foreach (var diff in board.Source.Changes(target))
            {
                if (diff.Command == 0xb3)
                {
                    int layer = diff.Offset / 184, pos = diff.Offset / 2 % 92;
                    int code = target.Get(layer, pos), factory = Profile.Key(board.Factory, layer, pos);
                    if (Profile.Blanks.Contains(pos) ||
                        (code != factory &&
                         (Mapping.Protected(layer, pos) || (!Mapping.Allowed(code) && !Advanced.IsSpecial(code)) ||
                          (code == 1 && layer % 4 == 0))))
                        throw new InvalidDataException("配置中有不支持的键值或受保护键位。");
                }
                else if (diff.Command == 0xd6)
                {
                    if (diff.Mode != board.Mode)
                        throw new InvalidDataException("灯光只能写入当前硬件模式。请拨到对应模式并重新读取。");
                    int i = diff.Mode * 17 + (diff.Offset >= 9 ? 9 : 0);
                    bool main = i % 17 == 0;
                    var l = target.Lights;
                    if ((main && (l[i] < 1 || l[i] > 21 || l[i + 3] > 1)) || (!main && l[i] > 3) || l[i + 1] > 100 ||
                        l[i + 2] > 4 || l[i + (main ? 4 : 3)] > 1)
                        throw new InvalidDataException("灯光参数超出范围。");
                }
                else if (diff.Command == 0xf5)
                {
                    byte[] s = target.Sleep;
                    if (s[0] > 1 || s[1] < 5 || s[2] < 5 || s[1] > 127 || s[2] > 127 || s[3] != board.Source.Sleep[3])
                        throw new InvalidDataException("休眠参数与键盘不兼容。");
                }
                else
                    Advanced.Validate(diff, target);
            }
        }

        internal static string SaveBackup(Board live, string directory)
        {
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, "Kick75-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".k75");
            live.Source.Save(file, live.Version);
            var backup = Profile.Load(file, live.Version);
            if (backup.LightingMode != live.Mode || live.Source.Changes(backup).Any() ||
                !backup.Pixels.SequenceEqual(live.Source.Pixels))
                throw new IOException("备份校验失败，未写入。");
            return file;
        }

        public static Board Run(IDevice device, Board previous, Profile target, string directory)
        {
            var live = Board.Read(device);
            if (live.Mode != previous.Mode || !live.Version.SequenceEqual(previous.Version) ||
                !live.Factory.SequenceEqual(previous.Factory) || Differs(live, previous.Source))
                throw new IOException("键盘设置已在其他地方改变，未写入。请重新读取。");
            Validate(previous, target);
            // Preserve any inactive bytes that changed since the editor opened.
            target = target.Copy();
            int other = 17 * (1 - live.Mode);
            Array.Copy(live.Source.Lights, other, target.Lights, other, 17);
            Validate(live, target);
            // When restoring ordinary keys, remove references before clearing the slots.
            // New bindings still follow their slot data.
            var changes =
                live.Source.Changes(target)
                    .OrderBy(e => e.Command == 0xb3 &&
                                          Advanced.IsSpecial(live.Source.Get(e.Offset / 184, e.Offset / 2 % 92)) &&
                                          !Advanced.IsSpecial(target.Get(e.Offset / 184, e.Offset / 2 % 92))
                                      ? 0
                                      : 1)
                    .ToList();
            if (changes.Count == 0)
                return live;
            // Do not overwrite a vendor-specific assignment that this build could
            // not put back from the automatic backup.
            try
            {
                Validate(
                    new Board { Source = target, Factory = live.Factory, Version = live.Version, Mode = live.Mode },
                    live.Source);
            }
            catch (InvalidDataException)
            {
                throw new InvalidDataException("原配置包含本版本无法还原的特殊设置，未覆盖。请用 NuPhyIO 修改该项。");
            }
            string file = SaveBackup(live, directory);
            bool customStarted = false;
            try
            {
                var expected = target.Copy();
                foreach (var change in changes)
                {
                    if (change.Command == 0xd8 || change.Command == 0xd6)
                    {
                        if (device.Read(0xa0, 0, 8)[0] != live.Mode)
                            throw new IOException("硬件模式已改变，已停止写入。");
                        if (change.Command == 0xd8 || change.Offset == 0 && change.Data[0] == 21)
                            customStarted = true;
                    }
                    change.Apply(device);
                    // The board derives RGB bytes from brightness. Accept those bytes
                    // only in a channel for which the user edited brightness alone.
                    if (change.Command == 0xd6 && change.Data.Length == 1 && change.Offset != 0)
                    {
                        var block = device.Read(0xd5, 0, 17, change.Mode);
                        int color = change.Offset == 1 ? 6 : 14;
                        Array.Copy(block, color, expected.Lights, change.Mode * 17 + color, 3);
                    }
                }
                Board result = Board.Read(device);
                if (result.Mode != live.Mode || !result.Version.SequenceEqual(live.Version) ||
                    Differs(result, expected))
                    throw new IOException("读回结果与目标配置不同。");
                return result;
            }
            catch (Exception ex)
            {
                string recovery = "";
                if (customStarted)
                {
                    try
                    {
                        int mode = live.Mode;
                        if (device.Read(0xa0, 0, 8)[0] != mode || device.Read(0xd5, 0, 17, mode)[0] != 21)
                            throw new IOException("设备模式改变");
                        if (live.Source.PixelMode == mode)
                            Extended.Paint(device, mode, live.Source.Pixels);
                        else
                            new Edit(0xd6, 0, new[] { live.Source.Lights[mode * 17] }, mode).Apply(device);
                        recovery = "\n已恢复之前的主背光模式。";
                    }
                    catch (Exception)
                    {
                        recovery = "\n未能确认灯光恢复，请重读后检查。";
                    }
                }
                throw new IOException(
                    ex.Message + recovery + "\n部分设置可能已生效，请重读键盘。原配置已备份到\n" + file, ex);
            }
        }
    }
}
