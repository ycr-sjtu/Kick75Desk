using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.IO;
using System.Linq;

namespace KickDesk
{
    [DataContract]
    internal sealed class RuleEntry
    {
        [DataMember(IsRequired = true)]
        public int trigger;
        [DataMember(IsRequired = true)]
        public int style;
        [DataMember(IsRequired = true)]
        public int gap;
        [DataMember(IsRequired = true)]
        public int[][] events;
    }
    internal static class LocalFiles
    {
        public const string Filter = "Kick75 本机规则 (*.k75local)|*.k75local";

        public static void Save(string file, List<LocalRule> rules)
        {
            LocalRule.Check(rules);
            var records = rules
                              .Select(r => new RuleEntry {
                                  trigger = r.Trigger, style = r.Style, gap = r.Gap,
                                  events = r.Events.Select(e => new[] { e.Key, e.Down ? 1 : 0, e.Delay }).ToArray()
                              })
                              .ToArray();
            using (var stream = File.Create(file)) new DataContractJsonSerializer(typeof(RuleEntry[]))
                .WriteObject(stream, records);
        }

        public static List<LocalRule> Load(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                if (stream.Length > 524288)
                    throw new InvalidDataException("规则文件过大。");
                var records = (RuleEntry[]) new DataContractJsonSerializer(typeof(RuleEntry[])).ReadObject(stream);
                if (records == null || records.Length > LocalRule.Keys.Length)
                    throw new InvalidDataException("无效的规则文件。");
                var rules = new List<LocalRule>();
                foreach (var r in records)
                {
                    if (r == null || r.events == null || r.events.Length > 496 ||
                        r.events.Any(e => e == null || e.Length != 3 || e[1] < 0 || e[1] > 1))
                        throw new InvalidDataException("规则动作格式错误。");
                    rules.Add(new LocalRule(r.trigger, r.style, r.gap,
                                            r.events.Select(e => new Stroke(e[0], e[1] == 1, e[2])).ToList()));
                }
                LocalRule.Check(rules);
                return rules;
            }
        }
    }
}
