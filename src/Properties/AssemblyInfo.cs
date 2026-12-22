using System.Reflection;
using System.Runtime.InteropServices;
using KickDesk;

[assembly: AssemblyTitle("Kick75 Desk")]
[assembly: AssemblyDescription("Unofficial Windows configuration utility for NuPhy Kick75 IO")]
[assembly: AssemblyProduct("Kick75 Desk")]
[assembly: AssemblyCopyright("Copyright (c) 2026 ycr-sjtu")]
[assembly: AssemblyVersion(AppInfo.Version + ".0")]
[assembly: AssemblyFileVersion(AppInfo.Version + ".0")]
[assembly: AssemblyInformationalVersion(AppInfo.Version)]
[assembly: AssemblyMetadata("License", "MIT")]
[assembly: ComVisible(false)]

namespace KickDesk
{
    internal static class AppInfo
    {
        internal const string Version = "2.7.0";
    }
}
