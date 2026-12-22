using Geeratya.Platform.Secrets;

namespace Geeratya.Platform.Tests.Secrets;

/// <summary>Answers every call with one reply, or keeps a call open until it is cancelled or released.</summary>
public sealed class FakeLibSecret : ILibSecret
{
    private readonly ManualResetEventSlim? _gate;

    public FakeLibSecret(LibSecretStatus status, string? secret = null, ManualResetEventSlim? gate = null)
    {
        Reply = new LibSecretReply(status, secret, "the library's text");
        _gate = gate;
    }

    public LibSecretReply Reply { get; set; }

    public List<string> Calls { get; } = [];

    /// <summary>The token of the last call; cancelled when the store gives up.</summary>
    public CancellationToken LastToken { get; private set; }

    public LibSecretReply Lookup(string account, CancellationToken cancellationToken)
    {
        return Answer($"lookup {account}", cancellationToken);
    }

    public LibSecretReply Store(string account, string secret, CancellationToken cancellationToken)
    {
        return Answer($"store {account} {secret}", cancellationToken);
    }

    public LibSecretReply Delete(string account, CancellationToken cancellationToken)
    {
        return Answer($"delete {account}", cancellationToken);
    }

    private LibSecretReply Answer(string call, CancellationToken cancellationToken)
    {
        Calls.Add(call);
        LastToken = cancellationToken;

        // A library stuck in a prompt that ignores the cancellation.
        _gate?.Wait(CancellationToken.None);

        return Reply;
    }
}
