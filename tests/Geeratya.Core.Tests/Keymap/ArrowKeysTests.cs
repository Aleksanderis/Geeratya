using Geeratya.Core.Keymap;

namespace Geeratya.Core.Tests.Keymap;

/// <summary>The arrow twins of h j k l: bound for every motion key and named beside the letters.</summary>
[Trait("Os", "Independent")]
public class ArrowKeysTests
{
    private readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Fact]
    public void GivenTheDefaultKeymap_WhenAKeyEndsInHjkl_ThenItsArrowTwinRunsTheSameAction()
    {
        // Text inputs keep Ctrl letters only (ux-keymap.md); leader sequences have no twin.
        var letters = _keymap.Bindings
            .Where(binding => binding.Mode is InputMode.Normal or InputMode.Help)
            .Where(binding => ArrowKeys.TwinOf(binding.Keys) is not null)
            .ToList();

        Assert.True(letters.Count > 10);
        Assert.All(letters, binding => Assert.Contains(
            _keymap.Bindings,
            twin => twin.Mode == binding.Mode
                && twin.Keys == ArrowKeys.TwinOf(binding.Keys)
                && twin.Action == binding.Action));
    }

    [Theory]
    [InlineData("j", "Down")]
    [InlineData("Ctrl-h", "Ctrl-Left")]
    [InlineData("Ctrl-w l", "Ctrl-w Right")]
    [InlineData("Ctrl-w k", "Ctrl-w Up")]
    [InlineData("J", null)]
    [InlineData("Space k k", null)]
    [InlineData("Alt-j", null)]
    [InlineData("g g", null)]
    public void GivenKeys_WhenAskingForTheTwin_ThenOnlyHjklMotionsHaveOne(string keys, string? twin)
    {
        Assert.Equal(twin, ArrowKeys.TwinOf(keys));
    }

    [Theory]
    [InlineData(false, "j/k/↓/↑", ActionIds.NavigateDown, ActionIds.NavigateUp)]
    [InlineData(false, "Ctrl-j/k/↓/↑", ActionIds.PaneFocusDown, ActionIds.PaneFocusUp)]
    [InlineData(false, "gg/G", ActionIds.NavigateTop, ActionIds.NavigateBottom)]
    [InlineData(false, "Ctrl-h/←", ActionIds.PaneFocusLeft)]
    public void GivenActions_WhenLabelling_ThenTheArrowsFollowTheLetters(
        bool compact,
        string label,
        params string[] actions)
    {
        Assert.Equal(label, ArrowKeys.Label(_keymap, InputMode.Normal, compact, actions));
    }

    [Fact]
    public void GivenTheFourPaneActions_WhenLabellingCompactly_ThenTheyShareOneCtrl()
    {
        var label = ArrowKeys.Label(
            _keymap,
            InputMode.Normal,
            compact: true,
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusDown,
            ActionIds.PaneFocusUp,
            ActionIds.PaneFocusRight);

        Assert.Equal("Ctrl-hjkl/←↓↑→", label);
    }

    [Fact]
    public void GivenAKeymapWithoutTheArrow_WhenLabelling_ThenOnlyTheLetterShows()
    {
        var keymap = new KeymapTable([new KeyBinding(InputMode.Normal, "j", ActionIds.NavigateDown)]);

        var label = ArrowKeys.Label(keymap, InputMode.Normal, false, ActionIds.NavigateDown, ActionIds.NavigateUp);

        Assert.Equal("j", label);
    }

    [Fact]
    public void GivenThePendingCtrlW_WhenBuildingWhichKey_ThenEachPaneKeyIsOneRowWithItsArrow()
    {
        var rows = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Ctrl-w")
            .Where(row => !row.IsHeader && !row.IsBlank);
        var keys = rows.Select(row => row.Key).ToList();

        Assert.Contains("h/←", keys);
        Assert.Contains("j/↓", keys);
        Assert.DoesNotContain(keys, key => key.Contains("Left", StringComparison.Ordinal));
    }
}
