using Geeratya.Core.Editing;
using Geeratya.Core.Keymap;
using Geeratya.Core.Panes;
using Geeratya.Core.State;
using Geeratya.Core.Suggestions;
using Geeratya.Core.Views;
using Geeratya.Jira.Writes.Models;

namespace Geeratya.Core.Forms;

/// <summary>
/// The form part of the reducer (<c>docs/internal/architecture.md</c>, "Where form state lives"): opens a form on a tab, fills
/// it from the metadata reply, edits the focused field, checks the form locally on submit and hands the changed
/// fields to the write pipeline. The form is open while the mode is Insert and the active tab holds one. Pure.
/// </summary>
public static partial class FormReducer
{
    private const string NoIssueText = "No issue selected: select a row or open an issue first";
    private const string NoPageText = "No issue page to open";
    private const string DetachedText = "Closed the form; the save continues";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary>True when the keys go to a form: Insert mode, no picker or profile form, the tab has one.</summary>
    public static bool IsOpen(AppState state)
    {
        return OpenForm(state) is not null;
    }

    /// <summary>The form that takes the keys, or null.</summary>
    public static FormState? OpenForm(AppState state)
    {
        if (state.Mode != InputMode.Insert || state.Picker is not null || state.Form is not null)
        {
            return null;
        }

        return ActiveTab(state)?.Form;
    }

    /// <summary>
    /// The form to draw: the one that takes the keys, or the one a discard question is asked over (the form stays
    /// visible so the answer is given with the text in view). Null when there is none.
    /// </summary>
    public static FormState? DrawnForm(AppState state)
    {
        if (OpenForm(state) is { } open)
        {
            return open;
        }

        var asking = state.Mode == InputMode.Confirm && state.Confirm?.ActionOnConfirm == DiscardPrompts.FormAction;

        return asking && state.Picker is null && state.Form is null ? ActiveTab(state)?.Form : null;
    }

    public static ReduceResult Reduce(AppState state, FormCommand command)
    {
        return command switch
        {
            OpenFormRequested { Target: AssignFormTarget assign } open => OpenAssign(state, open.Tab, assign),
            OpenFormRequested open => Open(state, open.Tab, open.Target),
            OpenCreateFormRequested create => CreateFormReducer.Open(state, create.Subtask),
            OpenChildFormRequested => CreateFormReducer.OpenChild(state),
            FormTypesLoaded types => CreateFormReducer.TypesLoaded(state, types),
            OpenLinkFormRequested => OpenLink(state),
            DiscardFormRequested discard => Discarded(state, discard.Tab),
            FormMetadataLoaded loaded => Loaded(state, loaded),
            FormMetadataFailed failed => Failed(state, failed),
            SuggestionsLoaded loaded => Suggested(state, loaded.Tab, SuggestionLoaded(loaded)),
            SuggestionsSlow slow => Suggested(state, slow.Tab, SuggestionSlow(slow)),
            SuggestionsFailed failed => Suggested(state, failed.Tab, SuggestionFailed(failed)),
            _ => new ReduceResult(state, _noEffects),
        };
    }

    /// <summary>A key while a form is open. Printable keys are text; only Esc, Enter and Ctrl- keys act.</summary>
    public static ReduceResult Key(AppState state, string key, DateTimeOffset at, KeymapTable keymap)
    {
        var tab = ActiveTab(state)!;
        var form = tab.Form!;
        var action = Unselected(form, keymap.Resolve(InputMode.Insert, string.Empty, key).Action);

        if (form.IsSaving)
        {
            return Saving(state, tab, action);
        }

        if (form.IsChoosingType)
        {
            // q closes a level like Esc where it is not text (docs/internal/ux.md, "Focus model and key style").
            var closing = key == NavigationLevels.CloseKey ? ActionIds.Cancel : action;

            return CreateFormReducer.ChoosingType(state, tab, form, closing);
        }

        if (form.Suggest is { } popup && Suggesting(state, tab, form, popup, action, at) is { } handled)
        {
            return Choosing(handled, tab.Id);
        }

        if (form.Navigating)
        {
            return Navigating(state, tab, form, key, action, at, keymap);
        }

        var result = action switch
        {
            ActionIds.Cancel when form.Navigable
                => Result(Replace(state, tab, form with { Navigating = true, Suggest = null }), tab.Id),
            ActionIds.Cancel => Cancel(state, tab, form),
            ActionIds.FormOpenAfter => Result(CreateFormReducer.ToggleOpenAfter(state, tab, form)),
            ActionIds.FormMoreFields => MoreFields(state, tab, form),
            ActionIds.FormSubmit => Submit(state, tab, form, at),
            ActionIds.FormOpenBrowser => OpenBrowser(state, form),
            ActionIds.FormFieldNext => Result(Replace(state, tab, form with { Focus = Step(form, 1) })),
            ActionIds.FormFieldPrevious => Result(Replace(state, tab, form with { Focus = Step(form, -1) })),
            ActionIds.FormNext => Enter(state, tab, form, at),
            ActionIds.FormBackspace => Edited(Edit(state, tab, form, FormEditor.Backspace), tab.Id),
            ActionIds.EditorCopy or ActionIds.EditorCut => CopySelection(state, tab, form, action == ActionIds.EditorCut),
            ActionIds.PickerPrevious or ActionIds.PickerNext when StepsFields(form, key)
                => Result(Replace(state, tab, form with { Focus = ChordStep(form, LinesOf(action, state)) })),
            ActionIds.PickerPrevious or ActionIds.PickerNext or ActionIds.EditorPageUp or ActionIds.EditorPageDown
                when InParagraph(form)
                => Result(Edit(state, tab, form, field => FormEditor.MoveLines(field, LinesOf(action, state)))),
            null => Edited(Typed(state, tab, form, KeyNotation.ToText(key)), tab.Id),
            _ when EditorActions.OperationOf(action, InParagraph(form)) is { } operation
                => Edited(Edit(state, tab, form, field => FormEditor.Apply(field, operation)), tab.Id),
            _ => Result(state),
        };

        var left = LeavesField(action) || (StepsFields(form, key) && !ReferenceEquals(result.State, state));

        return Choosing(left ? Unsuggested(result, tab.Id) : result, tab.Id);
    }

    // A select key in a field that does not select (a typed entry, a picker, up and down in a single line) is the
    // plain key it extends, so a popup or a picker still moves with Shift held.
    private static string? Unselected(FormState form, string? action)
    {
        var vertical = action is ActionIds.EditorSelectUp or ActionIds.EditorSelectDown;

        if (form.Fields.Count == 0 || form.Focus >= form.Fields.Count || form.Focus < 0)
        {
            return EditorActions.Unselected(action);
        }

        return FormEditor.Selects(form.Fields[form.Focus], vertical) ? action : EditorActions.Unselected(action);
    }

    // Copy puts the selected text of the focused field on the clipboard; cut also removes it.
    private static ReduceResult CopySelection(AppState state, TabState tab, FormState form, bool cut)
    {
        var field = form.Fields[Math.Clamp(form.Focus, 0, form.Fields.Count - 1)];
        var selected = FormEditor.SelectedText(field);

        if (selected.Length == 0)
        {
            return Result(state);
        }

        var next = cut ? Edit(state, tab, form, FormEditor.DeleteSelection) : state;

        return new ReduceResult(next, SelectionCopy.Effects(selected));
    }

    // A form of one field has nowhere to step to: there the chords stay the row keys of its paragraph.
    private static bool StepsFields(FormState form, string key)
    {
        return FormShell.IsFieldChord(key) && !FormShell.HasOneField(form);
    }

    // As the chords do in the navigate state: the create form stops at its ends, the other forms wrap.
    private static int ChordStep(FormState form, int delta)
    {
        var next = Step(form, delta);
        var wrapped = delta > 0 ? next <= form.Focus : next >= form.Focus;

        return form.Target is CreateFormTarget && wrapped ? form.Focus : next;
    }

    // Up, Down, PageUp and PageDown move the caret between the lines of a paragraph field (the Description editor).
    private static bool InParagraph(FormState form)
    {
        return form.Fields.Count > 0
            && form.Fields[Math.Clamp(form.Focus, 0, form.Fields.Count - 1)].Kind == FormFieldKind.Paragraph;
    }

    private static int LinesOf(string action, AppState state)
    {
        var page = Math.Max(1, state.ViewportRows / 2);

        return action switch
        {
            ActionIds.PickerPrevious => -1,
            ActionIds.PickerNext => 1,
            ActionIds.EditorPageUp => -page,
            _ => page,
        };
    }

    // The navigate state of the edit form (#650): fields are stops, nothing is typed. Enter or i starts editing.
    private static ReduceResult Navigating(
        AppState state,
        TabState tab,
        FormState form,
        string key,
        string? action,
        DateTimeOffset at,
        KeymapTable keymap)
    {
        if (PaneChord(state, tab, form, key, at, keymap) is { } chord)
        {
            return chord;
        }

        if (key == NavigationLevels.CloseKey)
        {
            return Cancel(state, tab, form);
        }

        var motion = keymap.Resolve(InputMode.Normal, string.Empty, key).Action;

        if (form.Target is CreateFormTarget && CreateNavigating(state, tab, form, motion, action) is { } created)
        {
            return created;
        }

        // Pane focus first (decision 2026-11-04, "pane keys in forms"): with panes on the tab, Ctrl-h/j/k/l move
        // between panes. In a form of several fields Ctrl-j/k step the field instead (#1168).
        var stepsFields = action is ActionIds.PickerNext or ActionIds.PickerPrevious && !FormShell.HasOneField(form);

        if (!stepsFields && PaneActions.Apply(state, motion) is { } focused)
        {
            return Result(focused);
        }

        // Ctrl-Down and Ctrl-Up, unbound in Insert mode, reach here only as the pane motions (arrow twins of Ctrl-j/k).
        if (action == ActionIds.FormFieldNext
            || motion is ActionIds.NavigateDown or ActionIds.PaneFocusDown
            || action == ActionIds.PickerNext)
        {
            return Result(Replace(state, tab, form with { Focus = Step(form, 1) }));
        }

        if (action == ActionIds.FormFieldPrevious
            || motion is ActionIds.NavigateUp or ActionIds.PaneFocusUp
            || action == ActionIds.PickerPrevious)
        {
            return Result(Replace(state, tab, form with { Focus = Step(form, -1) }));
        }

        if (action == ActionIds.FormNext || key == "i")
        {
            return Choosing(Result(Replace(state, tab, form with { Navigating = false })), tab.Id);
        }

        return action switch
        {
            ActionIds.Cancel => Cancel(state, tab, form),
            ActionIds.FormSubmit => Submit(state, tab, form, at),
            ActionIds.FormOpenBrowser => OpenBrowser(state, form),
            _ => Result(state),
        };
    }

    // The Ctrl-w h/j/k/l fallback of the pane keys (decision 2026-11-04): in the navigate state, with panes on the tab,
    // Ctrl-w is held in PendingKeys and the next key resolves in Normal mode; any other second key drops the chord.
    // Null when the key is not part of a chord. The editing state never gets here, so Ctrl-w stays delete-word.
    // In the create form the second key steps the form's fields like Ctrl-h/j/k/l (#1071), whatever the view behind has.
    private static ReduceResult? PaneChord(
        AppState state,
        TabState tab,
        FormState form,
        string key,
        DateTimeOffset at,
        KeymapTable keymap)
    {
        var create = form.Target is CreateFormTarget;

        if (state.PendingKeys.Length > 0)
        {
            var cleared = state with { PendingKeys = string.Empty, PendingSince = null };
            var action = keymap.Resolve(InputMode.Normal, state.PendingKeys, key).Action;

            if (create)
            {
                var focus = CreatePanes.Move(form, action) ?? form.Focus;

                return Result(Replace(cleared, tab, form with { Focus = focus }));
            }

            return Result(PaneActions.Apply(cleared, action) ?? cleared);
        }

        var starts = key == "Ctrl-w"
            && (create || tab.Panes.HasPanes)
            && keymap.Resolve(InputMode.Normal, string.Empty, key).Kind == KeyResolutionKind.Prefix;

        return starts ? Result(state with { PendingKeys = key, PendingSince = at, Message = null }) : null;
    }

    // Ctrl-f: folding may move the focus off the field whose suggestion lookup is running, so that lookup stops.
    internal static ReduceResult MoreFields(AppState state, TabState tab, FormState form)
    {
        var toggled = CreatePanes.ToggleMore(form);
        var next = Replace(state, tab, toggled);

        return form.Suggest is not null && toggled.Suggest is null ? Result(next, tab.Id) : Result(next);
    }

    // The navigate state of the create form: one list of fields (CreatePanes.Move), Ctrl-f and Ctrl-g work here too.
    private static ReduceResult? CreateNavigating(
        AppState state,
        TabState tab,
        FormState form,
        string? motion,
        string? action)
    {
        if (action == ActionIds.FormMoreFields)
        {
            return MoreFields(state, tab, form);
        }

        if (action == ActionIds.FormOpenAfter)
        {
            return Result(CreateFormReducer.ToggleOpenAfter(state, tab, form));
        }

        if (CreatePanes.Move(form, motion) is not { } focus)
        {
            return null;
        }

        return focus == form.Focus ? Result(state) : Result(Replace(state, tab, form with { Focus = focus }));
    }

    /// <summary>Pasted text goes to the focused field (first line only).</summary>
    public static ReduceResult Paste(AppState state, string text)
    {
        var tab = ActiveTab(state)!;
        var form = tab.Form!;

        return form.IsSaving || form.Navigating || text.Length == 0
            ? Result(state)
            : Choosing(Edited(Typed(state, tab, form, text), tab.Id), tab.Id);
    }

    /// <summary>
    /// Called after a write command was reduced: when the operation behind a form's save has ended, the form closes
    /// on success, or unlocks with the errors mapped to its fields on failure. A write that is still running
    /// (verifying a lost reply) changes nothing.
    /// </summary>
    public static ReduceResult Settled(ReduceResult result, long operationId, bool applied, WriteError? error)
    {
        var state = result.State;

        if (state.Session.Operations.Any(operation => operation.Id == operationId))
        {
            return result;
        }

        var tab = state.Session.Tabs.FirstOrDefault(candidate => candidate.Form?.OperationId == operationId);

        if (tab is null)
        {
            return result;
        }

        if (applied)
        {
            return result with { State = Closed(state, tab) };
        }

        // Unlocked: the focused choice field shows its list again.
        return Choosing(result with { State = Unlocked(state, tab, error) }, tab.Id);
    }

    private static AppState Edit(AppState state, TabState tab, FormState form, Func<FormField, FormField> edit)
    {
        if (form.Fields.Count == 0 || form.Focus >= form.Fields.Count)
        {
            return state;
        }

        var before = form.Fields[form.Focus];
        var field = edit(before);

        // Formats are checked as they are typed (number, date); required fields and Jira's answer wait for the save.
        if (FormFieldKinds.HasFormat(field.Kind) && field.Value.Text != before.Value.Text)
        {
            field = field with { Error = FormValidation.FormatError(field) };
        }

        return Replace(
            state,
            tab,
            form with { Fields = WithField(form.Fields, form.Focus, field), TopError = null, TextTop = null });
    }

    private static AppState Typed(AppState state, TabState tab, FormState form, string? text)
    {
        return text is null ? state : Edit(state, tab, form, field => FormEditor.Type(field, text));
    }

    private static FormField[] WithField(IReadOnlyList<FormField> fields, int index, FormField field)
    {
        var copy = fields.ToArray();

        copy[index] = field;

        return copy;
    }

    /// <summary>The focus after moving <paramref name="delta"/> editable fields (0: the first editable one).</summary>
    private static int Step(FormState form, int delta)
    {
        var editable = Enumerable.Range(0, form.Fields.Count)
            .Where(index => form.Fields[index].IsEditable && !CreatePanes.IsFolded(form, index))
            .ToArray();

        if (editable.Length == 0)
        {
            return 0;
        }

        var position = Array.IndexOf(editable, form.Focus);

        if (delta == 0 || position < 0)
        {
            return editable[0];
        }

        return editable[(position + delta + editable.Length) % editable.Length];
    }

    private static int? NextEditable(FormState form, int from)
    {
        for (var index = from + 1; index < form.Fields.Count; index++)
        {
            if (form.Fields[index].IsEditable)
            {
                return index;
            }
        }

        return null;
    }

    // The tab is looked up again: the state may have changed since the caller read it (a write patched its rows).
    internal static AppState Replace(AppState state, TabState tab, FormState form)
    {
        var current = ViewReducer.Find(state.Session.Tabs, tab.Id) ?? tab;

        return ViewReducer.Replace(state, current with { Form = form });
    }

    internal static TabState? ActiveTab(AppState state)
    {
        return state.Session.Active is { } id ? ViewReducer.Find(state.Session.Tabs, id) : null;
    }

    internal static ReduceResult Say(AppState state, string message)
    {
        return new ReduceResult(state with { Message = message }, _noEffects);
    }

    internal static ReduceResult Result(AppState state)
    {
        return new ReduceResult(state, _noEffects);
    }

    // A result that also stops the lookup of the popup that was just closed.
    private static ReduceResult Result(AppState state, TabId cancelled)
    {
        return new ReduceResult(state, [new CancelSuggestionsEffect(cancelled)]);
    }
}
