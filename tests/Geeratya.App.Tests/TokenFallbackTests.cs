using System.Net;
using Geeratya.App.Tests.Fakes;
using Geeratya.App.Tokens;
using Geeratya.Core.BoardKinds;
using Geeratya.Core.Cache;
using Geeratya.Core.History;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Platform;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Secrets;

namespace Geeratya.App.Tests;

/// <summary>
/// The secret store first, the token file only when it cannot be used and the user chose it (#1153). The store and Jira
/// are fakes; the file is the real one in a temporary folder.
/// </summary>
[Trait("Os", "Platform")]
public sealed class TokenFallbackTests : IDisposable
{
    private const string Token = "hunter2-secret";
    private const string Myself = """{"accountId":"a-1","displayName":"Jane Doe"}""";

    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly Profile _other = new("other", "https://other.atlassian.net", "me@other.test");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"geeratya-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_directory, "state", TokenFile.FileName);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task GivenNoUsableStoreAndNoChoice_WhenAdding_ThenNothingIsWritten(bool available, bool fails)
    {
        var fixture = Create(new FakeSecretStore(isAvailable: available, fails: fails));

        var outcome = await fixture.Handler.RunAsync(Add(Token, keepInFile: false), CancellationToken.None);

        var failed = Assert.IsType<ProfileOperationFailed>(outcome);
        Assert.Contains("Keep the token in a file", failed.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, failed.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(FilePath));
        Assert.Empty(fixture.Profiles.Store.Load().Catalog.Profiles);
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public async Task GivenNoUsableStoreAndTheChoice_WhenAdding_ThenTheFileKeepsTheToken(
        bool available,
        bool fails,
        bool forgets)
    {
        var fixture = Create(new FakeSecretStore(isAvailable: available, fails: fails, forgets: forgets));

        var outcome = await fixture.Handler.RunAsync(Add(Token, keepInFile: true), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.Contains("token file (not encrypted)", changed.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, changed.Message, StringComparison.Ordinal);
        Assert.Equal(_work, changed.Verify);
        Assert.Equal(Token, await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
    }

    [Fact]
    public async Task GivenAWorkingStore_WhenAddingWithTheChoice_ThenTheStoreTakesItAndNoFileIsWritten()
    {
        var store = new FakeSecretStore();
        var fixture = Create(store);

        await fixture.Handler.RunAsync(Add(Token, keepInFile: true), CancellationToken.None);

        Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task GivenAFiledToken_WhenSavingToTheStoreLater_ThenTheFileCopyIsRemoved()
    {
        var store = new FakeSecretStore();
        var fixture = Create(store);
        await fixture.TokenFile.SetAsync(_work.CredentialKey, "old", CancellationToken.None);
        await fixture.TokenFile.SetAsync(_other.CredentialKey, "kept", CancellationToken.None);

        await fixture.Handler.RunAsync(Edit(_work, _work, Token), CancellationToken.None);

        Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
        Assert.Null(await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
        Assert.Equal("kept", await fixture.TokenFile.GetAsync(_other.CredentialKey, CancellationToken.None));
    }

    [Fact]
    public async Task GivenAFiledToken_WhenTypingANewOneWithoutAStore_ThenTheFileIsUpdatedWithoutAskingAgain()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));
        await fixture.TokenFile.SetAsync(_work.CredentialKey, "old", CancellationToken.None);

        var outcome = await fixture.Handler.RunAsync(Edit(_work, _work, Token), CancellationToken.None);

        Assert.IsType<ProfilesChanged>(outcome);
        Assert.Equal(Token, await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task GivenAFiledToken_WhenTheSiteChanges_ThenItMovesToTheNewKey(bool available, bool fails)
    {
        var store = new FakeSecretStore(isAvailable: available, fails: fails, failsOnGet: fails);
        var fixture = Create(store);
        var moved = _work with { SiteUrl = "https://new.atlassian.net" };
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);

        var outcome = await fixture.Handler.RunAsync(Edit(_work, moved, null), CancellationToken.None);

        Assert.IsType<ProfilesChanged>(outcome);
        Assert.Equal(Token, await fixture.TokenFile.GetAsync(moved.CredentialKey, CancellationToken.None));
        Assert.Null(await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
    }

    [Fact]
    public async Task GivenAFiledToken_WhenSavingWithAnEmptyField_ThenItIsKept()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);

        var outcome = await fixture.Handler.RunAsync(Edit(_work, _work, null), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.False(changed.Warning);
        Assert.Contains("the token in the token file is kept", changed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenAFiledToken_WhenRemovingTheProfile_ThenOnlyItsTokenLeavesTheFile()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);
        await fixture.TokenFile.SetAsync(_other.CredentialKey, "kept", CancellationToken.None);
        var catalog = ProfileCatalog.Empty.With(_other);

        await fixture.Handler.RunAsync(new RemoveProfileEffect(_work, true, catalog, false), CancellationToken.None);

        Assert.Null(await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
        Assert.Equal("kept", await fixture.TokenFile.GetAsync(_other.CredentialKey, CancellationToken.None));
    }

    [Fact]
    public async Task GivenAProfilesFileThatCannotBeWritten_WhenAddingToTheFile_ThenTheTokenIsTakenOutAgain()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));
        Directory.CreateDirectory(Path.Combine(_directory, ProfileStore.FileName));

        var outcome = await fixture.Handler.RunAsync(Add(Token, keepInFile: true), CancellationToken.None);

        Assert.IsType<ProfileOperationFailed>(outcome);
        Assert.Null(await fixture.TokenFile.GetAsync(_work.CredentialKey, CancellationToken.None));
    }

    [Fact]
    public async Task GivenAFiledToken_WhenVerifyingAndListing_ThenTheFileIsNamedAsTheSource()
    {
        var store = new FakeSecretStore(isAvailable: false);
        var fixture = Create(store, new ScriptedJiraHandler().Reply(HttpStatusCode.OK, Myself));
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);

        var verified = await fixture.Handler.RunAsync(
            new VerifyProfileEffect(_work, false, true, 1),
            CancellationToken.None);
        var sources = await fixture.Handler.RunAsync(
            new LoadTokenSourcesEffect([_work, _other]),
            CancellationToken.None);

        var answer = Assert.IsType<ProfileVerified>(verified);
        Assert.True(answer.Succeeded);
        Assert.True(answer.FromFile);
        var loaded = Assert.IsType<TokenSourcesLoaded>(sources);
        Assert.Equal(TokenSourceKind.TokenFile, loaded.Sources[_work.CredentialKey]);
        Assert.Equal(TokenSourceKind.Unavailable, loaded.Sources[_other.CredentialKey]);
    }

    [Fact]
    public async Task GivenTheVariable_WhenAddingToTheFile_ThenTheMessageSaysTheVariableWins()
    {
        var environment = new EnvironmentReader(name => name == TokenProvider.EnvironmentVariable ? "from-env" : null);
        var fixture = Create(new FakeSecretStore(isAvailable: false), null, environment);

        var outcome = await fixture.Handler.RunAsync(Add(Token, keepInFile: true), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.Contains("GEERATYA_TOKEN is used instead", changed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenATokenSavedToTheFile_WhenTheStoreAnswersAgain_ThenTheFiledOneIsUsedAndTheOldOneRemoved()
    {
        var store = new FakeSecretStore();
        await store.SetAsync(_work.CredentialKey, "old", CancellationToken.None);
        var away = Create(new FakeSecretStore(failsOnGet: true, fails: true));
        await away.Handler.RunAsync(Add(Token, keepInFile: true), CancellationToken.None);
        var back = Create(store, new ScriptedJiraHandler().Reply(HttpStatusCode.OK, Myself));

        var outcome = await back.Handler.RunAsync(
            new VerifyProfileEffect(_work, false, true, 1),
            CancellationToken.None);

        Assert.True(Assert.IsType<ProfileVerified>(outcome).FromFile);
        Assert.Empty(store.Secrets);
    }

    [Fact]
    public async Task GivenAnOldStoredAndANewFiledToken_WhenTheSiteChanges_ThenTheFiledOneMoves()
    {
        var store = new FakeSecretStore();
        var fixture = Create(store);
        var moved = _work with { SiteUrl = "https://new.atlassian.net" };
        await store.SetAsync(_work.CredentialKey, "old", CancellationToken.None);
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);

        await fixture.Handler.RunAsync(Edit(_work, moved, null), CancellationToken.None);

        Assert.Equal(Token, store.Secrets[moved.CredentialKey]);
        Assert.False(store.Secrets.ContainsKey(_work.CredentialKey));
        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData(true, "old", false)]
    [InlineData(false, "old", false)]
    [InlineData(true, Token, true)]
    public async Task GivenAFileThatCannotBeChanged_WhenTheStoreTakesAToken_ThenItIsSavedOnlyIfTheFiledOneIsTheSame(
        bool readable,
        string filed,
        bool saved)
    {
        // Unix permissions: Windows has no token file.
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var store = new FakeSecretStore();
        var fixture = Create(store);
        await store.SetAsync(_work.CredentialKey, "in use", CancellationToken.None);
        await fixture.TokenFile.SetAsync(_work.CredentialKey, filed, CancellationToken.None);
        var folder = Path.GetDirectoryName(FilePath)!;
        var mode = File.GetUnixFileMode(folder);
        var fileMode = File.GetUnixFileMode(FilePath);

        if (!readable)
        {
            File.SetUnixFileMode(FilePath, UnixFileMode.None);
        }

        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        try
        {
            var outcome = await fixture.Handler.RunAsync(Edit(_work, _work, Token), CancellationToken.None);

            if (saved)
            {
                var changed = Assert.IsType<ProfilesChanged>(outcome);
                Assert.Contains("token file (not encrypted)", changed.Message, StringComparison.Ordinal);
                Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
            }
            else
            {
                var failed = Assert.IsType<ProfileOperationFailed>(outcome);
                var expected = readable ? "could not be deleted" : "cannot be read";
                Assert.Contains(expected, failed.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(Token, failed.Message, StringComparison.Ordinal);

                // Unreadable: the store is not touched. Read-only: the stale copy is taken out again.
                Assert.Equal(readable ? null : "in use", store.Secrets.GetValueOrDefault(_work.CredentialKey));
            }
        }
        finally
        {
            File.SetUnixFileMode(folder, mode);
            File.SetUnixFileMode(FilePath, fileMode);
        }
    }

    [Fact]
    public async Task GivenADamagedTokenFile_WhenTheStoreWorks_ThenTheTokenIsStored()
    {
        var store = new FakeSecretStore();
        var fixture = Create(store);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "not json");

        var outcome = await fixture.Handler.RunAsync(Edit(_work, _work, Token), CancellationToken.None);

        Assert.IsType<ProfilesChanged>(outcome);
        Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
    }

    [Fact]
    public async Task GivenASaveWaitingOnTheStore_WhenLookingUp_ThenTheNewTokenSurvives()
    {
        var store = new PausingSecretStore();
        var fixture = Create(store);
        await fixture.TokenFile.SetAsync(_work.CredentialKey, "old", CancellationToken.None);
        var saving = fixture.Handler.RunAsync(Edit(_work, _work, Token), CancellationToken.None);

        var resolving = fixture.Profiles.Tokens.ResolveAsync(_work.CredentialKey, false, CancellationToken.None);

        Assert.False(resolving.IsCompleted);
        store.Release();
        await saving;
        Assert.Equal(Token, (await resolving).Token);
        Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
    }

    [Fact]
    public async Task GivenAUsableFile_WhenCheckingTheStore_ThenTheFileIsOffered()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));

        var outcome = await fixture.Handler.RunAsync(new CheckSecretStoreEffect(), CancellationToken.None);

        Assert.True(Assert.IsType<SecretStoreChecked>(outcome).TokenFileOffered);
        Assert.False(File.Exists(FilePath));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public async Task GivenTwoProfilesWithFiledTokens_WhenConnecting_ThenTheTokenOfTheProfileIsUsed(
        bool available,
        bool failsOnGet)
    {
        var fixture = Create(new FakeSecretStore(isAvailable: available, failsOnGet: failsOnGet));
        await fixture.TokenFile.SetAsync(_work.CredentialKey, Token, CancellationToken.None);
        await fixture.TokenFile.SetAsync(_other.CredentialKey, "second", CancellationToken.None);
        using var connections = new SiteConnections(fixture.Profiles.Tokens);

        var failure = await connections.ActivateAsync(_other, 2, CancellationToken.None);

        Assert.Null(failure);
        Assert.NotNull(connections.Current);
    }

    [Fact]
    public async Task GivenALockedStoreAndNothingElse_WhenConnecting_ThenItSaysSoAndNamesTheFile()
    {
        var fixture = Create(new FakeSecretStore(failsOnGet: true));
        using var connections = new SiteConnections(fixture.Profiles.Tokens);

        var failure = await connections.ActivateAsync(_work, 1, CancellationToken.None);

        Assert.Contains("keyring locked", failure!.Message, StringComparison.Ordinal);
        Assert.Contains("keep the token in a file", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenALockedStore_WhenTestingWithTheStoredToken_ThenTheTestAnswersInsteadOfHanging()
    {
        var fixture = Create(new FakeSecretStore(failsOnGet: true));

        var outcome = await fixture.Handler.RunAsync(
            new TestProfileEffect(_work, null, _work.CredentialKey, false),
            CancellationToken.None);

        var tested = Assert.IsType<ProfileTested>(outcome);
        Assert.False(tested.Succeeded);
        Assert.Contains("keyring locked", tested.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenADamagedTokenFile_WhenListingSources_ThenTheFileIsNamed()
    {
        var fixture = Create(new FakeSecretStore());
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, "not json");

        var outcome = await fixture.Handler.RunAsync(new LoadTokenSourcesEffect([_work]), CancellationToken.None);

        var loaded = Assert.IsType<TokenSourcesLoaded>(outcome);
        Assert.Equal(TokenSourceKind.TokenFileUnreadable, loaded.Sources[_work.CredentialKey]);
    }

    private static AddProfileEffect Add(string token, bool keepInFile)
    {
        return new AddProfileEffect(_work, new SecretText(token), ProfileCatalog.Empty.With(_work))
        {
            Form = ProfileForm.Start with { Token = new SecretText(token) },
            KeepInFile = keepInFile,
        };
    }

    private static UpdateProfileEffect Edit(Profile old, Profile updated, string? token)
    {
        var typed = token is null ? null : new SecretText(token);

        return new UpdateProfileEffect(old, updated, typed, ProfileCatalog.Empty.With(updated), false)
        {
            Form = ProfileForm.For(old),
        };
    }

    private Fixture Create(
        ISecretStore store,
        HttpMessageHandler? http = null,
        EnvironmentReader? environment = null)
    {
        var state = Path.Combine(_directory, "state");
        var tokenFile = new TokenFile(state, OperatingSystemKind.Linux);
        var tokens = new TokenProvider(store, environment ?? new EnvironmentReader(_ => null), tokenFile);
        var profiles = new ProfileServices(
            new ProfileStore(_directory),
            tokens,
            new SiteCaches(Path.Combine(_directory, "cache")),
            new HistoryStore(state),
            new BoardKindStore(state));
        var transports = http is null ? null : new FakeTransportFactory(http);

        return new Fixture(new ProfileEffectHandler(profiles, transports), profiles, tokenFile);
    }

    private sealed record Fixture(ProfileEffectHandler Handler, ProfileServices Profiles, TokenFile TokenFile);
}
