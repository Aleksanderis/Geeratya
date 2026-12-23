using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;

namespace Geeratya.Core.State;

public static partial class ProfileReducer
{
    /// <summary>
    /// A field motion of the navigate state (<c>docs/internal/ux.md</c>): <c>Tab</c>/<c>Shift-Tab</c> wrap, <c>j</c>,
    /// <c>l</c>, <c>k</c>, <c>h</c>, their <c>Ctrl-</c> pane keys and the arrows stop at the ends, as in the create
    /// form. Null when the key is no motion. <c>Ctrl-j</c>/<c>Ctrl-k</c> while a field is edited step the same way.
    /// </summary>
    public static AppState? Stepped(AppState state, string? action, string? motion)
    {
        if (action is ActionIds.FormFieldNext or ActionIds.FormFieldPrevious)
        {
            return Focus(state, action == ActionIds.FormFieldNext ? 1 : -1);
        }

        var down = action == ActionIds.PickerNext || motion is ActionIds.NavigateDown or ActionIds.NavigateRight
            or ActionIds.PaneFocusDown or ActionIds.PaneFocusRight;
        var up = action == ActionIds.PickerPrevious || motion is ActionIds.NavigateUp or ActionIds.NavigateLeft
            or ActionIds.PaneFocusUp or ActionIds.PaneFocusLeft;

        if (state.Form is not { } form || (!down && !up))
        {
            return null;
        }

        var count = Enum.GetValues<ProfileFormField>().Length;
        var next = (ProfileFormField)ListCursor.Step((int)form.Field, down ? 1 : -1, count);

        return state with { Form = Normalize(form) with { Field = next, Back = 0 } };
    }

    /// <summary><c>Enter</c> or <c>i</c> in the navigate state: edits the focused field, the caret at its end.</summary>
    public static AppState StartEditing(AppState state)
    {
        return state.Form is { } form ? state with { Form = form with { Navigating = false, Back = 0 } } : state;
    }

    /// <summary><c>Esc</c> while a field is edited: back to the navigate state. Null when there is no such field.</summary>
    public static AppState? StopEditing(AppState state)
    {
        if (state.Mode != InputMode.Insert || state.Form is not { Navigating: false } form)
        {
            return null;
        }

        return state with { Form = Normalize(form) with { Navigating = true, Back = 0 } };
    }
}
