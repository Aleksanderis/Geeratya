using Geeratya.Core.Boards;
using Geeratya.Core.CommandPalette;
using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;
using Geeratya.Core.Sources;
using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// The quick picker of the swimlane grouping (<c>view.swimlane-field</c>, <c>:lanes</c>, #1115): a short fixed list of
/// groupings, plus <c>queries</c> when the board has query lanes (#1134). The key opens the command palette on the
/// rows below, the command takes the choice as an argument. The choice belongs to the tab. Pure.
/// </summary>
public static class LanePicker
{
    /// <summary>What the palette is filtered by when the picker opens: the prefix of every row title.</summary>
    public const string Prefix = "Lanes by:";

    private const string Usage = "Usage: :lanes [none|assignee|epic|labels|parent|components|versions|queries].";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    private static readonly IReadOnlyList<Choice> _choices =
    [
        new("none", "none", SwimlaneKind.None),
        new("assignee", "assignee", SwimlaneKind.Assignee),
        new("epic", "epic", SwimlaneKind.Epic),
        new("labels", "labels", SwimlaneKind.Labels),
        new("parent", "sub-task parent", SwimlaneKind.Parent),
        new("components", "components", SwimlaneKind.Components),
        new("versions", "fix versions", SwimlaneKind.FixVersions),
        new("queries", "queries", SwimlaneKind.Queries),
    ];

    /// <summary>
    /// <c>view.swimlane-field</c>: the palette with the picker rows. The board's query lanes are asked for the first
    /// time, and their row joins the list when they arrive. Refused on a tab that is not a board in the columns
    /// layout.
    /// </summary>
    public static ReduceResult Open(AppState state)
    {
        if (BoardTab(state) is not { } tab)
        {
            return Refused(state, BoardViewOptions.NoColumnsText);
        }

        var (asked, effects) = QueryLaneReducer.Ensure(state, tab);
        var opened = asked with
        {
            Mode = InputMode.Command,
            PaletteText = Prefix,
            PaletteBack = 0,
            PalettePick = PickList.First,
            Message = null,
        };

        return new ReduceResult(opened, effects);
    }

    /// <summary>The picker rows for the palette (empty unless the active tab is a board in the columns layout).</summary>
    public static IReadOnlyList<PaletteRow> Rows(AppState state)
    {
        if (BoardTab(state) is not { } tab)
        {
            return [];
        }

        var rows = new List<PaletteRow>();

        foreach (var choice in _choices)
        {
            if (choice.Kind == SwimlaneKind.Queries && tab.QueryLanes is not { Offered: true })
            {
                continue;
            }

            var current = tab.Swimlane == choice.Kind ? " (current)" : string.Empty;

            rows.Add(Row(choice.Word, $"{choice.Title}{current}"));
        }

        return rows;
    }

    /// <summary>
    /// <c>:lanes</c>: without an argument says what the lanes are grouped by; a word of the list chooses the
    /// grouping.
    /// </summary>
    public static ReduceResult Command(AppState state, string argument)
    {
        if (BoardTab(state) is not { } tab)
        {
            return Refused(state, BoardViewOptions.NoColumnsText);
        }

        if (argument.Length == 0)
        {
            return Refused(state, $"Lanes by {Swimlanes.Label(tab.Swimlane)}. {Usage}");
        }

        var choice = _choices.FirstOrDefault(
            candidate => string.Equals(candidate.Word, argument, StringComparison.OrdinalIgnoreCase));

        if (choice is null)
        {
            return Refused(state, $"No grouping \"{argument}\". {Usage}");
        }

        if (choice.Kind == SwimlaneKind.Queries && tab.QueryLanes is { Phase: QueryLanePhase.Loaded, Offered: false })
        {
            return Refused(state, QueryLaneReducer.NoQueryLanesText);
        }

        // A failed read is tried again: the command asks for the lanes, which the grouping then reads.
        var retried = choice.Kind == SwimlaneKind.Queries && tab.QueryLanes is { Phase: QueryLanePhase.Failed }
            ? tab with { QueryLanes = null }
            : tab;

        return BoardViewOptions.Group(state, retried, choice.Kind);
    }

    private static PaletteRow Row(string word, string text)
    {
        return new PaletteRow(
            PaletteRowKind.Command,
            $"{PaletteCommands.Lanes} {word}",
            $"{Prefix} {text}",
            string.Empty);
    }

    private static TabState? BoardTab(AppState state)
    {
        var tab = state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;

        if (tab is not { Definition.Layout: ViewLayout.Columns, Detail.Count: 0 })
        {
            return null;
        }

        return tab.Definition.Source.IsBoardBased() ? tab : null;
    }

    private static ReduceResult Refused(AppState state, string text)
    {
        return new ReduceResult(state with { Message = text }, _noEffects);
    }

    private sealed record Choice(string Word, string Title, SwimlaneKind Kind);
}
