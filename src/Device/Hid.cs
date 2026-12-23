using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace KickDesk
{
    // Windows adds the report ID (zero) before the board's 64 byte packet.
    internal sealed class Hid : IDisposable
    {
        const string Prefix = @"\\?\hid#vid_19f5&pid_1026&mi_03#";
        const string RadioPrefix = @"\\?\hid#vid_19f5&pid_2620&mi_03#";

        [DllImport("hid.dll")]
        static extern void HidD_GetHidGuid(out Guid guid);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_List_SizeW(out int len, ref Guid g, string id, int flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_Interface_ListW(ref Guid g, string id, [Out] char[] list, int len, int flags);

        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle h, out IntPtr p);

        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr p);

        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr p, [Out] ushort[] caps);

        [DllImport("hid.dll", CharSet = CharSet.Unicode)]
        static extern bool HidD_GetProductString(SafeFileHandle h, StringBuilder s, int length);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sa, uint disposition,
                                                uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool WriteFile(SafeFileHandle h, IntPtr buffer, int length, IntPtr written, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool ReadFile(SafeFileHandle h, IntPtr buffer, int length, IntPtr read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetOverlappedResult(SafeFileHandle h, IntPtr overlapped, out int transferred, bool wait);

        [DllImport("kernel32.dll")]
        static extern bool CancelIoEx(SafeFileHandle h, IntPtr overlapped);

        internal static string[] PresentInterfaces()
        {
            Guid g;
            HidD_GetHidGuid(out g);
            int n;
            if (CM_Get_Device_Interface_List_SizeW(out n, ref g, null, 0) != 0)
                throw new IOException("无法枚举 USB 设备。");
            var list = new char[n];
            if (CM_Get_Device_Interface_ListW(ref g, null, list, n, 0) != 0)
                throw new IOException("设备列表已变化，请重试。");
            return new string(list).Split('\0');
        }

        public static string[] Paths(bool radio = false, string[] interfaces = null)
        {
            return (interfaces ?? PresentInterfaces())
                .Where(p => p.StartsWith(radio ? RadioPrefix : Prefix, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }

        readonly SafeFileHandle handle;
        readonly bool receiverOnly;
        public readonly string Product;

        public Hid(bool radio = false)
        {
            receiverOnly = radio;
            string[] paths = Paths(radio);
            if (radio && paths.Length != 1)
                throw new IOException("请只插入一个 Kick75 接收器。");
            if (paths.Length == 0)
                throw new IOException("未找到有线 Kick75。请接入 USB 数据线，将开关拨至有线模式。");
            if (paths.Length > 1)
                throw new IOException("请只连接一把 Kick75 后重试。");
            handle = CreateFile(paths[0], 0xc0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
            if (handle.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                IntPtr p;
                if (!HidD_GetPreparsedData(handle, out p))
                    throw new IOException("无法读取 HID 描述。");
                try
                {
                    var caps = new ushort[32];
                    if (HidP_GetCaps(p, caps) != 0x110000 || caps[0] != 0 || caps[1] != 1 || caps[2] != 65 ||
                        caps[3] != 65)
                        throw new IOException("配置接口不匹配，已停止连接。");
                }
                finally
                {
                    HidD_FreePreparsedData(p);
                }
                var name = new StringBuilder(120);
                HidD_GetProductString(handle, name, 240);
                Product = name.ToString();
                if (radio && !string.Equals(Product, "Kick75 IO Dongle", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("不是已验证的 Kick75 IO 接收器。");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        void Transfer(byte[] data, bool write, int timeout)
        {
            using (var done = new ManualResetEvent(false))
            {
                var pin = GCHandle.Alloc(data, GCHandleType.Pinned);
                IntPtr ov = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
                try
                {
                    var info = new NativeOverlapped { EventHandle = done.SafeWaitHandle.DangerousGetHandle() };
                    Marshal.StructureToPtr(info, ov, false);
                    bool ok = write ? WriteFile(handle, pin.AddrOfPinnedObject(), 65, IntPtr.Zero, ov)
                                    : ReadFile(handle, pin.AddrOfPinnedObject(), 65, IntPtr.Zero, ov);
                    int count;
                    if (!ok)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err != 997)
                            throw new Win32Exception(err);
                        if (!done.WaitOne(timeout))
                        {
                            CancelIoEx(handle, ov);
                            GetOverlappedResult(handle, ov, out count, true);
                            throw new TimeoutException("键盘响应超时，请关闭其他配置工具后重试。");
                        }
                    }
                    if (!GetOverlappedResult(handle, ov, out count, true))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    if (count != 65)
                        throw new IOException("收到了不完整的 HID 报告。");
                }
                finally
                {
                    Marshal.FreeHGlobal(ov);
                    pin.Free();
                }
            }
        }

        public byte[] Exchange(byte[] request)
        {
            if (receiverOnly &&
                (request.Length != 64 || request[0] != 0x55 || request[1] != 0xee && request[1] != 0xa1))
                throw new IOException("接收器通道仅供识别和读取版本。");
            var data = new byte[65];
            Array.Copy(request, 0, data, 1, 64);
            Transfer(data, true, 1200);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (timer.ElapsedMilliseconds < 1200)
            {
                Transfer(data, false, 1200);
                if (data[0] == 0 && data[1] == 0xaa && data[2] == request[1])
                    return data.Skip(1).ToArray();
            }
            throw new IOException("配置通道正忙，请退出 NuPhyIO 后重新读取。");
        }

        public void Dispose()
        {
            handle.Dispose();
        }

        internal static string ReceiverVersion()
        {
            using (var h = new Hid(true))
            {
                var info = new Protocol(h.Exchange).Read(0xa1, 0, 8);
                if (info[3] != 170)
                    throw new IOException("接收器未返回有效版本。");
                return new Board { Version = info.Take(6).ToArray() }.Firmware;
            }
        }
    }
}
