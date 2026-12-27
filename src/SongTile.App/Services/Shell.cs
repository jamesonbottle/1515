using Windows.ApplicationModel.DataTransfer;

namespace SongTile.Services;

public interface IShell
{
    Task OpenAsync(Uri uri);

    void Copy(string text);
}

public sealed class Shell : IShell
{
    public async Task OpenAsync(Uri uri) => await Windows.System.Launcher.LaunchUriAsync(uri);

    public void Copy(string text)
    {
        var package = new DataPackage();
        package.SetText(text);
        Clipboard.SetContent(package);
        Clipboard.Flush();
    }
}
