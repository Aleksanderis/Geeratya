using System.Collections.Concurrent;
using Geeratya.Core.Cache;
using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Transport;
using Geeratya.Platform;
using Geeratya.Platform.Secrets;
using Geeratya.App.Tests.Fakes;

namespace Geeratya.App.Tests;

/// <summary>Shared setup of the issue detail flow tests: the reducer, the in-process Jira and the load handler.</summary>
#pragma warning disable CA1051 // Shared test state of the two flow test classes.

public abstract class IssueDetailFlowFixture : IDisposable
{
    protected const string Site = "/rest/api/3/issue";
    protected const string SearchPath = "/rest/api/3/search/jql";

    protected static readonly Profile _profile = new("a", "https://a.atlassian.net", "me@a.test");

    protected readonly AppReducer _reducer = new(DefaultKeymap.Load());
    protected readonly RoutedJiraHandler _http = new();
    protected readonly ConcurrentQueue<Command> _posted = new();
    protected SiteConnections? _connections;
    protected NetworkRunner? _runner;
    protected IssueDetailLoadHandler? _handler;
    protected readonly List<string> _folders = [];
    protected SiteCache? _cache;

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        _runner?.Dispose();
        _connections?.Dispose();
        _cache?.Dispose();

        foreach (var folder in _folders.Where(Directory.Exists))
        {
            Directory.Delete(folder, true);
        }
    }

    protected string CacheFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"geeratya-detail-{Guid.NewGuid():N}");

        _folders.Add(folder);

        return folder;
    }

    protected static IssueDetail Sample()
    {
        return new IssueDetail(
            "1",
            "GTM-5",
            "Sample",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            null,
            [],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            "GTM",
            null,
            null,
            [],
            [],
            []);
    }

    protected void ServeStory(string key, string fixture)
    {
        _http.Fixture($"{Site}/{key}", $"issues/issue-{fixture}.json")
            .Fixture($"{Site}/{key}/comment", "comments/comments-empty.json")
            .Fixture($"{Site}/{key}/remotelink", "links/remotelink-list-gcm6.json");
    }

    protected void ServeEpic(string key, string fixture, string childrenFixture)
    {
        _http.Fixture($"{Site}/{key}", $"issues/issue-{fixture}.json")
            .Fixture($"{Site}/{key}/comment", "comments/comments-empty.json")
            .Fixture($"{Site}/{key}/remotelink", "links/remotelink-list-empty.json")
            .Fixture(SearchPath, childrenFixture);
    }

    protected static TabState Tab(AppState state)
    {
        return state.Session.Tabs.Single(tab => tab.Id == state.Session.Active);
    }

    protected static DetailState Top(AppState state)
    {
        return Tab(state).Detail[^1];
    }

    protected static string Text(DetailState detail)
    {
        var side = detail.Document!.Side?.Lines ?? [];

        return string.Join('\n', detail.Document.Lines.Concat(side).Select(line => line.PlainText));
    }

    protected AppState ListState(string key)
    {
        var profiles = ProfileCatalog.Empty.With(_profile);
        var state = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(_profile) };

        state = _reducer.Reduce(state, new ViewportChanged(20, 100)).State;

        var definition = new ViewDefinition(ViewSourceKind.Jql, "project = A", ViewLayout.List, "project = A");
        var opened = _reducer.Reduce(state, new ViewOpenRequested(definition));
        var tab = Tab(opened.State);
        var row = new IssueSummary(
            "1",
            key,
            "Row summary",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A");
        var page = new IssuePage([row], null, null);

        return _reducer.Reduce(
            opened.State,
            new ViewPageLoaded(tab.Id, tab.RequestId, page, DateTimeOffset.UtcNow)).State;
    }

    protected async Task<AppState> OpenAsync(string key)
    {
        return await PumpAsync(ListState(key), new KeyPressed("Enter"));
    }

    /// <summary>Opens the jump prompt, types <paramref name="text"/> and presses Enter, then runs the loads.</summary>
    protected async Task<AppState> JumpAsync(AppState state, string text)
    {
        var typed = _reducer.Reduce(state, new KeyPressed("Space")).State;

        typed = _reducer.Reduce(typed, new KeyPressed("g")).State;

        foreach (var character in text)
        {
            typed = _reducer.Reduce(typed, new KeyPressed(character.ToString())).State;
        }

        return await PumpAsync(typed, new KeyPressed("Enter"));
    }

    protected Task StartEffect(Effect effect)
    {
        return effect is LoadFormMetadataEffect form
            ? new FormMetadataHandler(_runner!).StartAsync(form)
            : _handler!.StartAsync(effect);
    }

    protected async Task<AppState> PumpAsync(AppState state, Command command)
    {
        var pending = new Queue<Command>([command]);

        while (pending.Count > 0)
        {
            var result = _reducer.Reduce(state, pending.Dequeue());

            state = result.State;
            _posted.Clear();

            var runs = result.Effects.Select(StartEffect).ToList();

            await Task.WhenAll(runs);

            foreach (var posted in _posted)
            {
                pending.Enqueue(posted);
            }
        }

        return state;
    }

    protected async Task ConnectAsync()
    {
        var store = new FakeSecretStore();
        var options = new JiraTransportOptions
        {
            MaxRetries = 0,
            Delay = (_, _) => Task.CompletedTask,
            Jitter = () => 0.5,
        };

        await store.SetAsync(_profile.CredentialKey, "token-a", CancellationToken.None);

        _connections = new SiteConnections(
            new TokenProvider(store, new EnvironmentReader(_ => null)),
            new FakeTransportFactory(_http, options));

        await _connections.ActivateAsync(_profile, 1, CancellationToken.None);

        _runner = new NetworkRunner(_connections, new QueueCommandSink(_posted), CancellationToken.None);
        _handler = new IssueDetailLoadHandler(_runner);
    }
}
