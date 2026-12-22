namespace Geeratya.Platform.Secrets;

public enum TokenSource
{
    None,
    SecretStore,
    EnvironmentVariable,

    /// <summary>The unencrypted token file, the fallback the user chose.</summary>
    TokenFile,
}
