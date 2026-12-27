using Microsoft.Win32;
using Serilog;
using Windows.ApplicationModel;

namespace SongTile.Services;

/// <summary>
/// The per-user "Run" entry, or the manifest's startup task when installed as a package. Applied on every
/// launch, so a moved folder is picked up.
/// </summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "SongTile";
    private const string StartupTaskId = "SongTileStartup";   // as in Package.appxmanifest

    public static void Apply(bool enabled)
    {
        if (PackageInfo.IsPackaged)
        {
            _ = ApplyStartupTaskAsync(enabled);
            return;
        }

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Warning(ex, "Couldn't update autostart");
        }
    }

    // Windows keeps the task off if the user turned it off in Task Manager.
    private static async Task ApplyStartupTaskAsync(bool enabled)
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (enabled) await task.RequestEnableAsync();
            else task.Disable();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't update autostart");
        }
    }
}
