using Geeratya.Platform.Secrets;

namespace Geeratya.Platform.Tests.Secrets;

[Trait("Os", "Independent")]
public class TokenProviderTests
{
    [Fact]
    public async Task GivenStoredToken_WhenResolving_ThenStoreWinsOverEnvironment()
    {
        var store = new FakeSecretStore();
        await store.SetAsync("key", "from-store", CancellationToken.None);
        var provider = new TokenProvider(store, new EnvironmentReader(_ => "from-environment"));

        var resolution = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.Equal("from-store", resolution.Token);
        Assert.Equal(TokenSource.SecretStore, resolution.Source);
    }

    [Fact]
    public async Task GivenNothingStored_WhenResolving_ThenFallsBackToEnvironmentVariable()
    {
        var provider = new TokenProvider(new FakeSecretStore(), new EnvironmentReader(_ => "from-environment"));

        var resolution = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.Equal("from-environment", resolution.Token);
        Assert.Equal(TokenSource.EnvironmentVariable, resolution.Source);
    }

    [Fact]
    public async Task GivenEnvironmentNotAllowed_WhenNothingStored_ThenEnvironmentTokenIsIgnored()
    {
        var provider = new TokenProvider(new FakeSecretStore(), new EnvironmentReader(_ => "from-environment"));

        var resolution = await provider.ResolveAsync("key", allowEnvironment: false, CancellationToken.None);

        Assert.Null(resolution.Token);
        Assert.Equal(TokenSource.None, resolution.Source);
    }

    [Fact]
    public async Task GivenEnvironmentNotAllowed_WhenTokenStored_ThenStoredTokenIsUsed()
    {
        var store = new FakeSecretStore();
        await store.SetAsync("key", "from-store", CancellationToken.None);
        var provider = new TokenProvider(store, new EnvironmentReader(_ => "from-environment"));

        var resolution = await provider.ResolveAsync("key", allowEnvironment: false, CancellationToken.None);

        Assert.Equal("from-store", resolution.Token);
    }

    [Fact]
    public async Task GivenUnsupportedStoreAndNoVariable_WhenResolving_ThenNoToken()
    {
        var provider = new TokenProvider(new UnsupportedSecretStore(), new EnvironmentReader(_ => null));

        var resolution = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.Null(resolution.Token);
        Assert.Equal(TokenSource.None, resolution.Source);
    }

    [Fact]
    public void GivenToken_WhenFormattingResolution_ThenTokenIsNotShown()
    {
        var resolution = new TokenResolution("super-secret", TokenSource.SecretStore);

        Assert.DoesNotContain("super-secret", resolution.ToString());
    }

    [Fact]
    public async Task GivenEachSource_WhenResolving_ThenStoreThenVariableThenFile()
    {
        var store = new FakeSecretStore();
        var file = new FakeSecretStore();
        await file.SetAsync("key", "from-file", CancellationToken.None);
        var provider = new TokenProvider(store, new EnvironmentReader(_ => "from-environment"), file);

        var variable = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);
        var filed = await provider.ResolveAsync("key", allowEnvironment: false, CancellationToken.None);
        await file.DeleteAsync("key", CancellationToken.None);
        await store.SetAsync("key", "from-store", CancellationToken.None);
        var stored = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.Equal(TokenSource.EnvironmentVariable, variable.Source);
        Assert.Equal(TokenSource.TokenFile, filed.Source);
        Assert.Equal("from-file", filed.Token);
        Assert.Equal("from-store", stored.Token);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenAFiledTokenAndAnOlderStoredOne_WhenResolving_ThenTheStoredOneIsRemoved(bool allowVariable)
    {
        var store = new FakeSecretStore();
        var file = new FakeSecretStore();
        await store.SetAsync("key", "old", CancellationToken.None);
        await store.SetAsync("other", "kept", CancellationToken.None);
        await file.SetAsync("key", "new", CancellationToken.None);
        var provider = new TokenProvider(store, new EnvironmentReader(_ => "from-environment"), file);

        var resolution = await provider.ResolveAsync("key", allowVariable, CancellationToken.None);

        var expected = allowVariable ? TokenSource.EnvironmentVariable : TokenSource.TokenFile;
        Assert.Equal(expected, resolution.Source);
        Assert.Equal(allowVariable ? "from-environment" : "new", resolution.Token);
        Assert.Null(await store.GetAsync("key", CancellationToken.None));
        Assert.Equal("kept", await store.GetAsync("other", CancellationToken.None));
    }

    [Fact]
    public async Task GivenASaveInProgress_WhenResolving_ThenItWaitsAndKeepsTheNewStoredToken()
    {
        var store = new FakeSecretStore();
        var file = new FakeSecretStore();
        await file.SetAsync("key", "old", CancellationToken.None);
        var provider = new TokenProvider(store, new EnvironmentReader(_ => null), file);
        await provider.Gate.WaitAsync();

        var resolving = provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.False(resolving.IsCompleted);
        await store.SetAsync("key", "new", CancellationToken.None);
        await file.DeleteAsync("key", CancellationToken.None);
        provider.Gate.Release();
        var resolution = await resolving;
        Assert.Equal("new", resolution.Token);
        Assert.Equal("new", await store.GetAsync("key", CancellationToken.None));
    }

    [Fact]
    public async Task GivenALockedStoreAndAFiledToken_WhenResolving_ThenTheFileIsUsed()
    {
        var file = new FakeSecretStore();
        await file.SetAsync("key", "from-file", CancellationToken.None);
        var provider = new TokenProvider(Locked(), new EnvironmentReader(_ => null), file);

        var resolution = await provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None);

        Assert.Equal(TokenSource.TokenFile, resolution.Source);
    }

    [Fact]
    public async Task GivenALockedStoreAndNoFallback_WhenResolving_ThenTheFailureIsThrownNotNoToken()
    {
        var provider = new TokenProvider(Locked(), new EnvironmentReader(_ => null), new FakeSecretStore());

        var exception = await Assert.ThrowsAsync<SecretStoreException>(
            () => provider.ResolveAsync("key", allowEnvironment: true, CancellationToken.None));

        Assert.Contains("locked", exception.Message, StringComparison.Ordinal);
    }

    private static LinuxSecretStore Locked()
    {
        return new LinuxSecretStore(new FakeLibSecret(LibSecretStatus.Locked));
    }
}
