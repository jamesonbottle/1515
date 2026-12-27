using Windows.ApplicationModel;

namespace SongTile.Services;

/// <summary>Tells the MSIX install apart from the portable ZIP.</summary>
public static class PackageInfo
{
    public static bool IsPackaged { get; } = HasIdentity();

    private static bool HasIdentity()
    {
        try
        {
            return Package.Current.Id is not null;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
