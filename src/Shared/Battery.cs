using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace KickDesk
{
    internal sealed class Battery
    {
        internal int Level = -1;
        internal bool Cached;
        internal string Detail = "未取得键盘电量。请通过蓝牙连接 Kick75 IO。";
        internal string Label
        {
            get { return Level < 0 ? "电量 —" : (Cached ? "上次 " : "蓝牙 ") + Level + "%"; }
        }

        internal static Battery Select(IEnumerable<Tuple<string, int, bool>> sources)
        {
            var all = sources.ToArray();
            var present = all.Where(x => x.Item3).ToArray();
            var candidates = present.Length > 0 ? present : all;
            var result = new Battery();
            if (all.Length > 0)
                result.Detail = string.Join("\n", all.Select(x => x.Item1 + (x.Item3 ? " · 系统报告 " : " · 上次记录 ") +
                    (x.Item2 >= 0 && x.Item2 <= 100 ? x.Item2 + "%" : "无电量数据")));
            if (candidates.Length == 1 && candidates[0].Item2 >= 0 && candidates[0].Item2 <= 100)
            {
                result.Level = candidates[0].Item2;
                result.Cached = !candidates[0].Item3;
            }
            return result;
        }

        internal static Battery Read()
        {
            try
            {
#if AVALONIA
                return Linux("/sys/class/power_supply");
#else
                return DeviceLinks.Read().BatteryInfo;
#endif
            }
            catch (Exception)
            {
                return new Battery();
            }
        }

#if AVALONIA
        internal static Battery Linux(string root)
        {
            var sources = new List<Tuple<string, int, bool>>();
            foreach (string dir in Directory.EnumerateDirectories(root))
            {
                try
                {
                    var model = Path.Combine(dir, "model_name");
                    var name = File.Exists(model) ? File.ReadAllText(model).Trim() : "";
                    if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^Kick75 IO-[123]$",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                        continue;
                    int n;
                    if (int.TryParse(File.ReadAllText(Path.Combine(dir, "capacity")), out n))
                        sources.Add(Tuple.Create(name, n, true));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return Select(sources);
        }
#endif
    }
}
