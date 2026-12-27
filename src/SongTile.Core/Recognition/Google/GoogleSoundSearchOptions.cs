namespace SongTile.Core.Recognition.Google;

public sealed record GoogleSoundSearchOptions
{
    public Uri Endpoint { get; init; } =
        new("https://speechs3proto2-pa.googleapis.com/speech.s3.S3StubbyClientConnectorService/S3Bidi");

    public TimeSpan ListenDuration { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Extra time allowed for connecting and for the final answer.</summary>
    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(10);
}
