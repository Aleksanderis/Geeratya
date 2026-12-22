using Geeratya.Core.Editing;
using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Platform.Secrets;

namespace Geeratya.Tui.Rendering;

/// <summary>
/// The add and edit profile form (<c>:profile add</c>, <c>Ctrl-a</c> and <c>Ctrl-e</c> in the profile list) as a
/// centred box: one labelled row per field with the focused one marked, the token masked (or "kept" when editing and
/// nothing is typed), a line for the validation note or the connection test result, clickable buttons and the keys.
/// Pure. When it does not fit the caller keeps the whole prompt in the status line.
/// </summary>
public static class ProfileFormOverlay
{
    /// <summary>How many fields the form has (name, site, account, token).</summary>
    public const int FieldCount = 4;

    private const string AddTitle = "Add profile";
    private static readonly ChipButton[] _buttons =
    [
        new(TestLabel, MouseTarget.ProfileTestButton),
        new(SaveLabel, MouseTarget.ProfileSaveButton),
        new(CancelLabel, MouseTarget.ProfileCancelButton),
    ];

    private const string EditTitle = "Edit profile";
    private const string TestLabel = "Test connection";
    private const string SaveLabel = "Save";
    private const string CancelLabel = "Cancel";
    private const string KeptText = "kept (type or paste to replace)";
    private const string EmptyText = "type or paste the API token";
    private const string TerminalPaste = "Ctrl-Shift-v";
    private const string TokenFileAdvice =
        "Keep it in a file (not encrypted, only you can read it): tick the box below, or set GEERATYA_TOKEN " +
        "(one profile only) and leave Token empty.";

    private const string TokenFileBox = "Keep the token in a file (not encrypted)";

    private const string FileTokenNote =
        "The token is in a file that is not encrypted; a new one replaces it there if it cannot be stored otherwise.";

    private const string TestingText = "Testing the connection...";

    private const string NoStoreAdvice =
        "Use GEERATYA_TOKEN instead (it works with one profile only): leave Token empty and save.";

    private const int MaxBoxWidth = 76;
    private const int MinBoxWidth = 34;
    private const int Margin = 4;
    private const int FieldRows = 3;

    // The top edge, the buttons, the key footer and the bottom edge.
    private const int FrameRows = 4;
    private const char MaskChar = '*';

    /// <summary>
    /// Draws the form over <paramref name="body"/> (exactly <paramref name="height"/> lines), or returns null when not
    /// even one field fits. <paramref name="token"/> is where the token of the edited profile comes from (null while
    /// unknown), <paramref name="storeProblem"/> why none can be stored, <paramref name="offersTokenFile"/> whether
    /// the token file can be ticked instead.
    /// </summary>
    public static IReadOnlyList<StyledLine>? Compose(
        IReadOnlyList<StyledLine> body,
        ProfileForm form,
        KeymapTable keymap,
        int width,
        int height,
        List<OverlayRegion>? regions = null,
        TokenSourceKind? token = null,
        string? storeProblem = null,
        bool offersTokenFile = false)
    {
        var boxWidth = Math.Min(width - Margin, MaxBoxWidth);

        if (boxWidth < MinBoxWidth)
        {
            return null;
        }

        var contentWidth = boxWidth - 2;
        // A token already in the file needs no box: saving keeps it there.
        var inFile = token == TokenSourceKind.TokenFile;
        var boxRows = offersTokenFile && !inFile ? 1 : 0;
        var notes = NoteLines(form, Advice(storeProblem, offersTokenFile, inFile), contentWidth);
        var help = HelpLine(keymap, storeProblem, contentWidth);
        var spare = height - FrameRows - FieldRows - boxRows;

        if (spare < 0)
        {
            return null;
        }

        // A short terminal loses the paste help first, then note rows; the focused field and the keys stay.
        var helpRows = help is not null && spare > notes.Count ? 1 : 0;
        var noteRows = Math.Min(notes.Count, spare);
        var area = Math.Min(FieldCount * FieldRows, height - FrameRows - noteRows - helpRows - boxRows);
        var fields = FieldLines(form, contentWidth - 2, token);
        var first = Math.Clamp((int)form.Field * FieldRows + FieldRows - area, 0, fields.Count - area);
        var title = form.IsEdit ? $"{EditTitle} · {form.EditingName}" : AddTitle;
        var lines = new List<StyledLine> { OverlayBox.Top(boxWidth, title) };

        for (var row = 0; row < area; row++)
        {
            var marker = OverlayBox.ScrollMarker(row, area, first, fields.Count);

            lines.Add(OverlayBox.Wall(fields[first + row], contentWidth, marker));
        }

        lines.AddRange(notes.Take(noteRows).Select(note => OverlayBox.Wall(note, contentWidth)));

        if (helpRows > 0)
        {
            lines.Add(OverlayBox.Wall(help!, contentWidth));
        }

        if (boxRows > 0)
        {
            lines.Add(OverlayBox.Wall(TokenFileLine(keymap, form), contentWidth));
        }

        lines.Add(OverlayBox.Wall(ChipButtons.Line(_buttons), contentWidth));
        lines.Add(OverlayBox.Wall(Footer(keymap, form, contentWidth), contentWidth));
        lines.Add(OverlayBox.Bottom(boxWidth));

        var top = Math.Max(0, (height - lines.Count) / 2);
        var left = (width - boxWidth) / 2;
        var result = OverlayBox.Backdrop(body);

        OverlayBox.Cover(regions, top, left, boxWidth, lines.Count);

        for (var index = 0; index < lines.Count; index++)
        {
            result[top + index] = OverlayBox.Over(result[top + index], lines[index], left, width);
        }

        if (regions is not null)
        {
            MarkFields(regions, top, left, boxWidth, first, area);
            var below = top + 1 + area + noteRows + helpRows;

            if (boxRows > 0)
            {
                var box = new OverlayRegion(MouseTarget.ProfileTokenFile, below, left + 1, boxWidth - 2, 1, 0);

                regions.Add(box);
            }

            ChipButtons.Mark(regions, below + boxRows, left + 2, _buttons);
        }

        return result;
    }

    /// <summary>
    /// The short status-line text while the box is drawn: the focused field, or its error as every form says it
    /// (<c>! Field: message</c>, as <see cref="FormOverlay.StatusText"/>).
    /// </summary>
    public static string StatusText(ProfileForm form)
    {
        if (form.Error is { } error)
        {
            return $"! {Label(form.Field)}: {error}";
        }

        return form.Navigating ? $"{Label(form.Field)}  {FormShell.NavigateNote}" : Label(form.Field);
    }

    /// <summary>The name of a field as the form and the status line show it.</summary>
    public static string Label(ProfileFormField field)
    {
        return field switch
        {
            ProfileFormField.Name => "Profile name",
            ProfileFormField.SiteUrl => "Site URL",
            ProfileFormField.Email => "Account email",
            _ => "API token (hidden)",
        };
    }

    private static string ShownOf(ProfileForm form, ProfileFormField field)
    {
        return field switch
        {
            ProfileFormField.Name => form.Name,
            ProfileFormField.SiteUrl => form.SiteUrl,
            ProfileFormField.Email => form.Email,
            _ => new string(MaskChar, form.Token.Length),
        };
    }

    // Every field is a box of the field forms (FieldBox), labelled and marked required by FieldLabels.
    private static List<StyledLine> FieldLines(ProfileForm form, int width, TokenSourceKind? token)
    {
        var lines = new List<StyledLine>(FieldCount * FieldRows);

        foreach (var field in Enum.GetValues<ProfileFormField>())
        {
            var focused = field == form.Field;
            var isToken = field == ProfileFormField.Token;
            var required = !isToken || (!form.IsEdit && token is null);
            var title = new StyledSpan(FieldLabels.With(Label(field), required), TextRole.Heading);
            var value = ValueLine(form, field, Panel.InnerWidth(width), token);
            var chip = isToken ? TokenChip(form, token) : null;

            lines.AddRange(FieldBox.Build([title], [value], width, focused, chip));
        }

        return lines;
    }

    // Whether a token is already stored, in the token box's edge.
    private static List<StyledSpan> TokenChip(ProfileForm form, TokenSourceKind? token)
    {
        var (text, role) = token switch
        {
            TokenSourceKind.SecretStore => ("stored", TextRole.StatusDone),
            TokenSourceKind.EnvironmentVariable => (TokenProvider.EnvironmentVariable, TextRole.Muted),
            TokenSourceKind.TokenFile => ("stored in a file", TextRole.StatusDone),
            TokenSourceKind.TokenFileUnreadable => ("token file unreadable", TextRole.Warning),
            TokenSourceKind.Unavailable => ("secret store unavailable", TextRole.Warning),
            TokenSourceKind.None => ("not stored", TextRole.Warning),
            _ when form.IsEdit => ("checking...", TextRole.Muted),
            _ => ("not stored yet", TextRole.Muted),
        };

        return [new StyledSpan(text, role)];
    }

    private static StyledLine ValueLine(ProfileForm form, ProfileFormField field, int width, TokenSourceKind? token)
    {
        var editing = field == form.Field && !form.Navigating;

        if (field == ProfileFormField.Token && form.Token.IsEmpty)
        {
            var missing = token is TokenSourceKind.None or TokenSourceKind.Unavailable
                or TokenSourceKind.TokenFileUnreadable;
            var kept = form.IsEdit && !missing;
            var placeholder = new StyledSpan(kept ? KeptText : EmptyText, TextRole.Muted);
            var caret = new StyledSpan(" ", TextRole.EditCaret);

            return new StyledLine(editing ? [caret, placeholder] : [placeholder]);
        }

        var prompt = PromptOf(form, field);

        if (!editing)
        {
            return StyledLine.Of(StatusBar.Tail(prompt.Text, width));
        }

        return new StyledLine([.. CaretText.Spans(prompt, width)]);
    }

    // The text of a field with its caret; the token is one mask character per letter with the caret in the same place.
    internal static TextBuffer PromptOf(ProfileForm form, ProfileFormField field)
    {
        if (field == ProfileFormField.Token)
        {
            var masked = new string(MaskChar, form.Token.Length);

            return TextBuffer.FromBack(masked, form.Token.ElementsAfter(form.Back));
        }

        var text = ShownOf(form, field);

        return field == form.Field ? TextBuffer.FromBack(text, form.Back) : TextBuffer.Of(text);
    }

    // What to say about where the token can go, or null when the secret store works.
    private static string? Advice(string? storeProblem, bool offersTokenFile, bool inFile)
    {
        if (inFile)
        {
            return FileTokenNote;
        }

        if (storeProblem is null)
        {
            return null;
        }

        var choice = offersTokenFile ? TokenFileAdvice : NoStoreAdvice;

        return $"The token cannot be stored here: {storeProblem}. {choice}";
    }

    // The box with its key beside it: the footer has no room for one more chip.
    private static StyledLine TokenFileLine(KeymapTable keymap, ProfileForm form)
    {
        var tick = form.KeepInFile ? "[x]" : "[ ]";
        var key = keymap.FindKeyLabel(InputMode.Insert, ActionIds.ProfileTokenFile);

        return new StyledLine(
        [
            new StyledSpan(tick, TextRole.Key),
            new StyledSpan($" {TokenFileBox}  ", TextRole.Body),
            new StyledSpan(key ?? string.Empty, TextRole.Key),
        ]);
    }

    // What needs saying under the fields: the error (wrapped as on every form), a test, else where the token can go,
    // said before one is typed.
    private static List<StyledLine> NoteLines(ProfileForm form, string? advice, int contentWidth)
    {
        if (form.Error is { } error)
        {
            return FormErrors.Lines(error, contentWidth - 1);
        }

        if (form.Testing)
        {
            return [StyledLine.Of(TestingText, TextRole.Loading)];
        }

        if (form.TestResult is { } result)
        {
            var role = form.TestFailed ? TextRole.Error : TextRole.StatusDone;

            return [.. ConfirmDialog.Wrap(result, contentWidth - 2).Select(row => StyledLine.Of(row, role))];
        }

        if (advice is null)
        {
            return [];
        }

        return [.. ConfirmDialog.Wrap(advice, contentWidth - 2).Select(row => StyledLine.Of(row, TextRole.Warning))];
    }

    // How to get the token in and keep it, the keys from the keymap.
    private static StyledLine? HelpLine(KeymapTable keymap, string? storeProblem, int contentWidth)
    {
        if (storeProblem is not null)
        {
            return null;
        }

        var key = keymap.FindKeyLabel(InputMode.Insert, ActionIds.EditorPaste);
        var paste = string.IsNullOrEmpty(key) ? TerminalPaste : $"{key}/{TerminalPaste}";
        var chips = new[]
        {
            new HintChip(paste, HintLabels.PasteToken),
            DialogFooter.Chip(keymap, InputMode.Insert, ActionIds.FormSubmit, HintLabels.Save),
        };

        return DialogFooter.Fitted(chips, contentWidth - 2);
    }

    private static void MarkFields(List<OverlayRegion> regions, int top, int left, int boxWidth, int first, int area)
    {
        var row = 0;

        while (row < area)
        {
            var index = (first + row) / FieldRows;
            var rows = Math.Min(area - row, (index + 1) * FieldRows - first - row);

            regions.Add(new OverlayRegion(MouseTarget.FormField, top + 1 + row, left + 1, boxWidth - 2, rows, index));
            row += rows;
        }
    }

    private static StyledLine Footer(KeymapTable keymap, ProfileForm form, int width)
    {
        return DialogFooter.Fitted(SurfaceHints.ProfileForm(keymap, form), width - 2);
    }
}
