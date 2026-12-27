using System.Numerics;

namespace SongTile.Core.Library;

/// <summary>The values match the Win32 MOD_* flags.</summary>
[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8,
}

/// <summary>The global shortcut: a letter, digit or F key, with modifiers. <paramref name="Key"/> is a virtual key code.</summary>
public readonly record struct Hotkey(HotkeyModifiers Modifiers, int Key)
{
    public const int MaxKeys = 3;
    public const int FirstFunctionKey = 0x70;   // F1
    public const int LastFunctionKey = 0x87;    // F24

    private const HotkeyModifiers All =
        HotkeyModifiers.Alt | HotkeyModifiers.Control | HotkeyModifiers.Shift | HotkeyModifiers.Windows;

    public static Hotkey Default => new(HotkeyModifiers.Alt, 'X');

    public bool IsFunctionKey => Key is >= FirstFunctionKey and <= LastFunctionKey;

    /// <summary>
    /// At most three keys. A letter or digit needs Ctrl, Alt or Win, so that the shortcut never
    /// takes over ordinary typing.
    /// </summary>
    public bool IsValid =>
        (Modifiers & ~All) == 0
        && BitOperations.PopCount((uint)Modifiers) < MaxKeys
        && (IsFunctionKey
            || (Key is (>= 'A' and <= 'Z') or (>= '0' and <= '9') && (Modifiers & ~HotkeyModifiers.Shift) != 0));
}
