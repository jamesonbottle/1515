using SongTile.Core.Library;

namespace SongTile.Services;

/// <summary>The settings row, kept in memory so that closing the window can read it at once.</summary>
public sealed class SettingsService(ILibraryStore store)
{
    public AppSettings Current { get; private set; } = new();

    public async Task LoadAsync(CancellationToken cancellationToken) =>
        Current = await store.GetSettingsAsync(cancellationToken);

    public async Task UpdateAsync(Action<AppSettings> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(Current);
        await store.SaveSettingsAsync(Current, cancellationToken);
    }
}
