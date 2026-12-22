namespace Geeratya.Platform.Secrets;

/// <summary>The token file could not be read or written. The message never contains a token.</summary>
public sealed class TokenFileException : SecretStoreException
{
    public TokenFileException(string message, bool isDamaged = false)
        : base(message)
    {
        IsDamaged = isDamaged;
    }

    /// <summary>The content cannot be parsed, so no token can ever be read from the file as it is.</summary>
    public bool IsDamaged { get; }
}
