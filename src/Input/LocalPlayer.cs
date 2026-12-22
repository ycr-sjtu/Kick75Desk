using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace KickDesk
{
    // Only the keys registered by the user generate WM_HOTKEY. No keyboard hook.
    internal sealed class LocalRule
    {
        public int Trigger, Style, Gap;
        public List<Stroke> Events;
        internal static readonly string[] Styles = { "单次", "再按停止", "松开停止" };
        internal static readonly int[] Keys = Enumerable.Range(58, 11)
                                                  .Concat(Enumerable.Range(104, 12))
                                                  .Concat(new[] { 73, 74, 75, 76, 77, 78 })
                                                  .ToArray();

        internal LocalRule(int key, int style, int gap, List<Stroke> actions)
        {
            if (!Keys.Contains(key) || style < 0 || style >= Styles.Length || gap < 20 || gap > 65535)
                throw new InvalidDataException("请选择触发键、播放方式和 20–65535 毫秒的轮间等待。");
            if (actions == null || actions.Count == 0 || actions.Count > 496)
                throw new InvalidDataException("本机宏应有 1–496 个动作。");
            Macros.Check(actions);
            foreach (var e in actions)
                NativeOutput.Validate(e.Key);
            Trigger = key;
            Style = style;
            Gap = gap;
            Events = actions.Select(e => new Stroke(e.Key, e.Down, e.Delay)).ToList();
        }

        internal static void Check(IList<LocalRule> list)
        {
            if (list.Count == 0 || list.Count > Keys.Length)
                throw new InvalidDataException("请先添加一条规则。");
            var keys = new HashSet<int>(list.Select(e => e.Trigger));
            if (keys.Count != list.Count)
                throw new InvalidDataException("同一个触发键只能使用一次。");
            foreach (var rule in list)
                if (rule.Events.Any(e => keys.Contains(e.Key) || e.Key == 68))
                    throw new InvalidDataException("输出不能包含任一已用触发键或停止组合中的 F11，以防重复触发。");
        }

        internal string Summary()
        {
            return Mapping.Label(Trigger, 4) + "   →   " +
                   (Events.Count == 2 ? Mapping.Label(Events[0].Key, 4) : Events.Count + " 动作") + "    ·    " +
                   Styles[Style];
        }
    }

    internal static class NativeOutput
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Mouse
        {
            internal int dx, dy, data;
            internal uint flags, time;
            internal UIntPtr extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Keyboard
        {
            internal ushort vk, scan;
            internal uint flags, time;
            internal UIntPtr extra;
        }

        [StructLayout(LayoutKind.Explicit)]
        internal struct Payload
        {
            [FieldOffset(0)]
            internal Mouse mouse;
            [FieldOffset(0)]
            internal Keyboard key;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct Input
        {
            internal uint type;
            internal Payload payload;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern uint SendInput(uint count, Input[] keys, int size);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int vk);

        [DllImport("user32.dll")]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint flags, uint vk);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);

        static readonly int[] named = { 13,  27, 8,   9,   32,  189, 187, 219, 221,
                                        220, 0,  186, 222, 192, 188, 190, 191, 20 };
        static readonly int[] nav = { 44,  145, 19, 45, 36, 33, 46,  35,  34,  39,  37,  40,  38, 144, 111, 106,
                                      109, 107, 13, 97, 98, 99, 100, 101, 102, 103, 104, 105, 96, 110, 0,   93 };
        static readonly int[] mods = { 162, 160, 164, 91, 163, 161, 165, 92 };
        static readonly int[] buttons = { 2, 4, 8, 16, 32, 64, 128, 256, 128, 256 };

        internal static int Vk(int k)
        {
            if (k >= 4 && k <= 29)
                return 65 + k - 4;
            if (k >= 30 && k <= 39)
                return 48 + (k - 29) % 10;
            if (k >= 40 && k <= 57)
                return named[k - 40];
            if (k >= 58 && k <= 69)
                return 112 + k - 58;
            if (k >= 70 && k <= 101)
                return nav[k - 70];
            if (k >= 104 && k <= 115)
                return 124 + k - 104;
            if (k >= 224 && k <= 231)
                return mods[k - 224];
            return 0;
        }

        internal static void Validate(int k)
        {
            if (Vk(k) == 0 && !(k >= 209 && k <= 213 || k >= 217 && k <= 220))
                throw new InvalidDataException("本机播放不支持该动作。");
        }

        internal static bool EmergencyDown()
        {
            // Also stop when the macro itself has Shift or Win held and Windows
            // therefore does not match the registered Ctrl+Alt+F11 chord.
            return (GetAsyncKeyState(122) & 0x8000) != 0 && (GetAsyncKeyState(17) & 0x8000) != 0 &&
                   (GetAsyncKeyState(18) & 0x8000) != 0;
        }

        internal static Input Pack(int k, bool down)
        {
            Validate(k);
            var input = new Input();
            if (k >= 209 && k <= 220)
            {
                var mouse = new Mouse();
                if (k <= 213)
                {
                    mouse.flags = (uint)buttons[2 * (k - 209) + (down ? 0 : 1)];
                    if (k >= 212)
                        mouse.data = k - 211;
                }
                else
                {
                    mouse.flags = k <= 218 ? 0x800u : 0x1000u;
                    mouse.data = k == 217 || k == 220 ? 120 : -120;
                }
                input.payload.mouse = mouse;
            }
            else
            {
                input.type = 1;
                bool ext = k == 70 || k >= 73 && k <= 84 || k == 88 || k == 101 || k == 227 || k == 228 || k == 230 ||
                           k == 231;
                input.payload.key = new Keyboard { vk = (ushort)Vk(k), flags = (down ? 0u : 2u) | (ext ? 1u : 0u) };
            }
            return input;
        }

        internal static void Send(int k, bool down)
        {
            if (k >= 217 && k <= 220 && !down)
                return;
            if (SendInput(1, new[] { Pack(k, down) }, Marshal.SizeOf(typeof(Input))) != 1)
                throw new IOException("Windows 未接受动作。请检查目标窗口权限。");
        }
    }

    // All transitions, including cancellation and release, run on the same UI thread.
    internal sealed class Playback
    {
        readonly Action<int, bool> emit;
        readonly List<int> held = new List<int>();
        int index;

        internal int Rounds { get; private set; }

        internal LocalRule Rule { get; private set; }

        internal Playback(Action<int, bool> output)
        {
            emit = output;
        }

        internal void Start(LocalRule rule)
        {
            Stop();
            Rule = rule;
            index = Rounds = 0;
        }

        internal int Step()
        {
            var rule = Rule;
            if (rule == null)
                return -1;
            if (index == rule.Events.Count)
            {
                if (rule.Style == 0)
                {
                    Stop();
                    return -1;
                }
                index = 0;
            }
            var e = rule.Events[index++];
            try
            {
                emit(e.Key, e.Down);
                if (e.Down)
                    held.Add(e.Key);
                else
                    held.Remove(e.Key);
            }
            catch
            {
                Stop();
                throw;
            }
            if (index == rule.Events.Count)
            {
                Rounds++;
                if (rule.Style == 0)
                {
                    Stop();
                    return -1;
                }
                return rule.Gap;
            }
            return e.Delay;
        }

        internal void Stop()
        {
            Rule = null;
            for (int i = held.Count - 1; i >= 0; i--)
            {
                try
                {
                    emit(held[i], false);
                    held.RemoveAt(i);
                }
                catch
                {
                }
            }
            if (held.Count > 0)
                throw new IOException("部分释放事件未送达，请手动按下并松开对应的键或鼠标按钮。");
        }
    }

    internal sealed class LocalPlayer : IDisposable
    {
        readonly IntPtr window;
        readonly HwndSource source;
        readonly Dictionary<int, LocalRule> registered = new Dictionary<int, LocalRule>();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Input);
        readonly DispatcherTimer debounce =
            new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
        readonly HashSet<int> waitingForUp = new HashSet<int>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        readonly Playback player = new Playback(NativeOutput.Send);
        readonly Func<IntPtr, bool> permit;
        readonly Action<string> status;
        IntPtr target;
        const int Emergency = 0x4150;
        long due;
        bool attached, stopRegistered;

        internal bool Active
        {
            get {
                return player.Rule != null;
            }
        }

        internal int Count
        {
            get {
                return player.Rounds;
            }
        }

        internal LocalPlayer(Window owner, Action<string> update, Func<IntPtr, bool> allowed)
        {
            window = new WindowInteropHelper(owner).EnsureHandle();
            source = HwndSource.FromHwnd(window);
            status = update;
            permit = allowed;
            timer.Tick += delegate
            {
                Tick();
            };
            debounce.Tick += delegate
            {
                waitingForUp.RemoveWhere(k => (NativeOutput.GetAsyncKeyState(NativeOutput.Vk(k)) & 0x8000) == 0);
                if (waitingForUp.Count == 0)
                    debounce.Stop();
            };
        }

        internal void Enable(IList<LocalRule> rules)
        {
            LocalRule.Check(rules);
            if (attached)
                throw new InvalidOperationException();
            try
            {
                source.AddHook(Message);
                attached = true;
                stopRegistered = NativeOutput.RegisterHotKey(window, Emergency, 0x4003, 122);
                if (!stopRegistered)
                    throw new IOException("停止键 Ctrl + Alt + F11 被占用，未启用。");
                foreach (var rule in rules)
                {
                    int id = Emergency + 1 + rule.Trigger;
                    if (!NativeOutput.RegisterHotKey(window, id, 0x4000, (uint)NativeOutput.Vk(rule.Trigger)))
                        throw new IOException(Mapping.Label(rule.Trigger, 4) + " 已被占用，全部规则均未启用。");
                    registered.Add(id, rule);
                }
            }
            catch
            {
                Dispose();
                throw;
            }
            status("已启用   ·   请到目标窗口按触发键");
        }

        IntPtr Message(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg != 0x312 || !attached)
                return IntPtr.Zero;
            int id = w.ToInt32();
            LocalRule rule;
            if (id == Emergency)
            {
                handled = true;
                Stop("紧急停止");
            }
            else if (registered.TryGetValue(id, out rule))
            {
                handled = true;
                // Sending output can reset Windows' MOD_NOREPEAT tracking.
                // Do not treat key repeats as fresh presses.
                if (!waitingForUp.Add(rule.Trigger))
                    return IntPtr.Zero;
                debounce.Start();
                if (player.Rule == rule && rule.Style == 2)
                    return IntPtr.Zero;
                if (Active)
                    Stop("触发键停止");
                else
                {
                    target = NativeOutput.GetForegroundWindow();
                    if (target == IntPtr.Zero || !permit(target))
                    {
                        status("请切换到目标窗口再按触发键");
                        return IntPtr.Zero;
                    }
                    player.Start(rule);
                    clock.Restart();
                    due = 0;
                    status("播放中   ·   " + rule.Summary());
                    Tick();
                }
            }
            return IntPtr.Zero;
        }

        void Tick()
        {
            timer.Stop();
            try
            {
                // Bound each pump so zero delays cannot starve stop/focus events.
                for (int step = 0; step < 16 && Active; step++)
                {
                    if (NativeOutput.EmergencyDown())
                    {
                        Stop("紧急停止");
                        return;
                    }
                    if (target != NativeOutput.GetForegroundWindow() || !permit(target))
                    {
                        Stop("窗口改变，已停止");
                        return;
                    }
                    if (player.Rule.Style == 2 &&
                        (NativeOutput.GetAsyncKeyState(NativeOutput.Vk(player.Rule.Trigger)) & 0x8000) == 0)
                    {
                        Stop("已松开");
                        return;
                    }
                    if (clock.ElapsedMilliseconds < due)
                        break;
                    int delay = player.Step();
                    if (delay < 0)
                    {
                        Stop("已完成");
                        return;
                    }
                    due = clock.ElapsedMilliseconds + delay;
                    if (delay > 0)
                        break;
                }
                if (Active)
                {
                    timer.Interval =
                        TimeSpan.FromMilliseconds(Math.Min(20, Math.Max(1, due - clock.ElapsedMilliseconds)));
                    timer.Start();
                }
            }
            catch (Exception e)
            {
                Stop(e.Message);
            }
        }

        internal void Stop(string reason)
        {
            timer.Stop();
            clock.Stop();
            try
            {
                player.Stop();
            }
            catch (Exception e)
            {
                reason = e.Message;
            }
            status(reason + "   ·   " + Count + " 轮");
        }

        public void Dispose()
        {
            timer.Stop();
            debounce.Stop();
            waitingForUp.Clear();
            foreach (var id in registered.Keys)
                NativeOutput.UnregisterHotKey(window, id);
            registered.Clear();
            if (stopRegistered)
                NativeOutput.UnregisterHotKey(window, Emergency);
            stopRegistered = false;
            if (attached && !source.IsDisposed)
                source.RemoveHook(Message);
            attached = false;
            Stop("已停用");
        }
    }
}
