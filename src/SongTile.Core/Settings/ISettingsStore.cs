namespace SongTile.Core.Settings;

public interface ISettingsStore
{
    /// <exception cref="SettingsException">The saved settings can't be read.</exception>
    AppSettings Load();

    /// <exception cref="SettingsException">The settings can't be written.</exception>
    void Save(AppSettings settings);
}

public sealed class SettingsException(string message, Exception inner) : Exception(message, inner);
