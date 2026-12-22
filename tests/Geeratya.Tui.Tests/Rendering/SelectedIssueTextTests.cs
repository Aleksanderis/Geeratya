using Geeratya.Core.Backlog;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Paging;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Sprints.Models;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

[Trait("Os", "Independent")]
public class SelectedIssueTextTests
{
    private const string GlobalHints = "? help  : commands  q back";

    private static readonly KeymapTable _keymap = DefaultKeymap.Load();
    private static readonly Sprint _active = new(7, "Sprint 1", SprintState.Active, null, null, null, null, 6);

    private static readonly BoardConfiguration _configuration = new(
        4,
        "Board",
        BoardType.Kanban,
        [new BoardColumn("To Do", ["1"]), new BoardColumn("Doing", ["2"]), new BoardColumn("Done", ["4"])],
        "10001",
        null,
        null,
        null);

    [Fact]
    public void GivenAListWithTheCursorOnTheFifthOfForty_WhenGettingTheText_ThenItIsFiveOfForty()
    {
        var tab = ListTab(40) with { Selected = 4 };

        Assert.Equal("A-5 Status", SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenAListWithMorePages_WhenGettingTheText_ThenTheTotalCarriesAPlus()
    {
        var tab = ListTab(40) with { Selected = 39, Next = new PageCursor("next") };

        Assert.Equal("A-40 Status", SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenATruncatedList_WhenGettingTheText_ThenTheTotalCarriesAPlus()
    {
        var tab = ListTab(3) with { Truncated = true };

        Assert.Equal("A-1 Status", SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenAnEmptyList_WhenGettingTheText_ThenThereIsNoPosition()
    {
        Assert.Equal(string.Empty, SelectedIssueText.Text(ListTab(0)));
    }

    [Fact]
    public void GivenAScrumBacklogWithSections_WhenGettingTheText_ThenTheRowCountsAcrossAllSections()
    {
        var tab = BacklogTab() with { Selected = 2 };

        Assert.Equal("A-5 Status", SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenTheCursorOnACollapsedBacklogSection_WhenGettingTheText_ThenThereIsNoPosition()
    {
        var tab = BacklogTab() with { Selected = 0, CollapsedSections = [BacklogSections.SprintKey(7)] };

        Assert.Equal(string.Empty, SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenABoard_WhenGettingTheText_ThenItNamesTheColumnAndTheCard()
    {
        Assert.Equal("A-2 Status", SelectedIssueText.Text(BoardTab("A-2")));
        Assert.Equal("A-4 Status", SelectedIssueText.Text(BoardTab("A-4")));
    }

    [Fact]
    public void GivenABoardWithMorePages_WhenGettingTheText_ThenTheCardTotalCarriesAPlus()
    {
        var tab = BoardTab("A-1") with { Next = new PageCursor("next") };

        Assert.Equal("A-1 Status", SelectedIssueText.Text(tab));
    }

    [Theory]
    [InlineData(160)]
    [InlineData(120)]
    [InlineData(80)]
    [InlineData(40)]
    public void GivenAListInTheStatusBar_WhenRenderingAtEveryWidth_ThenTheGlobalHintsStayAndThePositionShowsWhereThereIsRoom(int width)
    {
        var line = StatusBar.Render(ActiveOf(ListTab(40) with { Selected = 4 }), width, _keymap);

        Assert.Equal(width, line.Length);
        Assert.EndsWith(GlobalHints, line);

        if (width >= 160)
        {
            Assert.Contains("A-5 Status", line);
        }
    }

    [Fact]
    public void GivenABoardAt80Columns_WhenRendering_ThenThePositionShowsBeforeTheBoardTextAndTheGlobalHintsStay()
    {
        var line = StatusBar.Render(ActiveOf(BoardTab("A-2")), 80, _keymap);

        Assert.Contains("h/l/←/→ column", line);
        Assert.EndsWith(GlobalHints, line);
        Assert.Equal(80, line.Length);
    }

    [Fact]
    public void GivenABoardAt180Columns_WhenRendering_ThenThePositionShowsWithoutDroppingAScreenHint()
    {
        var withoutPosition = StatusBar.Render(ActiveOf(BoardTab("A-2") with { Definition = Plain() }), 180, _keymap);
        var line = StatusBar.Render(ActiveOf(BoardTab("A-2")), 180, _keymap);

        Assert.Contains("A-2 Status", line);
        Assert.Contains("<space>l list", line);
        Assert.Contains("h/l/←/→ column  j/k/↓/↑ card", withoutPosition);
    }

    [Fact]
    public void GivenAFocusedSprintSection_WhenGettingTheText_ThenThereIsNoPosition()
    {
        var tab = BacklogTab() with { FocusedSprintId = 9 };

        Assert.Equal(string.Empty, SelectedIssueText.Text(tab));
    }

    [Fact]
    public void GivenAnyWidth_WhenRenderingABoardAndABacklog_ThenTheLineKeepsTheWidth()
    {
        for (var width = 1; width <= 130; width++)
        {
            Assert.Equal(width, StatusBar.Render(ActiveOf(BoardTab("A-2")), width, _keymap).Length);
            Assert.Equal(width, StatusBar.Render(ActiveOf(BacklogTab()), width, _keymap).Length);
        }
    }

    [Fact]
    public void GivenASprintBoardWhoseGoalFits_WhenThePositionWouldPushItOut_ThenThePositionHidesFirst()
    {
        const string goal = "Ship the board and polish everything";
        var sprint = new Sprint(7, "Sprint 1", SprintState.Active, goal, null, null, null, 4);
        var definition = new ViewDefinition(ViewSourceKind.Sprint, "4:active", ViewLayout.Columns, "Board");
        var tab = BoardTab("A-2") with { Definition = definition, Sprint = sprint, SprintResolved = true };
        var goalOnly = 0;
        var seen = false;

        for (var width = 80; width <= 300; width++)
        {
            var line = StatusBar.Render(ActiveOf(tab), width, _keymap);
            var hasGoal = line.Contains(goal, StringComparison.Ordinal);
            var hasPosition = line.Contains("A-2 Status", StringComparison.Ordinal);

            goalOnly += hasGoal && !hasPosition ? 1 : 0;
            Assert.True(!seen || hasGoal, line);
            Assert.EndsWith(GlobalHints, line);
            seen |= hasGoal;
        }

        Assert.True(goalOnly > 0);
    }

    [Fact]
    public void GivenAStatusNameWithAControlCharacter_WhenGettingTheText_ThenItIsReplacedBySpace()
    {
        var tab = ListTab(1);
        var issue = tab.Rows[0] with { Status = new IssueStatus("1", $"Do{(char)27}[31mne", "done") };

        Assert.Equal("A-1 Do [31mne", SelectedIssueText.Text(tab with { Rows = [issue] }));
    }

    private static ViewDefinition Plain()
    {
        return new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
    }

    private static AppState ActiveOf(TabState tab)
    {
        var profile = new Profile("work", "https://work.atlassian.net", "me@work.test");
        var session = SiteSession.Empty(profile) with { Tabs = [tab], Active = tab.Id };

        return AppState.Initial with { Profiles = ProfileCatalog.Empty.With(profile), Session = session };
    }

    private static TabState ListTab(int count)
    {
        var definition = new ViewDefinition(ViewSourceKind.Jql, "project = A", ViewLayout.List, "A");
        var rows = Enumerable.Range(1, count).Select(number => Issue($"A-{number}", "1", null)).ToList();

        return TabState.Opened(new TabId(1), definition, 1, 1, 20) with
        {
            Rows = rows,
            Selected = 0,
            SelectedKey = count == 0 ? null : "A-1",
            KeyWidth = 4,
            Load = LoadState.Idle,
        };
    }

    private static TabState BacklogTab()
    {
        var definition = new ViewDefinition(ViewSourceKind.ScrumBacklog, "6", ViewLayout.List, "Scrum board");
        var rows = BacklogSections.Order(
        [
            Issue("A-5", "1", null),
            Issue("A-3", "1", _active),
            Issue("A-4", "1", _active),
            Issue("A-6", "1", null),
        ]);

        return TabState.Opened(new TabId(1), definition, 1, 1, 20) with
        {
            Rows = rows,
            Selected = 0,
            SelectedKey = rows[0].Key,
            KeyWidth = 3,
            Load = LoadState.Idle,
            Sprints = [_active],
        };
    }

    private static TabState BoardTab(string selectedKey)
    {
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var rows = new[]
        {
            Issue("A-1", "1", null),
            Issue("A-2", "1", null),
            Issue("A-3", "1", null),
            Issue("A-4", "2", null),
        };

        return TabState.Opened(new TabId(1), definition, 1, 1, 10) with
        {
            Load = LoadState.Idle,
            Rows = rows,
            Board = _configuration,
            SelectedKey = selectedKey,
            KeyWidth = 3,
        };
    }

    private static IssueSummary Issue(string key, string statusId, Sprint? sprint)
    {
        IssueSprint[] sprints = sprint is null ? [] : [new IssueSprint(sprint.Id, sprint.Name, sprint.State)];

        return new IssueSummary(
            key,
            key,
            "Summary",
            new IssueStatus(statusId, "Status", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A")
        {
            Sprints = sprints,
        };
    }
}
