namespace SongTile.Core.Protocol;

/// <summary>What the user enters in Settings. Never logged: <see cref="ToString"/> hides it.</summary>
public sealed record ApiCredentials(string ApiKey, string AndroidPackage, string AndroidCert)
{
    public override string ToString() => nameof(ApiCredentials);
}

public enum CredentialProblem
{
    ApiKey,
    AndroidPackage,
    AndroidCert,
}
