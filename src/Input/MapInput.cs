using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KickDesk
{
    // Foreground keyboard usage only. No background registration, hook or log.
    internal sealed class MapInput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device
        {
            internal ushort page, usage;
            internal uint flags;
            internal IntPtr hwnd;
        }

        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(Device[] devices, uint n, uint size);

        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr p, ref uint n, uint header);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetRawInputDeviceInfoW(IntPtr h, uint cmd, StringBuilder data, ref uint size);

        readonly Window owner;
        readonly HwndSource source;
        readonly Action<int, bool> onKey;
        readonly List<string> ble = new List<string>();
        bool registered;

        internal MapInput(Window window, Action<int, bool> action)
        {
            owner = window;
            onKey = action;
            var hwnd = new WindowInteropHelper(owner).Handle;
            source = HwndSource.FromHwnd(hwnd);
            try
            {
                BluetoothInfo.Read(ble);
            }
            catch
            {
            }
            source.AddHook(OnInput);
            registered = RegisterRawInputDevices(new[] { new Device { page = 1, usage = 6, hwnd = hwnd } }, 1,
                                                 (uint)Marshal.SizeOf(typeof(Device)));
            if (!registered)
            {
                source.RemoveHook(OnInput);
                throw new InvalidOperationException("无法筛选键盘来源。");
            }
        }

        internal static bool IsKick(string path, IEnumerable<string> wireless)
        {
            string name = path.ToUpperInvariant();
            return name.Contains("VID_19F5&PID_1026&MI_") || name.Contains("VID_19F5&PID_2620&MI_") ||
                   name.Contains("VID&0107D7_PID&0000") &&
                       wireless.Any(id => id.Length == 12 && name.Contains(id.ToUpperInvariant()));
        }

        IntPtr OnInput(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (!registered || msg != 0xff || w != IntPtr.Zero || !owner.IsActive || !owner.IsEnabled)
                return IntPtr.Zero;
            uint n = 128, header = (uint)(8 + 2 * IntPtr.Size);
            var p = Marshal.AllocHGlobal((int)n);
            try
            {
                if (GetRawInputData(l, 0x10000003, p, ref n, header) != header + 16 || Marshal.ReadInt32(p) != 1)
                    return IntPtr.Zero;
                var name = new StringBuilder(512);
                uint chars = 512;
                if (GetRawInputDeviceInfoW(Marshal.ReadIntPtr(p, 8), 0x20000007, name, ref chars) == uint.MaxValue ||
                    !IsKick(name.ToString(), ble))
                    return IntPtr.Zero;
                int a = (int)header, flags = Marshal.ReadInt16(p, a + 2);
                int k = MapCheck.FromRaw(Marshal.ReadInt16(p, a + 6), Marshal.ReadInt16(p, a), (flags & 2) != 0);
                if (k != 0)
                    onKey(k, (flags & 1) == 0);
            }
            finally
            {
                Marshal.FreeHGlobal(p);
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (!registered)
                return;
            registered = false;
            RegisterRawInputDevices(new[] { new Device { page = 1, usage = 6, flags = 1, hwnd = IntPtr.Zero } }, 1,
                                    (uint)Marshal.SizeOf(typeof(Device)));
            if (!source.IsDisposed)
                source.RemoveHook(OnInput);
        }
    }
}
