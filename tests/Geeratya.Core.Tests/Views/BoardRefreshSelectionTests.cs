using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.Selection;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Paging;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Views;

/// <summary>A board refresh moves the selected card away: the highlight and the write target stay one issue (#1179).</summary>
[Trait("Os", "Independent")]
public class BoardRefreshSelectionTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly IssueStatus _toDo = new("1", "To Do", "new");
    private static readonly IssueStatus _done = new("2", "Done", "done");

    private static readonly BoardConfiguration _configuration = new(
        4,
        "GCM board",
        BoardType.Kanban,
        [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["2"])],
        "10001",
        null,
        null,
        null);

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenTheSelectedCardMovedByARefresh_WhenItArrives_ThenTheHighlightedCardIsTheTarget()
    {
        var state = Load(Open(), Card("A-1"), Card("A-3"));
        var onCard = Press(state, "j", "k");

        var next = Load(Refreshing(onCard), Card("A-1") with { Status = _done }, Card("A-3"));

        var tab = next.Session.Tabs[0];
        Assert.Equal("A-3", ColumnsNavigation.SelectedIssue(tab)?.Key);
        Assert.Equal("A-3", tab.SelectedKey);
        Assert.Equal("A-3", tab.Rows[tab.Selected].Key);
        Assert.Equal(["A-3"], RowSelection.Targets(tab));
    }

    [Fact]
    public void GivenTheSelectedColumnEmptiedByARefresh_WhenItArrives_ThenNothingIsTargeted()
    {
        var state = Load(Open(), Card("A-1"));
        var onCard = Press(state, "j");

        var next = Load(Refreshing(onCard), Card("A-1") with { Status = _done });

        var tab = next.Session.Tabs[0];
        Assert.Null(ColumnsNavigation.SelectedIssue(tab));
        Assert.Empty(RowSelection.Targets(tab));
    }

    private static AppState Refreshing(AppState state)
    {
        var tab = state.Session.Tabs[0] with { Load = new Loading(LoadReason.Refresh), RequestId = 99 };

        return state with { Session = state.Session with { Tabs = [tab] } };
    }

    private static IssueSummary Card(string key)
    {
        return new IssueSummary(
            key,
            key,
            key,
            _toDo,
            new IssueTypeSummary("10", "Story", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A");
    }

    private AppState Open()
    {
        var start = AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work),
        };
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "GCM board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var tab = opened.Session.Tabs[0];

        return _reducer.Reduce(opened, new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration)).State;
    }

    private AppState Load(AppState state, params IssueSummary[] rows)
    {
        var tab = state.Session.Tabs[0];
        var page = new IssuePage(rows, (PageCursor?)null, null);

        return _reducer.Reduce(state, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;
    }

    private AppState Press(AppState state, params string[] keys)
    {
        return keys.Aggregate(state, (current, key) => _reducer.Reduce(current, new KeyPressed(key)).State);
    }
}
