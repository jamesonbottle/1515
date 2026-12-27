namespace SongTile.Core.Protocol;

/// <summary>Every fixed value of the wire protocol (docs/protocol.md), defined once.</summary>
public static class ProtocolConstants
{
    public const string Endpoint = "https://speechs3proto2-pa.googleapis.com:443";

    public const string ApiKeyHeader = "x-goog-api-key";
    public const string AndroidPackageHeader = "x-android-package";
    public const string AndroidCertHeader = "x-android-cert";

    /// <summary>The public package name of the Google app; the settings field starts with it.</summary>
    public const string DefaultAndroidPackage = "com.google.android.googlequicksearchbox";

    public const string Service = "sound-search";
    public const int Version = 1;
    public const int EndOfAudio = 1;

    /// <summary>The only locale tested upstream.</summary>
    public const string Language = "en-US";
    public const string Country = "US";

    public const int LocaleItemF2 = 2;
    public const float SampleRate = 16000;
    public const int FormatCodec = 10;
    public const int Channels = 1;
    public const int SpeechLangF2 = 0;
    public const int SpeechLangF13 = 3;
    public const int InputSource = 1;
    public const int InputCodec = 9;
    public const int SpeechF3 = 0;
    public const string SpeechF10 = "";

    public const int StatusDone = 1;
    public const int StatusError = 2;
    public const int Flag = 1;
}
