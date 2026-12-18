using System.Globalization;
using Geeratya.Core.Boards;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.Startup;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Views;

[Trait("Os", "Independent")]
public class LanePickerTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");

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
    public void GivenAGroupingThatNeedsAField_WhenChoosingIt_ThenTheBoardLoadsAgainAskingForThatFieldAndNothingElse()
    {
        var state = Loaded();

        var result = Run(state, "lanes components");

        var load = Assert.IsType<LoadViewPageEffect>(
            Assert.Single(result.Effects, effect => effect is LoadViewPageEffect));
        Assert.Equal("components", load.GroupFieldId);
        Assert.Equal(SwimlaneKind.Components, Tab(result.State).Swimlane);
        Assert.Empty(Tab(result.State).Rows);
    }

    [Fact]
    public void GivenAGroupingThatNeedsNoField_WhenChoosingIt_ThenNothingLoadsAgain()
    {
        var result = Run(Loaded(), "lanes parent");

        Assert.Empty(result.Effects);
        Assert.Equal(SwimlaneKind.Parent, Tab(result.State).Swimlane);
        Assert.Equal(2, Tab(result.State).Rows.Count);
    }

    [Fact]
    public void GivenTheSameFieldAgain_WhenChoosingIt_ThenTheBoardIsNotLoadedAgain()
    {
        var grouped = Run(Loaded(), "lanes components");
        var arrived = _reducer.Reduce(grouped.State, PageOf(grouped.State, Row("A-1", "Web"))).State;

        var again = Run(arrived, "lanes Components");

        Assert.Empty(again.Effects);
    }

    [Fact]
    public void GivenAComponentsGrouping_WhenALaterPageLoads_ThenItAsksForTheSameField()
    {
        var grouped = Run(Loaded(), "lanes components");
        var tab = Tab(grouped.State);
        var next = new IssuePage([Row("A-1", "Web")], Jira.Paging.PageCursor.Offset(50), 80);

        var result = _reducer.Reduce(grouped.State, new ViewPageLoaded(tab.Id, tab.RequestId, next, _now));

        var load = result.Effects.OfType<LoadViewPageEffect>().Single();
        Assert.Equal("components", load.GroupFieldId);
    }

    [Fact]
    public void GivenTheCycle_WhenPressingItThroughABoardWithoutQueryLanes_ThenQueriesIsNeverChosen()
    {
        var kinds = new List<SwimlaneKind> { SwimlaneKind.None };

        do
        {
            kinds.Add(Swimlanes.Next(kinds[^1]));
        }
        while (kinds[^1] != SwimlaneKind.None);

        Assert.DoesNotContain(SwimlaneKind.Queries, kinds);
        Assert.Equal(SwimlaneKind.Queries, Swimlanes.Next(SwimlaneKind.FixVersions, true));
        Assert.Equal(SwimlaneKind.None, Swimlanes.Next(SwimlaneKind.Queries, true));
    }

    [Fact]
    public void GivenTheOpenedPicker_WhenListingTheRows_ThenOnlyTheFixedGroupingsAreOfferedAndTheCurrentOneMarked()
    {
        var grouped = Run(Loaded(), "lanes assignee").State;

        var rows = LanePicker.Rows(grouped);

        Assert.Equal(
            [
                "Lanes by: none",
                "Lanes by: assignee (current)",
                "Lanes by: epic",
                "Lanes by: labels",
                "Lanes by: sub-task parent",
                "Lanes by: components",
                "Lanes by: fix versions",
            ],
            rows.Select(row => row.Title));
    }

    [Fact]
    public void GivenAnUnknownName_WhenChoosingIt_ThenItIsRefusedWithTheUsage()
    {
        var result = Run(Loaded(), "lanes Agent");

        Assert.Contains("No grouping \"Agent\"", result.State.Message, StringComparison.Ordinal);
        Assert.Equal(SwimlaneKind.None, Tab(result.State).Swimlane);
    }

    [Fact]
    public void GivenATabsFileWithTheRemovedFieldGrouping_WhenRestoring_ThenTheTabHasNoGrouping()
    {
        var item = new RememberedTab("Board", "4", "Columns", "Board", null, "Field");

        var restored = new RememberedTabs([item]).ToRestored().Tabs.Single();

        Assert.Equal(SwimlaneKind.None, restored.Swimlane);
    }

    [Fact]
    public void GivenAListLayout_WhenOpeningThePicker_ThenItIsRefused()
    {
        var loaded = Loaded();
        var list = _reducer.Reduce(loaded, new ViewLayoutChanged(Tab(loaded).Id, ViewLayout.List)).State;

        var result = PressKeys(list, "Space", "v", "g");

        Assert.Equal(BoardViewOptions.NoColumnsText, result.State.Message);
        Assert.Empty(result.Effects);
    }

    private static TabState Tab(AppState state)
    {
        return state.Session.Tabs.Single(candidate => candidate.Id == state.Session.Active);
    }

    private static AppState Start()
    {
        return AppState.Initial with
        {
            Profiles = ProfileCatalog.Empty.With(_work),
            Session = SiteSession.Empty(_work),
        };
    }

    private static IssueSummary Row(string key, string? value)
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
            "A")
        {
            GroupValues = value is null ? [] : [value],
        };
    }

    private static ViewPageLoaded PageOf(AppState state, params IssueSummary[] rows)
    {
        var tab = Tab(state);

        return new ViewPageLoaded(tab.Id, tab.RequestId, new IssuePage(rows, null, rows.Length), _now);
    }

    private AppState Loaded()
    {
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = _reducer.Reduce(Start(), new ViewOpenRequested(definition)).State;
        var sized = _reducer.Reduce(opened, new ViewportChanged(20)).State;
        var tab = Tab(sized);
        var configured = _reducer.Reduce(sized, new BoardConfigurationLoaded(tab.Id, tab.RequestId, _configuration));

        return _reducer.Reduce(configured.State, PageOf(configured.State, Row("A-1", null), Row("A-2", null))).State;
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
