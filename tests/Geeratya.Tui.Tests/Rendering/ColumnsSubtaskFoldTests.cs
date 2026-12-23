using Geeratya.App.Tests.Fakes;
using Geeratya.Core.Keymap;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>Sub-tasks that the board returns as cards, in their parent's column (#1172), on both project kinds.</summary>
[Trait("Os", "Independent")]
public class ColumnsSubtaskFoldTests
{
    private const int Width = 120;
    private const int Height = 36;
    private const int Rows = Height - 1 - 2 - 2 - 1;

    private static readonly KeymapTable _keymap = DefaultKeymap.Load();
    private static readonly AppReducer _reducer = new(_keymap);

    [Theory]
    [InlineData("gcm", "GCM-10")]
    [InlineData("gtm", "GTM-11")]
    public async Task GivenSubtaskCardsInTheParentColumn_WhenDrawing_ThenTheyAreFoldedAndStillCounted(
        string kind,
        string parent)
    {
        var apart = await OpenAsync(kind, parent, false);
        var state = await OpenAsync(kind, parent, true);
        var subtasks = SubtasksOf(state, parent);

        var text = Frame(state);

        Assert.Contains("▸1/2", text, StringComparison.Ordinal);
        Assert.DoesNotContain(Keys(state), subtasks.Contains);
        Assert.Equal(Cards(apart), Cards(state));
    }

    [Theory]
    [InlineData("gcm", "GCM-10")]
    [InlineData("gtm", "GTM-11")]
    public async Task GivenFoldedSubtaskCards_WhenTogglingTwiceFromASubtask_ThenTheyShowAndFoldWithTheCursorOnTheParent(
        string kind,
        string parent)
    {
        var state = await OpenAsync(kind, parent, true);
        var subtasks = SubtasksOf(state, parent);

        var opened = Press(state, "z", "a");
        var onSubtask = Press(opened, "j");
        var closed = Press(onSubtask, "z", "a");

        Assert.All(subtasks, key => Assert.Contains(key, Keys(opened)));
        Assert.Contains("▾1/2", Frame(opened), StringComparison.Ordinal);
        Assert.Contains(ColumnsNavigation.SelectedIssue(Active(onSubtask))!.Key, subtasks);
        Assert.Equal(parent, ColumnsNavigation.SelectedIssue(Active(closed))?.Key);
        Assert.DoesNotContain(Keys(closed), subtasks.Contains);
    }

    [Theory]
    [InlineData("gcm", "GCM-10")]
    [InlineData("gtm", "GTM-11")]
    public async Task GivenAMarkedSubtaskCard_WhenFolding_ThenItsMarkGoes(string kind, string parent)
    {
        var opened = Press(await OpenAsync(kind, parent, true), "z", "a", "j");
        var marked = Press(opened, "Alt-m", "k");

        var closed = Press(marked, "z", "a");

        Assert.NotEmpty(Active(marked).Marks);
        Assert.Empty(Active(closed).Marks);
    }

    [Theory]
    [InlineData("gcm", "GCM-10")]
    [InlineData("gtm", "GTM-11")]
    public async Task GivenSubtasksWithCardsInOtherColumns_WhenToggling_ThenThereIsNoFoldMarkAndTheStatusSaysWhy(
        string kind,
        string parent)
    {
        var state = await OpenAsync(kind, parent, false);

        var result = Press(state, "z", "a");

        Assert.DoesNotContain("▸1/2", Frame(state), StringComparison.Ordinal);
        Assert.Empty(Active(result).ExpandedSubtasks);
        Assert.Contains("cards of their own", result.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("gcm", "GCM-10")]
    [InlineData("gtm", "GTM-11")]
    public async Task GivenAFoldedSubtask_WhenFlashJumpingToItsKey_ThenItUnfoldsAndIsSelected(string kind, string parent)
    {
        var state = await OpenAsync(kind, parent, true);
        var wanted = SubtasksOf(state, parent)[0];

        var typed = wanted.Aggregate(Press(state, "Space", "j"), (current, letter) => Press(current, $"{letter}"));
        var jumped = Press(typed, "Enter");

        Assert.Equal(wanted, ColumnsNavigation.SelectedIssue(Active(jumped))?.Key);
        Assert.Contains(parent, Active(jumped).ExpandedSubtasks);
    }

    private static async Task<AppState> OpenAsync(string kind, string parent, bool together)
    {
        var state = await BoardStateFixtures.WithSubtasksAsync(kind, false, Rows, Width);

        if (together)
        {
            state = InParentColumn(state, parent);
        }

        return Select(state, parent);
    }

    // The recorded sub-tasks sit in other columns: move their cards into the parent's status.
    private static AppState InParentColumn(AppState state, string parent)
    {
        var tab = Active(state);
        var status = tab.Rows.First(row => row.Key == parent).Status;
        var subtasks = SubtasksOf(state, parent);
        var rows = tab.Rows.Select(row => subtasks.Contains(row.Key) ? row with { Status = status } : row).ToArray();
        var tabs = state.Session.Tabs.Select(each => each.Id == tab.Id ? tab with { Rows = rows } : each).ToArray();

        return state with { Session = state.Session with { Tabs = tabs } };
    }

    private static AppState Select(AppState state, string key)
    {
        var current = Press(state, "0");

        for (var column = 0; column < ColumnsNavigation.ColumnsOf(Active(state)).Count; column++)
        {
            var top = Press(current, "g", "g");

            for (var step = 0; step < 30; step++)
            {
                if (ColumnsNavigation.SelectedIssue(Active(top))?.Key == key)
                {
                    return top;
                }

                top = Press(top, "j");
            }

            current = Press(current, "l");
        }

        throw new InvalidOperationException($"{key} is not on the board.");
    }

    private static AppState Press(AppState state, params string[] keys)
    {
        return keys.Aggregate(state, (current, key) => _reducer.Reduce(current, new KeyPressed(key)).State);
    }

    private static string Frame(AppState state)
    {
        return string.Join('\n', FrameBuilder.Build(state, Width, Height, _keymap));
    }

    private static TabState Active(AppState state)
    {
        return state.Session.Tabs.First(tab => tab.Id == state.Session.Active);
    }

    private static List<string> SubtasksOf(AppState state, string parent)
    {
        return [.. Active(state).Rows.First(row => row.Key == parent).Subtasks.Select(stub => stub.Key)];
    }

    private static List<string> Keys(AppState state)
    {
        return [.. ColumnsNavigation.ColumnsOf(Active(state)).SelectMany(column => column.Rows).Select(row => row.Key)];
    }

    private static int Cards(AppState state)
    {
        return ColumnsNavigation.ColumnsOf(Active(state)).Sum(column => column.Rows.Count + column.FoldedCards);
    }
}
