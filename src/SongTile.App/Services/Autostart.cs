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

    /// <summary>Returns false if the app couldn't be made to start, or not start, as asked.</summary>
    public static async Task<bool> ApplyAsync(bool enabled)
    {
        if (PackageInfo.IsPackaged) return await ApplyStartupTaskAsync(enabled);

        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Warning(ex, "Couldn't update autostart");
            return false;
        }
    }

    // Windows keeps the task off if the user turned it off in Task Manager.
    private static async Task<bool> ApplyStartupTaskAsync(bool enabled)
    {
        try
        {
            var task = await StartupTask.GetAsync(StartupTaskId);
            if (!enabled)
            {
                task.Disable();
                return true;
            }

            var state = await task.RequestEnableAsync();
            return state is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't update autostart");
            return false;
        }
    }
}
