using Geeratya.Core.Editing;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>
/// The profile part of the reducer: the <c>:profile</c> commands and the add-profile form. Pure; the host runs
/// the effects (secret store, profile file) and answers with <see cref="ProfilesChanged"/> or
/// <see cref="ProfileOperationFailed"/>. Switching the active profile replaces the connection: views and caches
/// are scoped to the active profile and are dropped with it.
/// </summary>
public static partial class ProfileReducer
{
    public const string RemoveAction = ActionIds.ProfileRemove;
    public const string SwitchAction = "profile.switch";
    public const string DiscardAction = "profile.discard";

    private const string RemoveWarning = "This cannot be undone.";
    private const string AddVerb = "add";
    private const string ListVerb = "list";
    private const string SwitchVerb = "switch";
    private const string RemoveVerb = "remove";
    private const string CheckVerb = "check";
    private const string EditVerb = "edit";
    private const string BusyMessage = "Still saving the previous profile change; try again in a moment.";
    private const string Usage = "Usage: profile [list] | add | edit [name] | switch <name> | remove <name> | check";

    private const string TokenMissing = "The API token cannot be empty.";

    private const string TokenForChangedSite =
        "Type the token to test a changed site or account: the stored one is sent only to the saved site.";

    private static readonly IReadOnlyList<Effect> _noEffects = [];

    /// <summary>Runs <c>profile ...</c>; <paramref name="arguments"/> is the text after the word profile.</summary>
    public static ReduceResult Palette(AppState state, string arguments)
    {
        var text = arguments.Trim();
        var space = text.IndexOf(' ');
        var verb = space < 0 ? text : text[..space];
        var name = space < 0 ? string.Empty : text[(space + 1)..].Trim();

        if (state.ProfileBusy && verb is AddVerb or EditVerb or SwitchVerb or RemoveVerb)
        {
            return Plain(Say(state, BusyMessage));
        }

        if (verb is SwitchVerb or RemoveVerb && name.Length == 0)
        {
            return Plain(Say(state, Usage));
        }

        return verb switch
        {
            AddVerb => Add(state),
            EditVerb => Edit(state, name.Length == 0 ? state.Profiles.ActiveName : name),
            "" or ListVerb => OpenManager(state),
            SwitchVerb => Switch(state, name),
            RemoveVerb => AskRemove(state, name),
            CheckVerb => CheckConnection(state, announce: true),
            _ => Plain(Say(state, Usage)),
        };
    }

    /// <summary>Opens the form for a new profile (from the palette, the list or the start screen).</summary>
    public static ReduceResult Add(AppState state)
    {
        if (state.ProfileBusy)
        {
            return Plain(Say(state, BusyMessage));
        }

        var opened = state with
        {
            Mode = InputMode.Insert,
            PendingKeys = string.Empty,
            Form = ProfileForm.Start,
            Message = null,
        };

        return new ReduceResult(opened, [new CheckSecretStoreEffect()]);
    }

    /// <summary>Ctrl-e in the profile list: edits the highlighted profile.</summary>
    public static ReduceResult EditHighlighted(AppState state, int? row = null)
    {
        return Highlighted(state, row) is { } profile ? Edit(state, profile.Name) : Plain(state);
    }

    /// <summary>Opens the form of the named profile; the stored token is not read and stays hidden.</summary>
    public static ReduceResult Edit(AppState state, string? name)
    {
        if (state.ProfileBusy)
        {
            return Plain(Say(state, BusyMessage));
        }

        if (state.Profiles.Profiles.Count == 0)
        {
            return Plain(Say(state, List(state.Profiles)));
        }

        if (state.Profiles.Find(name) is not { } profile)
        {
            return Plain(Say(state, $"No profile named {name}. {List(state.Profiles)}"));
        }

        var form = ProfileForm.For(profile);
        var opened = state with { Mode = InputMode.Insert, PendingKeys = string.Empty, Form = form, Message = null };

        // The form says whether a token is stored and whether one can be.
        return new ReduceResult(opened, [.. TokenSourceEffects(opened), new CheckSecretStoreEffect()]);
    }

    /// <summary>
    /// Ticks or unticks "keep the token in a file", offered only where the secret store cannot be used. Nothing is
    /// written here; saving does it.
    /// </summary>
    public static AppState ToggleTokenFile(AppState state)
    {
        if (state.Form is not { } form || !OffersTokenFile(state, form))
        {
            return state;
        }

        return state with { Form = form with { KeepInFile = !form.KeepInFile, Error = null } };
    }

    /// <summary>Whether the form shows the token file choice.</summary>
    public static bool OffersTokenFile(AppState state, ProfileForm form)
    {
        return state.TokenFileOffered && (state.SecretStoreProblem is not null || form.KeepInFile);
    }

    /// <summary>Tab and Shift-Tab: moves the focus one field, wrapping around.</summary>
    public static AppState Focus(AppState state, int delta)
    {
        if (state.Form is not { } form)
        {
            return state;
        }

        var count = Enum.GetValues<ProfileFormField>().Length;
        var next = (ProfileFormField)(((int)form.Field + delta + count) % count);

        return state with { Form = Normalize(form) with { Field = next, Back = 0 } };
    }

    /// <summary>A click on a field: focuses it.</summary>
    public static AppState FocusField(AppState state, int index)
    {
        if (state.Form is not { } form || !Enum.IsDefined((ProfileFormField)index))
        {
            return state;
        }

        var focused = Normalize(form) with { Field = (ProfileFormField)index, Back = 0, Navigating = false };

        return state with { Form = focused };
    }

    /// <summary>
    /// Alt-t in the form: checks the typed site, account and token (or the stored one) without saving. The stored token
    /// is only sent to the saved site and account: a changed site or account needs a typed token.
    /// </summary>
    public static ReduceResult TestConnection(AppState state)
    {
        if (state.Form is not { } form || form.Testing)
        {
            return Plain(state);
        }

        var siteProblem = ValidateSite(form.SiteUrl);
        var emailProblem = ValidateEmail(form.Email.Trim());

        if (siteProblem is not null || emailProblem is not null)
        {
            var field = siteProblem is null ? ProfileFormField.Email : ProfileFormField.SiteUrl;

            return Plain(state with { Form = form with { Field = field, Back = 0, Error = siteProblem ?? emailProblem } });
        }

        var profile = new Profile(form.Name.Trim(), TryNormalizeSite(form.SiteUrl) ?? form.SiteUrl, form.Email.Trim());
        var original = form.EditingName is null ? null : state.Profiles.Find(form.EditingName);
        var trimmed = form.Token.Trimmed();
        var typed = trimmed.IsEmpty ? null : trimmed;
        var allowEnvironment = state.Profiles.Profiles.Count == 1;

        if (typed is null && original is null)
        {
            return Plain(state with { Form = form with { Field = ProfileFormField.Token, Back = 0, Error = TokenMissing } });
        }

        if (typed is null && original!.CredentialKey != profile.CredentialKey)
        {
            var asking = form with { Field = ProfileFormField.Token, Back = 0, Error = TokenForChangedSite };

            return Plain(state with { Form = asking });
        }

        var tested = form with { Testing = true, TestResult = null, TestFailed = false, Error = null };

        return new ReduceResult(
            state with { Form = tested },
            [new TestProfileEffect(profile, typed, original?.CredentialKey, allowEnvironment)]);
    }

    /// <summary>
    /// The answer of a connection test; dropped when the form is closed, was edited since (an edit ends the test) or
    /// now holds other values than the ones tested.
    /// </summary>
    public static ReduceResult Tested(AppState state, ProfileTested tested)
    {
        if (state.Form is not { Testing: true } form || !Matches(form, tested.Profile))
        {
            return Plain(state);
        }

        return Plain(state with
        {
            Form = form with { Testing = false, TestFailed = !tested.Succeeded, TestResult = tested.Message },
        });
    }

    /// <summary>Moves the highlight of the profile list one row (clamped).</summary>
    public static AppState MoveList(AppState state, int delta)
    {
        if (state.ProfileList is not { } list)
        {
            return state;
        }

        var pick = list.Pick.At(ClampedRow(state, list), state.Profiles.Profiles.Count)
            .Moved(delta, state.Profiles.Profiles.Count);

        return state with { ProfileList = list with { Pick = pick } };
    }

    /// <summary>Enter in the profile list: switches to the highlighted profile (as the palette command does).</summary>
    public static ReduceResult SwitchHighlighted(AppState state, int? row = null)
    {
        if (state.ProfileBusy)
        {
            return Plain(Say(state, BusyMessage));
        }

        if (Highlighted(state, row) is not { } profile)
        {
            return Plain(state);
        }

        // The active profile needs no switch: Enter on it leaves the manager.
        return state.Profiles.ActiveName == profile.Name ? Plain(Closed(state)) : Switch(Closed(state), profile.Name);
    }

    /// <summary>Ctrl-x in the profile list: asks to remove the highlighted profile (as the palette command does).</summary>
    public static ReduceResult RemoveHighlighted(AppState state, int? row = null)
    {
        if (state.ProfileBusy)
        {
            return Plain(Say(state, BusyMessage));
        }

        return Highlighted(state, row) is { } profile ? AskRemove(state, profile.Name) : Plain(state);
    }

    /// <summary>
    /// True when the open profile form differs from what it was opened with: any text in a new profile's fields or a
    /// typed token, or an edited name, site or email of an existing one.
    /// </summary>
    public static bool IsDirty(AppState state, ProfileForm form)
    {
        if (!form.Token.IsEmpty)
        {
            return true;
        }

        if (state.Profiles.Find(form.EditingName) is { } original)
        {
            return form.Name != original.Name || form.SiteUrl != original.SiteUrl || form.Email != original.Email;
        }

        return form.Name.Length > 0 || form.SiteUrl.Length > 0 || form.Email.Length > 0;
    }

    /// <summary>Closes the profile list and leaves Insert mode.</summary>
    public static AppState Closed(AppState state)
    {
        return state with { Mode = InputMode.Normal, ProfileList = null, PendingKeys = string.Empty };
    }

    /// <summary>
    /// Typed or pasted text goes in at the caret of the focused field. In the navigate state only a paste gets here
    /// (typed keys are motions), and it starts editing that field: a pasted token is never dropped silently.
    /// </summary>
    public static AppState Type(AppState state, string text)
    {
        if (text.Length == 0)
        {
            return state;
        }

        var editing = state.Form is { Navigating: true } ? StartEditing(state) : state;

        return Edit(editing, prompt => prompt.Insert(text));
    }

    public static AppState Backspace(AppState state)
    {
        return Apply(state, EditorOperation.Backspace);
    }

    /// <summary>An editing key (caret moves, deletes) in the focused field.</summary>
    public static AppState Apply(AppState state, EditorOperation operation)
    {
        return Edit(state, prompt => prompt.Apply(operation));
    }

    /// <summary>Runs one edit on the focused field; a changed text re-validates, a caret move keeps the notes.</summary>
    public static AppState Edit(AppState state, Func<TextBuffer, TextBuffer> change)
    {
        if (state.Form is not { } form)
        {
            return state;
        }

        var (edited, changed) = EditField(form, change);

        return changed ? Typed(state, edited) : state with { Form = edited };
    }
}
