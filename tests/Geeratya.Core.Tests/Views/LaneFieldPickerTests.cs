using System.Globalization;
using Geeratya.Core.Boards;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.Startup;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Fields;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Views;

[Trait("Os", "Independent")]
public class LaneFieldPickerTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly GroupField _agent = new("customfield_10042", "Agent");
    private static readonly GroupField _capitalisable = new("customfield_10050", "Capitalisable");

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
        var grouped = Run(WithFields(Loaded()), "lanes Agent");
        var arrived = _reducer.Reduce(grouped.State, PageOf(grouped.State, Row("A-1", "Alpha"))).State;

        var again = Run(arrived, "lanes agent");

        Assert.Empty(again.Effects);
    }

    [Fact]
    public void GivenFieldsNotRead_WhenOpeningThePicker_ThenTheyAreRequestedAndThePickerOpensWhenTheyArrive()
    {
        var state = Loaded();

        var asked = PressKeys(state, "Space", "v", "g");
        var effect = Assert.IsType<LoadLaneFieldsEffect>(Assert.Single(asked.Effects));
        var arrived = _reducer.Reduce(asked.State, new LaneFieldsLoaded(effect.Tab, [_agent, _capitalisable], true));

        Assert.True(effect.Apply);
        Assert.Equal(InputMode.Command, arrived.State.Mode);
        Assert.Equal(LaneFieldPicker.Prefix, arrived.State.PaletteText);
        Assert.Equal([_agent, _capitalisable], Tab(arrived.State).LaneFields);
        Assert.Equal(LaneFieldPicker.QueriesText, arrived.State.Message);
    }

    [Fact]
    public void GivenFields_WhenListingTheRows_ThenEveryGroupingAndEveryFieldIsOfferedAndTheCurrentOneMarked()
    {
        var grouped = Run(WithFields(Loaded()), "lanes Agent").State;

        var rows = LaneFieldPicker.Rows(grouped);

        Assert.Equal(
            [
                "Lanes by: none",
                "Lanes by: assignee",
                "Lanes by: epic",
                "Lanes by: labels",
                "Lanes by: sub-task parent",
                "Lanes by: components",
                "Lanes by: fix versions",
                "Lanes by: Agent (current)",
                "Lanes by: Capitalisable",
            ],
            rows.Select(row => row.Title));
        Assert.Equal("lanes customfield_10050", rows[^1].Id);
    }

    [Fact]
    public void GivenTwoFieldsOfOneName_WhenChoosingByTheRowId_ThenEachIsReachable()
    {
        var twin = new GroupField("customfield_20001", "Agent");
        var state = Loaded();
        var known = _reducer.Reduce(state, new LaneFieldsLoaded(Tab(state).Id, [_agent, twin], false)).State;

        var second = Run(known, "lanes customfield_20001");

        Assert.Equal(twin, Tab(second.State).SwimlaneField);
    }

    [Fact]
    public void GivenAFieldNamedLikeAGrouping_WhenChoosingByTheRowId_ThenTheFieldIsGroupedBy()
    {
        var shadow = new GroupField("customfield_20002", "Components");
        var state = Loaded();
        var known = _reducer.Reduce(state, new LaneFieldsLoaded(Tab(state).Id, [shadow], false)).State;

        var result = Run(known, "lanes customfield_20002");

        Assert.Equal(SwimlaneKind.Field, Tab(result.State).Swimlane);
        Assert.Equal(shadow, Tab(result.State).SwimlaneField);
    }

    [Fact]
    public void GivenAnEditorOpenedMeanwhile_WhenTheFieldsArrive_ThenThePaletteDoesNotReplaceIt()
    {
        var asked = PressKeys(Loaded(), "Space", "v", "g");
        var editing = asked.State with { Mode = InputMode.Insert };

        var arrived = _reducer.Reduce(editing, new LaneFieldsLoaded(Tab(editing).Id, [_agent], true));

        Assert.Equal(InputMode.Insert, arrived.State.Mode);
        Assert.Equal([_agent], Tab(arrived.State).LaneFields);
    }

    [Fact]
    public void GivenAnUnknownName_WhenChoosingIt_ThenItIsRefusedWithTheUsage()
    {
        var result = Run(WithFields(Loaded()), "lanes Nonsense");

        Assert.Contains("No grouping \"Nonsense\"", result.State.Message, StringComparison.Ordinal);
        Assert.Equal(SwimlaneKind.None, Tab(result.State).Swimlane);
    }

    [Fact]
    public void GivenAFailedLookup_WhenTheFieldsArrive_ThenThePickerStaysClosedAndSaysWhy()
    {
        var asked = PressKeys(Loaded(), "Space", "v", "g");
        var tab = Tab(asked.State).Id;

        var failed = _reducer.Reduce(asked.State, new LaneFieldsLoaded(tab, [], true, "Cannot reach Jira."));

        Assert.Equal("Cannot reach Jira.", failed.State.Message);
        Assert.Equal(InputMode.Normal, failed.State.Mode);
        Assert.False(Tab(failed.State).LaneFieldsKnown);
    }

    [Fact]
    public void GivenAFieldGrouping_WhenTheTabIsRemembered_ThenTheFieldIsKeptAndRestoredWithTheTab()
    {
        var grouped = Run(WithFields(Loaded()), "lanes Agent").State;

        var remembered = RememberedTabs.Of(grouped.Session);
        var restored = remembered.ToRestored().Tabs.Single();

        Assert.Equal(nameof(SwimlaneKind.Field), remembered.Items.Single().Swimlane);
        Assert.Equal(_agent, restored.SwimlaneField);
        Assert.Equal(SwimlaneKind.Field, restored.Swimlane);
    }

    [Fact]
    public void GivenAFieldGroupingWithoutItsField_WhenRestoring_ThenTheTabHasNoGrouping()
    {
        var item = new RememberedTab("Board", "4", "Columns", "Board", null, nameof(SwimlaneKind.Field));

        var restored = new RememberedTabs([item]).ToRestored().Tabs.Single();

        Assert.Equal(SwimlaneKind.None, restored.Swimlane);
        Assert.Null(restored.SwimlaneField);
    }

    [Fact]
    public void GivenAFieldGrouping_WhenALaterPageLoads_ThenItAsksForTheSameField()
    {
        var grouped = Run(WithFields(Loaded()), "lanes Agent");
        var tab = Tab(grouped.State);
        var next = new IssuePage([Row("A-1", "Alpha")], Jira.Paging.PageCursor.Offset(50), 80);

        var result = _reducer.Reduce(grouped.State, new ViewPageLoaded(tab.Id, tab.RequestId, next, _now));

        var load = result.Effects.OfType<LoadViewPageEffect>().Single();
        Assert.Equal(_agent.Id, load.GroupFieldId);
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

    private AppState WithFields(AppState state)
    {
        return _reducer.Reduce(state, new LaneFieldsLoaded(Tab(state).Id, [_agent, _capitalisable], false)).State;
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
