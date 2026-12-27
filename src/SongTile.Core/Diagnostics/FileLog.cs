namespace SongTile.Core.Diagnostics;

public sealed class FileLog(string filePath) : IAppLog
{
    private const long MaxBytes = 1_000_000;
    private readonly Lock _gate = new();

    public void Error(string message, Exception exception)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
                if (File.Exists(filePath) && new FileInfo(filePath).Length > MaxBytes) File.Delete(filePath);
                File.AppendAllText(filePath,
                    $"{DateTimeOffset.Now:u} {message}{Environment.NewLine}{exception}{Environment.NewLine}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never take the app down.
            }
        }
    }
}
