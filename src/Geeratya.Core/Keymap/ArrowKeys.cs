namespace Geeratya.Core.Keymap;

/// <summary>
/// The arrow twins of <c>h j k l</c> (<c>docs/internal/ux-keymap.md</c>, "Arrow keys"): bare, with <c>Ctrl-</c> and
/// at the end of a <c>Ctrl-w</c> chord. Hints, the help and which-key name both as one entry (<c>j/k/↓/↑</c>,
/// <c>Ctrl-hjkl/←↓↑→</c>), the arrow only where the keymap really binds it to the same action. Leader
/// (<c>&lt;space&gt;</c>) sequences are mnemonics and have no twins. Pure.
/// </summary>
public static class ArrowKeys
{
    private const string CtrlPrefix = "Ctrl-";

    /// <summary>The arrow spelling of a binding whose last key is <c>h j k l</c>, else null.</summary>
    public static string? TwinOf(string keys)
    {
        if (keys.StartsWith(KeyNotation.Space, StringComparison.Ordinal))
        {
            return null;
        }

        var start = keys.LastIndexOf(' ') + 1;

        if (keys[start..].StartsWith(CtrlPrefix, StringComparison.Ordinal))
        {
            start += CtrlPrefix.Length;
        }

        var name = keys[start..] switch
        {
            "h" => "Left",
            "j" => "Down",
            "k" => "Up",
            "l" => "Right",
            _ => null,
        };

        return name is null ? null : $"{keys[..start]}{name}";
    }

    /// <summary>
    /// The key text of one hint for <paramref name="actions"/> (those with a key in <paramref name="mode"/>), null
    /// when none has one. Keys that differ only in the letter share their prefix (<c>Ctrl-j/k/↓/↑</c>); with
    /// <paramref name="compact"/> the letters and arrows run together (<c>Ctrl-hjkl/←↓↑→</c>).
    /// </summary>
    public static string? Label(KeymapTable keymap, InputMode mode, bool compact, params string[] actions)
    {
        var bound = actions
            .Select(action => (Action: action, Keys: keymap.FindKeys(mode, action)))
            .Where(static entry => entry.Keys is not null)
            .Select(entry => (Keys: entry.Keys!, Arrow: ArrowOf(keymap, mode, entry.Action, entry.Keys!)))
            .ToList();

        if (bound.Count == 0)
        {
            return null;
        }

        var prefix = bound[0].Keys[..^1];
        var shared = bound.Count > 1
            && bound.All(entry => entry.Arrow is not null && entry.Keys[..^1] == prefix);

        if (shared)
        {
            var separator = compact ? string.Empty : "/";
            var shown = KeyNotation.Display(bound[0].Keys)[..^1];
            var letters = string.Join(separator, bound.Select(static entry => entry.Keys[^1]));
            var arrows = string.Join(separator, bound.Select(static entry => entry.Arrow));

            return $"{shown}{letters}/{arrows}";
        }

        return string.Join('/', bound.Select(static entry => Merged(entry.Keys, entry.Arrow)));
    }

    /// <summary>The shown keys with their arrow twin, <c>j/↓</c>; <paramref name="arrow"/> null shows the keys alone.</summary>
    public static string Merged(string keys, string? arrow)
    {
        var shown = KeyNotation.Display(keys);

        return arrow is null ? shown : $"{shown}/{arrow}";
    }

    /// <summary>The arrow sign of <paramref name="keys"/>' twin, null when it has none.</summary>
    public static string? GlyphOf(string keys)
    {
        var twin = TwinOf(keys);

        if (twin is null)
        {
            return null;
        }

        return keys[^1] switch
        {
            'h' => "←",
            'j' => "↓",
            'k' => "↑",
            _ => "→",
        };
    }

    private static string? ArrowOf(KeymapTable keymap, InputMode mode, string action, string keys)
    {
        var twin = TwinOf(keys);
        var bound = twin is not null
            && keymap.Bindings.Any(
                binding => binding.Mode == mode && binding.Keys == twin && binding.Action == action);

        return bound ? GlyphOf(keys) : null;
    }
}
