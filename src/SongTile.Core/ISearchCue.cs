namespace SongTile.Core;

/// <summary>Tells the user that a search is starting.</summary>
public interface ISearchCue
{
    /// <summary>Completes once its sound is over, so that capture can't record it.</summary>
    Task PlayAsync(CancellationToken cancellationToken);
}
