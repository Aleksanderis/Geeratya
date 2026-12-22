namespace Geeratya.Platform.Secrets;

/// <summary>The token file could not be read or written. The message never contains a token.</summary>
public sealed class TokenFileException : SecretStoreException
{
    public TokenFileException(string message)
        : base(message)
    {
    }
}
