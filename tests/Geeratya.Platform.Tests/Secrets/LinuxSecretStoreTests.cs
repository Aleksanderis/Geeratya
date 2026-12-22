using Geeratya.Platform.Directories;
using Geeratya.Platform.Secrets;

namespace Geeratya.Platform.Tests.Secrets;

[Trait("Os", "Independent")]
public class LinuxSecretStoreTests
{
    [Fact]
    public async Task GivenStoredToken_WhenGetting_ThenReturnsIt()
    {
        var library = new FakeLibSecret(LibSecretStatus.Ok, "the-token");
        var store = new LinuxSecretStore(library);

        Assert.Equal("the-token", await store.GetAsync("site|me", CancellationToken.None));
        Assert.Equal("lookup site|me", library.Calls.Single());
        Assert.True(store.IsAvailable);
    }

    [Fact]
    public async Task GivenNothingStored_WhenGetting_ThenNullAndStillAvailable()
    {
        var store = new LinuxSecretStore(new FakeLibSecret(LibSecretStatus.NotFound));

        Assert.Null(await store.GetAsync("key", CancellationToken.None));
        Assert.True(store.IsAvailable);
    }

    [Fact]
    public async Task GivenToken_WhenSettingAndDeleting_ThenTheLibraryIsAsked()
    {
        var library = new FakeLibSecret(LibSecretStatus.Ok);
        var store = new LinuxSecretStore(library);

        Assert.True(await store.SetAsync("key", "the-token", CancellationToken.None));
        await store.DeleteAsync("key", CancellationToken.None);

        Assert.Equal(["store key the-token", "delete key"], library.Calls);
    }

    [Theory]
    [InlineData(LibSecretStatus.MissingLibrary, "libsecret is not installed")]
    [InlineData(LibSecretStatus.NoService, "no keyring")]
    public async Task GivenNoUsableKeyring_WhenUsing_ThenUnavailableWithTheReason(LibSecretStatus status, string reason)
    {
        var store = new LinuxSecretStore(new FakeLibSecret(status));

        var saved = await store.SetAsync("key", "the-token", CancellationToken.None);
        var found = await store.GetAsync("key", CancellationToken.None);

        Assert.False(saved);
        Assert.Null(found);
        Assert.False(store.IsAvailable);
        Assert.Contains(reason, store.UnavailableReason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenAKeyringThatAppears_WhenUsingAgain_ThenAvailable()
    {
        var library = new FakeLibSecret(LibSecretStatus.NoService);
        var store = new LinuxSecretStore(library);
        await store.GetAsync("key", CancellationToken.None);

        library.Reply = new LibSecretReply(LibSecretStatus.NotFound);
        await store.GetAsync("key", CancellationToken.None);

        Assert.True(store.IsAvailable);
    }

    [Theory]
    [InlineData(LibSecretStatus.Locked, "locked")]
    [InlineData(LibSecretStatus.Failed, "the library's text")]
    [InlineData(LibSecretStatus.Cancelled, "did not answer in time")]
    public async Task GivenAFailingKeyring_WhenUsing_ThenThrowsAndNeverSaysNothingStored(
        LibSecretStatus status,
        string message)
    {
        var store = new LinuxSecretStore(new FakeLibSecret(status));

        var get = await Assert.ThrowsAsync<SecretStoreException>(() => store.GetAsync("key", CancellationToken.None));
        var set = await Assert.ThrowsAsync<SecretStoreException>(
            () => store.SetAsync("key", "the-token", CancellationToken.None));
        await Assert.ThrowsAsync<SecretStoreException>(() => store.DeleteAsync("key", CancellationToken.None));

        Assert.Contains(message, get.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("the-token", set.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenACallThatNeverAnswers_WhenTheTimeoutPasses_ThenThrowsAndCancelsTheLibrary()
    {
        // Not disposed: the abandoned call still waits on it until released.
        var gate = new ManualResetEventSlim();
        var library = new FakeLibSecret(LibSecretStatus.Ok, "late", gate);
        var store = new LinuxSecretStore(library, TimeSpan.FromMilliseconds(50));

        var exception = await Assert.ThrowsAsync<SecretStoreException>(
            () => store.GetAsync("key", CancellationToken.None));

        gate.Set();
        Assert.Contains("did not answer in time", exception.Message, StringComparison.Ordinal);
        Assert.True(library.LastToken.IsCancellationRequested);
    }

    [Fact]
    public async Task GivenACancelledCaller_WhenGetting_ThenCancellationNotAStoreFailure()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var store = new LinuxSecretStore(new FakeLibSecret(LibSecretStatus.Cancelled));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.GetAsync("key", cancelled.Token));
    }

    [Fact]
    public void GivenAReplyWithASecret_WhenPrinted_ThenTheSecretIsNotShown()
    {
        var reply = new LibSecretReply(LibSecretStatus.Ok, "the-token");

        Assert.DoesNotContain("the-token", reply.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(OperatingSystemKind.Linux, typeof(LinuxSecretStore))]
    [InlineData(OperatingSystemKind.MacOs, typeof(MacOsSecretStore))]
    public void GivenOperatingSystem_WhenCreatingStore_ThenPicksItsStore(OperatingSystemKind kind, Type expected)
    {
        var store = SecretStores.Create(kind, FakeProcessRunner.Missing());

        Assert.IsType(expected, store);
    }
}
