using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace KickDesk;

// Ubuntu x86-64 hidraw. The protocol only sees unnumbered 64-byte packets.
internal sealed class Hid : IDisposable
{
    const int ReadWriteNonBlocking = 2 | 0x800 | 0x20000 | 0x80000; // O_RDWR | NONBLOCK | NOFOLLOW | CLOEXEC
    const uint GetRawInfo = 0x80084803; // HIDIOCGRAWINFO, _IOR('H', 3, struct hidraw_devinfo)
    readonly SafeFileHandle handle;

    [StructLayout(LayoutKind.Sequential)]
    struct DeviceInfo { public uint Bus; public ushort Vendor, Product; }
    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Result; }

    [DllImport("libc", SetLastError = true)] static extern int open(string path, int flags);
    [DllImport("libc", SetLastError = true)] static extern int ioctl(SafeFileHandle fd, nuint cmd, out DeviceInfo info);
    [DllImport("libc", SetLastError = true)] static extern int flock(SafeFileHandle fd, int operation);
    [DllImport("libc", SetLastError = true)] static extern int poll(ref PollFd p, nuint count, int timeout);
    [DllImport("libc", SetLastError = true)] static extern nint read(SafeFileHandle fd, [Out] byte[] data, nuint size);
    [DllImport("libc", SetLastError = true)] static extern nint write(SafeFileHandle fd, byte[] data, nuint size);

    internal static bool IsConfig(string device)
    {
        try
        {
            return Directory.ResolveLinkTarget(device, true) is DirectoryInfo hid && MatchesInterface(hid);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    internal static bool MatchesInterface(DirectoryInfo hid)
    {
        if (hid.Parent == null) return false;
        try
        {
            return File.ReadLines(Path.Combine(hid.FullName, "uevent")).Any(line =>
                    line.Equals("HID_ID=0003:000019F5:00001026", StringComparison.OrdinalIgnoreCase))
                && File.ReadAllText(Path.Combine(hid.Parent.FullName, "bInterfaceNumber")).Trim() == "03";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    internal static string[] Candidates(string sys = "/sys/class/hidraw")
    {
        if (!Directory.Exists(sys)) return [];
        return Directory.EnumerateDirectories(sys, "hidraw*")
            .Where(p => Regex.IsMatch(Path.GetFileName(p), @"^hidraw[0-9]+$") && IsConfig(Path.Combine(p, "device")))
            .Select(p => "/dev/" + Path.GetFileName(p)).ToArray();
    }

    public Hid()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64)
            throw new PlatformNotSupportedException("此版本需要 64 位 Ubuntu 桌面。");
        var paths = Candidates();
        if (paths.Length == 0) throw new IOException("未找到 Kick75 IO，请拨到有线模式并插入 USB 数据线。");
        if (paths.Length != 1) throw new IOException("请只连接一把 Kick75 IO 后重试。");
        int fd = open(paths[0], ReadWriteNonBlocking);
        if (fd < 0)
            throw new IOException(Marshal.GetLastPInvokeError() is 13 or 1
                ? "没有设备权限。请安装随包提供的 udev 规则，再重新插拔键盘。"
                : "无法打开配置接口，请重新连接。");
        handle = new SafeFileHandle((IntPtr)fd, true);
        try
        {
            if (ioctl(handle, GetRawInfo, out var info) != 0 || info.Bus != 3 ||
                info.Vendor != 0x19f5 || info.Product != 0x1026 ||
                !IsConfig("/sys/class/hidraw/" + Path.GetFileName(paths[0]) + "/device"))
                throw new IOException("USB 接口已改变，请重新连接。");
            if (flock(handle, 2 | 4) != 0) throw new IOException("配置接口被占用，请关闭其他控制台。");
        }
        catch { handle.Dispose(); throw; }
    }

    internal static byte[] Output(byte[] request)
    {
        if (request.Length != 64 || request[0] != 0x55) throw new InvalidDataException("无效的设备请求。");
        var report = new byte[65]; // hidraw requires a zero report ID on writes only.
        request.CopyTo(report, 1);
        return report;
    }

    internal static bool MatchingReply(byte[] response, int count, byte command) =>
        count == 64 && response.Length >= 64 && response[0] == 0xaa && response[1] == command;

    public byte[] Exchange(byte[] request)
    {
        var output = Output(request);
        if (write(handle, output, 65) != 65) throw new IOException("USB 发送失败，请检查连接。");
        var timer = Stopwatch.StartNew();
        var p = new PollFd { Fd = handle.DangerousGetHandle().ToInt32(), Events = 1 };
        var data = new byte[65]; // read one extra byte so oversized reports cannot pass as valid
        while (timer.ElapsedMilliseconds < 1200)
        {
            int ready = poll(ref p, 1, Math.Max(1, 1200 - (int)timer.ElapsedMilliseconds));
            if (ready == 0) break;
            if (ready < 0 && Marshal.GetLastPInvokeError() == 4) continue;
            if (ready < 0 || (p.Result & 0x38) != 0) throw new IOException("USB 接口已断开。");
            int n = (int)read(handle, data, 65);
            if (n < 0 && Marshal.GetLastPInvokeError() is 4 or 11) continue;
            if (n != 64) throw new IOException("HID 响应长度异常。");
            if (MatchingReply(data, n, request[1])) return data[..64];
        }
        throw new TimeoutException("读取超时，请关闭其他配置工具后重试。");
    }

    public void Dispose() => handle.Dispose();
}
