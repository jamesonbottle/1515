namespace SongTile.Core.Diagnostics;

public interface IAppLog
{
    void Error(string message, Exception exception);
}
