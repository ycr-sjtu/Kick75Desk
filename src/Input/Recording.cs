using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace KickDesk
{
    [DataContract]
    class MacroFile
    {
        [DataMember]
        public string label;
        [DataMember]
        public MacroInfo info;
    }
    [DataContract]
    class MacroInfo
    {
        [DataMember]
        public int macroId;
        [DataMember]
        public List<MacroEvent> actions;
    }
    [DataContract]
    class MacroEvent
    {
        [DataMember]
        public int keyCode;
        [DataMember]
        public int keyAction;
        [DataMember]
        public int delayMs;
        [DataMember]
        public bool isEnd;
    }
    internal static partial class Recording
    {
        public static void Save(string path, int slot, List<Stroke> events)
        {
            var data =
                new MacroFile { label = "MACRO " + (slot + 1), info = new MacroInfo {
                                   macroId = slot, actions = events
                                                                 .Select((e, i) => new MacroEvent {
                                                                     keyCode = e.Key, keyAction = e.Down ? 1 : 0,
                                                                     delayMs = e.Delay, isEnd = i == events.Count - 1
                                                                 })
                                                                 .ToList()
                               } };
            using (var stream = File.Create(path)) new DataContractJsonSerializer(typeof(MacroFile))
                .WriteObject(stream, data);
        }

        public static List<Stroke> Open(string path)
        {
            using (var file = File.OpenRead(path))
            {
                if (file.Length > 262144)
                    throw new InvalidDataException("宏文件过大。");
                var f = (MacroFile) new DataContractJsonSerializer(typeof(MacroFile)).ReadObject(file);
                if (f == null || f.info == null || f.info.actions == null || f.info.actions.Count > 496 ||
                    f.info.actions.Any(e => e == null || !Macros.IsKey(e.keyCode) || e.keyAction < 0 ||
                                            e.keyAction > 1 || e.delayMs < 0 || e.delayMs > 65535))
                    throw new InvalidDataException("不支持的宏文件，请检查动作格式。");
                return f.info.actions.Select(e => new Stroke(e.keyCode, e.keyAction == 1, e.delayMs)).ToList();
            }
        }
    }
}
