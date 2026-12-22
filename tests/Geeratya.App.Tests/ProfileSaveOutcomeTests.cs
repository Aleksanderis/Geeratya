using System.Net;
using Geeratya.App.Tests.Fakes;
using Geeratya.Core.BoardKinds;
using Geeratya.Core.Cache;
using Geeratya.Core.History;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Platform;
using Geeratya.Platform.Secrets;

namespace Geeratya.App.Tests;

/// <summary>
/// What saving a profile says happened: the token stored and found again, checked with Jira, or not stored and why
/// (#1150). The secret store and Jira are fakes.
/// </summary>
[Trait("Os", "Platform")]
public sealed class ProfileSaveOutcomeTests : IDisposable
{
    private const string Token = "hunter2-secret";
    private const string Myself = """{"accountId":"a-1","displayName":"Jane Doe"}""";

    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"geeratya-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public async Task GivenAStore_WhenAdding_ThenJiraIsAskedNextAboutTheStoredToken()
    {
        var store = new FakeSecretStore();

        var outcome = await Create(store).Handler.RunAsync(Add(Token), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.Equal(_work, changed.Verify);
        Assert.True(changed.Stored);
        Assert.Null(changed.Reopen);
        Assert.Equal(Token, store.Secrets[_work.CredentialKey]);
    }

    [Fact]
    public async Task GivenAStoreThatLosesTheValue_WhenAdding_ThenNothingIsSavedAndTheFormComesBack()
    {
        var fixture = Create(new FakeSecretStore(forgets: true));

        var outcome = await fixture.Handler.RunAsync(Add(Token), CancellationToken.None);

        var failed = Assert.IsType<ProfileOperationFailed>(outcome);
        Assert.Contains("did not return it", failed.Message);
        Assert.StartsWith("Profile not saved", failed.Reopen!.Error, StringComparison.Ordinal);
        Assert.NotNull(failed.StoreProblem);
        Assert.Equal(Token, failed.Reopen.Token.Reveal());
        Assert.Empty(fixture.Profiles.Store.Load().Catalog.Profiles);
    }

    [Fact]
    public async Task GivenNoStoreAndAnEmptyToken_WhenAdding_ThenTheProfileIsSavedAndWarnsItHasNoToken()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));

        var outcome = await fixture.Handler.RunAsync(Add(string.Empty), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.True(changed.Warning);
        Assert.Contains("WITHOUT a token", changed.Message);
        Assert.Null(changed.Verify);
        Assert.Single(fixture.Profiles.Store.Load().Catalog.Profiles);
    }

    [Fact]
    public async Task GivenNoStoreAndTheVariable_WhenAddingWithoutAToken_ThenTheVariableIsCheckedWithJira()
    {
        var environment = new EnvironmentReader(name => name == TokenProvider.EnvironmentVariable ? Token : null);
        var fixture = Create(new FakeSecretStore(isAvailable: false), environment);

        var outcome = await fixture.Handler.RunAsync(Add(string.Empty), CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.False(changed.Warning);
        Assert.False(changed.Stored);
        Assert.Equal(_work, changed.Verify);
        Assert.DoesNotContain(Token, changed.Message);
    }

    [Fact]
    public async Task GivenAKeptTokenThatDoesNotExist_WhenSavingAnEdit_ThenTheFormComesBackAskingForIt()
    {
        var fixture = Create(new FakeSecretStore());
        var renamed = _work with { Name = "office" };
        var effect = new UpdateProfileEffect(_work, renamed, null, ProfileCatalog.Empty.With(renamed), false)
        {
            Form = ProfileForm.For(_work),
        };

        var outcome = await fixture.Handler.RunAsync(effect, CancellationToken.None);

        var changed = Assert.IsType<ProfilesChanged>(outcome);
        Assert.True(changed.Warning);
        Assert.Contains("No API token is stored", changed.Reopen!.Error);
        Assert.Equal(ProfileFormField.Token, changed.Reopen.Field);
    }

    [Fact]
    public async Task GivenNoStore_WhenSavingATypedTokenOnAnEdit_ThenNothingChanges()
    {
        var fixture = Create(new FakeSecretStore(isAvailable: false));
        var renamed = _work with { Name = "office" };
        var effect = new UpdateProfileEffect(
            _work,
            renamed,
            new SecretText(Token),
            ProfileCatalog.Empty.With(renamed),
            false);

        var outcome = await fixture.Handler.RunAsync(effect, CancellationToken.None);

        Assert.IsType<ProfileOperationFailed>(outcome);
        Assert.Empty(fixture.Profiles.Store.Load().Catalog.Profiles);
    }

    [Fact]
    public async Task GivenNoStoredToken_WhenAnEditMovesTheSite_ThenTheFormComesBackAskingForIt()
    {
        var fixture = Create(new FakeSecretStore());
        var moved = _work with { SiteUrl = "https://new.atlassian.net" };
        var effect = new UpdateProfileEffect(_work, moved, null, ProfileCatalog.Empty.With(moved), false)
        {
            Form = ProfileForm.For(_work) with { SiteUrl = moved.SiteUrl },
        };

        var outcome = await fixture.Handler.RunAsync(effect, CancellationToken.None);

        var failed = Assert.IsType<ProfileOperationFailed>(outcome);
        Assert.Equal(moved.SiteUrl, failed.Reopen!.SiteUrl);
        Assert.Equal(ProfileFormField.Token, failed.Reopen.Field);
        Assert.Contains("paste the token again", failed.Reopen.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, Myself, true, false, "Connected as Jane Doe.")]
    [InlineData(HttpStatusCode.Unauthorized, "Client must be authenticated.", false, true, "401")]
    public async Task GivenASavedToken_WhenVerifying_ThenTheAnswerSaysAcceptedOrRefused(
        HttpStatusCode status,
        string body,
        bool succeeded,
        bool refused,
        string text)
    {
        var store = new FakeSecretStore();
        var fixture = Create(store, null, new ScriptedJiraHandler().Reply(status, body));
        await store.SetAsync(_work.CredentialKey, Token, CancellationToken.None);

        var outcome = await fixture.Handler.RunAsync(
            new VerifyProfileEffect(_work, false, true, 7),
            CancellationToken.None);

        var verified = Assert.IsType<ProfileVerified>(outcome);
        Assert.Equal(7, verified.Ticket);
        Assert.Equal(succeeded, verified.Succeeded);
        Assert.Equal(refused, verified.Refused);
        Assert.Contains(text, verified.Message);
        Assert.DoesNotContain(Token, verified.Message);
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(false, "this system has no secret store")]
    public async Task GivenAStore_WhenCheckingIt_ThenTheProblemIsReportedOnlyWithoutOne(bool available, string? problem)
    {
        var fixture = Create(new FakeSecretStore(isAvailable: available));

        var outcome = await fixture.Handler.RunAsync(new CheckSecretStoreEffect(), CancellationToken.None);

        Assert.Equal(new SecretStoreChecked(problem), outcome);
    }

    private static AddProfileEffect Add(string token)
    {
        return new AddProfileEffect(_work, new SecretText(token), ProfileCatalog.Empty.With(_work))
        {
            Form = ProfileForm.Start with { Token = new SecretText(token) },
        };
    }

    private Fixture Create(
        FakeSecretStore store,
        EnvironmentReader? environment = null,
        HttpMessageHandler? http = null)
    {
        var profiles = new ProfileServices(
            new ProfileStore(_directory),
            new TokenProvider(store, environment ?? new EnvironmentReader(_ => null)),
            new SiteCaches(Path.Combine(_directory, "cache")),
            new HistoryStore(Path.Combine(_directory, "state")),
            new BoardKindStore(Path.Combine(_directory, "state")));
        var transports = http is null ? null : new FakeTransportFactory(http);

        return new Fixture(new ProfileEffectHandler(profiles, transports), profiles);
    }

    private sealed record Fixture(ProfileEffectHandler Handler, ProfileServices Profiles);
}
