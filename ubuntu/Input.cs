using P = Avalonia.Input.PhysicalKey;

namespace KickDesk;

internal partial class Desktop
{
    internal MapCheck map;
    Action refreshMap;

    internal void StartMap()
    {
        map = new MapCheck(board, mode);
        Draw();
    }

    void ShowStats() => _ = StatsWindow(map.Counts).ShowDialog(this);

    void TestKey(KeyEventArgs e, bool down)
    {
        if (map == null || map.Paused || !IsActive || !IsEnabled) return;
        e.Handled = true;
        if (map.Input(InputCode(e.PhysicalKey, e.Key), down, Environment.TickCount))
            refreshMap?.Invoke();
    }

    // Keep physical positions independent of the desktop's language and keyboard layout.
    internal static int InputCode(P key, Key logical = Key.None) => key switch
    {
        >= P.A and <= P.Z => 4 + (key - P.A),
        >= P.Digit1 and <= P.Digit9 => 30 + (key - P.Digit1),
        >= P.F1 and <= P.F12 => 58 + (key - P.F1),
        >= P.F13 and <= P.F24 => 104 + (key - P.F13),
        >= P.NumPad1 and <= P.NumPad9 => 89 + (key - P.NumPad1),
        P.Digit0 => 39, P.Enter => 40, P.Escape => 41, P.Backspace => 42, P.Tab => 43,
        P.Space => 44, P.Minus => 45, P.Equal => 46, P.BracketLeft => 47, P.BracketRight => 48,
        P.Backslash => 49, P.Semicolon => 51, P.Quote => 52, P.Backquote => 53, P.Comma => 54,
        P.Period => 55, P.Slash => 56, P.CapsLock => 57, P.PrintScreen => 70, P.ScrollLock => 71,
        P.Pause => 72, P.Insert => 73, P.Home => 74, P.PageUp => 75, P.Delete => 76, P.End => 77,
        P.PageDown => 78, P.ArrowRight => 79, P.ArrowLeft => 80, P.ArrowDown => 81, P.ArrowUp => 82,
        P.NumLock => 83, P.NumPadDivide => 84, P.NumPadMultiply => 85, P.NumPadSubtract => 86,
        P.NumPadAdd => 87, P.NumPadEnter => 88, P.NumPad0 => 98, P.NumPadDecimal => 99,
        P.IntlBackslash => 100, P.ContextMenu => 101, P.NumPadEqual => 103,
        P.AudioVolumeMute => 168, P.AudioVolumeUp => 169, P.AudioVolumeDown => 170,
        P.MediaTrackNext => 171, P.MediaTrackPrevious => 172, P.MediaStop => 173, P.MediaPlayPause => 174,
        P.ControlLeft => 224, P.ShiftLeft => 225, P.AltLeft => 226, P.MetaLeft => 227,
        P.ControlRight => 228, P.ShiftRight => 229, P.AltRight => 230, P.MetaRight => 231,
        _ => MapCheck.FromKey(logical)
    };
}
