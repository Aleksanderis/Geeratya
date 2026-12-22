namespace Geeratya.Core.Keymap;

/// <summary>
/// The rows of the which-key popup, from the keymap and the action titles (never hand-written). With fewer than
/// <see cref="GroupFrom"/> rows the list is flat. From there the plain actions come first in parts under a header row
/// (a blank row before every header but the first): the <see cref="HintGroups"/> heading of the action id (Status,
/// People, ...), else the id prefix when several actions share it (<c>rank.*</c>); lone actions go last under
/// "Other", then the <c>+noun (n)</c> groups under "More". Parts are alphabetical, so are the rows inside a part
/// (lowercase before uppercase). The headers are left out when nothing but one part exists. Pure.
/// </summary>
public static class WhichKeyBuilder
{
    /// <summary>The number of rows (actions and <c>+noun</c> groups) from which the popup groups under headings.</summary>
    public const int GroupFrom = 5;

    private const string GroupMarker = "+";
    private const string OtherHeader = "Other";
    private const string MoreHeader = "More";
    private const string NoActionsNoun = "keys";

    private static readonly char[] _wordSeparators = ['.', '-'];

    private sealed record Part(string Name, List<WhichKeyRow> Rows);

    private static readonly IComparer<WhichKeyRow> _rowOrder = Comparer<WhichKeyRow>.Create(CompareRows);

    public static IReadOnlyList<WhichKeyRow> Build(
        KeymapTable keymap,
        InputMode mode,
        string pending,
        CommandLevel level = CommandLevel.Advanced,
        ActionContext? context = null)
    {
        var plain = new List<(string Prefix, string? Heading, WhichKeyRow Row)>();
        var groups = new List<WhichKeyRow>();

        var nextKeys = keymap.NextKeys(mode, pending, level, context);
        // An arrow twin of an h j k l row (Ctrl-w Left) is named on that row (h/←), not listed again.
        var twins = nextKeys
            .Where(next => next.Action is not null)
            .Select(next => (Key: ArrowKeys.TwinOf($"{pending} {next.Key}"), next.Action))
            .Where(twin => nextKeys.Any(other => $"{pending} {other.Key}" == twin.Key && other.Action == twin.Action))
            .Select(twin => twin.Key)
            .ToHashSet();

        foreach (var next in nextKeys.Where(next => !twins.Contains($"{pending} {next.Key}")))
        {
            if (next.Action is null)
            {
                var noun = Noun(keymap, mode, $"{pending} {next.Key}", level, context);

                groups.Add(new WhichKeyRow(KeyNotation.Display(next.Key), $"{GroupMarker}{noun} ({next.Count})"));
            }
            else
            {
                var title = ActionCatalog.FindTitle(next.Action) ?? next.Action;

                var twin = ArrowKeys.TwinOf($"{pending} {next.Key}");
                var arrow = twin is not null && twins.Contains(twin) ? ArrowKeys.GlyphOf(next.Key) : null;
                var row = new WhichKeyRow(ArrowKeys.Merged(next.Key, arrow), title);

                plain.Add((PrefixOf(next.Action), HintGroups.Of(next.Action), row));
            }
        }

        var grouped = plain.Count + groups.Count >= GroupFrom;
        var parts = grouped
            ? PartsOf(plain)
            : [new Part(string.Empty, Sorted(plain.Select(entry => entry.Row)))];

        parts.Add(new Part(MoreHeader, Sorted(groups)));
        parts = [.. parts.Where(part => part.Rows.Count > 0)];

        var rows = new List<WhichKeyRow>();
        var headed = grouped && parts.Count > 1;

        foreach (var part in parts)
        {
            if (rows.Count > 0)
            {
                rows.Add(WhichKeyRow.Blank);
            }

            if (headed)
            {
                rows.Add(WhichKeyRow.Header(part.Name));
            }

            rows.AddRange(part.Rows);
        }

        return rows;
    }

    /// <summary>The header for the actions whose ids start with <paramref name="prefix"/>: <c>issue</c> gives <c>Issue</c>.</summary>
    public static string GroupTitle(string prefix)
    {
        return prefix.Length == 0 ? prefix : string.Concat(char.ToUpperInvariant(prefix[0]).ToString(), prefix.AsSpan(1));
    }

    /// <summary>The rows without the blank separators and headers, for a popup too short to show them.</summary>
    public static IReadOnlyList<WhichKeyRow> WithoutHeaders(IReadOnlyList<WhichKeyRow> rows)
    {
        return rows.Where(row => !row.IsBlank && !row.IsHeader).ToList();
    }

    /// <summary>
    /// The plain actions in parts: under the action's <see cref="HintGroups"/> heading, else its id prefix when two
    /// or more share it, the rest under "Other" (last). Parts alphabetical by heading.
    /// </summary>
    private static List<Part> PartsOf(List<(string Prefix, string? Heading, WhichKeyRow Row)> plain)
    {
        var prefixCount = plain
            .Where(entry => entry.Heading is null)
            .GroupBy(entry => entry.Prefix, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var named = plain
            .Select(entry => (Name: HeadingOf(entry.Prefix, entry.Heading, prefixCount), entry.Row))
            .ToList();
        var parts = named
            .Where(entry => entry.Name != OtherHeader)
            .GroupBy(entry => entry.Name, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new Part(group.Key, Sorted(group.Select(entry => entry.Row))))
            .ToList();
        var other = named.Where(entry => entry.Name == OtherHeader).Select(entry => entry.Row);

        parts.Add(new Part(OtherHeader, Sorted(other)));

        return parts;
    }

    private static string HeadingOf(string prefix, string? heading, Dictionary<string, int> prefixCount)
    {
        if (heading is not null)
        {
            return heading;
        }

        return prefixCount[prefix] > 1 ? GroupTitle(prefix) : OtherHeader;
    }

    /// <summary>The rows without the blank separators, for a popup too short to show them.</summary>
    public static IReadOnlyList<WhichKeyRow> WithoutBlanks(IReadOnlyList<WhichKeyRow> rows)
    {
        return rows.Where(row => !row.IsBlank).ToList();
    }

    private static List<WhichKeyRow> Sorted(IEnumerable<WhichKeyRow> rows)
    {
        var list = rows.ToList();

        list.Sort(_rowOrder);

        return list;
    }

    /// <summary>Alphabetical by label ignoring case; equal labels put the lowercase key first.</summary>
    private static int CompareRows(WhichKeyRow? left, WhichKeyRow? right)
    {
        var byLabel = string.Compare(left!.Label, right!.Label, StringComparison.OrdinalIgnoreCase);

        return byLabel != 0 ? byLabel : string.CompareOrdinal(right.Key, left.Key);
    }

    /// <summary>The part of an action id before its first dot.</summary>
    public static string PrefixOf(string action)
    {
        var dot = action.IndexOf('.');

        return dot < 0 ? action : action[..dot];
    }

    /// <summary>The noun of a group: the last whole word that every action id under it shares.</summary>
    private static string Noun(
        KeymapTable keymap,
        InputMode mode,
        string pending,
        CommandLevel level,
        ActionContext? context)
    {
        var actions = new List<string>();

        CollectActions(keymap, mode, pending, level, context, actions);

        if (actions.Count == 0)
        {
            return NoActionsNoun;
        }

        var shared = SharedWords(actions);
        var start = shared.LastIndexOfAny(_wordSeparators) + 1;
        var noun = shared.Length == 0 ? PrefixOf(actions[0]) : shared[start..];

        return noun;
    }

    private static void CollectActions(
        KeymapTable keymap,
        InputMode mode,
        string pending,
        CommandLevel level,
        ActionContext? context,
        List<string> actions)
    {
        foreach (var next in keymap.NextKeys(mode, pending, level, context))
        {
            if (next.Action is null)
            {
                CollectActions(keymap, mode, $"{pending} {next.Key}", level, context, actions);
            }
            else
            {
                actions.Add(next.Action);
            }
        }
    }

    /// <summary>
    /// The longest start that all <paramref name="actions"/> share, cut back to whole words and without the trailing
    /// separator: <c>sprint.move-issues</c> and <c>sprint.move-backlog</c> give <c>sprint.move</c>.
    /// </summary>
    private static string SharedWords(List<string> actions)
    {
        var length = actions[0].Length;

        foreach (var action in actions)
        {
            length = Math.Min(length, action.Length);

            for (var index = 0; index < length; index++)
            {
                if (action[index] != actions[0][index])
                {
                    length = index;
                    break;
                }
            }
        }

        var common = actions[0][..length];
        var wholeWords = actions.All(action => action.Length == length || _wordSeparators.Contains(action[length]));

        if (wholeWords)
        {
            return common;
        }

        var cut = common.LastIndexOfAny(_wordSeparators);

        return cut < 0 ? string.Empty : common[..cut];
    }
}
