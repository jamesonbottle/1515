using Windows.Win32;
using Windows.Win32.Foundation;

namespace SongTile.Services;

/// <summary>Tells the MSIX install apart from the portable ZIP.</summary>
public static class PackageInfo
{
    public static bool IsPackaged { get; } = HasIdentity();

    // Asked for the name's length only: without a package there is no name, and Windows says so.
    private static unsafe bool HasIdentity()
    {
        uint length = 0;
        return PInvoke.GetCurrentPackageFullName(&length, default(PWSTR)) != WIN32_ERROR.APPMODEL_ERROR_NO_PACKAGE;
    }
}
