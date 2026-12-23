using Geeratya.Core.Detail;
using Geeratya.Core.Keymap;
using Geeratya.Core.Menus;
using Geeratya.Core.Mouse;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Adf;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Detail;

[Trait("Os", "Independent")]
public class DetailOverlayTests
{
    private const int Header = 2;

    private static readonly DateTimeOffset _now = new(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly IssueStatus _status = new("1", "To Do", "new");
    private static readonly IssueTypeSummary _type = new("10", "Task", 0, false);

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Theory]
    [InlineData(64, 24, 0, 0, 64, 24, true)]
    [InlineData(99, 24, 0, 0, 99, 24, true)]
    [InlineData(100, 24, 4, 2, 92, 20, false)]
    [InlineData(120, 34, 4, 2, 112, 30, false)]
    [InlineData(180, 48, 4, 2, 172, 44, false)]
    [InlineData(181, 48, 4, 2, 172, 44, false)]
    [InlineData(200, 48, 14, 2, 172, 44, false)]
    [InlineData(300, 90, 64, 2, 172, 86, false)]
    [InlineData(120, 9, 4, 2, 112, 5, false)]
    public void GivenATerminal_WhenPlacing_ThenTheOverlayIsCentredCappedAndFillsBelow100(
        int width,
        int bodyHeight,
        int left,
        int top,
        int boxWidth,
        int boxHeight,
        bool fills)
    {
        var box = DetailOverlayGeometry.Place(width, bodyHeight, false);

        Assert.Equal(new DetailOverlayGeometry(left, top, boxWidth, boxHeight, fills), box);
        var rest = width - box.CardLeft - box.CardWidth;

        Assert.InRange(rest - box.CardLeft, 0, 1);
    }

    [Theory]
    [InlineData(99, 24, 0, 99, true)]
    [InlineData(180, 48, 4, 172, false)]
    [InlineData(200, 48, 4, 192, false)]
    [InlineData(300, 90, 4, 292, false)]
    public void GivenFullScreen_WhenPlacing_ThenTheOverlayTakesTheWidthLessTheMargin(
        int width,
        int bodyHeight,
        int left,
        int boxWidth,
        bool fills)
    {
        var box = DetailOverlayGeometry.Place(width, bodyHeight, true);

        Assert.Equal((left, boxWidth, fills), (box.Left, box.Width, box.Fills));
        Assert.Equal(DetailOverlayGeometry.Place(width, bodyHeight, false).Height, box.Height);
    }

    [Fact]
    public void GivenAnOpenIssueOnAWideTerminal_WhenSpaceShiftZIsPressed_ThenTheDocumentTakesTheWholeWidthAndBack()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);

        var full = Press(state, "Space", "Z");
        var back = Press(full, "Space", "Z");

        Assert.False(state.PopupFullScreen);
        Assert.Equal(172, Active(state).Detail[^1].Document!.Width);
        Assert.True(full.PopupFullScreen);
        Assert.Equal(192, Active(full).Detail[^1].Document!.Width);
        Assert.False(back.PopupFullScreen);
        Assert.Equal(172, Active(back).Detail[^1].Document!.Width);
    }

    [Fact]
    public void GivenTheCursorOnADescriptionLine_WhenTheWidthIsToggled_ThenItStaysOnTheDescription()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);
        var tab = Active(state);
        var description = AdfMarkdownParser.Parse($"{Sentence(16)}\n\n{Sentence(16)}");
        var loaded = new IssueDetailLoaded(tab.Id, tab.Detail[^1].IssueRequest, Issue(description), _now);
        state = _reducer.Reduce(state, loaded).State;

        for (var step = 0; step < 20 && !OnDescription(state); step++)
        {
            state = Press(state, "j");
        }

        state = Press(state, "j", "j", "j");
        var full = Press(state, "Space", "Z");
        var back = Press(full, "Space", "Z");

        Assert.True(OnDescription(state));
        Assert.True(OnDescription(full));
        Assert.True(OnDescription(back));
    }

    [Fact]
    public void GivenTheCursorOnTheLastDescriptionLine_WhenTheTextRewrapsShorter_ThenItStaysOnTheDescription()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);
        var tab = Active(state);
        var description = AdfMarkdownParser.Parse(Sentence(60));
        var loaded = new IssueDetailLoaded(tab.Id, tab.Detail[^1].IssueRequest, Issue(description), _now);
        state = _reducer.Reduce(state, loaded).State;

        for (var step = 0; step < 20 && !OnDescription(state); step++)
        {
            state = Press(state, "j");
        }

        for (var step = 0; step < 20 && OnDescription(Press(state, "j")) && Press(state, "j") != state; step++)
        {
            state = Press(state, "j");
        }

        var full = Press(state, "Space", "Z");

        Assert.True(OnDescription(state));
        Assert.True(DescriptionLines(full) < DescriptionLines(state));
        Assert.True(OnDescription(full));
    }

    [Fact]
    public void GivenTwoTabsWithAnOpenIssue_WhenFullScreenIsToggled_ThenBothAreLaidOutAgain()
    {
        var first = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);
        var both = Open(first, ViewLayout.Columns);

        var full = Press(both, "Space", "Z");

        Assert.Equal([192, 192], full.Session.Tabs.Select(tab => tab.Detail[^1].Document!.Width));
    }

    [Fact]
    public void GivenATerminalTheCapDoesNotNarrow_WhenSpaceShiftZIsPressed_ThenItSaysSoAndKeepsTheChoice()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 180, 33)).State);

        var pressed = Press(state, "Space", "Z");

        Assert.False(pressed.PopupFullScreen);
        Assert.Equal("The popup already takes the full width here.", pressed.Message);
    }

    [Fact]
    public void GivenNoOpenIssue_WhenSpaceShiftZIsPressed_ThenNothingChanges()
    {
        var state = _reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State;

        Assert.False(Press(state, "Space", "Z").PopupFullScreen);
    }

    [Fact]
    public void GivenTheCappedPopup_WhenClickingBesideItAndAgainInFullScreen_ThenOnlyTheCappedOneCloses()
    {
        var capped = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);
        var full = Press(capped, "Space", "Z");

        var beside = MouseResolver.Resolve(
            MouseContext.From(capped, 200, 36, Header, _now), 6, Header + 5, MouseGesture.Click, _now);
        var within = MouseResolver.Resolve(
            MouseContext.From(full, 200, 36, Header, _now), 6, Header + 5, MouseGesture.Click, _now);

        Assert.IsType<IssueDetailCloseRequested>(Assert.Single(beside));
        Assert.IsType<PointerPlaced>(Assert.Single(within));
    }

    [Fact]
    public void GivenAnOpenIssue_WhenTheMenuIsBuilt_ThenItOffersFullScreen()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State);

        var menu = ContextMenus.For(state)!;

        Assert.Contains(menu.Items, item => item.Action == ActionIds.DetailFullScreen);
    }

    [Fact]
    public void GivenAnOverlay_WhenAskingForACell_ThenOnlyTheBoxContainsIt()
    {
        var box = DetailOverlayGeometry.Place(120, 30, false);

        Assert.True(box.Contains(2, 1));
        Assert.True(box.Contains(117, 28));
        Assert.False(box.Contains(1, 5));
        Assert.False(box.Contains(118, 5));
        Assert.False(box.Contains(5, 0));
        Assert.False(box.Contains(5, 29));
    }

    [Fact]
    public void GivenTwoIssuesOpen_WhenEscArrives_ThenOneIsPoppedAndTheLastEscClosesTheOverlay()
    {
        var state = TwoOpen();

        var popped = _reducer.Reduce(state, new KeyPressed("Esc")).State;
        var closed = _reducer.Reduce(popped, new KeyPressed("Esc")).State;

        Assert.Equal(["A-1"], Active(popped).Detail.Select(detail => detail.Key));
        Assert.Empty(Active(closed).Detail);
    }

    [Fact]
    public void GivenTwoIssuesOpen_WhenTheBackdropIsClicked_ThenTheWholeStackClosesAndTheViewIsAsLeft()
    {
        var state = TwoOpen();
        var selected = Active(state).Selected;

        var closed = _reducer.Reduce(state, new IssueDetailCloseRequested(Active(state).Id)).State;

        Assert.Empty(Active(closed).Detail);
        Assert.Equal(selected, Active(closed).Selected);
    }

    [Fact]
    public void GivenAWideTerminal_WhenOpeningAnIssue_ThenTheDocumentIsLaidOutForTheOverlayWidth()
    {
        var wide = _reducer.Reduce(Start(), new ViewportChanged(30, 200, 33)).State;
        var opened = Open(wide);

        Assert.Equal(172, Active(opened).Detail[^1].Document!.Width);
    }

    [Fact]
    public void GivenAnOpenIssue_WhenTheTerminalGrowsWide_ThenTheDocumentIsLaidOutAgainForTheOverlay()
    {
        var narrow = Open(_reducer.Reduce(Start(), new ViewportChanged(20, 80, 23)).State);

        var wide = _reducer.Reduce(narrow, new ViewportChanged(30, 120, 33)).State;

        Assert.Equal(80, Active(narrow).Detail[^1].Document!.Width);
        Assert.Equal(112, Active(wide).Detail[^1].Document!.Width);
    }

    [Fact]
    public void GivenAnOverlayInTheBody_WhenClickingOutsideAndInside_ThenOutsideClosesAndInsideDoesNot()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 120, 33)).State);
        var context = MouseContext.From(state, 120, 36, Header, _now);

        var outside = MouseResolver.Resolve(context, 0, Header + 5, MouseGesture.Click, _now);
        var inside = MouseResolver.Resolve(context, 60, Header + 5, MouseGesture.Click, _now);
        var margin = MouseResolver.Resolve(context, 60, Header, MouseGesture.Click, _now);

        Assert.Equal(Active(state).Id, Assert.IsType<IssueDetailCloseRequested>(Assert.Single(outside)).Tab);
        Assert.IsType<PointerPlaced>(Assert.Single(inside));
        Assert.IsType<IssueDetailCloseRequested>(Assert.Single(margin));
    }

    [Fact]
    public void GivenAnOverlayInTheBody_WhenTheWheelTurnsOverTheBackdrop_ThenTheDetailStillScrolls()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 120, 33)).State);
        var context = MouseContext.From(state, 120, 36, Header, _now);

        var wheel = MouseResolver.Resolve(context, 0, Header + 5, MouseGesture.WheelDown, _now);

        Assert.IsType<DetailWheeled>(Assert.Single(wheel));
    }

    [Fact]
    public void GivenANarrowTerminal_WhenClickingAnywhereInTheBody_ThenNothingClosesBecauseTheOverlayFillsIt()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(20, 80, 23)).State);
        var context = MouseContext.From(state, 80, 26, Header, _now);

        var click = MouseResolver.Resolve(context, 0, Header, MouseGesture.Click, _now);

        Assert.IsType<PointerPlaced>(Assert.Single(click));
    }

    [Fact]
    public void GivenAClickInTheOverlay_WhenPlacingTheCursor_ThenTheRowIsCountedFromTheOverlayTop()
    {
        var state = Open(_reducer.Reduce(Start(), new ViewportChanged(30, 120, 33)).State);
        var top = DetailOverlayGeometry.Place(120, 33, false).Top;

        var document = Active(state).Detail[^1].Document!;
        var onEdge = _reducer.Reduce(state, new PointerPlaced(60, top, 120));
        var below = _reducer.Reduce(state, new PointerPlaced(60, top + 4, 120));
        var above = _reducer.Reduce(state, new PointerPlaced(60, top - 1, 120));

        Assert.Equal(document.Stops[0], Active(onEdge.State).Detail[^1].Cursor);
        Assert.Equal(document.Snap(4), Active(below.State).Detail[^1].Cursor);
        Assert.Equal(state, above.State);
    }

    [Theory]
    [InlineData("l")]
    [InlineData("$")]
    public void GivenABoardWithTwoColumns_WhenAColumnKeyArrivesWithoutAnIssue_ThenTheCursorMoves(string key)
    {
        var board = Board(false);

        var after = Active(_reducer.Reduce(board, new KeyPressed(key)).State);

        Assert.NotEqual(Active(board).SelectedKey, after.SelectedKey);
    }

    [Theory]
    [InlineData("l")]
    [InlineData("$")]
    [InlineData("h")]
    [InlineData("0")]
    public void GivenAnOpenIssueOverABoard_WhenAColumnKeyArrives_ThenTheViewUnderneathIsUnchanged(string key)
    {
        var board = Board(true);

        var result = _reducer.Reduce(board, new KeyPressed(key));

        Assert.Equal(board, result.State);
        Assert.Empty(result.Effects);
    }

    [Fact]
    public void GivenAnOpenIssueOverABoardInInsertMode_WhenAKeyArrives_ThenTheGateDoesNotSwallowIt()
    {
        var board = Board(true) with { Mode = InputMode.Insert };

        var result = _reducer.Reduce(board, new KeyPressed("l"));

        Assert.Equal(InputMode.Insert, result.State.Mode);
    }

    private AppState Board(bool withIssue)
    {
        var start = _reducer.Reduce(Start(), new ViewportChanged(30, 120, 33)).State;
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var tab = Active(opened);
        var configuration = new BoardConfiguration(
            4,
            "Board",
            BoardType.Kanban,
            [new BoardColumn("To Do", ["1"]), new BoardColumn("Done", ["2"])],
            "10001",
            null,
            null,
            null);
        var configured = _reducer.Reduce(opened, new BoardConfigurationLoaded(tab.Id, tab.RequestId, configuration));
        var page = new IssuePage([Row(1), Row(2, new IssueStatus("2", "Done", "done"))], null, 2);
        var loaded = _reducer.Reduce(configured.State, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;

        return withIssue ? _reducer.Reduce(loaded, new KeyPressed("Enter")).State : loaded;
    }

    private AppState TwoOpen()
    {
        var first = Open(_reducer.Reduce(Start(), new ViewportChanged(20, 120, 23)).State);

        return _reducer.Reduce(first, new IssueDetailOpenRequested(Active(first).Id, "A-2", null)).State;
    }

    private AppState Open(AppState state, ViewLayout layout = ViewLayout.List)
    {
        var opened = _reducer.Reduce(state, new ViewOpenRequested(Definition() with { Layout = layout }));
        var tab = Active(opened.State);
        var page = new IssuePage([Row(1), Row(2)], null, null);
        var loaded = _reducer.Reduce(opened.State, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now));

        return _reducer.Reduce(loaded.State, new KeyPressed("Enter")).State;
    }

    private AppState Press(AppState state, params string[] keys)
    {
        foreach (var key in keys)
        {
            state = _reducer.Reduce(state, new KeyPressed(key)).State;
        }

        return state;
    }

    private static int DescriptionLines(AppState state)
    {
        return Active(state).Detail[^1].Document!.Targets
            .Count(target => target?.Value == DetailFieldIds.Description);
    }

    private static bool OnDescription(AppState state)
    {
        var detail = Active(state).Detail[^1];

        return detail.Document!.Targets[detail.Cursor] is { Kind: DetailTargetKind.Field } target
            && target.Value == DetailFieldIds.Description;
    }

    private static string Sentence(int words)
    {
        return string.Join(' ', Enumerable.Repeat("lengthy", words));
    }

    private static IssueDetail Issue(AdfDocument description)
    {
        return new IssueDetail(
            "1",
            "A-1",
            "Issue 1",
            _status,
            _type,
            null,
            null,
            null,
            [],
            _now,
            _now,
            "A",
            description,
            null,
            [new IssueStub("A-18", "Migration", _status, _type)],
            [],
            []);
    }

    private static AppState Start()
    {
        var profiles = ProfileCatalog.Empty.With(_work);

        return AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profiles.Active) };
    }

    private static TabState Active(AppState state)
    {
        return state.Session.Tabs.Single(tab => tab.Id == state.Session.Active);
    }

    private static ViewDefinition Definition()
    {
        return new ViewDefinition(ViewSourceKind.Jql, "project = A", ViewLayout.List, "project = A");
    }

    private static IssueSummary Row(int number, IssueStatus? status = null)
    {
        return new IssueSummary(
            $"{number}",
            $"A-{number}",
            $"Issue {number}",
            status ?? _status,
            _type,
            null,
            null,
            [],
            null,
            null,
            "A");
    }
}
