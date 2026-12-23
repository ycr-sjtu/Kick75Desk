using System;

namespace KickDesk
{
    [Flags]
    internal enum Link
    {
        None = 0, Usb = 1, Radio = 2, Bluetooth1 = 4, Bluetooth2 = 8, Bluetooth3 = 16
    }

    // A plugged-in receiver stays enumerated even when the keyboard is off or using Bluetooth.
    internal sealed class Connection
    {
        internal Link Present { get; private set; }
        internal Link Active { get; private set; }
        internal bool Known { get; private set; }
        internal bool CanConfirm = true;
        Link lastInput;

        internal static Link Bluetooth(string name)
        {
            for (int i = 1; i <= 3; i++)
                if (string.Equals(name, "Kick75 IO-" + i, StringComparison.OrdinalIgnoreCase))
                    return (Link)(2 << i);
            return Link.None;
        }

        internal void Observe(Link source)
        {
            if (source == Link.None)
                return;
            lastInput = Active = source;
            Known = true;
        }

        internal void Update(Link devices)
        {
            Known = true;
            // Idle time says nothing about the radio link. Only a disconnect, a new wired/BLE
            // connection or input from another channel supersedes the last observed source.
            var arriving = devices & ~Present & ~Link.Radio;
            if ((devices & lastInput) == 0 || (arriving & ~lastInput) != 0)
                lastInput = Link.None;
            Present = devices;
            if (lastInput != Link.None)
                Active = lastInput;
            else if ((devices & Link.Usb) != 0)
                Active = Link.Usb;
            else
            {
                var bt = devices & ~Link.Radio;
                Active = bt == Link.Bluetooth1 || bt == Link.Bluetooth2 || bt == Link.Bluetooth3 ? bt : Link.None;
            }
        }

        internal string Label
        {
            get {
                switch (Active)
                {
                    case Link.Usb: return "USB 有线";
                    case Link.Radio: return "2.4G 无线";
                    case Link.Bluetooth1: return "蓝牙 1";
                    case Link.Bluetooth2: return "蓝牙 2";
                    case Link.Bluetooth3: return "蓝牙 3";
                    default: return Present == Link.Radio ? "接收器已插入" :
                                    Present != Link.None ? "通道待确认" : Known ? "未连接" : "检测中";
                }
            }
        }

        internal string Color
        {
            get {
                switch (Active)
                {
                    case Link.Usb: return "#12A77A";
                    case Link.Radio: return "#E37B22";
                    case Link.None: return "#97A7A9";
                    default: return "#3579DA";
                }
            }
        }

        internal string Detail
        {
            get {
                if (Active == Link.Radio)
                    return "上次输入来自 2.4G 接收器。空闲时保留此状态，无法判断键盘是否已休眠或关机。";
                if (Active == Link.None && Present != Link.None)
                    return CanConfirm ? "使用 Kick75 正常打字后，自动显示输入通道。" :
                                        "系统未提供输入来源，无法确认当前通道。";
                return (Active == Link.Usb ? "检测到 Kick75 IO 有线接口。" :
                       Active != Link.None ? "系统已连接 Kick75 IO 的" + Label + " 通道。" :
                       Known ? "未检测到 Kick75 IO。" : "正在检测键盘。") +
                       ((Present & Link.Radio) != 0 ? "\n2.4G 接收器也已插入。" : "");
            }
        }
    }
}
