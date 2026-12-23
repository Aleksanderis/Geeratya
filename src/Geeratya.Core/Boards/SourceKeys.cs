using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Boards;

/// <summary>
/// The keys of the issues of a source, built when first asked for and shared by every column and lane of one row list:
/// building it per column cost hundreds of milliseconds on a large board with many lanes.
/// </summary>
public sealed class SourceKeys(IReadOnlyList<IssueSummary> rows)
{
    private HashSet<string>? _keys;

    /// <summary>The issues the keys are of.</summary>
    public IReadOnlyList<IssueSummary> Rows { get; } = rows;

    /// <summary>Whether an issue of the source has <paramref name="key"/>.</summary>
    public bool Contains(string key)
    {
        _keys ??= new HashSet<string>(Rows.Select(static row => row.Key), StringComparer.Ordinal);

        return _keys.Contains(key);
    }
}
