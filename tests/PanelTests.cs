using System;
using System.IO;
using System.Linq;
using System.Text;

namespace KickDesk
{
    internal static partial class Tests
    {
        static void PanelTests()
        {
            var connection = new Connection();
            connection.Update(Link.Radio);
            Assert(connection.Label == "接收器已插入" && connection.Active == Link.None,
                   "dongle alone is not a session");
            connection.Observe(Link.None);
            Assert(connection.Label == "接收器已插入", "ignore unrelated keyboard");
            connection.Observe(Link.Radio);
            Assert(connection.Label == "2.4G 无线", "receiver input");
            for (int i = 0; i < 43200; i++) // 24 hours of two-second device scans without input
                connection.Update(Link.Radio);
            Assert(connection.Label == "2.4G 无线", "idle scans retain receiver status");
            connection.Update(Link.Radio | Link.Usb);
            Assert(connection.Active == Link.Usb, "wired connection supersedes receiver input");
            connection.Update(Link.Radio);
            Assert(connection.Label == "接收器已插入", "USB removal does not restore earlier radio input");
            connection.Observe(Link.Radio);
            foreach (var channel in new[] { 1, 2, 3 })
            {
                var link = Connection.Bluetooth("Kick75 IO-" + channel);
                connection.Update(Link.Radio | link);
                Assert(connection.Label == "蓝牙 " + channel, "switch to BLE " + channel);
            }
            connection.Update(Link.Radio);
            Assert(connection.Label == "接收器已插入", "BLE disconnect does not confirm receiver");
            Assert(Connection.Bluetooth("Kick75 IO-4") == Link.None &&
                   Connection.Bluetooth("Other IO-1") == Link.None, "ignore unrelated Bluetooth pairings");
            connection.Update(Link.Bluetooth1 | Link.Bluetooth2);
            Assert(connection.Label == "通道待确认", "ambiguous BLE");
            connection.Observe(Link.Bluetooth1);
            connection.Update(Link.Bluetooth1 | Link.Bluetooth2);
            Assert(connection.Label == "蓝牙 1", "resolve BLE by source");
            connection.Update(Link.Usb | Link.Radio | Link.Bluetooth1);
            Assert(connection.Label == "USB 有线", "USB connected with receiver");
            connection.Observe(Link.Radio);
            connection.Update(Link.Radio | Link.Bluetooth1);
            Assert(connection.Active == Link.Radio, "actual input before stale bluetooth");
            connection.Update(Link.None);
            Assert(connection.Label == "未连接", "unplug all");
            connection.Update(Link.Radio);
            Assert(connection.Label == "接收器已插入" && connection.Active == Link.None,
                   "do not reuse old receiver activity");
            var folder = Path.Combine("build", "test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var hooks = Path.Combine(folder, "hooks.json");
            const string other = "{\"description\":\"existing\",\"hooks\":{\"Stop\":[{\"hooks\":[{\"type\":\"command\",\"command\":\"echo user\"}]}]}}";
            File.WriteAllText(hooks, other);
            const string command = "& 'C:\\My Stuff\\Kick75Desk.exe' --codex-hook";
            CodexHooks.Configure(hooks, command, true);
            Assert(CodexHooks.Installed(hooks, command) && File.ReadAllText(hooks).Contains("echo user"), "merge hooks");
            CodexHooks.Configure(hooks, command, true);
            Assert(File.ReadAllText(hooks).Split(new[] { "--codex-hook" }, StringSplitOptions.None).Length == 7,
                   "no duplicate hooks");
            CodexHooks.Configure(hooks, command, false);
            Assert(!CodexHooks.Installed(hooks, command) && File.ReadAllText(hooks).Contains("echo user") &&
                   Directory.GetFiles(folder, "*.bak").Any(p => File.ReadAllText(p) == other), "remove only owned hooks");
            File.WriteAllText(hooks, "{\"hooks\":{\"Stop\":{}}}");
            Reject(() => CodexHooks.Configure(hooks, command, true), "unsafe hook merge");
            var time = DateTime.UtcNow;
            Action<string, string, string> send = (name, id, result) => CodexHooks.Record(folder, Encoding.UTF8.GetBytes(
                "{\"session_id\":\"" + id + "\",\"turn_id\":\"t\",\"hook_event_name\":\"" + name +
                "\",\"prompt\":\"PRIVATE\",\"tool_response\":" + result + "}"), time);
            Func<TaskLight> read = () => CodexHooks.Current(folder, time);
            send("UserPromptSubmit", "session-A", "null");
            send("UserPromptSubmit", "session-B", "null");
            Assert(read() == TaskLight.Running, "running");
            send("PermissionRequest", "session-A", "null");
            Assert(read() == TaskLight.Permission, "permission wins");
            send("PostToolUse", "session-B", "{\"isError\":true}");
            Assert(read() == TaskLight.Failure, "failure wins");
            send("PostToolUse", "session-B", "{\"exit_code\":0}");
            Assert(read() == TaskLight.Permission, "recovered tool");
            send("Stop", "session-A", "null");
            Assert(read() == TaskLight.Running, "not all completed");
            send("Stop", "session-B", "null");
            Assert(read() == TaskLight.Completed, "all complete");
            Assert(!Directory.GetFiles(folder, "*.task").Select(File.ReadAllText)
                       .Any(s => s.Contains("PRIVATE") || s.Contains("session-")), "no prompt or session text");
            time = time.AddSeconds(10);
            Assert(read() == TaskLight.Idle, "expired completion");
            send("PostToolUse", "session-C", "\"Exit code: 1\\nOutput: ...\"");
            Assert(read() == TaskLight.Failure, "shell failure");
            send("Interrupt", "session-C", "null");
            Assert(read() == TaskLight.Idle, "interrupt");
            send("UserPromptSubmit", "session-D", "null");
            send("SessionEnd", "session-D", "null");
            Assert(read() == TaskLight.Idle, "session ended");
            send("UserPromptSubmit", "session-D", "null");
            time = time.AddHours(12);
            Assert(read() == TaskLight.Idle, "stale active session");

            var config = new SidePalette();
            config.Levels[2] = 42;
            config.Colors[2] = "#123ABC";
            config.Save(folder);
            var running = SidePalette.Load(folder).Frame(TaskLight.Running);
            Assert(running.SequenceEqual(new byte[] { 2, 42, 1, 0, 0, 18, 58, 188 }), "custom RGB and brightness");
            foreach (byte mode in new byte[] { 0, 1 })
            {
                var d = new Fake { modeId = mode };
                var b = Board.Read(d);
                var lights = new SideLights();
                lights.Change(d, b, running, folder);
                Assert(File.Exists(lights.Backup) && Profile.Load(lights.Backup, b.Version).Lights.SequenceEqual(b.Source.Lights),
                       "backup before side takeover");
                var changes = b.Source.Changes(d.p).ToList();
                Assert(changes.Count == 1 && changes[0].Mode == mode && changes[0].Offset == 9 &&
                       changes[0].Command == 0xd6 && changes[0].Data.SequenceEqual(running), "side only");
                lights.Change(d, b, running, folder);
                Assert(d.writes == 1, "no repeated write");
                lights.Change(d, b, config.Frame(TaskLight.Completed), folder);
                lights.Change(d, b, null, folder);
                Assert(d.writes == 3 && d.p.Lights.SequenceEqual(b.Source.Lights) && !lights.Active, "restore original");
                lights.Change(d, b, running, folder);
                d.modeId = (byte)(1 - mode);
                Reject(() => lights.Change(d, b, null, folder), "restore on wrong mode");
                d.modeId = mode;
                d.p.Lights[mode * 17 + 10] = 19;
                Reject(() => lights.Change(d, b, null, folder), "external change overwritten");
                Assert(d.writes == 4 && !lights.Active, "external change retained");
            }
            var cached = Tuple.Create("Kick75 IO-1", 100, false);
            var live = Tuple.Create("Kick75 IO-2", 0, true);
            Assert(Battery.Select(new[] { cached }).Label == "上次 100%" &&
                   Battery.Select(new[] { live, cached }).Label == "蓝牙 0%" &&
                   Battery.Select(new[] { live, live }).Level < 0 &&
                   Battery.Select(new[] { Tuple.Create("Kick75 IO-3", 101, true) }).Level < 0, "battery selection");
        }
    }
}
