using Geeratya.Core.Keymap;

namespace Geeratya.Core.Help;

/// <summary>
/// The first page of the help, the few keys needed to get around (<c>docs/internal/ux.md</c>, "Help"): short fixed
/// wording, the keys from the keymap. A row whose keys are unbound is left out, and so is a group without rows. Sized
/// to fit an 80x24 terminal without scrolling. Pure.
/// </summary>
internal static class HelpBasics
{
    /// <summary>The key column of this page: wide enough for <c>Ctrl-hjkl/←↓↑→</c>.</summary>
    public const int KeyWidth = 15;

    private static readonly (string Name, Row[] Rows)[] _groups =
    [
        ("Move and switch",
        [
            new("Move", ActionIds.NavigateDown, ActionIds.NavigateUp),
            new("Left and right", ActionIds.NavigateLeft, ActionIds.NavigateRight),
            new("Go to the top, bottom", ActionIds.NavigateTop, ActionIds.NavigateBottom),
            new("Open", ActionIds.ItemOpen),
            new("Back, close", ActionIds.Cancel, ActionIds.NavigateClose),
            new("Quit at the top", ActionIds.NavigateClose),

            new(
                "Switch pane",
                ActionIds.PaneFocusLeft,
                ActionIds.PaneFocusDown,
                ActionIds.PaneFocusUp,
                ActionIds.PaneFocusRight) { Compact = true },
            new("Next, previous tab", ActionIds.TabNext, ActionIds.TabPrevious),
        ]),
        ("Commands and help",
        [
            new("Command palette", ActionIds.PaletteOpen),
            new("Key menu") { Leader = true },
            new("Search", ActionIds.ViewSearch),
            new("Toggle this help", ActionIds.HelpToggle),
        ]),
    ];

    public static List<string> Lines(KeymapTable keymap, string filter)
    {
        var lines = new List<string>();

        foreach (var (name, rows) in _groups)
        {
            var shown = rows
                .Select(row => (Keys: KeysOf(keymap, row), row.Title))
                .Where(row => row.Keys is not null && Matches(filter, row.Keys, row.Title))
                .Select(row => $"  {row.Keys,-KeyWidth} {row.Title}")
                .ToList();

            if (shown.Count == 0)
            {
                continue;
            }

            if (lines.Count > 0)
            {
                lines.Add(string.Empty);
            }

            lines.Add(name);
            lines.AddRange(shown);
        }

        return lines;
    }

    private static string? KeysOf(KeymapTable keymap, Row row)
    {
        if (!row.Leader)
        {
            return ArrowKeys.Label(keymap, InputMode.Normal, row.Compact, row.Actions);
        }

        var leader = keymap.Bindings.Any(static binding => binding.Mode == InputMode.Normal
            && binding.Keys.StartsWith($"{KeyNotation.Space} ", StringComparison.Ordinal));

        return leader ? KeyNotation.Display(KeyNotation.Space) : null;
    }

    private static bool Matches(string filter, string keys, string title)
    {
        return filter.Length == 0
            || keys.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || title.Contains(filter, StringComparison.OrdinalIgnoreCase);
    }

    private sealed record Row(string Title, params string[] Actions)
    {
        public bool Compact { get; init; }

        /// <summary>The row of the <c>&lt;space&gt;</c> leader itself, which is a prefix and not an action.</summary>
        public bool Leader { get; init; }
    }
}
