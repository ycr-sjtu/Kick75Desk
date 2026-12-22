#if !AVALONIA
using System.Windows.Input;
#endif

namespace KickDesk
{
    internal sealed partial class MapCheck
    {
        internal static int FromKey(Key key)
        {
            switch (key)
            {
                case Key.VolumeMute:
                    return 168;
                case Key.VolumeUp:
                    return 169;
                case Key.VolumeDown:
                    return 170;
                case Key.MediaNextTrack:
                    return 171;
                case Key.MediaPreviousTrack:
                    return 172;
                case Key.MediaStop:
                    return 173;
                case Key.MediaPlayPause:
                    return 174;
                default:
                    return Recording.Code(key);
            }
        }

#if !AVALONIA
        internal static int FromRaw(int vk, int scan, bool extended)
        {
            if (vk == 16)
                return scan == 0x36 ? 229 : 225;
            if (vk == 17)
                return extended ? 228 : 224;
            if (vk == 18)
                return extended ? 230 : 226;
            if (vk == 13 && extended)
                return 88;
            if (vk <= 0 || vk >= 255)
                return 0;
            return FromKey(KeyInterop.KeyFromVirtualKey(vk));
        }
#endif
    }

    internal static partial class Recording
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
    }
}
