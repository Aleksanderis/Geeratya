using Geeratya.Core.Boards;
using Geeratya.Core.CommandPalette;
using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;
using Geeratya.Core.Sources;
using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// The quick picker of the swimlane grouping (<c>view.swimlane-field</c>, <c>:lanes</c>, #1115): every grouping of the
/// cycle plus the site's custom select-type fields. The key opens the command palette on the rows below, the command
/// takes the choice as an argument. The fields come from the site's field list (one request per connection, read the
/// first time the picker opens), never per card. The choice belongs to the tab. Pure.
/// </summary>
public static class LaneFieldPicker
{
    /// <summary>What the palette is filtered by when the picker opens: the prefix of every row title.</summary>
    public const string Prefix = "Lanes by:";

    public const string LoadingText = "Reading the site's fields...";
    public const string LoadingCommandText = "Reading the site's fields: run the command again in a moment.";

    /// <summary>The note about the board's own lanes, which Jira keeps in a private endpoint.</summary>
    public const string QueriesText =
        "Lanes by query are not read: the agile API does not expose them, so lanes are Geeratya's own grouping.";

    private const string Usage = "Usage: :lanes [none|assignee|epic|labels|parent|components|versions|<field>].";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    private static readonly IReadOnlyList<Choice> _builtIn =
    [
        new("none", "none", SwimlaneKind.None),
        new("assignee", "assignee", SwimlaneKind.Assignee),
        new("epic", "epic", SwimlaneKind.Epic),
        new("labels", "labels", SwimlaneKind.Labels),
        new("parent", "sub-task parent", SwimlaneKind.Parent),
        new("components", "components", SwimlaneKind.Components),
        new("versions", "fix versions", SwimlaneKind.FixVersions),
    ];

    /// <summary>
    /// <c>view.swimlane-field</c>: the palette with the picker rows; the first time it asks for the site's fields and
    /// opens when they arrive. Refused on a tab that is not a board in the columns layout.
    /// </summary>
    public static ReduceResult Open(AppState state)
    {
        if (BoardTab(state) is not { } tab)
        {
            return Refused(state, BoardViewOptions.NoColumnsText);
        }

        if (!tab.LaneFieldsKnown)
        {
            return Load(state, tab, true, LoadingText);
        }

        var opened = state with
        {
            Mode = InputMode.Command,
            PaletteText = Prefix,
            PaletteBack = 0,
            PalettePick = PickList.First,
        };

        return new ReduceResult(opened with { Message = QueriesText }, _noEffects);
    }

    /// <summary>
    /// The picker rows for the palette (empty unless the active tab is a board in the columns layout). A field row
    /// carries the field id, so two fields of one name stay apart.
    /// </summary>
    public static IReadOnlyList<PaletteRow> Rows(AppState state)
    {
        if (BoardTab(state) is not { } tab)
        {
            return [];
        }

        var rows = new List<PaletteRow>();

        foreach (var choice in _builtIn)
        {
            var current = tab.Swimlane == choice.Kind ? " (current)" : string.Empty;

            rows.Add(Row(choice.Word, $"{choice.Title}{current}"));
        }

        foreach (var field in tab.LaneFields)
        {
            var isCurrent = tab.Swimlane == SwimlaneKind.Field && tab.SwimlaneField?.Id == field.Id;

            rows.Add(Row(field.Id, $"{field.Name}{(isCurrent ? " (current)" : string.Empty)}"));
        }

        return rows;
    }

    /// <summary>
    /// <c>:lanes</c>: without an argument says what the lanes are grouped by; a word of the cycle, or the name of a
    /// custom field of the site, chooses the grouping (a field the rows were not loaded with loads the board again).
    /// </summary>
    public static ReduceResult Command(AppState state, string argument)
    {
        if (BoardTab(state) is not { } tab)
        {
            return Refused(state, BoardViewOptions.NoColumnsText);
        }

        if (argument.Length == 0)
        {
            var label = Swimlanes.Label(tab.Swimlane, tab.SwimlaneField?.Name);

            return Refused(state, $"Lanes by {label}. {Usage} {QueriesText}");
        }

        // A field id (what the picker rows carry) wins, so a field named like a grouping stays reachable.
        var byId = tab.LaneFields.FirstOrDefault(candidate => Same(candidate.Id, argument));

        if (byId is not null)
        {
            return BoardViewOptions.Group(state, tab, SwimlaneKind.Field, byId);
        }

        if (_builtIn.FirstOrDefault(choice => Same(choice.Word, argument)) is { } builtIn)
        {
            return BoardViewOptions.Group(state, tab, builtIn.Kind, null);
        }

        if (!tab.LaneFieldsKnown)
        {
            return Load(state, tab, false, LoadingCommandText);
        }

        var field = tab.LaneFields.FirstOrDefault(candidate => Same(candidate.Name, argument));

        return field is null
            ? Refused(state, $"No grouping \"{argument}\". {Usage}")
            : BoardViewOptions.Group(state, tab, SwimlaneKind.Field, field);
    }

    /// <summary>
    /// The site's fields arrived: kept in the tab; with <see cref="LaneFieldsLoaded.Apply"/> the picker opens on the
    /// active tab. A failed lookup says so and leaves the picker closed.
    /// </summary>
    internal static AppState Arrived(AppState state, LaneFieldsLoaded loaded)
    {
        if (ViewReducer.Find(state.Session.Tabs, loaded.Tab) is not { } tab)
        {
            return state;
        }

        if (loaded.Failure is not null)
        {
            return state with { Message = loaded.Failure, MessageSeverity = StatusSeverity.Warning };
        }

        var stored = ViewReducer.Replace(state, tab with { LaneFields = loaded.Fields, LaneFieldsKnown = true });

        // A late reply never replaces a prompt or dialog the user has opened meanwhile.
        var opens = loaded.Apply && state.Session.Active == tab.Id && state.Mode == InputMode.Normal;

        return opens ? Open(stored).State : stored;
    }

    private static ReduceResult Load(AppState state, TabState tab, bool apply, string text)
    {
        return new ReduceResult(state with { Message = text }, [new LoadLaneFieldsEffect(tab.Id, apply)]);
    }

    private static bool Same(string left, string right)
    {
        return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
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
