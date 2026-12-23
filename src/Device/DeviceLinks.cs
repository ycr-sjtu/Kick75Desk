using System;
using System.Collections.Generic;
using System.Linq;

namespace KickDesk
{
    internal sealed class DeviceLinks
    {
        internal Link Present;
        internal int Boards, Receivers;
        internal Battery BatteryInfo = new Battery();
        internal readonly Dictionary<string, Link> Channels = new Dictionary<string, Link>(StringComparer.OrdinalIgnoreCase);

        internal static bool Matches(string path, string address)
        {
            return address.Length == 12 && path.IndexOf("VID&0107D7_PID&0000", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   path.IndexOf("_" + address + "&", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal Link Source(string path)
        {
            if (path.IndexOf("VID_19F5&PID_1026&MI_", StringComparison.OrdinalIgnoreCase) >= 0)
                return Link.Usb;
            if (path.IndexOf("VID_19F5&PID_2620&MI_", StringComparison.OrdinalIgnoreCase) >= 0)
                return Link.Radio;
            foreach (var entry in Channels)
                if (Matches(path, entry.Key))
                    return entry.Value;
            return Link.None;
        }

        internal static DeviceLinks Read()
        {
            var paths = Hid.PresentInterfaces();
            var devices = new DeviceLinks { Boards = Hid.Paths(false, paths).Length,
                                            Receivers = Hid.Paths(true, paths).Length };
            if (devices.Boards > 0)
                devices.Present |= Link.Usb;
            if (devices.Receivers > 0)
                devices.Present |= Link.Radio;
            var sources = new List<Tuple<string, int, bool>>();
            BluetoothInfo.Read((name, id, level) => {
                var link = Connection.Bluetooth(name);
                devices.Channels[id] = link;
                bool present = paths.Any(p => Matches(p, id));
                if (present)
                    devices.Present |= link;
                sources.Add(Tuple.Create(name, level, present));
            });
            devices.BatteryInfo = Battery.Select(sources);
            return devices;
        }
    }
}
