using System.Globalization;
using Geeratya.Core.Boards;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.Startup;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Views;

[Trait("Os", "Independent")]
public class QueryLaneReducerTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");

    private static readonly QueryLane _expedite = new(3, "Expedite", "priority = Highest", false, 0);
    private static readonly QueryLane _bugs = new(5, "Bugs", "type = Bug", false, 1);
    private static readonly QueryLane _rest = new(4, "Everything Else", string.Empty, true, 2);

    private static readonly BoardConfiguration _configuration = new(
        4,
        "Board",
        BoardType.Kanban,
        [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["4"])],
        "10001",
        null,
        null,
        null);

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenAGroupingByQueries_WhenTheLanesArrive_ThenTheLoadedCardsAreMatched()
    {
        var asked = Run(Loaded(), "lanes queries");

        var load = Assert.Single(asked.Effects.OfType<LoadQueryLanesEffect>());
        var arrived = _reducer.Reduce(asked.State, new QueryLanesLoaded(load.Tab, [_expedite, _bugs, _rest]));
        var match = Assert.Single(arrived.Effects.OfType<MatchQueryLanesEffect>());

        Assert.Equal(QueryLaneReducer.ReadingText, asked.State.Message);
        Assert.Equal(["A-1", "A-2", "A-3"], match.Rows.Select(row => row.Key));
        Assert.Equal([_expedite, _bugs, _rest], match.Lanes);
        Assert.False(match.Background);
    }

    [Fact]
    public void GivenMatchedCards_WhenTheAnswerArrives_ThenLanesFollowTheBoardOrderAndTheFirstIsShown()
    {
        var grouped = Grouped(("A-3", 3), ("A-2", 5));

        var tab = Tab(grouped);
        var lanes = ColumnsNavigation.LanesOf(tab);
        Assert.Equal(["Expedite", "Bugs", "Everything Else"], lanes.Select(lane => lane.Name));
        Assert.Equal([1, 1, 1], lanes.Select(lane => lane.Count));
        Assert.Equal(["A-3"], ShownKeys(tab));
        Assert.StartsWith("Swimlanes by queries: 3 lanes", grouped.Message, StringComparison.Ordinal);
        Assert.Equal("Lane 1/3: Expedite", BoardViewOptions.LaneLabel(tab));
    }

    [Fact]
    public void GivenALaneWithoutCards_WhenGrouped_ThenItIsLeftOutAndTheRestGoToTheDefaultLane()
    {
        var grouped = Grouped(("A-2", 5));

        var lanes = ColumnsNavigation.LanesOf(Tab(grouped));
        Assert.Equal(["Bugs", "Everything Else"], lanes.Select(lane => lane.Name));
        Assert.Equal([1, 2], lanes.Select(lane => lane.Count));
    }

    [Fact]
    public void GivenARefreshedPage_WhenItArrives_ThenTheCardsAreMatchedAgainInTheBackground()
    {
        var grouped = Grouped(("A-3", 3));
        var refreshing = _reducer.Reduce(grouped, new RefreshRequested(Tab(grouped).Id)).State;

        var page = _reducer.Reduce(refreshing, PageOf(refreshing, "A-1", "A-2", "A-3", "A-4"));

        var match = Assert.Single(page.Effects.OfType<MatchQueryLanesEffect>());
        Assert.True(match.Background);
        Assert.Equal(4, match.Rows.Count);
    }

    [Fact]
    public void GivenARefreshByHand_WhenTheBoardConfigurationArrives_ThenTheLanesAreReadAgain()
    {
        var grouped = Grouped(("A-3", 3));
        var refreshing = _reducer.Reduce(grouped, new RefreshRequested(Tab(grouped).Id)).State;
        var tab = Tab(refreshing);

        var configured = _reducer.Reduce(
            refreshing,
            new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration));

        Assert.Single(configured.Effects.OfType<LoadQueryLanesEffect>());
        Assert.NotEmpty(ColumnsNavigation.LanesOf(Tab(configured.State)));
    }

    [Fact]
    public void GivenAMatchInFlight_WhenAKeyIsPressed_ThenNoSecondMatchStarts()
    {
        var matching = Matching();

        var moved = _reducer.Reduce(matching.State, new KeyPressed("j"));

        Assert.Empty(moved.Effects.OfType<MatchQueryLanesEffect>());
    }

    [Fact]
    public void GivenAReplyForOtherRows_WhenItArrives_ThenItChangesNothing()
    {
        var matching = Matching();
        var tab = Tab(matching.State);

        var stale = _reducer.Reduce(
            matching.State,
            new QueryLanesMatched(tab.Id, [], new Dictionary<string, long> { ["A-1"] = 3 }));

        Assert.Null(Tab(stale.State).QueryLanes!.Assignment);
    }

    [Fact]
    public void GivenARunningWrite_WhenTheRowsChange_ThenTheMatchWaitsForItToEnd()
    {
        var grouped = Grouped(("A-3", 3));
        var tab = Tab(grouped);
        var assign = new AssignRequest("A-3", new IssueAssignee("u1", "Al"));
        var writing = _reducer.Reduce(grouped, new WriteRequested(tab.Id, assign, _now));
        var operation = Assert.Single(writing.State.Session.Operations);

        var done = _reducer.Reduce(writing.State, new WriteSucceeded(operation.Id, _now, [Row("A-3")]));

        Assert.Empty(writing.Effects.OfType<MatchQueryLanesEffect>());
        Assert.Single(done.Effects.OfType<MatchQueryLanesEffect>());
    }

    [Fact]
    public void GivenAFailedMatch_WhenItArrives_ThenEveryCardIsShownAndItIsNotAskedAgain()
    {
        var matching = Matching();
        var match = matching.Effects.OfType<MatchQueryLanesEffect>().Single();

        var failed = _reducer.Reduce(
            matching.State,
            new QueryLanesMatched(match.Tab, match.Rows, new Dictionary<string, long>(), "No network."));

        Assert.Equal("No network. All cards are shown.", failed.State.Message);
        Assert.Equal(3, ShownKeys(Tab(failed.State)).Count);
        Assert.Empty(failed.Effects);
    }

    [Fact]
    public void GivenAFailedMatch_WhenQueriesIsChosenAgain_ThenTheMatchIsRetried()
    {
        var failed = FailedMatch();

        var stepped = PressKeys(failed, "]", "]");
        var again = Run(failed, "lanes queries");

        Assert.Equal(QueryLaneReducer.NotReadText, stepped.State.Message);
        Assert.Single(again.Effects.OfType<MatchQueryLanesEffect>());
        Assert.Equal(QueryLaneReducer.ReadingText, again.State.Message);
    }

    [Fact]
    public void GivenARefreshWithTheSameRows_WhenItEnds_ThenTheCardsAreMatchedAgain()
    {
        var grouped = Grouped(("A-3", 3));
        var refreshing = _reducer.Reduce(grouped, new RefreshRequested(Tab(grouped).Id)).State;

        var page = _reducer.Reduce(refreshing, PageOf(refreshing, "A-1", "A-2", "A-3"));

        Assert.Same(Tab(grouped).Rows, Tab(page.State).Rows);
        var match = Assert.Single(page.Effects.OfType<MatchQueryLanesEffect>());
        Assert.True(match.Background);
    }

    [Fact]
    public void GivenAnEmptyBoard_WhenGroupingByQueries_ThenItDoesNotSayTheLanesAreBeingRead()
    {
        var asked = Run(Loaded(), "lanes queries");
        var arrived = _reducer.Reduce(asked.State, new QueryLanesLoaded(Tab(asked.State).Id, [_expedite, _rest]));
        var lanes = Tab(arrived.State).QueryLanes! with { MatchingRows = null };
        var empty = Tab(arrived.State) with { Rows = [], QueryLanes = lanes };
        var state = arrived.State with { Session = arrived.State.Session with { Tabs = [empty] } };

        var stepped = PressKeys(state, "]", "]");

        Assert.Equal(BoardViewOptions.NoLanesText, stepped.State.Message);
    }

    [Fact]
    public void GivenARefreshEndingDuringAMatch_WhenTheOlderReplyArrives_ThenTheCardsAreMatchedAgain()
    {
        var first = Refreshed(Grouped(("A-3", 3)));
        var inFlight = Assert.Single(first.Effects.OfType<MatchQueryLanesEffect>());
        var second = Refreshed(first.State);
        var reply = new QueryLanesMatched(inFlight.Tab, inFlight.Rows, new Dictionary<string, long> { ["A-3"] = 3 });

        var answered = _reducer.Reduce(second.State, reply);

        Assert.Empty(second.Effects.OfType<MatchQueryLanesEffect>());
        Assert.Single(answered.Effects.OfType<MatchQueryLanesEffect>());
    }

    [Fact]
    public void GivenARememberedLane_WhenTheFirstMatchArrives_ThenThatLaneIsShown()
    {
        var onBugs = PressKeys(Grouped(("A-3", 3), ("A-2", 5)), "]", "]").State;
        var start = AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work) with { Startup = StartupPhase.Loading },
        };
        var restored = _reducer.Reduce(start, new TabsLoaded(_work, RememberedTabs.Of(onBugs.Session))).State;
        var sized = _reducer.Reduce(restored, new ViewportChanged(20)).State;
        var tab = Tab(sized);
        var configured = _reducer.Reduce(sized, new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration));
        var loaded = _reducer.Reduce(configured.State, PageOf(configured.State, "A-1", "A-2", "A-3")).State;
        var arrived = _reducer.Reduce(loaded, new QueryLanesLoaded(tab.Id, [_expedite, _bugs, _rest]));
        var match = Assert.Single(arrived.Effects.OfType<MatchQueryLanesEffect>());
        var lanes = new Dictionary<string, long> { ["A-3"] = 3, ["A-2"] = 5 };

        var matched = _reducer.Reduce(arrived.State, new QueryLanesMatched(tab.Id, match.Rows, lanes));

        Assert.Equal("Lane 2/3: Bugs", BoardViewOptions.LaneLabel(Tab(matched.State)));
        Assert.Equal(["A-2"], ShownKeys(Tab(matched.State)));
    }

    [Fact]
    public void GivenMarkedCardsAndASelection_WhenTheSelectedCardChangesLane_ThenTheViewFollowsAndHiddenMarksGo()
    {
        var grouped = Grouped(("A-3", 3));
        var marked = PressKeys(PressKeys(grouped, "]", "]").State, "Alt-m").State;
        var refreshed = Refreshed(marked);
        var match = Assert.Single(refreshed.Effects.OfType<MatchQueryLanesEffect>());
        var selected = Tab(refreshed.State).SelectedKey!;
        var lanes = new Dictionary<string, long> { ["A-3"] = 3, [selected] = 3 };

        var matched = _reducer.Reduce(refreshed.State, new QueryLanesMatched(match.Tab, match.Rows, lanes));

        Assert.NotEmpty(Tab(marked).Marks);
        Assert.Equal("Lane 1/2: Expedite", BoardViewOptions.LaneLabel(Tab(matched.State)));
        Assert.Equal(selected, Tab(matched.State).SelectedKey);
        Assert.All(Tab(matched.State).Marks, key => Assert.Contains(key, ShownKeys(Tab(matched.State))));
    }

    [Fact]
    public void GivenTheCursorOnAListedSubtask_WhenTheLanesChange_ThenTheViewStaysInItsParentsLane()
    {
        var grouped = Grouped(("A-3", 3));
        var subtask = new IssueSubtask("A-9", "Child", new IssueStatus("1", "To Do", "new"), "Sub-task");
        var tab = Tab(grouped);
        var parent = tab.Rows[2] with { Subtasks = [subtask] };
        var expanded = tab with
        {
            Rows = [tab.Rows[0], tab.Rows[1], parent],
            ExpandedSubtasks = [parent.Key],
        };
        var onChild = ColumnsNavigation.Select(expanded, "A-9");
        var state = grouped with { Session = grouped.Session with { Tabs = [onChild] } };
        var refreshed = _reducer.Reduce(state, new KeyPressed("x"));
        var match = Assert.Single(refreshed.Effects.OfType<MatchQueryLanesEffect>());
        var lanes = new Dictionary<string, long> { ["A-3"] = 3, ["A-2"] = 5 };

        var matched = _reducer.Reduce(refreshed.State, new QueryLanesMatched(match.Tab, match.Rows, lanes));

        Assert.Equal("A-9", onChild.SelectedKey);
        Assert.Equal("A-9", Tab(matched.State).SelectedKey);
        Assert.Equal("Lane 1/3: Expedite", BoardViewOptions.LaneLabel(Tab(matched.State)));
    }

    [Fact]
    public void GivenATabWithQueryLanes_WhenItIsClosed_ThenItsCancellationSaysSo()
    {
        var grouped = Grouped(("A-3", 3));

        var closed = _reducer.Reduce(grouped, new TabClosed(Tab(grouped).Id));

        var cancel = Assert.Single(closed.Effects.OfType<CancelTabEffect>());
        Assert.True(cancel.Closed);
    }

    [Fact]
    public void GivenABoardWithoutQueryLanes_WhenGroupingByQueries_ThenTheGroupingIsDroppedAndSaidSo()
    {
        var asked = Run(Loaded(), "lanes queries");

        var arrived = _reducer.Reduce(asked.State, new QueryLanesLoaded(Tab(asked.State).Id, []));

        Assert.Equal(SwimlaneKind.None, Tab(arrived.State).Swimlane);
        Assert.Equal(QueryLaneReducer.NoQueryLanesText, arrived.State.Message);
        Assert.Equal(QueryLaneReducer.NoQueryLanesText, Run(arrived.State, "lanes queries").State.Message);
    }

    [Fact]
    public void GivenOnlyADefaultLane_WhenThePickerAsks_ThenQueriesIsNotOffered()
    {
        var opened = PressKeys(Loaded(), "Space", "v", "g");

        var arrived = _reducer.Reduce(opened.State, new QueryLanesLoaded(Tab(opened.State).Id, [_rest]));

        Assert.DoesNotContain(LanePicker.Rows(arrived.State), row => row.Title.Contains("queries"));
    }

    [Fact]
    public void GivenAFailedRead_WhenThePickerOpensAgain_ThenTheLanesAreAskedForAgain()
    {
        var opened = PressKeys(Loaded(), "Space", "v", "g");
        var failed = _reducer.Reduce(opened.State, new QueryLanesLoaded(Tab(opened.State).Id, [], "Gone.")).State;
        // The first Esc clears the picker filter, the second closes the palette.
        var closed = PressKeys(failed, "Esc", "Esc").State;

        var again = PressKeys(closed, "Space", "v", "g");

        Assert.Equal(InputMode.Command, opened.State.Mode);
        Assert.DoesNotContain("Gone.", failed.Message ?? string.Empty, StringComparison.Ordinal);
        Assert.Single(again.Effects.OfType<LoadQueryLanesEffect>());
    }

    [Fact]
    public void GivenARememberedQueriesGrouping_WhenRestoredAndShown_ThenTheLanesAreAskedFor()
    {
        var remembered = RememberedTabs.Of(Grouped(("A-3", 3)).Session);
        var start = AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work) with { Startup = StartupPhase.Loading },
        };

        var restored = _reducer.Reduce(start, new TabsLoaded(_work, remembered));

        Assert.Equal(SwimlaneKind.Queries, Tab(restored.State).Swimlane);
        Assert.Single(restored.Effects.OfType<LoadQueryLanesEffect>());
    }

    private AppState FailedMatch()
    {
        var matching = Matching();
        var match = matching.Effects.OfType<MatchQueryLanesEffect>().Single();
        var reply = new QueryLanesMatched(match.Tab, match.Rows, new Dictionary<string, long>(), "No network.");

        return _reducer.Reduce(matching.State, reply).State;
    }

    private ReduceResult Refreshed(AppState state)
    {
        var refreshing = _reducer.Reduce(state, new RefreshRequested(Tab(state).Id)).State;

        return _reducer.Reduce(refreshing, PageOf(refreshing, "A-1", "A-2", "A-3"));
    }

    private static TabState Tab(AppState state)
    {
        return state.Session.Tabs.Single(candidate => candidate.Id == state.Session.Active);
    }

    private static List<string> ShownKeys(TabState tab)
    {
        return [.. ColumnsNavigation.ColumnsOf(tab).SelectMany(column => column.Rows).Select(row => row.Key)];
    }

    private static IssueSummary Row(string key)
    {
        return new IssueSummary(
            key,
            key,
            $"Summary {key}",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A") with
        {
            Updated = _now,
        };
    }

    private static ViewPageLoaded PageOf(AppState state, params string[] keys)
    {
        var tab = Tab(state);
        var page = new IssuePage([.. keys.Select(Row)], null, keys.Length);

        return new ViewPageLoaded(tab.Id, tab.RequestId, page, _now);
    }

    private AppState Loaded()
    {
        var start = AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work),
        };
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var sized = _reducer.Reduce(opened, new ViewportChanged(20)).State;
        var tab = Tab(sized);
        var configured = _reducer.Reduce(sized, new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration));

        return _reducer.Reduce(configured.State, PageOf(configured.State, "A-1", "A-2", "A-3")).State;
    }

    private ReduceResult Matching()
    {
        var asked = Run(Loaded(), "lanes queries");

        return _reducer.Reduce(asked.State, new QueryLanesLoaded(Tab(asked.State).Id, [_expedite, _bugs, _rest]));
    }

    private AppState Grouped(params (string Key, long Lane)[] matches)
    {
        var matching = Matching();
        var match = matching.Effects.OfType<MatchQueryLanesEffect>().Single();
        var lanes = matches.ToDictionary(entry => entry.Key, entry => entry.Lane);

        return _reducer.Reduce(matching.State, new QueryLanesMatched(match.Tab, match.Rows, lanes)).State;
    }

    private ReduceResult PressKeys(AppState state, params string[] keys)
    {
        var result = new ReduceResult(state, []);

        foreach (var key in keys)
        {
            result = _reducer.Reduce(result.State, new KeyPressed(key));
        }

        return result;
    }

    private ReduceResult Run(AppState state, string command)
    {
        var result = _reducer.Reduce(state, new KeyPressed(":"));

        foreach (var character in command)
        {
            var key = character == ' ' ? "Space" : character.ToString(CultureInfo.InvariantCulture);
            result = _reducer.Reduce(result.State, new KeyPressed(key));
        }

        return _reducer.Reduce(result.State, new KeyPressed("Enter"));
    }
}
