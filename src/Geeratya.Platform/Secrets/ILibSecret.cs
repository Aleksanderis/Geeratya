namespace Geeratya.Platform.Secrets;

/// <summary>
/// The secret service through libsecret. Calls block (an unlock prompt may be open), so the caller runs them off its
/// thread; cancelling the token makes the library give up.
/// </summary>
public interface ILibSecret
{
    LibSecretReply Lookup(string account, CancellationToken cancellationToken);

    LibSecretReply Store(string account, string secret, CancellationToken cancellationToken);

    LibSecretReply Delete(string account, CancellationToken cancellationToken);
}
