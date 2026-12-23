using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace KickDesk;

// Identify the transport from live input nodes, independently of power-supply records.
internal sealed class LinuxLinks : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct PollFd { public int Fd; public short Events, Result; }

    [DllImport("libc", SetLastError = true)] static extern int open(string path, int flags);
    [DllImport("libc", SetLastError = true)] static extern int poll(ref PollFd p, nuint count, int timeout);

    SafeFileHandle receiver;
    string receiverNode;
    bool disposed;

    internal static Link Identify(string path)
    {
        string Read(string file) => File.ReadAllText(Path.Combine(path, file)).Trim();
        string bus = Read("id/bustype");
        if (bus == "0005")
            return Connection.Bluetooth(Read("name"));
        if (bus != "0003" || !Read("id/vendor").Equals("19f5", StringComparison.OrdinalIgnoreCase))
            return Link.None;
        return Read("id/product") switch { "1026" => Link.Usb, "2620" => Link.Radio, _ => Link.None };
    }

    internal static (Link Present, string Receiver) Scan(string root = "/sys/class/input")
    {
        Link present = Link.None;
        string receiver = null;
        if (!Directory.Exists(root)) return (present, null);
        foreach (var dir in Directory.EnumerateDirectories(root, "event*"))
        {
            var node = Path.GetFileName(dir);
            if (!Regex.IsMatch(node, @"^event[0-9]+$")) continue;
            try
            {
                var path = Path.Combine(dir, "device");
                var link = Identify(path);
                present |= link;
                // KEY_A in the static capabilities bitmap distinguishes the typing interface from mouse/media.
                if (link != Link.Radio) continue;
                var word = File.ReadAllText(Path.Combine(path, "capabilities/key")).Trim().Split(' ')[^1];
                if ((Convert.ToUInt64(word, 16) & (1UL << 30)) != 0) receiver = "/dev/input/" + node;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or FormatException or OverflowException) { }
        }
        return (present, receiver);
    }

    // Only poll for activity when there is no live wired or Bluetooth node. Never read evdev payloads.
    // Most desktop accounts have no direct access; in that case retain the receiver-only indication.
    internal (bool Available, bool Activity) Check(string node)
    {
        if (!OperatingSystem.IsLinux() || disposed) return (false, false);
        if (node != receiverNode)
        {
            receiver?.Dispose();
            receiver = null;
            receiverNode = node;
        }
        if (node == null) return (false, false);
        if (receiver == null)
        {
            int fd = open(node, 0x800 | 0x20000 | 0x80000); // read-only, nonblocking, nofollow, cloexec
            if (fd < 0) return (false, false);
            receiver = new SafeFileHandle((IntPtr)fd, true);
        }
        var p = new PollFd { Fd = (int)receiver.DangerousGetHandle(), Events = 1 };
        int count = poll(ref p, 1, 0);
        if (count == 0) return (true, false);
        receiver.Dispose();
        receiver = null;
        bool activity = count == 1 && p.Result == 1;
        return (activity, activity);
    }

    public void Dispose()
    {
        disposed = true;
        receiver?.Dispose();
    }
}
