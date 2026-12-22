using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace KickDesk
{
    // An output is credited to a position only after receiving both edges.
    internal sealed class MapCheck
    {
        internal readonly Board Hardware;
        internal readonly bool FactoryOnly;
        internal readonly Dictionary<int, TestKeyCounts> Counts = new Dictionary<int, TestKeyCounts>();
        readonly Dictionary<int, int[]> positions = new Dictionary<int, int[]>();
        internal readonly HashSet<int> Done = new HashSet<int>();
        internal readonly HashSet<int> Down = new HashSet<int>();
        readonly HashSet<int> interrupted = new HashSet<int>();
        readonly HashSet<int> activeCodes = new HashSet<int>();
        internal int[] Pending = new int[0];
        internal int Last, Peak;
        internal bool FnCheck, Paused;
        internal string Note = "请直接按键，试试同时按住多个键";

        internal int Passed
        {
            get {
                return Desktop.ByLed.Count(p => Done.Contains(p));
            }
        }

        internal int[] Remaining
        {
            get {
                return Desktop.ByLed.Where(p => !Done.Contains(p)).ToArray();
            }
        }

        internal int Code(int pos)
        {
            return Desktop.TestCode(Hardware, pos);
        }

        internal string Name(int pos)
        {
            return Mapping.Position(Hardware, pos);
        }

        internal MapCheck(Board b, int fallbackMode = 1)
        {
            FactoryOnly = b == null;
            if (b == null)
            {
                var f = Offline.Factory();
                b = new Board { Mode = fallbackMode, Factory = f, Source = new Profile { Keys = f } };
            }
            Hardware = b;
            var all = Desktop.Layout().Select(x => x.Item1).ToArray();
            foreach (var group in all.Where(p => p != 86).GroupBy(Code))
                positions.Add(group.Key, group.ToArray());
            int layer = b.Mode * 4;
            FnCheck = b.Source.Get(layer, 86) == 0x5221 + layer && b.Source.Get(layer + 1, 13) == 73 &&
                      !positions.ContainsKey(73);
            if (FnCheck)
                positions[73] = new[] { 86 };
        }

        internal static int FromKey(Key key)
        {
            switch (key)
            {
                case Key.VolumeMute:
                    return 168;
                case Key.VolumeUp:
                    return 169;
                case Key.VolumeDown:
                    return 170;
                case Key.MediaNextTrack:
                    return 171;
                case Key.MediaPreviousTrack:
                    return 172;
                case Key.MediaStop:
                    return 173;
                case Key.MediaPlayPause:
                    return 174;
                default:
                    return Recording.Code(key);
            }
        }

        internal static int FromRaw(int vk, int scan, bool extended)
        {
            if (vk == 16)
                return scan == 0x36 ? 229 : 225;
            if (vk == 17)
                return extended ? 228 : 224;
            if (vk == 18)
                return extended ? 230 : 226;
            if (vk == 13 && extended)
                return 88;
            if (vk <= 0 || vk >= 255)
                return 0;
            return FromKey(KeyInterop.KeyFromVirtualKey(vk));
        }

        internal bool Input(int k, bool down, int time, bool repeat = false)
        {
            if (k == 0 || Paused)
                return false;
            if (interrupted.Contains(k))
            {
                if (!down)
                    interrupted.Remove(k);
                return false;
            }
            TestKeyCounts counter;
            if (!Counts.TryGetValue(k, out counter))
                counter = new TestKeyCounts();
            if (!counter.Accept(down, repeat, time))
                return false;
            Counts[k] = counter;
            Last = k;
            if (down)
                activeCodes.Add(k);
            else
                activeCodes.Remove(k);
            Peak = Math.Max(Peak, activeCodes.Count);
            int[] matches;
            if (!positions.TryGetValue(k, out matches))
            {
                Note = Mapping.Label(k, 4) + "   ·   未匹配基础层位置";
                return true;
            }
            if (down)
                Down.UnionWith(matches);
            else
                Down.ExceptWith(matches);
            if (matches.Length > 1)
            {
                if (!down)
                    Pending = matches;
                Note = Mapping.Label(k, 4) + " 有多个位置，松开后点选对应键帽确认";
            }
            else
            {
                int pos = matches[0];
                if (!down)
                    Done.Add(pos);
                string name = pos == 86 ? "Fn + Del" : Name(pos);
                string output = Mapping.Label(k, 4);
                Note = name + (name == output ? "" : "  →  " + output) + (down ? "   ·   按下" : "   ·   已测试");
            }
            return true;
        }

        internal bool Confirm(int pos)
        {
            if (!Pending.Contains(pos) || Down.Contains(pos))
                return false;
            Done.Add(pos);
            Pending = new int[0];
            Note = Name(pos) + "   ·   已确认位置";
            return true;
        }

        internal void Blur()
        {
            foreach (var t in Counts.Values)
                t.Blur();
            interrupted.UnionWith(activeCodes);
            activeCodes.Clear();
            Down.Clear();
        }

        internal void Resume(Func<int, bool> stillHeld)
        {
            interrupted.RemoveWhere(k => !stillHeld(k));
        }

        internal void Reset()
        {
            Blur();
            Done.Clear();
            Counts.Clear();
            Pending = new int[0];
            Peak = Last = 0;
            Note = "已清空，等待按键";
        }
    }
}
