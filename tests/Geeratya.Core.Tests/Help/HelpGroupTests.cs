using Geeratya.Core.Help;
using Geeratya.Core.Keymap;
using Geeratya.Core.State;

namespace Geeratya.Core.Tests.Help;

/// <summary>The Basics page and the jumps between group headers, through the real reducer.</summary>
[Trait("Os", "Independent")]
public class HelpGroupTests
{
    private readonly KeymapTable _keymap = DefaultKeymap.Load();
    private readonly AppReducer _reducer;

    public HelpGroupTests()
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
    public void GivenAllActions_WhenJumpingByGroup_ThenTheScrollLandsOnEachHeaderAndStopsAtTheEnds(
        string next,
        string previous)
    {
        var state = AllActions();
        var lines = HelpPages.Lines(state, _keymap).ToList();
        var headers = Enumerable.Range(0, lines.Count).Where(index => HelpPages.IsHeader(lines[index])).ToList();

        Assert.True(headers.Count > 3);
        Assert.Equal(0, Press(state, previous).HelpScroll);

        foreach (var header in headers.Skip(1))
        {
            state = Press(state, next);

            Assert.Equal(header, state.HelpScroll);
        }

        Assert.Equal(headers[^1], Press(state, next).HelpScroll);
        Assert.Equal(headers[^2], Press(state, previous).HelpScroll);
    }

    [Fact]
    public void GivenAScrollInsideAGroup_WhenPressingCtrlK_ThenItGoesToThatGroupsHeader()
    {
        var state = Press(Press(AllActions(), "Ctrl-j"), "J");
        var header = state.HelpScroll - 1;

        Assert.Equal(header, Press(state, "Ctrl-k").HelpScroll);
    }

    [Fact]
    public void GivenAFilterBeingTyped_WhenPressingCtrlJ_ThenItJumpsAndTheFilterStays()
    {
        var typing = Press(Press(AllActions(), "/"), "e");

        var state = Press(typing, "Ctrl-j");

        Assert.True(state.HelpScroll > 0);
        Assert.True(state.HelpFiltering);
        Assert.Equal("e", state.HelpFilter);
    }

    [Fact]
    public void GivenAPrintableKeyBoundToAGroupJump_WhenTypingTheFilter_ThenItIsText()
    {
        var binding = new KeyBinding(InputMode.Help, "x", ActionIds.HelpGroupNext);
        var reducer = new AppReducer(new KeymapTable([.. _keymap.Bindings, binding]));
        var typing = Press(AllActions(), "/");

        var state = reducer.Reduce(typing, new KeyPressed("x")).State;

        Assert.Equal("x", state.HelpFilter);
        Assert.Equal(0, state.HelpScroll);
    }

    [Fact]
    public void GivenAPageWithoutHeaders_WhenPressingCtrlJ_ThenNothingMoves()
    {
        var state = AllActions();
        state = state with { HelpPage = HelpPages.Names(state, _keymap).ToList().IndexOf(HelpPages.CommandsName) };

        Assert.Equal(0, Press(state, "Ctrl-j").HelpScroll);
    }

    [Fact]
    public void GivenTheMessagesOverlay_WhenPressingCtrlJ_ThenNothingChanges()
    {
        var messages = StatusMessages.OpenHistory(AppState.Initial);

        Assert.Equal(0, Press(messages, "Ctrl-j").HelpScroll);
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
