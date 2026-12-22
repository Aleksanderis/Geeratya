using Geeratya.Core.Keymap;

namespace Geeratya.Core.State;

/// <summary>
/// The <c>editor.paste</c> key (<c>Ctrl-v</c>) of every text surface: asks the host for the clipboard and hands the
/// answer back only while nothing else was pressed or clicked since, so a late reply never lands in another field
/// (a token must not turn up in a field that shows it). Pure.
/// </summary>
public static class PasteRequests
{
    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary>Whether <paramref name="key"/> asks for a paste on the text surface that is open.</summary>
    public static bool IsAsked(AppState state, string key, KeymapTable keymap)
    {
        var mode = state.Mode == InputMode.Command ? InputMode.Command : InputMode.Insert;

        return HasTextSurface(state) && keymap.Resolve(mode, string.Empty, key).Action == ActionIds.EditorPaste;
    }

    public static ReduceResult Start(AppState state)
    {
        if (!HasTextSurface(state))
        {
            return new ReduceResult(state, _noEffects);
        }

        var ticket = state.Sequence + 1;
        var waiting = state with { Sequence = ticket, PasteTicket = ticket, PendingKeys = string.Empty, Count = 0 };

        return new ReduceResult(waiting, [new PasteClipboardEffect(ticket)]);
    }

    private static bool HasTextSurface(AppState state)
    {
        return state.Mode switch
        {
            InputMode.Command => true,
            InputMode.Help => state.HelpFiltering,
            InputMode.Insert => state is not ({ ContextMenu: not null } or { ProfileList: not null, Form: null }),
            _ => false,
        };
    }
}
