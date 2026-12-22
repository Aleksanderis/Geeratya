using Geeratya.Core.Comments;
using Geeratya.Core.Forms;
using Geeratya.Core.Help;
using Geeratya.Core.Jump;
using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.Sources;
using Geeratya.Core.Views;

namespace Geeratya.Core.State;

public sealed partial class AppReducer
{
    /// <summary>
    /// A click on an overlay row: the row is chosen, then the key's handler runs (Enter takes it, Tab focuses a field,
    /// Ctrl-x removes a profile), so a click and a key end in the same state.
    /// </summary>
    private ReduceResult ReduceOverlayRow(AppState state, OverlayRowClicked clicked)
    {
        var cleared = state with { PendingKeys = string.Empty, Count = 0, Message = null };

        return clicked.Target switch
        {
            MouseTarget.PickerRow when cleared.Picker is { } picker
                => SourceReducer.Accept(cleared with { Picker = picker with { Selected = clicked.Index } }, clicked.At),
            MouseTarget.JumpRow when cleared.Jump is { } jump
                => JumpReducer.Accept(cleared with { Jump = jump with { Selected = clicked.Index } }),
            MouseTarget.SettingsCategory => SettingsScreenReducer.GoToCategory(cleared, clicked.Index),
            MouseTarget.SettingsRow => SettingsScreenReducer.Clicked(cleared, clicked.Index, clicked.Action),
            MouseTarget.SettingsChoice => SettingsScreenReducer.ChoiceClicked(cleared, clicked.Index),
            MouseTarget.ProfileRow when clicked.Action == ActionIds.ProfileRemove
                => ProfileReducer.RemoveHighlighted(cleared, clicked.Index),
            MouseTarget.ProfileRow => ProfileReducer.SwitchHighlighted(cleared, clicked.Index),
            MouseTarget.ProfileAddButton when cleared.ProfileList is not null => ProfileReducer.Add(cleared),
            MouseTarget.ProfileEditButton when cleared.ProfileList is not null
                => ProfileReducer.EditHighlighted(cleared),
            MouseTarget.ProfileTestButton when cleared.Form is not null => ProfileReducer.TestConnection(cleared),
            MouseTarget.ProfileSaveButton when cleared.Form is not null => ProfileReducer.Save(cleared),
            MouseTarget.ProfileCancelButton when cleared.Form is not null => Result(ToNormal(cleared)),
            MouseTarget.ProfileTokenFile when cleared.Form is not null
                => Result(ProfileReducer.ToggleTokenFile(cleared)),
            MouseTarget.FormField when cleared.Form is not null
                => Result(ProfileReducer.FocusField(cleared, clicked.Index)),
            MouseTarget.FormField or MouseTarget.FormChoice or MouseTarget.FormMoreFields
                => FormReducer.Clicked(cleared, clicked),
            MouseTarget.ContextMenu when cleared.ContextMenu is { } menu && clicked.Index < menu.Items.Count
                => RunMenuItem(cleared, menu.Items[clicked.Index], clicked.At),
            MouseTarget.EditorChoice => EditorSuggestions.Clicked(cleared, clicked.Index),
            MouseTarget.PaletteRow when state.Mode == InputMode.Command => ClickPaletteRow(cleared, clicked),
            MouseTarget.HelpPage when state.Mode == InputMode.Help => Result(HelpReducer.Show(cleared, clicked.Index)),
            MouseTarget.ConfirmYes when state.Mode == InputMode.Confirm => Confirmed(state, clicked.At),
            MouseTarget.ConfirmNo when state.Mode == InputMode.Confirm => DeclineConfirm(state),
            _ => Result(state),
        };
    }

    // A click or double-click on the text being edited: the comment editor or the focused text field of a form.
    private static ReduceResult PointedText(AppState state, TextPointed pointed)
    {
        var cleared = state with { PendingKeys = string.Empty, Count = 0, Message = null };

        return state.Editor is not null
            ? Result(CommentEditing.Pointed(cleared, pointed))
            : FormReducer.Pointed(cleared, pointed);
    }

    // A drag over the text being edited (see PointedText).
    private static ReduceResult DraggedText(AppState state, TextDragged dragged)
    {
        var cleared = state with { PendingKeys = string.Empty, Count = 0, Message = null };

        return state.Editor is not null
            ? Result(CommentEditing.Dragged(cleared, dragged))
            : FormReducer.Dragged(cleared, dragged);
    }

    /// <summary>
    /// A wheel notch over an overlay with a highlight: the highlight moves and nothing runs, so a stray scroll never
    /// opens or changes anything.
    /// </summary>
    private ReduceResult ReduceOverlayWheel(AppState state, OverlayWheeled wheeled)
    {
        var cleared = state with { PendingKeys = string.Empty, Count = 0, Message = null };

        return wheeled.Target switch
        {
            MouseTarget.PaletteRow when state.Mode == InputMode.Command => Result(MovePalette(cleared, wheeled.Rows)),
            MouseTarget.JumpRow => Result(JumpReducer.Move(cleared, wheeled.Rows)),
            MouseTarget.PickerRow => Result(SourceReducer.Move(cleared, wheeled.Rows)),
            MouseTarget.SettingsRow or MouseTarget.SettingsChoice
                => SettingsScreenReducer.Wheeled(cleared, wheeled.Rows),
            MouseTarget.ProfileRow => Result(ProfileReducer.MoveList(cleared, wheeled.Rows)),
            MouseTarget.FormChoice => FormReducer.Wheeled(cleared, wheeled.Rows),
            MouseTarget.EditorChoice => EditorSuggestions.Wheeled(cleared, wheeled.Rows),
            _ => Result(state),
        };
    }

    /// <summary>
    /// A click on the body: like an action it drops a half-typed chord, a count and the notice, then places the
    /// cursor and, when something was hit, runs the action that came with the gesture on it.
    /// </summary>
    private ReduceResult Pointed(AppState state, PointerPlaced placed)
    {
        var cleared = Unpended(state);

        if (ViewReducer.PlaceCursor(cleared, placed) is not { } placement)
        {
            return Result(cleared);
        }

        if (ViewReducer.IsDetailFrameClick(cleared, placed) || IsLaneClick(cleared, placed))
        {
            return placement;
        }

        if (placed.Then is not { } action)
        {
            if (ViewReducer.ClickTogglesDetailRow(cleared, placed))
            {
                return WithPlacement(placement, _toggleClick);
            }

            if (ViewReducer.ClickOpensDetailRow(cleared, placed))
            {
                return WithPlacement(placement, _openClick);
            }

            return IsSubtaskRowClick(cleared, placed) ? WithPlacement(placement, _subtaskClick) : placement;
        }

        // A mark needs a card under the pointer: a column header only moves the cursor there.
        if (action.Action == ActionIds.SelectionMark && !CardUnderPointer(cleared, placed))
        {
            return placement;
        }

        var acted = ReduceRequested(placement.State, action);

        return new ReduceResult(acted.State, [.. placement.Effects, .. acted.Effects]);
    }

    /// <summary>
    /// A wheel notch over the opened issue: the pane under the pointer takes the focus, then the notch scrolls it like
    /// the motion key does.
    /// </summary>
    private ReduceResult DetailWheel(AppState state, DetailWheeled wheeled)
    {
        var focused = ViewReducer.FocusUnderWheel(Unpended(state), wheeled.Column, wheeled.Row);

        return ReduceRequested(focused, wheeled.Action);
    }

    private ReduceResult WithPlacement(ReduceResult placement, ActionRequested action)
    {
        var acted = ReduceRequested(placement.State, action);

        return new ReduceResult(acted.State, [.. placement.Effects, .. acted.Effects]);
    }

    // A plain click on the sub-task row of a card toggles its list (mouse table: SubtaskRow), the same handler as z a.
    private static bool IsSubtaskRowClick(AppState before, PointerPlaced placed)
    {
        var tab = before.Session.Active is { } id ? ViewReducer.Find(before.Session.Tabs, id) : null;

        return tab is { Detail.Count: 0, Definition.Layout: ViewLayout.Columns }
            && ColumnsNavigation.IsSubtaskRowAt(tab, placed.Width, placed.Column, placed.Row);
    }

    // A click on a lane of the lane strip only shows that lane; no action (open, mark) runs on it.
    private static bool IsLaneClick(AppState before, PointerPlaced placed)
    {
        var tab = before.Session.Active is { } id ? ViewReducer.Find(before.Session.Tabs, id) : null;

        return tab is { Detail.Count: 0 }
            && (ColumnsNavigation.LaneAt(tab, placed.Width, placed.Column, placed.Row) is not null
                || ColumnsNavigation.IsLaneHeaderAt(tab, placed.Row));
    }

    private static bool CardUnderPointer(AppState before, PointerPlaced placed)
    {
        var tab = before.Session.Active is { } id ? ViewReducer.Find(before.Session.Tabs, id) : null;

        return tab is not { Detail.Count: 0, Definition.Layout: ViewLayout.Columns }
            || ColumnsNavigation.IsCardAt(tab, placed.Width, placed.Column, placed.Row);
    }

    private static AppState Unpended(AppState state)
    {
        if (state.PendingKeys.Length == 0 && state.Count == 0 && state.Message is null)
        {
            return state;
        }

        return state with { PendingKeys = string.Empty, Count = 0, Message = null };
    }
}
