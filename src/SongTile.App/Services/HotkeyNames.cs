using System.Globalization;
using SongTile.Core.Library;

namespace SongTile.Services;

/// <summary>How a shortcut is written, for example "Ctrl+Shift+K".</summary>
public static class HotkeyNames
{
    private const string Separator = "+";

    private static readonly HotkeyModifiers[] Order =
        [HotkeyModifiers.Control, HotkeyModifiers.Alt, HotkeyModifiers.Shift, HotkeyModifiers.Windows];

    public static string For(Hotkey hotkey)
    {
        var key = hotkey.IsFunctionKey
            ? "F" + (hotkey.Key - Hotkey.FirstFunctionKey + 1).ToString(CultureInfo.InvariantCulture)
            : ((char)hotkey.Key).ToString();
        var modifiers = Order.Where(m => hotkey.Modifiers.HasFlag(m)).Select(m => Strings.Get($"Key_{m}"));
        return string.Join(Separator, modifiers.Append(key));
    }
}
