using System.Net;
using Geeratya.Core.Cache;
using Geeratya.Core.Detail;
using Geeratya.Core.State;
using Geeratya.Platform;
using Geeratya.Platform.Secrets;
using Geeratya.App.Tests.Fakes;

namespace Geeratya.App.Tests;

/// <summary>The issue detail flow with the on-disk cache: cached replies and dropping gone entries.</summary>
[Trait("Os", "Platform")]
public sealed class IssueDetailCacheFlowTests : IssueDetailFlowFixture
{
    [Fact]
    public async Task GivenCachedIssue_WhenOpened_ThenTheCachedIssueIsPostedBeforeTheNetworkReply()
    {
        _http.Fixture($"{Site}/GTM-5", "adf/issue-gtm5-rich-description.json")
            .Fixture($"{Site}/GTM-5/comment", "adf/comments-gtm5.json")
            .Fixture($"{Site}/GTM-5/remotelink", "links/remotelink-list-gtm5.json");
        await ConnectAsync();
        var cache = new SiteCache(CacheFolder());
        _cache = cache;
        var fresh = await OpenAsync("GTM-5");
        var issue = Top(fresh).Issue!;
        cache.PutIssue(new CachedIssue(issue with { Summary = "Cached summary" }, DateTimeOffset.UnixEpoch));
        _handler = new IssueDetailLoadHandler(_runner!);

        var state = ListState("GTM-5");
        var opened = _reducer.Reduce(state, new KeyPressed("Enter"));
        var effect = opened.Effects.OfType<LoadIssueDetailEffect>().Single();
        _posted.Clear();

        await _handler.StartAsync(effect, cache);

        var posted = _posted.ToArray();
        var cached = Assert.IsType<IssueDetailCached>(posted[0]);
        Assert.IsType<IssueDetailLoaded>(posted[1]);
        Assert.Equal("Cached summary", cached.Cached.Detail.Summary);

        var shown = _reducer.Reduce(opened.State, cached).State;
        Assert.True(Top(shown).IssueStale);
        Assert.Contains("Cached summary", Text(Top(shown)));
    }

    [Fact]
    public async Task GivenEmptyCache_WhenOpened_ThenOnlyTheNetworkReplyIsPosted()
    {
        _http.Fixture($"{Site}/GTM-5", "adf/issue-gtm5-rich-description.json");
        await ConnectAsync();
        _cache = new SiteCache(CacheFolder());
        var opened = _reducer.Reduce(ListState("GTM-5"), new KeyPressed("Enter"));
        var effect = opened.Effects.OfType<LoadIssueDetailEffect>().Single();
        _posted.Clear();

        await _handler!.StartAsync(effect, _cache);

        Assert.IsType<IssueDetailLoaded>(Assert.Single(_posted));
    }

    [Fact]
    public async Task GivenCachedIssueAndNoConnection_WhenOpened_ThenTheCachedIssueIsPostedBeforeTheFailure()
    {
        _runner = new NetworkRunner(new SiteConnections(
            new TokenProvider(new FakeSecretStore(), new EnvironmentReader(_ => null)),
            new FakeTransportFactory(_http)), new QueueCommandSink(_posted), CancellationToken.None);
        _handler = new IssueDetailLoadHandler(_runner);
        _cache = new SiteCache(CacheFolder());
        var opened = _reducer.Reduce(ListState("GTM-5"), new KeyPressed("Enter"));
        var effect = opened.Effects.OfType<LoadIssueDetailEffect>().Single();
        _cache.PutIssue(new CachedIssue(Sample(), DateTimeOffset.UnixEpoch));
        _posted.Clear();

        await _handler.StartAsync(effect, _cache);

        Assert.IsType<IssueDetailCached>(_posted.ToArray()[0]);
        Assert.IsType<IssueDetailFailed>(_posted.ToArray()[1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.Forbidden, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    public async Task GivenCachedIssue_WhenGoneReplyReachesTheHandlerWithNoStackedIssue_ThenTheEntryIsDroppedOnlyForNotFoundOrForbidden(
        HttpStatusCode status,
        bool dropped)
    {
        _http.Fixture($"{Site}/GTM-5", "errors/issue-404.json", status);
        await ConnectAsync();
        _cache = new SiteCache(CacheFolder());
        _cache.PutIssue(new CachedIssue(Sample(), DateTimeOffset.UnixEpoch));
        var opened = _reducer.Reduce(ListState("GTM-5"), new KeyPressed("Enter"));
        var effect = opened.Effects.OfType<LoadIssueDetailEffect>().Single();

        // The reducer never sees the failure with a stacked issue to name the key: only the handler can drop it.
        await _handler!.StartAsync(effect, _cache);

        Assert.Equal(dropped, _cache.GetIssue("GTM-5") is null);
    }
}
