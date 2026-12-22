using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;

namespace Geeratya.Core.Tests.State;

/// <summary>The profile form's navigate state, paste with <c>Ctrl-v</c> and what a save reports (#1150).</summary>
[Trait("Os", "Independent")]
public class ProfileSaveFlowTests
{
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenAnEditedField_WhenPressingEnter_ThenTheFormNavigatesAndNothingIsSaved()
    {
        var state = Press(Add(), "w", "o", "Enter");

        Assert.True(state.Form!.Navigating);
        Assert.Equal(ProfileFormField.Name, state.Form.Field);
        Assert.Equal("wo", state.Form.Name);
    }

    [Theory]
    [InlineData("j")]
    [InlineData("l")]
    [InlineData("Tab")]
    [InlineData("Down")]
    [InlineData("Ctrl-j")]
    public void GivenTheNavigateState_WhenPressingADownKey_ThenTheNextFieldIsFocusedAndNothingIsTyped(string key)
    {
        var state = Press(Add(), "Esc", key);

        Assert.Equal(ProfileFormField.SiteUrl, state.Form!.Field);
        Assert.Equal(string.Empty, state.Form.Name);
        Assert.Equal(string.Empty, state.Form.SiteUrl);
    }

    [Theory]
    [InlineData("k")]
    [InlineData("Up")]
    public void GivenTheFirstField_WhenPressingAnUpKey_ThenItStaysThere(string key)
    {
        var state = Press(Add(), "Esc", key);

        Assert.Equal(ProfileFormField.Name, state.Form!.Field);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData("i")]
    public void GivenTheNavigateState_WhenStartingToEdit_ThenTypingGoesIntoTheField(string key)
    {
        var state = Press(Add(), "Esc", key, "j");

        Assert.False(state.Form!.Navigating);
        Assert.Equal("j", state.Form.Name);
    }

    [Fact]
    public void GivenTheNavigateState_WhenPressingQ_ThenTheFormCloses()
    {
        var state = Press(Add(), "Esc", "q");

        Assert.Null(state.Form);
    }

    [Fact]
    public void GivenATextField_WhenPressingCtrlV_ThenTheClipboardIsAskedAndItsTextGoesIntoThatField()
    {
        var opened = Token(Add());

        var asked = _reducer.Reduce(opened, Key("Ctrl-v"));
        var effect = Assert.IsType<PasteClipboardEffect>(Assert.Single(asked.Effects));
        var pasted = _reducer.Reduce(
            asked.State,
            new ClipboardPasted(effect.Ticket, new SecretText("pasted-secret\n"), null)).State;

        Assert.Equal("pasted-secret", pasted.Form!.Token.Reveal());
        Assert.DoesNotContain("pasted-secret", pasted.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAPendingPaste_WhenAnotherKeyComesFirst_ThenTheLateTextIsDropped()
    {
        var asked = _reducer.Reduce(Token(Add()), Key("Ctrl-v"));
        var ticket = Assert.IsType<PasteClipboardEffect>(Assert.Single(asked.Effects)).Ticket;

        var moved = Press(asked.State, "Shift-Tab");
        var late = _reducer.Reduce(moved, new ClipboardPasted(ticket, new SecretText("pasted-secret"), null)).State;

        Assert.Equal(string.Empty, late.Form!.Email);
        Assert.True(late.Form.Token.IsEmpty);
    }

    [Fact]
    public void GivenAClipboardThatCannotBeRead_WhenPasting_ThenTheFormSaysWhy()
    {
        var asked = _reducer.Reduce(Token(Add()), Key("Ctrl-v"));
        var ticket = Assert.IsType<PasteClipboardEffect>(Assert.Single(asked.Effects)).Ticket;

        var reply = new ClipboardPasted(ticket, SecretText.Empty, "no clipboard tool found");
        var state = _reducer.Reduce(asked.State, reply).State;

        Assert.Contains("no clipboard tool found", state.Form!.Error);
        Assert.Contains("Ctrl-Shift-v", state.Form.Error);
    }

    [Fact]
    public void GivenTheNavigateState_WhenPasting_ThenTheFocusedFieldTakesTheText()
    {
        var state = _reducer.Reduce(Press(Add(), "Esc"), new TextPasted("work")).State;

        Assert.Equal("work", state.Form!.Name);
        Assert.False(state.Form.Navigating);
    }

    [Fact]
    public void GivenNoSecretStore_WhenSavingATypedToken_ThenTheSaveStillTriesSoAStoreThatWorksByNowTakesIt()
    {
        var state = WithStoreProblem(Filled("abc"));

        var result = _reducer.Reduce(state, Key("Ctrl-s"));

        Assert.Equal("abc", Assert.IsType<AddProfileEffect>(Assert.Single(result.Effects)).Token.Reveal());
    }

    [Fact]
    public void GivenNoSecretStore_WhenSavingWithAnEmptyToken_ThenTheProfileIsSavedWithoutOne()
    {
        var state = WithStoreProblem(Filled(string.Empty));

        var result = _reducer.Reduce(state, Key("Ctrl-s"));

        Assert.True(Assert.IsType<AddProfileEffect>(Assert.Single(result.Effects)).Token.IsEmpty);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("  \n ")]
    public void GivenABlankToken_WhenAdding_ThenItCountsAsEmpty(string token)
    {
        var result = _reducer.Reduce(Filled(token), Key("Ctrl-s"));

        Assert.Empty(result.Effects);
        Assert.Contains("cannot be empty", result.State.Form!.Error);
    }

    [Fact]
    public void GivenABlankToken_WhenSavingAnEdit_ThenNoTokenIsSentSoTheStoredOneStays()
    {
        var state = AppState.Initial with
        {
            Mode = InputMode.Insert,
            Profiles = ProfileCatalog.Empty.With(_work),
            Form = ProfileForm.For(_work) with { Token = new SecretText("  ") },
        };

        var result = _reducer.Reduce(state, Key("Ctrl-s"));

        Assert.Null(Assert.IsType<UpdateProfileEffect>(Assert.Single(result.Effects)).NewToken);
    }

    [Fact]
    public void GivenTheVariableAndNoOtherProfile_WhenAddingWithAnEmptyToken_ThenItIsSaved()
    {
        var state = _reducer.Reduce(Filled(string.Empty), new SecretStoreChecked(null, true)).State;

        var result = _reducer.Reduce(state, Key("Ctrl-s"));

        Assert.IsType<AddProfileEffect>(Assert.Single(result.Effects));
    }

    [Fact]
    public void GivenAStoreThatFailed_WhenTheFormComesBack_ThenItWarnsAndTakesAnEmptyToken()
    {
        var sent = _reducer.Reduce(Filled("abc"), Key("Ctrl-s"));
        var failure = new ProfileOperationFailed("failed")
        {
            Reopen = Filled(string.Empty).Form,
            StoreProblem = "no Secret Service",
        };

        var back = _reducer.Reduce(sent.State, failure).State;
        var saved = _reducer.Reduce(back, Key("Ctrl-s"));

        Assert.Equal("no Secret Service", back.SecretStoreProblem);
        Assert.IsType<AddProfileEffect>(Assert.Single(saved.Effects));
    }

    [Fact]
    public void GivenTwoSavesOfOneProfile_WhenTheOlderAnswerComesLast_ThenItIsDropped()
    {
        var changed = new ProfilesChanged(ProfileCatalog.Empty.With(_work), "Saved.") { Verify = _work, Stored = true };
        var first = _reducer.Reduce(AppState.Initial, changed);
        var second = _reducer.Reduce(first.State, changed);
        var older = first.Effects.OfType<VerifyProfileEffect>().Single().Ticket;
        var newer = second.Effects.OfType<VerifyProfileEffect>().Single().Ticket;

        var answered = _reducer.Reduce(
            second.State,
            new ProfileVerified(_work, true, false, "Connected as New.", true) { Ticket = newer }).State;
        var late = _reducer.Reduce(
            answered,
            new ProfileVerified(_work, false, true, "old token.", true) { Ticket = older }).State;

        Assert.Equal(answered.Message, late.Message);
    }

    [Theory]
    [InlineData(InputMode.Command)]
    [InlineData(InputMode.Help)]
    public void GivenATextSurfaceOutsideTheForm_WhenThePasteFails_ThenTheReasonStaysUntilTheNextKey(InputMode mode)
    {
        var asked = _reducer.Reduce(AppState.Initial with { Mode = mode, HelpFiltering = mode == InputMode.Help }, Key("Ctrl-v"));
        var ticket = Assert.IsType<PasteClipboardEffect>(Assert.Single(asked.Effects)).Ticket;

        var failed = _reducer.Reduce(asked.State, new ClipboardPasted(ticket, SecretText.Empty, "no tool")).State;
        var next = _reducer.Reduce(failed, Key("x")).State;

        Assert.Contains("no tool", failed.PasteProblem);
        Assert.Null(next.PasteProblem);
    }

    [Fact]
    public void GivenATypedTokenWithSpaces_WhenSaving_ThenItIsTrimmed()
    {
        var result = _reducer.Reduce(Filled("  abc  "), Key("Ctrl-s"));

        Assert.Equal("abc", Assert.IsType<AddProfileEffect>(Assert.Single(result.Effects)).Token.Reveal());
    }

    [Fact]
    public void GivenAFailedSave_WhenReducing_ThenTheFormComesBackWithWhatWasTyped()
    {
        var saving = _reducer.Reduce(Filled("abc"), Key("Ctrl-s"));
        var sent = Assert.IsType<AddProfileEffect>(Assert.Single(saving.Effects));

        var failure = new ProfileOperationFailed("No store.") { Reopen = sent.Form! with { Error = "No store." } };
        var state = _reducer.Reduce(saving.State, failure).State;

        Assert.Equal("abc", state.Form!.Token.Reveal());
        Assert.Equal("No store.", state.Form.Error);
        Assert.Equal(InputMode.Insert, state.Mode);
        Assert.False(state.ProfileBusy);
    }

    [Fact]
    public void GivenASavedToken_WhenTheProfilesChange_ThenJiraIsAsked()
    {
        var catalog = ProfileCatalog.Empty.With(_work);

        var result = _reducer.Reduce(
            AppState.Initial,
            new ProfilesChanged(catalog, "Added.") { Verify = _work, Stored = true });

        Assert.Equal(new VerifyProfileEffect(_work, true, true, 1), result.Effects.OfType<VerifyProfileEffect>().Single());
    }

    [Theory]
    [InlineData(true, false, true, "Profile work: token stored. Connected as Jane.")]
    [InlineData(false, true, true, "Profile work: token stored, but Jira refused it: Connected as Jane.")]
    [InlineData(false, false, false, "Profile work: token from GEERATYA_TOKEN, but Jira could not check it: Connected as Jane.")]
    public void GivenJirasAnswer_WhenReducing_ThenTheStatusSaysWhatHappened(
        bool succeeded,
        bool refused,
        bool stored,
        string expected)
    {
        var state = AppState.Initial with { Profiles = ProfileCatalog.Empty.With(_work) };

        var answered = _reducer.Reduce(
            state,
            new ProfileVerified(_work, succeeded, refused, "Connected as Jane.", stored)).State;

        Assert.Equal(expected, answered.Message);
    }

    [Fact]
    public void GivenAnEditForm_WhenOpened_ThenTheTokenSourceAndTheStoreAreLookedUp()
    {
        var state = AppState.Initial with { Profiles = ProfileCatalog.Empty.With(_work) };
        var palette = state with { Mode = InputMode.Command, PaletteText = "profile edit work" };

        var result = _reducer.Reduce(palette, Key("Enter"));

        Assert.Single(result.Effects.OfType<LoadTokenSourcesEffect>());
        Assert.Single(result.Effects.OfType<CheckSecretStoreEffect>());
    }

    private static KeyPressed Key(string key)
    {
        return new KeyPressed(key, DateTimeOffset.UnixEpoch);
    }

    private static AppState WithStoreProblem(AppState state)
    {
        return state with { SecretStoreProblem = "secret-tool is not installed" };
    }

    private static AppState Token(AppState state)
    {
        return state with { Form = state.Form! with { Field = ProfileFormField.Token } };
    }

    private static AppState Filled(string token)
    {
        var form = ProfileForm.Start with
        {
            Field = ProfileFormField.Token,
            Name = "work",
            SiteUrl = "work.atlassian.net",
            Email = "me@work.test",
            Token = new SecretText(token),
        };

        return AppState.Initial with { Mode = InputMode.Insert, Form = form };
    }

    private static AppState Add()
    {
        return AppState.Initial with { Mode = InputMode.Insert, Form = ProfileForm.Start };
    }

    private AppState Press(AppState state, params string[] keys)
    {
        return keys.Aggregate(state, (current, key) => _reducer.Reduce(current, Key(key)).State);
    }
}
