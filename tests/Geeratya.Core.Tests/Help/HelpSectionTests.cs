using Geeratya.Core.Help;
using Geeratya.Core.Keymap;
using Geeratya.Core.State;

namespace Geeratya.Core.Tests.Help;

/// <summary>The Basics page and the section keys, through the real reducer.</summary>
[Trait("Os", "Independent")]
public class HelpSectionTests
{
    private readonly KeymapTable _keymap = DefaultKeymap.Load();
    private readonly AppReducer _reducer;

    public HelpSectionTests()
    {
        _reducer = new AppReducer(_keymap);
    }

    [Fact]
    public void GivenHelpOpened_WhenShowingIt_ThenTheBasicsPageComesFirst()
    {
        var state = Press(AppState.Initial, "?");
        var lines = HelpPages.Lines(state, _keymap);

        Assert.Equal(HelpPages.BasicsName, HelpPages.Names(state, _keymap)[state.HelpPage]);
        Assert.Equal(["Move and switch", "Commands and help"], lines.Where(HelpPages.IsHeader));
        Assert.Contains("  j/k/↓/↑         Move", lines);
        Assert.Contains("  Ctrl-hjkl/←↓↑→  Switch pane", lines);
    }

    [Theory]
    [InlineData("Ctrl-j", "Ctrl-k")]
    [InlineData("Ctrl-Down", "Ctrl-Up")]
    public void GivenHelp_WhenPressingTheSectionKeys_ThenEachSectionShowsAndItStopsAtTheEnds(
        string next,
        string previous)
    {
        var state = Press(AppState.Initial, "?");
        var last = HelpPages.Names(state, _keymap).Count - 1;

        Assert.Equal(0, Press(state, previous).HelpPage);

        for (var page = 1; page <= last; page++)
        {
            state = Press(state, next);

            Assert.Equal(page, state.HelpPage);
        }

        var scrolled = Press(state, "J");

        Assert.Equal(scrolled, Press(scrolled, next));
        Assert.Equal(last - 1, Press(state, previous).HelpPage);
    }

    [Fact]
    public void GivenAFilterBeingTyped_WhenPressingCtrlJ_ThenTheNextSectionShowsAndTheFilterStays()
    {
        var typing = Press(Press(AllActions(), "/"), "e");

        var state = Press(typing, "Ctrl-j");

        Assert.Equal(typing.HelpPage + 1, state.HelpPage);
        Assert.True(state.HelpFiltering);
        Assert.Equal("e", state.HelpFilter);
    }

    [Fact]
    public void GivenAPrintableKeyBoundToTheSectionStep_WhenTypingTheFilter_ThenItIsText()
    {
        var binding = new KeyBinding(InputMode.Help, "x", ActionIds.SidebarNext);
        var reducer = new AppReducer(new KeymapTable([.. _keymap.Bindings, binding]));
        var typing = Press(AllActions(), "/");

        var state = reducer.Reduce(typing, new KeyPressed("x")).State;

        Assert.Equal("x", state.HelpFilter);
        Assert.Equal(typing.HelpPage, state.HelpPage);
    }

    [Fact]
    public void GivenTheMessagesOverlay_WhenPressingCtrlJ_ThenNothingChanges()
    {
        var messages = StatusMessages.OpenHistory(AppState.Initial);

        Assert.Equal(messages, Press(messages, "Ctrl-j"));
    }

    [Fact]
    public void GivenTheBasicsPage_WhenPressingSlash_ThenTheFilterOpensOnAllActions()
    {
        var state = Press(Press(AppState.Initial, "?"), "/");

        Assert.Equal(HelpPages.AllName, HelpPages.Names(state, _keymap)[state.HelpPage]);
        Assert.True(state.HelpFiltering);
    }

    private AppState AllActions()
    {
        var state = Press(AppState.Initial, "?");
        var index = HelpPages.Names(state, _keymap).ToList().IndexOf(HelpPages.AllName);

        return state with { HelpPage = index };
    }

    private AppState Press(AppState state, string key)
    {
        return _reducer.Reduce(state, new KeyPressed(key)).State;
    }
}
