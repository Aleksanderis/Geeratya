namespace Geeratya.Platform.Secrets;

/// <summary>
/// The Linux keyring (GNOME Keyring, KWallet or another secret service) through libsecret. A missing library or service
/// makes the store unavailable; a locked or refused wallet and a timeout are failures, never "no token stored".
/// </summary>
public sealed class LinuxSecretStore : ISecretStore
{
    private const string MissingLibraryReason =
        "libsecret is not installed (sudo apt install libsecret-1-0; Fedora and Arch: libsecret)";

    private const string NoServiceReason =
        "no keyring (secret service) answers in this session (GNOME Keyring or KWallet provides one)";

    private const string LockedMessage = "the keyring is locked or the unlock request was refused.";

    private const string TimeoutMessage = "the keyring did not answer in time (locked, or a hidden password prompt?).";

    private static readonly TimeSpan _defaultTimeout = TimeSpan.FromSeconds(30);

    private readonly ILibSecret _library;
    private readonly TimeSpan _timeout;

    public LinuxSecretStore(ILibSecret library, TimeSpan? timeout = null)
    {
        _library = library;
        _timeout = timeout ?? _defaultTimeout;
    }

    public bool IsAvailable { get; private set; } = true;

    public string UnavailableReason { get; private set; } = MissingLibraryReason;

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        var reply = await CallAsync(token => _library.Lookup(key, token), cancellationToken);

        return reply.Status == LibSecretStatus.Ok ? reply.Secret : null;
    }

    public async Task<bool> SetAsync(string key, string secret, CancellationToken cancellationToken)
    {
        var reply = await CallAsync(token => _library.Store(key, secret, token), cancellationToken);

        return reply.Status == LibSecretStatus.Ok;
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        await CallAsync(token => _library.Delete(key, token), cancellationToken);
    }

    // The library blocks, so it gets a thread of its own; the wait ends on the timeout even if the library does not.
    private async Task<LibSecretReply> CallAsync(
        Func<CancellationToken, LibSecretReply> call,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(_timeout);

        var token = timeout.Token;
        LibSecretReply reply;

        try
        {
            var running = Task.Factory.StartNew(
                () => call(token),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);

            reply = await running.WaitAsync(token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SecretStoreException(TimeoutMessage);
        }

        cancellationToken.ThrowIfCancellationRequested();

        return Checked(reply);
    }

    // Keeps the availability up to date (the user may have followed the hint) and turns failures into exceptions.
    private LibSecretReply Checked(LibSecretReply reply)
    {
        switch (reply.Status)
        {
            case LibSecretStatus.MissingLibrary:
                IsAvailable = false;
                UnavailableReason = MissingLibraryReason;

                return reply;

            case LibSecretStatus.NoService:
                IsAvailable = false;
                UnavailableReason = NoServiceReason;

                return reply;

            case LibSecretStatus.Locked:
                throw new SecretStoreException(LockedMessage);

            case LibSecretStatus.Cancelled:
                throw new SecretStoreException(TimeoutMessage);

            case LibSecretStatus.Failed:
                throw new SecretStoreException($"the keyring failed: {reply.Detail}");

            default:
                IsAvailable = true;

                return reply;
        }
    }
}
