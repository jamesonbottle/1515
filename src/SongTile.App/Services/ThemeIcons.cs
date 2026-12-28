using Microsoft.UI.Xaml;
using Microsoft.Win32;

namespace SongTile.Services;

/// <summary>
/// The icon for each theme: black on a light surface, white on a dark one. The taskbar and tray follow the
/// "Windows mode" setting, as notifications do; the window's content follows the "app mode" setting, and the two can differ.
/// </summary>
public static class ThemeIcons
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    /// <summary>The .ico for the tray and the taskbar button.</summary>
    public static string TaskbarIcon => Asset(TaskbarIsLight ? "AppIconLightTheme.ico" : "AppIcon.ico");

    /// <summary>The image for the title bar inside the window.</summary>
    public static Uri TitleBarImage(ElementTheme theme) =>
        new($"ms-appx:///Assets/{(theme == ElementTheme.Light ? "AppIconLightTheme.png" : "AppIcon.png")}");

    /// <summary>The song list's placeholder as an image, for a notification about a song with no cover.</summary>
    public static Uri ArtworkPlaceholder
    {
        get
        {
            var name = TaskbarIsLight ? "ArtworkPlaceholderLightTheme.png" : "ArtworkPlaceholder.png";
            // Windows reads a package's own images through ms-appx; unpackaged, there is only the file.
            return PackageInfo.IsPackaged ? new Uri($"ms-appx:///Assets/{name}") : new Uri(Asset(name));
        }
    }

    // WinUI only reports the app mode. Without the value, as before Windows 10 1903, the taskbar is dark.
    private static bool TaskbarIsLight
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is 1;
        }
    }

    private static string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "Assets", name);
}
