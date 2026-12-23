using System;
using System.Text;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace KickDesk
{
    // One registration per keyboard usage. Connection detection requests RID_HEADER only.
    // The key tester may read the payload only while its window is in the foreground.
    internal sealed class MapInput : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device
        {
            internal ushort page, usage;
            internal uint flags;
            internal IntPtr hwnd;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Header
        {
            internal uint type, size;
            internal IntPtr device, param;
        }

        const uint InputSink = 0x100, DeviceNotify = 0x2000, HeaderOnly = 0x10000005;

        [DllImport("user32.dll", EntryPoint = "GetRawInputData")]
        static extern uint GetHeader(IntPtr h, uint cmd, out Header value, ref uint n, uint header);

        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(Device[] devices, uint n, uint size);

        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr p, ref uint n, uint header);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint GetRawInputDeviceInfoW(IntPtr h, uint cmd, StringBuilder data, ref uint size);

        readonly Window owner;
        readonly HwndSource source;
        readonly Action<Link> observe;
        readonly Action receiverRemoved;
        internal Action<int, bool> TestKey;
        internal DeviceLinks Devices = new DeviceLinks();
        IntPtr lastDevice, receiverDevice;
        Link lastSource;
        bool registered;

        internal MapInput(Window window, Action<Link> observe, Action receiverRemoved)
        {
            owner = window;
            this.observe = observe;
            this.receiverRemoved = receiverRemoved;
            var hwnd = new WindowInteropHelper(owner).Handle;
            source = HwndSource.FromHwnd(hwnd);
            source.AddHook(OnInput);
            registered = RegisterRawInputDevices(new[] { new Device { page = 1, usage = 6, hwnd = hwnd,
                                                                       flags = InputSink | DeviceNotify } }, 1,
                                                 (uint)Marshal.SizeOf(typeof(Device)));
            if (!registered)
            {
                source.RemoveHook(OnInput);
                throw new InvalidOperationException("无法筛选键盘来源。");
            }
        }

        Link Source(IntPtr device)
        {
            if (device == lastDevice)
                return lastSource;
            var name = new StringBuilder(512);
            uint chars = 512;
            if (GetRawInputDeviceInfoW(device, 0x20000007, name, ref chars) == uint.MaxValue)
                return Link.None;
            lastSource = Devices.Source(name.ToString());
            lastDevice = device;
            return lastSource;
        }

        internal void Refresh(DeviceLinks devices)
        {
            Devices = devices;
            lastDevice = IntPtr.Zero;
            lastSource = Link.None;
        }

        IntPtr OnInput(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0xfe) // WM_INPUT_DEVICE_CHANGE: Windows can reuse a raw device handle.
            {
                // A quick unplug/replug can occur entirely between two device scans.
                if (w == (IntPtr)2 && l != IntPtr.Zero && l == receiverDevice) // GIDC_REMOVAL
                {
                    receiverDevice = IntPtr.Zero;
                    receiverRemoved();
                }
                Refresh(Devices);
            }
            if (!registered || msg != 0xff)
                return IntPtr.Zero;
            Header info;
            uint header = (uint)(8 + 2 * IntPtr.Size), size = header;
            if (GetHeader(l, HeaderOnly, out info, ref size, header) != header ||
                info.type != 1 || info.device == IntPtr.Zero)
                return IntPtr.Zero;
            var link = Source(info.device);
            if (link == Link.None)
                return IntPtr.Zero;
            if (link == Link.Radio)
                receiverDevice = info.device;
            observe(link);
            if (TestKey == null || w != IntPtr.Zero || !owner.IsActive || !owner.IsEnabled)
                return IntPtr.Zero;
            uint n = 128;
            var p = Marshal.AllocHGlobal((int)n);
            try
            {
                if (GetRawInputData(l, 0x10000003, p, ref n, header) != header + 16 || Marshal.ReadInt32(p) != 1)
                    return IntPtr.Zero;
                int a = (int)header, flags = Marshal.ReadInt16(p, a + 2);
                int k = MapCheck.FromRaw(Marshal.ReadInt16(p, a + 6), Marshal.ReadInt16(p, a), (flags & 2) != 0);
                if (k != 0)
                    TestKey(k, (flags & 1) == 0);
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
