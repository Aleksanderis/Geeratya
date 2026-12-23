using Geeratya.Core.Help;
using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Core.Views;
using Geeratya.Jira.Search.Models;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>
/// The layout help page of each layout at the three snapshot sizes, plus a filtered and the Custom page. To refresh
/// after an intended change run the tests with <c>GEERATYA_UPDATE_SNAPSHOTS=1</c> and review the diff.
/// </summary>
[Trait("Os", "Independent")]
public class HelpPageSnapshotTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    public static TheoryData<string, int, int> Layouts
    {
        get
        {
            var data = new TheoryData<string, int, int>();

            foreach (var layout in new[] { "list", "columns", "detail", "backlog" })
            {
                data.Add(layout, 120, 36);
                data.Add(layout, 80, 24);
                data.Add(layout, 40, 10);
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void GivenALayout_WhenShowingItsHelpPage_ThenItMatchesTheSnapshot(string layout, int width, int height)
    {
        // Page 0 is Basics, the same for every layout; page 1 is the layout's own.
        var lines = FrameBuilder.Build(StateFor(layout) with { HelpPage = 1 }, width, height, _keymap);

        AssertSnapshot($"help-page-{layout}-{width}x{height}.txt", lines);
    }

    [Fact]
    public void GivenAnEightyByTwentyFourFrame_WhenOpeningTheHelp_ThenTheBasicsFitWithoutScrolling()
    {
        var lines = FrameBuilder.Build(StateFor("list"), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("Toggle this help"));
        Assert.DoesNotContain(lines, line => line.Contains('▼'));
    }

    [Fact]
    public void GivenAPageWithGroups_WhenDrawn_ThenTheHeadersHaveTheirOwnRoleAndTheKeysKeepTheKeyRole()
    {
        var frame = FrameBuilder.BuildStyled(StateFor("list"), 80, 24, _keymap)!;
        var spans = frame.Body.SelectMany(line => line.Spans).ToList();

        Assert.Contains(spans, span => span.Role == TextRole.GroupHeading && span.Text.Trim() == "Commands and help");
        Assert.Contains(spans, span => span.Role == TextRole.Key && span.Text.Trim() == "Ctrl-hjkl/←↓↑→");
    }

    [Fact]
    public void GivenAKeptFilter_WhenShowingTheAllActionsPage_ThenItMatchesTheSnapshot()
    {
        var state = StateFor("list") with { HelpPage = 3, HelpFilter = "tab" };

        AssertSnapshot("help-page-filter-80x24.txt", FrameBuilder.Build(state, 80, 24, _keymap));
    }

    [Fact]
    public void GivenAFilterBeingTyped_WhenShowingAPage_ThenTheFilterLineShowsTheCursor()
    {
        var state = StateFor("list") with { HelpFilter = "mo", HelpFiltering = true };

        var lines = FrameBuilder.Build(state, 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("╭─ Help  / mo ─"));
    }

    [Fact]
    public void GivenALongRow_WhenShowingAPageAt80Columns_ThenItWrapsAndNothingIsCut()
    {
        var lines = FrameBuilder.Build(StateFor("list") with { HelpPage = 4, HelpFilter = "profile" }, 80, 30, _keymap);

        Assert.Contains(lines, line => line.Contains("a profile"));
        Assert.Contains(lines, line => line.Contains("check"));
    }

    [Fact]
    public void GivenAKeymapFile_WhenShowingTheCustomPage_ThenItMatchesTheSnapshot()
    {
        const string json = """
            {
              "bindings": [ { "mode": "normal", "keys": "Ctrl-q", "action": "app.quit" } ],
              "unbind": [ { "mode": "normal", "keys": "q" } ]
            }
            """;
        var result = UserKeymap.Merge(_keymap.Bindings, json);
        var custom = new KeymapTable(result.Bindings);

        custom.Replace(result.Bindings, result.Custom);

        var last = HelpPages.Names(StateFor("list"), custom).Count - 1;
        var lines = FrameBuilder.Build(StateFor("list") with { HelpPage = last }, 80, 24, custom);

        AssertSnapshot("help-page-custom-80x24.txt", lines);
    }

    [Fact]
    public void GivenTheFrame_WhenBuildingTheHelp_ThenEachSectionNameIsAClickableRegionInTheMenu()
    {
        var frame = FrameBuilder.BuildStyled(StateFor("list"), 80, 24, _keymap)!;

        var names = HelpPages.Names(StateFor("list"), _keymap);
        var regions = frame.Regions.Where(region => region.Target == MouseTarget.HelpPage).ToList();

        Assert.Equal(names.Count, regions.Count);

        for (var index = 0; index < names.Count; index++)
        {
            var row = frame.Body[regions[index].Top - FrameBuilder.HeaderRows].PlainText;

            Assert.Contains(names[index], row.Substring(regions[index].Left, regions[index].Width));
            Assert.Equal(index, regions[index].Index);
        }

    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public void GivenANarrowFrame_WhenASectionIsSelected_ThenItsMenuEntryIsMarkedAndClickable(int page)
    {
        const string json = """
            { "bindings": [ { "mode": "normal", "keys": "Ctrl-q", "action": "app.quit" } ] }
            """;
        var result = UserKeymap.Merge(_keymap.Bindings, json);
        var custom = new KeymapTable(result.Bindings);

        custom.Replace(result.Bindings, result.Custom);

        var state = StateFor("detail") with { HelpPage = page };
        var frame = FrameBuilder.BuildStyled(state, 40, 10, custom)!;
        var region = frame.Regions.Single(
            candidate => candidate.Target == MouseTarget.HelpPage && candidate.Index == page);
        var row = frame.Body[region.Top - FrameBuilder.HeaderRows].PlainText;

        Assert.StartsWith("  ", row.Substring(region.Left, region.Width));
        Assert.Contains(
            frame.Body[region.Top - FrameBuilder.HeaderRows].Spans,
            span => span.Role == TextRole.Selected);
        Assert.True(region.Left + region.Width <= 40);
    }

    [Fact]
    public void GivenAClickOnAPageName_WhenResolvingAndReducing_ThenThatPageShows()
    {
        var state = StateFor("list");
        var frame = FrameBuilder.BuildStyled(state, 80, 24, _keymap)!;
        var region = frame.Regions.Single(
            candidate => candidate.Target == MouseTarget.HelpPage && candidate.Index == 3);
        var context = MouseContext.From(state, 80, 24, FrameBuilder.HeaderRows, _now, frame.Regions);

        var commands = MouseResolver.Resolve(context, region.Left, region.Top, MouseGesture.Click, _now);
        var shown = new AppReducer(_keymap).Reduce(state, commands.Single()).State;

        Assert.Equal(3, shown.HelpPage);
        Assert.Equal(HelpPages.AllName, HelpPages.Names(shown, _keymap)[shown.HelpPage]);
    }

    [Fact]
    public void GivenANarrowTerminal_WhenBuildingTheHelp_ThenNoRegionLeavesTheScreen()
    {
        var frame = FrameBuilder.BuildStyled(StateFor("list"), 12, 10, _keymap)!;

        Assert.All(frame.Regions, region => Assert.True(region.Left + region.Width <= 12));
    }

    private static void AssertSnapshot(string name, IReadOnlyList<string> lines)
    {
        var actual = string.Join('\n', lines) + "\n";
        var expected = SnapshotFile.Expect(name, actual);

        Assert.Equal(expected, actual);
    }

    internal static AppState StateFor(string layout)
    {
        var (source, view) = layout switch
        {
            "columns" => (ViewSourceKind.Board, ViewLayout.Columns),
            "backlog" => (ViewSourceKind.Backlog, ViewLayout.List),
            _ => (ViewSourceKind.Jql, ViewLayout.List),
        };
        var reducer = new AppReducer(_keymap);
        var profiles = ProfileCatalog.Empty.With(_work);
        var start = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profiles.Active) };
        var opened = reducer.Reduce(start, new ViewOpenRequested(new ViewDefinition(source, "1", view, "Sample")));
        var tab = opened.State.Session.Tabs[0];
        var sized = reducer.Reduce(opened.State, new ViewportChanged(20));
        var page = new IssuePage([Issue()], null, null);
        var loaded = reducer.Reduce(sized.State, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;
        var shown = layout == "detail" ? reducer.Reduce(loaded, new KeyPressed("Enter")).State : loaded;

        return shown with { Mode = InputMode.Help };
    }

    private static IssueSummary Issue()
    {
        return new IssueSummary(
            "1",
            "A-1",
            "Summary",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            [],
            null,
            null,
            "A");
    }
}
