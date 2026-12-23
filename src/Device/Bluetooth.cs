using System;
using System.Text;
using System.Linq;
using System.Runtime.InteropServices;

namespace KickDesk
{
    // Windows' last reported battery value. An enumerated BLE pairing can outlive its link.
    internal static class BluetoothInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Key
        {
            public Guid guid;
            public uint number;

            internal Key(string g, uint n)
            {
                guid = new Guid(g);
                number = n;
            }
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_ID_List_SizeW(out int n, string filter, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_Device_ID_ListW(string filter, [Out] char[] ids, int n, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Locate_DevNodeW(out uint id, string name, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        static extern int CM_Get_DevNode_PropertyW(uint id, ref Key k, out uint type, [Out] byte[] data, ref uint len,
                                                   uint flags);

        internal static string Address(string item)
        {
            const string prefix = @"BTHLE\DEV_";
            if (!item.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;
            // The PnP instance suffix after the next backslash is not part of the address.
            string value = item.Substring(prefix.Length).Split('\\')[0];
            return value.Length == 12 && value.All(Uri.IsHexDigit) ? value : null;
        }

        internal static string Read(Action<string, string, int> report = null)
        {
            const string none = "未发现 Kick75 蓝牙记录";
            int n;
            if (CM_Get_Device_ID_List_SizeW(out n, "BTHLE", 0x101) != 0 || n < 2 || n > 1024 * 1024)
                return none;
            var ids = new char[n];
            if (CM_Get_Device_ID_ListW("BTHLE", ids, n, 0x101) != 0)
                return none;
            var names = new Key("a45c254e-df1c-4efd-8020-67d146a850e0", 14);
            var battery = new Key("104ea319-6ee2-4701-bd47-8ddbf425bbe5", 2);
            var results = new System.Collections.Generic.List<string>();
            foreach (var item in new string(ids).Split('\0'))
            {
                string address = Address(item);
                if (address == null)
                    continue;
                uint id, t, len = 512;
                var data = new byte[len];
                if (CM_Locate_DevNodeW(out id, item, 0) != 0 ||
                    CM_Get_DevNode_PropertyW(id, ref names, out t, data, ref len, 0) != 0 || t != 18)
                    continue;
                var name = Encoding.Unicode.GetString(data, 0, (int)len).TrimEnd('\0');
                if (Connection.Bluetooth(name) == Link.None)
                    continue;
                len = 1;
                bool valid = CM_Get_DevNode_PropertyW(id, ref battery, out t, data, ref len, 0) == 0 && t == 3 &&
                             len == 1 && data[0] <= 100;
                if (report != null)
                    report(name, address, valid ? (int)data[0] : -1);
                string value = valid ? "  " + data[0] + "%" : "";
                results.Add(name + value);
            }
            return results.Count == 0 ? none : string.Join("   /   ", results);
        }
    }
}
