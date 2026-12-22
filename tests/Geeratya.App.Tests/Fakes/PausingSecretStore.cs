using Geeratya.Platform.Secrets;

namespace Geeratya.App.Tests.Fakes;

/// <summary>A working secret store whose write waits until the test releases it.</summary>
public sealed class PausingSecretStore : ISecretStore
{
    private readonly FakeSecretStore _store = new();
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool IsAvailable => true;

    public IReadOnlyDictionary<string, string> Secrets => _store.Secrets;

    public void Release()
    {
        _release.SetResult();
    }

    public Task<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        return _store.GetAsync(key, cancellationToken);
    }

    public async Task<bool> SetAsync(string key, string secret, CancellationToken cancellationToken)
    {
        await _release.Task.WaitAsync(cancellationToken);

        return await _store.SetAsync(key, secret, cancellationToken);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        return _store.DeleteAsync(key, cancellationToken);
    }
}
