namespace SongTile.Core.Recognition;

/// <summary>The service refused or could not handle a request. The message is shown to the user.</summary>
public sealed class RecognitionException(string message) : Exception(message);
