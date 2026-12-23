using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;

namespace KickDesk
{
    internal enum TaskLight { Idle, Completed, Running, Permission, Failure }

    // Hook processes never open HID. Only a hashed session, hashed turn and finite state leave the process.
    internal static class CodexHooks
    {
        static readonly string[] Events = { "UserPromptSubmit", "PermissionRequest", "PostToolUse",
                                             "Stop", "Interrupt", "SessionEnd" };
        internal static string Folder
        {
            get { return Path.Combine(Path.GetDirectoryName(Apply.BackupDir), "Codex"); }
        }

        internal static string Config
        {
            get {
                string home = Environment.GetEnvironmentVariable("CODEX_HOME");
                if (string.IsNullOrEmpty(home))
                    home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
                if (!Path.IsPathRooted(home))
                    throw new IOException("CODEX_HOME 需要使用绝对路径。");
                return Path.Combine(home, "hooks.json");
            }
        }

        internal static string Command
        {
            get {
#if AVALONIA
                string path = Environment.ProcessPath;
                if (string.IsNullOrEmpty(path) || Path.GetFileName(path) == "dotnet")
                    throw new IOException("请使用安装包中的 Kick75Desk 可执行程序。");
                return "'" + path.Replace("'", "'\\''") + "' --codex-hook";
#else
                string path = typeof(CodexHooks).Assembly.Location;
                return "& '" + path.Replace("'", "''") + "' --codex-hook";
#endif
            }
        }

        // The framework JSON reader exposes objects and arrays as typed XML nodes on both targets.
        static XmlElement Parse(byte[] json)
        {
            int skip = json.Length >= 3 && json[0] == 239 && json[1] == 187 && json[2] == 191 ? 3 : 0;
            var doc = new XmlDocument { XmlResolver = null };
            using (var reader = JsonReaderWriterFactory.CreateJsonReader(json, skip, json.Length - skip,
                       new XmlDictionaryReaderQuotas { MaxDepth = 64, MaxStringContentLength = 4194304 }))
                doc.Load(reader);
            if (doc.DocumentElement.GetAttribute("type") != "object")
                throw new InvalidDataException("需要 JSON 对象。");
            return doc.DocumentElement;
        }

        static XmlElement Add(XmlElement parent, string key, string type, string value = null)
        {
            var node = parent.OwnerDocument.CreateElement(key);
            node.SetAttribute("type", type);
            if (value != null)
                node.InnerText = value;
            parent.AppendChild(node);
            return node;
        }

        static bool Ours(XmlElement entry, string command)
        {
            return entry["type"] != null && entry["type"].InnerText == "command" &&
                   entry["command"] != null && entry["command"].InnerText == command;
        }

        internal static bool Installed(string path, string command)
        {
            if (!File.Exists(path))
                return false;
            var hooks = Parse(File.ReadAllBytes(path))["hooks"];
            return hooks != null && Events.All(name => hooks[name] != null &&
                hooks[name].SelectNodes("item/hooks/item").OfType<XmlElement>().Any(n => Ours(n, command)));
        }

        internal static void Configure(string path, string command, bool enable)
        {
            bool exists = File.Exists(path);
            if (!exists && !enable)
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            byte[] original = exists ? File.ReadAllBytes(path) : Encoding.UTF8.GetBytes("{}");
            var root = Parse(original);
            var hooks = root["hooks"] ?? Add(root, "hooks", "object");
            if (hooks.GetAttribute("type") != "object" || root.SelectNodes("hooks").Count != 1)
                throw new InvalidDataException("无法合并现有 hooks.json，请检查 hooks 格式。");
            foreach (string name in Events)
            {
                var groups = hooks[name] ?? Add(hooks, name, "array");
                if (groups.GetAttribute("type") != "array" || hooks.SelectNodes(name).Count != 1)
                    throw new InvalidDataException("无法合并 " + name + "，原文件未更改。");
                foreach (var group in groups.ChildNodes.OfType<XmlElement>().ToArray())
                {
                    var handlers = group["hooks"];
                    if (handlers == null)
                        continue;
                    foreach (var item in handlers.ChildNodes.OfType<XmlElement>().ToArray())
                    {
                        if (Ours(item, command))
                        {
                            handlers.RemoveChild(item);
                            if (!handlers.HasChildNodes)
                                groups.RemoveChild(group);
                        }
                        else if (enable && item["command"] != null &&
                                 item["command"].InnerText.EndsWith(" --codex-hook", StringComparison.Ordinal))
                            throw new IOException("已有其他路径的联动命令，请先在原位置停用联动。");
                    }
                }
                if (enable)
                {
                    var handler = Add(Add(Add(groups, "item", "object"), "hooks", "array"), "item", "object");
                    Add(handler, "type", "string", "command");
                    Add(handler, "command", "string", command);
                    Add(handler, "timeout", "number", "3");
                }
                else if (!groups.HasChildNodes)
                    hooks.RemoveChild(groups);
            }
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, false, true))
                    root.WriteTo(writer);
                if (Installed(tmp, command) != enable)
                    throw new IOException("联动配置校验失败。");
                if (exists)
                {
                    if (!original.SequenceEqual(File.ReadAllBytes(path)))
                        throw new IOException("hooks.json 已在其他程序中更改，请重试。");
                    File.Replace(tmp, path, path + ".kick75-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".bak");
                }
                else
                    File.Move(tmp, path);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }

        static string Hash(string text)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        static bool Failed(XmlElement response)
        {
            if (response == null)
                return false;
            if (response.GetAttribute("type") == "string")
            {
                string s = response.InnerText;
                if (s.StartsWith("{", StringComparison.Ordinal))
                {
                    try { return Failed(Parse(Encoding.UTF8.GetBytes(s))); }
                    catch (XmlException) { }
                }
                return Regex.IsMatch(s, @"(?im)^(?:exit code:\s*|process exited with code\s+)-?[1-9]\d*\b");
            }
            foreach (string key in new[] { "isError", "is_error", "failed", "success" })
                if (response[key] != null && response[key].GetAttribute("type") == "boolean" &&
                    response[key].InnerText == (key == "success" ? "false" : "true"))
                    return true;
            foreach (string key in new[] { "exit_code", "exitCode", "returncode" })
            {
                int code;
                if (response[key] != null && int.TryParse(response[key].InnerText, out code) && code != 0)
                    return true;
            }
            return false;
        }

        static FileStream Lock(string dir)
        {
            Directory.CreateDirectory(dir);
            for (int i = 0; ; i++)
                try
                {
                    return new FileStream(Path.Combine(dir, "events.lock"), FileMode.OpenOrCreate,
                                          FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException)
                {
                    if (i >= 20)
                        throw;
                    Thread.Sleep(10);
                }
        }

        internal static void Record(string dir, byte[] data, DateTime now)
        {
            var root = Parse(data);
            string name = root["hook_event_name"] == null ? "" : root["hook_event_name"].InnerText;
            var session = root["session_id"];
            if (!Events.Contains(name) || session == null || string.IsNullOrWhiteSpace(session.InnerText))
                return;
            string path = Path.Combine(dir, Hash(session.InnerText) + ".task");
            string turn = root["turn_id"] == null ? "-" : Hash(root["turn_id"].InnerText);
            bool failed = name == "PostToolUse" && Failed(root["tool_response"]);
            using (Lock(dir))
            {
                string[] last = File.Exists(path) ? File.ReadAllLines(path) : new string[0];
                if (name == "SessionEnd" || name == "Interrupt")
                {
                    if (name == "SessionEnd" || last.Length < 2 || turn == "-" || last[0] == turn)
                        File.Delete(path);
                    return;
                }
                if (name != "UserPromptSubmit" && last.Length >= 2 && turn != "-" && last[0] != "-" &&
                    last[0] != turn && name == "Stop")
                    return;
                bool stopped = name == "Stop";
                if (stopped && last.Length >= 2 && last[1] == "Failure")
                    failed = true;
                var state = failed ? TaskLight.Failure : stopped ? TaskLight.Completed :
                            name == "PermissionRequest" ? TaskLight.Permission : TaskLight.Running;
                var expires = stopped ? now.AddSeconds(10) : now.AddHours(12);
                File.WriteAllLines(path, new[] { turn, state.ToString(), expires.Ticks.ToString() });
            }
        }

        internal static TaskLight Current(string dir, DateTime now, bool clear = false)
        {
            var result = TaskLight.Idle;
            using (Lock(dir))
            foreach (string file in Directory.EnumerateFiles(dir, "*.task"))
            {
                if (!Regex.IsMatch(Path.GetFileName(file), @"^[0-9A-F]{64}\.task$"))
                    continue;
                var lines = File.ReadAllLines(file);
                TaskLight state;
                long until;
                if (clear || lines.Length != 3 || !long.TryParse(lines[2], out until) || now.Ticks >= until ||
                    !Enum.TryParse(lines[1], out state) || !Enum.IsDefined(typeof(TaskLight), state))
                    File.Delete(file);
                else if (state > result)
                    result = state;
            }
            return result;
        }

        internal static void Receive()
        {
            try
            {
                using (var input = Console.OpenStandardInput())
                using (var data = new MemoryStream())
                {
                    var bytes = new byte[8192];
                    int n;
                    while ((n = input.Read(bytes, 0, bytes.Length)) > 0)
                        if (data.Length <= 4194304)
                            data.Write(bytes, 0, n);
                    if (data.Length <= 4194304)
                        Record(Folder, data.ToArray(), DateTime.UtcNow);
                }
            }
            catch (Exception) { } // Never interfere with tool or permission decisions.
            using (var output = Console.OpenStandardOutput())
                output.Write(new byte[] { 123, 125, 10 }, 0, 3);
        }
    }
}
