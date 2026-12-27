using System.Text.Json;

namespace SongTile.Core.Settings;

public sealed class JsonSettingsStore(string filePath) : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(filePath)) return new AppSettings();
            var saved = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), Options);
            return SettingsValidator.Normalize(saved ?? new AppSettings());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new SettingsException("The saved settings can't be read. Enter them again and save.", ex);
        }
    }

    public void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);

            // Write beside the real file, then swap, so a crash can't leave half a file.
            var temporary = filePath + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, Options));
            File.Move(temporary, filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new SettingsException("The settings couldn't be saved.", ex);
        }
    }
}
