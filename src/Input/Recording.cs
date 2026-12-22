using System.Windows.Input;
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
    internal static class Recording
    {
        public static int Code(Key key)
        {
            if (key >= Key.A && key <= Key.Z)
                return 4 + (int)key - (int)Key.A;
            if (key >= Key.F1 && key <= Key.F12)
                return 58 + (int)key - (int)Key.F1;
            if (key >= Key.F13 && key <= Key.F24)
                return 104 + (int)key - (int)Key.F13;
            if (key >= Key.D1 && key <= Key.D9)
                return 30 + (int)key - (int)Key.D1;
            if (key >= Key.NumPad1 && key <= Key.NumPad9)
                return 89 + (int)key - (int)Key.NumPad1;
            switch (key)
            {
                case Key.D0:
                    return 39;
                case Key.Return:
                    return 40;
                case Key.Escape:
                    return 41;
                case Key.Back:
                    return 42;
                case Key.Tab:
                    return 43;
                case Key.Space:
                    return 44;
                case Key.OemMinus:
                    return 45;
                case Key.OemPlus:
                    return 46;
                case Key.OemOpenBrackets:
                    return 47;
                case Key.OemCloseBrackets:
                    return 48;
                case Key.OemPipe:
                    return 49;
                case Key.OemSemicolon:
                    return 51;
                case Key.OemQuotes:
                    return 52;
                case Key.OemTilde:
                    return 53;
                case Key.OemComma:
                    return 54;
                case Key.OemPeriod:
                    return 55;
                case Key.OemQuestion:
                    return 56;
                case Key.CapsLock:
                    return 57;
                case Key.PrintScreen:
                    return 70;
                case Key.Scroll:
                    return 71;
                case Key.Pause:
                    return 72;
                case Key.Insert:
                    return 73;
                case Key.Home:
                    return 74;
                case Key.PageUp:
                    return 75;
                case Key.Delete:
                    return 76;
                case Key.End:
                    return 77;
                case Key.PageDown:
                    return 78;
                case Key.Right:
                    return 79;
                case Key.Left:
                    return 80;
                case Key.Down:
                    return 81;
                case Key.Up:
                    return 82;
                case Key.NumLock:
                    return 83;
                case Key.Divide:
                    return 84;
                case Key.Multiply:
                    return 85;
                case Key.Subtract:
                    return 86;
                case Key.Add:
                    return 87;
                case Key.NumPad0:
                    return 98;
                case Key.Decimal:
                    return 99;
                case Key.Apps:
                    return 101;
                case Key.LeftCtrl:
                    return 224;
                case Key.LeftShift:
                    return 225;
                case Key.LeftAlt:
                    return 226;
                case Key.LWin:
                    return 227;
                case Key.RightCtrl:
                    return 228;
                case Key.RightShift:
                    return 229;
                case Key.RightAlt:
                    return 230;
                case Key.RWin:
                    return 231;
                default:
                    return 0;
            }
        }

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
