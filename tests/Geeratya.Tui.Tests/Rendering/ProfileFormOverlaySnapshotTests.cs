using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>
/// The add-profile prompt box at the three snapshot sizes, the status-line fallback and the masked token. To refresh
/// after an intended change run with <c>GEERATYA_UPDATE_SNAPSHOTS=1</c> and review the diff.
/// </summary>
[Trait("Os", "Independent")]
public class ProfileFormOverlaySnapshotTests
{
    private const string Token = "s3cr3t-token-value";

    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Theory]
    [InlineData(120, 36)]
    [InlineData(80, 24)]
    [InlineData(40, 10)]
    public void GivenTheTokenStep_WhenBuildingTheFrame_ThenItMatchesTheSnapshot(int width, int height)
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Token, null), width, height, _keymap);
        var actual = string.Join('\n', lines) + "\n";
        var expected = SnapshotFile.Expect($"profile-form-{width}x{height}.txt", actual);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(120, 36)]
    [InlineData(80, 24)]
    [InlineData(40, 10)]
    public void GivenTheTokenStep_WhenBuildingTheFrame_ThenTheTokenNeverAppearsInClearText(int width, int height)
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Token, null), width, height, _keymap);

        Assert.DoesNotContain(lines, line => line.Contains("s3cr3t", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("***", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAnError_WhenBuildingTheFrame_ThenTheBoxShowsIt()
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Name, "The name cannot be empty."), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("! The name cannot be empty.", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAnOpenBox_WhenBuildingTheFrame_ThenTheStatusLineKeepsOnlyTheStep()
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Email, null), 80, 24, _keymap);
        var status = lines[^1];

        Assert.Contains("INSERT  Account email", status, StringComparison.Ordinal);
        Assert.DoesNotContain("_", status, StringComparison.Ordinal);
        Assert.Contains(lines, line => line.Contains("Account", StringComparison.Ordinal) && line.Contains('│'));
    }

    [Theory]
    [InlineData(80, 6)]
    public void GivenATooSmallScreen_WhenBuildingTheFrame_ThenThePromptStaysInTheStatusLine(int width, int height)
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Token, null), width, height, _keymap);

        Assert.DoesNotContain(lines.Take(lines.Count - 1), line => line.Contains('┌'));
        Assert.Contains("[4/4]", lines[^1], StringComparison.Ordinal);
        Assert.Contains("***_", lines[^1], StringComparison.Ordinal);
        Assert.DoesNotContain(lines, line => line.Contains("s3cr3t", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenATooNarrowScreen_WhenBuildingTheFrame_ThenNothingIsBoxedAndTheTokenStaysHidden()
    {
        var lines = FrameBuilder.Build(Sample(ProfileFormField.Token, null), 20, 24, _keymap);

        Assert.DoesNotContain(lines, line => line.Contains('┌'));
        Assert.DoesNotContain(lines, line => line.Contains("s3cr3t", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false, "Esc stop editing")]
    [InlineData(true, "Enter edit")]
    public void GivenEachState_WhenBuildingTheFrame_ThenTheStatusHintSaysWhatTheKeysDo(bool navigating, string expected)
    {
        var sample = Sample(ProfileFormField.Token, null);
        var state = sample with { Form = sample.Form! with { Navigating = navigating } };

        var lines = FrameBuilder.Build(state, 100, 30, _keymap);

        var text = string.Join('\n', lines);

        Assert.Single(lines, line => line.Contains(expected, StringComparison.Ordinal));
        Assert.Single(lines, line => line.Contains("Ctrl-s save", StringComparison.Ordinal));
        Assert.Equal(1, text.Split("Ctrl-s save").Length - 1);
    }

    [Fact]
    public void GivenTheEditForm_WhenBuildingTheFrame_ThenItNamesTheProfileAndSaysTheTokenIsKept()
    {
        var lines = FrameBuilder.Build(Editing(), 80, 24, _keymap);
        var text = string.Join('\n', lines);

        Assert.Contains("Edit profile · work", text, StringComparison.Ordinal);
        Assert.Contains("kept (type or paste to replace)", text, StringComparison.Ordinal);
        Assert.Contains("https://work.atlassian.net", text, StringComparison.Ordinal);
        Assert.Contains("Ctrl-s save", text, StringComparison.Ordinal);
        Assert.Contains("Alt-t test", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenALongError_WhenBuildingTheFrame_ThenItWrapsAndTheButtonsMoveDownWithIt()
    {
        const string error = "Enter an https site address such as https://example.atlassian.net, with the scheme and no path.";

        var plain = Editing() with { Form = ProfileForm.Start with { Name = "work" } };
        var failing = Editing() with { Form = ProfileForm.Start with { Name = "work", Error = error } };

        var before = FrameBuilder.BuildStyled(plain, 60, 24, _keymap)!;
        var frame = FrameBuilder.BuildStyled(failing, 60, 24, _keymap)!;
        var save = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileSaveButton));
        var saveBefore = Assert.Single(RegionProbe.Rows(before, MouseTarget.ProfileSaveButton));

        Assert.Contains(frame.PlainLines(), static line => line.Contains("! Enter an https", StringComparison.Ordinal));
        Assert.True(save.Region.Top > saveBefore.Region.Top, "the button row follows the wrapped note");
        Assert.Contains("Save", save.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheSmallestBoxHeight_WhenAnErrorIsLong_ThenTheBoxKeepsItsRowsAndTheButtonsStayOnScreen()
    {
        const string error = "Enter an https site address such as https://example.atlassian.net, with the scheme and no path.";

        var state = Editing() with { Form = ProfileForm.Start with { Name = "work", Error = error } };

        var frame = FrameBuilder.BuildStyled(state, 60, 13, _keymap);

        Assert.NotNull(frame);

        var save = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileSaveButton));
        Assert.Contains("Save", save.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheForm_WhenClickingFieldsAndButtons_ThenTheyFocusTestSaveAndCancelLikeTheKeys()
    {
        var state = Editing();
        var frame = FrameBuilder.BuildStyled(state, 80, 24, _keymap)!;
        var fields = RegionProbe.Rows(frame, MouseTarget.FormField);
        var test = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileTestButton)).Region;
        var save = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileSaveButton)).Region;
        var cancel = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileCancelButton)).Region;

        var focused = RegionProbe.Click(state, frame, fields[2].Region, MouseGesture.Click)!;
        var tested = RegionProbe.Click(state, frame, test, MouseGesture.Click)!;
        var saved = RegionProbe.Click(state, frame, save, MouseGesture.Click)!;
        var cancelled = RegionProbe.Click(state, frame, cancel, MouseGesture.Click)!;

        Assert.Equal(4, fields.Count);
        Assert.Contains("Account", fields[2].Text, StringComparison.Ordinal);
        Assert.Equal(ProfileFormField.Email, focused.State.Form!.Field);
        Assert.IsType<TestProfileEffect>(Assert.Single(tested.Effects));
        Assert.IsType<UpdateProfileEffect>(Assert.Single(saved.Effects));
        Assert.Null(cancelled.State.Form);
    }

    [Theory]
    [InlineData(120, 36)]
    [InlineData(80, 24)]
    [InlineData(60, 16)]
    public void GivenNoUsableStore_WhenBuildingTheFrame_ThenTheBoxOffersTheFileAndAClickTicksIt(int width, int height)
    {
        var state = Editing() with { SecretStoreProblem = "no keyring answers", TokenFileOffered = true };

        var frame = FrameBuilder.BuildStyled(state, width, height, _keymap)!;
        var box = Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileTokenFile));
        var ticked = RegionProbe.Click(state, frame, box.Region, MouseGesture.Click)!.State;
        var after = FrameBuilder.Build(ticked, width, height, _keymap);

        Assert.Contains("[ ] Keep the token in a file (not encrypted)  Alt-k", box.Text, StringComparison.Ordinal);
        Assert.Contains(after, static line => line.Contains("[x] Keep the token", StringComparison.Ordinal));
        Assert.Single(RegionProbe.Rows(frame, MouseTarget.ProfileSaveButton));
    }

    [Fact]
    public void GivenAWorkingStore_WhenBuildingTheFrame_ThenNoFileIsOffered()
    {
        var state = Editing() with { TokenFileOffered = true };

        var frame = FrameBuilder.BuildStyled(state, 80, 24, _keymap)!;

        Assert.Empty(RegionProbe.Rows(frame, MouseTarget.ProfileTokenFile));
        Assert.DoesNotContain(frame.PlainLines(), static line => line.Contains("Alt-k", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenATokenInTheFile_WhenBuildingTheFrame_ThenTheBoxSaysSoInsteadOfOfferingIt()
    {
        var editing = Editing();
        var profile = editing.Profiles.Find(editing.Form!.EditingName)!;
        var sources = new Dictionary<string, TokenSourceKind> { [profile.CredentialKey] = TokenSourceKind.TokenFile };
        var state = editing with
        {
            TokenSources = sources,
            SecretStoreProblem = "no keyring answers",
            TokenFileOffered = true,
        };

        var frame = FrameBuilder.BuildStyled(state, 80, 24, _keymap)!;

        Assert.Empty(RegionProbe.Rows(frame, MouseTarget.ProfileTokenFile));
        Assert.Contains(frame.PlainLines(), static line => line.Contains("stored in a file", StringComparison.Ordinal));
        Assert.Contains(frame.PlainLines(), static line => line.Contains("not encrypted", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenATestResultAndANote_WhenBuildingTheFrame_ThenTheBoxShowsThem()
    {
        var failed = Editing() with { Form = Editing().Form! with { TestResult = "Failed: 401", TestFailed = true } };
        var running = Editing() with { Form = Editing().Form! with { Testing = true } };

        Assert.Contains(FrameBuilder.Build(failed, 80, 24, _keymap), line => line.Contains("Failed: 401"));
        Assert.Contains(FrameBuilder.Build(running, 80, 24, _keymap), line => line.Contains("Testing the connection"));
    }

    [Fact]
    public void GivenTheEditForm_WhenTheTokenSourceIsKnown_ThenTheTokenBoxSaysWhetherOneIsStored()
    {
        var editing = Editing();
        var key = editing.Profiles.Profiles[0].CredentialKey;
        var stored = editing with
        {
            TokenSources = new Dictionary<string, TokenSourceKind> { [key] = TokenSourceKind.SecretStore },
        };
        var missing = editing with
        {
            TokenSources = new Dictionary<string, TokenSourceKind> { [key] = TokenSourceKind.None },
        };

        Assert.Contains(FrameBuilder.Build(stored, 80, 24, _keymap), line => line.Contains(" stored ", StringComparison.Ordinal));
        var lines = FrameBuilder.Build(missing, 80, 24, _keymap);
        Assert.Contains(lines, line => line.Contains("not stored", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("type or paste the API token", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheForm_WhenBuildingTheFrame_ThenItSaysHowToPasteAndSave()
    {
        var lines = FrameBuilder.Build(Editing(), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("Ctrl-v/Ctrl-Shift-v paste token", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(80, 24)]
    [InlineData(120, 36)]
    public void GivenNoSecretStore_WhenBuildingTheFrame_ThenTheFormSaysSoBeforeATokenIsTyped(int width, int height)
    {
        var state = Editing() with { Form = ProfileForm.Start, SecretStoreProblem = "secret-tool is not installed" };

        var text = string.Join(' ', FrameBuilder.Build(state, width, height, _keymap));

        Assert.Contains("The token cannot be stored here: secret-tool is not installed.", text, StringComparison.Ordinal);
        Assert.Contains("GEERATYA_TOKEN", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(120, 36)]
    [InlineData(80, 24)]
    public void GivenTheCaretInsideTheToken_WhenBuildingTheFrame_ThenOnlyMaskCharactersAndTheCaretShow(int width, int height)
    {
        var form = ProfileForm.Start with { Field = ProfileFormField.Token, Token = new SecretText(Token), Back = 5 };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = form };
        var lines = FrameBuilder.Build(state, width, height, _keymap);
        var text = string.Join('\n', lines);

        Assert.DoesNotContain("s3cr3t", text, StringComparison.Ordinal);
        Assert.DoesNotContain("-token-", text, StringComparison.Ordinal);
        Assert.Contains("*************[*]****", CaretRow(state, width, height), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(80, 24)]
    [InlineData(40, 10)]
    public void GivenATokenTypedWithKeys_WhenMovingTheCaretLeft_ThenOnlyMaskAndCaretShow(int width, int height)
    {
        var reducer = new AppReducer(_keymap);
        var state = AppState.Initial with
        {
            Mode = InputMode.Insert,
            Form = ProfileForm.Start with { Field = ProfileFormField.Token },
        };

        foreach (var key in new[] { "q", "w", "e", "r", "t", "Left", "Left" })
        {
            state = reducer.Reduce(state, new KeyPressed(key)).State;
        }

        var text = string.Join('\n', FrameBuilder.Build(state, width, height, _keymap));

        Assert.DoesNotContain("qwert", text, StringComparison.Ordinal);

        Assert.Contains("***[*]*", CaretRow(state, width, height), StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheCaretInsideAName_WhenBuildingTheFrame_ThenTheCaretCellCoversTheCharacterUnderIt()
    {
        var form = ProfileForm.Start with { Name = "workdev", Back = 3 };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = form };

        Assert.Contains("work[d]ev", CaretRow(state, 80, 24), StringComparison.Ordinal);
    }

    // The row that holds the caret cell, as before[cell]after, so a test sees what the caret covers.
    private static string CaretRow(AppState state, int width, int height)
    {
        var frame = FrameBuilder.BuildStyled(state, width, height, _keymap)!;
        var line = frame.Body.First(row => row.Spans.Any(span => span.Role == TextRole.EditCaret));
        var text = string.Concat(line.Spans.Select(
            span => span.Role == TextRole.EditCaret ? $"[{span.Text}]" : span.Text));

        return text;
    }

    [Fact]
    public void GivenAnyTerminalSize_WhenBuildingTheEditFrame_ThenItNeverThrows()
    {
        for (var width = 0; width <= 40; width++)
        {
            for (var height = 0; height <= 14; height++)
            {
                FrameBuilder.BuildStyled(Editing(), width, height, _keymap);
            }
        }
    }

    internal static AppState Editing()
    {
        var profile = new Profile("work", "https://work.atlassian.net", "me@work.test");
        var catalog = ProfileCatalog.Empty.With(profile);

        return AppState.Initial with { Mode = InputMode.Insert, Profiles = catalog, Form = ProfileForm.For(profile) };
    }

    private static AppState Sample(ProfileFormField field, string? error)
    {
        var form = ProfileForm.Start with { Field = field, Token = new SecretText(Token), Error = error };

        return AppState.Initial with { Mode = InputMode.Insert, Form = form };
    }
}
