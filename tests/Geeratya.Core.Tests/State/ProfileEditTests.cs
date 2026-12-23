using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;

namespace Geeratya.Core.Tests.State;

[Trait("Os", "Independent")]
public class ProfileEditTests
{
    private const string Secret = "tok-s3cret-value";

    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly Profile _dev = new("dev", "https://dev.atlassian.net", "me@dev.test");

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenTheProfileList_WhenPressingCtrlE_ThenTheFormOpensFilledWithoutAnyToken()
    {
        var list = Palette(WithProfiles(_work, _dev), "profile list").State;
        var down = Press(list, "Down").State;

        var result = Press(down, "Ctrl-e");

        var form = result.State.Form!;

        Assert.True(form.IsEdit);
        Assert.Equal("dev", form.EditingName);
        Assert.Equal("https://dev.atlassian.net", form.SiteUrl);
        Assert.Equal("me@dev.test", form.Email);
        Assert.True(form.Token.IsEmpty);
        Assert.NotNull(result.State.ProfileList);
        Assert.Equal(InputMode.Insert, result.State.Mode);
    }

    [Fact]
    public void GivenTheProfileList_WhenPressingCtrlA_ThenAnEmptyAddFormOpens()
    {
        var list = Palette(WithProfiles(_work), "profile list").State;

        var result = Press(list, "Ctrl-a");

        Assert.False(result.State.Form!.IsEdit);
        Assert.Equal(string.Empty, result.State.Form.Name);
        Assert.NotNull(result.State.ProfileList);
    }

    [Fact]
    public void GivenAnEditedUrlAndNoToken_WhenSaving_ThenTheUpdateKeepsTheStoredToken()
    {
        var form = Palette(WithProfiles(_work, _dev), "profile edit work").State;
        var state = form with { Form = form.Form! with { SiteUrl = "https://new.atlassian.net" } };

        var result = Press(state, "Ctrl-s");

        var effect = Assert.IsType<UpdateProfileEffect>(Assert.Single(result.Effects));

        Assert.Equal(_work, effect.Old);
        Assert.Equal("https://new.atlassian.net", effect.New.SiteUrl);
        Assert.Null(effect.NewToken);
        Assert.Equal(["work", "dev"], effect.Catalog.Profiles.Select(profile => profile.Name));
        Assert.Equal("work", effect.Catalog.ActiveName);
        Assert.False(effect.OldKeyShared);
        Assert.True(result.State.ProfileBusy);
        Assert.Null(result.State.Form);
    }

    [Fact]
    public void GivenATypedToken_WhenSavingAnEdit_ThenTheEffectCarriesItAndNothingPrintsIt()
    {
        var opened = Palette(WithProfiles(_work), "profile edit").State;
        var focused = opened with { Form = opened.Form! with { Field = ProfileFormField.Token } };
        var typed = Type(focused, Secret).State;

        var result = Press(typed, "Ctrl-s");

        var effect = Assert.IsType<UpdateProfileEffect>(Assert.Single(result.Effects));

        Assert.Equal(Secret, effect.NewToken!.Reveal());
        Assert.DoesNotContain(Secret, typed.ToString());
        Assert.DoesNotContain(Secret, effect.ToString());
        Assert.DoesNotContain(Secret, result.State.ToString());
    }

    [Fact]
    public void GivenARename_WhenEditing_ThenTheActiveMarkAndPositionFollow()
    {
        var opened = Palette(WithProfiles(_work, _dev), "profile edit work").State;
        var renamed = opened with { Form = opened.Form! with { Name = "office" } };

        var effect = Assert.IsType<UpdateProfileEffect>(Assert.Single(Press(renamed, "Ctrl-s").Effects));

        Assert.Equal(["office", "dev"], effect.Catalog.Profiles.Select(profile => profile.Name));
        Assert.Equal("office", effect.Catalog.ActiveName);
    }

    [Fact]
    public void GivenTheNameOfAnotherProfile_WhenSavingAnEdit_ThenItIsRefusedOnTheNameField()
    {
        var opened = Palette(WithProfiles(_work, _dev), "profile edit work").State;
        var state = opened with { Form = opened.Form! with { Name = "dev", Field = ProfileFormField.Token } };

        var result = Press(state, "Ctrl-s");

        Assert.Empty(result.Effects);
        Assert.Equal(ProfileFormField.Name, result.State.Form!.Field);
        Assert.Contains("already exists", result.State.Form.Error);
    }

    [Fact]
    public void GivenTheOwnName_WhenSavingAnEdit_ThenItIsNotADuplicate()
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;

        var result = Press(opened, "Ctrl-s");

        Assert.IsType<UpdateProfileEffect>(Assert.Single(result.Effects));
    }

    [Theory]
    [InlineData("ftp://x.test")]
    [InlineData("")]
    public void GivenABadUrl_WhenSavingAnEdit_ThenTheSiteFieldIsFocusedWithAnError(string url)
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;
        var state = opened with { Form = opened.Form! with { SiteUrl = url, Field = ProfileFormField.Token } };

        var result = Press(state, "Ctrl-s");

        Assert.Empty(result.Effects);
        Assert.Equal(ProfileFormField.SiteUrl, result.State.Form!.Field);
        Assert.NotNull(result.State.Form.Error);
    }

    [Fact]
    public void GivenTheAddForm_WhenSavingWithAnEmptyTokenFromAnyField_ThenTheTokenFieldShowsTheError()
    {
        var state = Palette(AppState.Initial, "profile add").State;
        var filled = state with
        {
            Form = state.Form! with { Name = "work", SiteUrl = "https://w.atlassian.net", Email = "me@w.test" },
        };

        var result = Press(filled, "Ctrl-s");

        Assert.Empty(result.Effects);
        Assert.Equal(ProfileFormField.Token, result.State.Form!.Field);
        Assert.Contains("token", result.State.Form.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GivenTheSiteField_WhenTypingABadAddressThenAGoodOne_ThenTheNoteAppearsAndGoesAsYouType()
    {
        var state = Palette(AppState.Initial, "profile add").State;
        var site = state with { Form = state.Form! with { Field = ProfileFormField.SiteUrl } };

        var bad = Type(site, "http://x").State;
        var good = Type(site, "x.atlassian.net").State;

        Assert.NotNull(bad.Form!.Error);
        Assert.Null(good.Form!.Error);
    }

    [Fact]
    public void GivenTheForm_WhenPressingTabAndShiftTab_ThenTheFocusWrapsOverTheFourFields()
    {
        var state = Palette(AppState.Initial, "profile add").State;

        var forward = Press(state, "Tab").State;
        var back = Press(state, "Shift-Tab").State;

        Assert.Equal(ProfileFormField.SiteUrl, forward.Form!.Field);
        Assert.Equal(ProfileFormField.Token, back.Form!.Field);
    }

    [Fact]
    public void GivenAnEditWithoutAToken_WhenTesting_ThenTheEffectReadsTheStoredTokenOfTheOldKey()
    {
        var opened = Palette(WithProfiles(_work, _dev), "profile edit work").State;

        var result = Press(opened, "Alt-t");

        var effect = Assert.IsType<TestProfileEffect>(Assert.Single(result.Effects));

        Assert.Null(effect.Token);
        Assert.Equal(_work.CredentialKey, effect.StoredKey);
        Assert.Equal(_work.SiteUrl, effect.Profile.SiteUrl);
        Assert.False(effect.AllowEnvironment);
        Assert.True(result.State.Form!.Testing);
    }

    [Fact]
    public void GivenAChangedSiteAndNoTypedToken_WhenTesting_ThenTheStoredTokenIsNotSentAndTheTokenFieldAsks()
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;
        var changed = opened with { Form = opened.Form! with { SiteUrl = "https://other.atlassian.net" } };

        var result = Press(changed, "Alt-t");

        Assert.Empty(result.Effects);
        Assert.Equal(ProfileFormField.Token, result.State.Form!.Field);
        Assert.Contains("Type the token", result.State.Form.Error);
    }

    [Fact]
    public void GivenAnEditWhileTesting_WhenTheOldAnswerArrives_ThenItIsDropped()
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;
        var testing = Press(opened, "Alt-t").State;
        var siteFocused = testing with { Form = testing.Form! with { Field = ProfileFormField.SiteUrl } };
        var edited = Type(siteFocused, "x").State;

        var late = _reducer.Reduce(edited, new ProfileTested(_work, true, "Connected as Me.")).State;

        Assert.False(late.Form!.Testing);
        Assert.Null(late.Form.TestResult);
    }

    [Fact]
    public void GivenAnAnswerForOtherValues_WhenItArrivesWhileTesting_ThenItIsDropped()
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;
        var testing = Press(opened, "Alt-t").State;
        var other = new Profile("work", "https://other.atlassian.net", _work.Email);

        var late = _reducer.Reduce(testing, new ProfileTested(other, true, "Connected as Me.")).State;

        Assert.True(late.Form!.Testing);
        Assert.Null(late.Form.TestResult);
    }

    [Fact]
    public void GivenTheAddFormWithoutAToken_WhenTesting_ThenNothingRunsAndTheTokenFieldComplains()
    {
        var state = Palette(AppState.Initial, "profile add").State;
        var filled = state with
        {
            Form = state.Form! with { Name = "w", SiteUrl = "https://w.atlassian.net", Email = "me@w.test" },
        };

        var result = Press(filled, "Alt-t");

        Assert.Empty(result.Effects);
        Assert.Equal(ProfileFormField.Token, result.State.Form!.Field);
    }

    [Fact]
    public void GivenARunningTest_WhenTheAnswerArrives_ThenTheFormShowsItAndAnEditClearsIt()
    {
        var opened = Palette(WithProfiles(_work), "profile edit work").State;
        var testing = Press(opened, "Alt-t").State;
        var tested = new ProfileTested(_work, false, "Failed: Token or email rejected (401).");

        var answered = _reducer.Reduce(testing, tested).State;

        Assert.False(answered.Form!.Testing);
        Assert.True(answered.Form.TestFailed);
        Assert.Contains("401", answered.Form.TestResult);

        var edited = Type(answered, "x").State;

        Assert.Null(edited.Form!.TestResult);
    }

    [Fact]
    public void GivenAClosedForm_WhenATestAnswerArrives_ThenItIsDropped()
    {
        var result = _reducer.Reduce(WithProfiles(_work), new ProfileTested(_work, true, "Connected as Me."));

        Assert.Null(result.State.Form);
    }

    [Fact]
    public void GivenTheActiveProfileEdited_WhenTheSaveIsReported_ThenTheSessionIsReplacedAndTheCacheDropped()
    {
        var state = WithProfiles(_work, _dev);
        var edited = new Profile("work", "https://new.atlassian.net", "me@work.test");
        var catalog = state.Profiles.Replace("work", edited);

        var result = _reducer.Reduce(state, new ProfilesChanged(catalog, "Updated."));

        Assert.Equal(edited, result.State.Profiles.Active);
        Assert.Contains(result.Effects, effect => effect is DropSiteCacheEffect drop && drop.Profile == _work);
        Assert.Contains(result.Effects, effect => effect is CheckConnectionEffect check && check.Profile == edited);
        Assert.Equal("work", result.State.Session.ProfileName);
    }

    [Fact]
    public void GivenAReplacedTokenOfTheActiveProfile_WhenTheSaveIsReported_ThenItReconnects()
    {
        var state = WithProfiles(_work);

        var result = _reducer.Reduce(state, new ProfilesChanged(state.Profiles, "Updated.", Reconnect: true));

        Assert.Contains(result.Effects, effect => effect is DropSiteCacheEffect);
        Assert.Contains(result.Effects, effect => effect is CheckConnectionEffect);
    }

    [Fact]
    public void GivenAnUnchangedActiveProfile_WhenTheSaveIsReported_ThenTheConnectionIsLeftAlone()
    {
        var state = WithProfiles(_work);

        var result = _reducer.Reduce(state, new ProfilesChanged(state.Profiles, "Updated."));

        Assert.Empty(result.Effects);
    }

    [Fact]
    public void GivenAProfileBusy_WhenOpeningTheEditForm_ThenItIsRefused()
    {
        var state = WithProfiles(_work) with { ProfileBusy = true };

        var result = Palette(state, "profile edit work");

        Assert.Null(result.State.Form);
    }

    [Fact]
    public void GivenAnUnknownName_WhenEditing_ThenTheMessageNamesTheProfiles()
    {
        var result = Palette(WithProfiles(_work), "profile edit nope");

        Assert.Null(result.State.Form);
        Assert.Contains("No profile named nope", result.State.Message);
    }

    [Fact]
    public void GivenTheMouseButtons_WhenClicked_ThenTheyRunTheSameHandlersAsTheKeys()
    {
        var list = Palette(WithProfiles(_work), "profile list").State;

        var add = _reducer.Reduce(list, Click(MouseTarget.ProfileAddButton, ActionIds.ProfileAdd)).State;
        var edit = _reducer.Reduce(list, Click(MouseTarget.ProfileEditButton, ActionIds.ProfileEdit)).State;

        Assert.False(add.Form!.IsEdit);
        Assert.Equal("work", edit.Form!.EditingName);

        var field = _reducer.Reduce(edit, new OverlayRowClicked(MouseTarget.FormField, 3, ActionIds.FormFieldNext));
        var save = _reducer.Reduce(edit, Click(MouseTarget.ProfileSaveButton, ActionIds.FormSubmit));
        var cancel = _reducer.Reduce(edit, Click(MouseTarget.ProfileCancelButton, ActionIds.Cancel));

        Assert.Equal(ProfileFormField.Token, field.State.Form!.Field);
        Assert.IsType<UpdateProfileEffect>(Assert.Single(save.Effects));
        Assert.Null(cancel.State.Form);
    }

    [Fact]
    public void GivenTheCatalog_WhenReplacingTheActiveProfile_ThenTheActiveMarkAndOrderAreKept()
    {
        var catalog = ProfileCatalog.Empty.With(_work).With(_dev).Activate("dev");

        var replaced = catalog.Replace("dev", new Profile("dev2", _dev.SiteUrl, _dev.Email));

        Assert.Equal("dev2", replaced.ActiveName);
        Assert.Equal(["work", "dev2"], replaced.Profiles.Select(profile => profile.Name));
    }

    private static OverlayRowClicked Click(MouseTarget target, string action)
    {
        return new OverlayRowClicked(target, 0, action);
    }

    [Theory]
    [InlineData(true, "keyring locked", true)]
    [InlineData(true, null, false)]
    [InlineData(false, "keyring locked", false)]
    public void GivenTheStoreCheck_WhenPressingAltK_ThenTheBoxTicksOnlyWhereTheFileIsOffered(
        bool offered,
        string? problem,
        bool ticked)
    {
        var opened = Palette(AppState.Initial, "profile add").State;
        var checkedState = _reducer.Reduce(opened, new SecretStoreChecked(problem, false, offered)).State;

        var result = Press(checkedState, "Alt-k");

        Assert.Equal(ticked, result.State.Form!.KeepInFile);
        Assert.Empty(result.Effects);
    }

    [Fact]
    public void GivenATickedBox_WhenSaving_ThenTheEffectCarriesTheChoiceAndAFailedSaveKeepsIt()
    {
        var state = TickedForm(Palette(WithProfiles(_work), "profile edit work").State);
        state = state with { Form = state.Form! with { Token = new SecretText("pasted") } };

        var saved = Press(state, "Ctrl-s");

        var effect = Assert.IsType<UpdateProfileEffect>(Assert.Single(saved.Effects));
        Assert.True(effect.KeepInFile);
        Assert.True(effect.Form!.KeepInFile);
    }

    [Fact]
    public void GivenATickedBoxInTheNavigateState_WhenPressingAltK_ThenItUnticks()
    {
        var state = TickedForm(Palette(AppState.Initial, "profile add").State);
        state = state with { Form = state.Form! with { Navigating = true } };

        var result = Press(state, "Alt-k");

        Assert.False(result.State.Form!.KeepInFile);
    }

    [Fact]
    public void GivenATickedBoxAndNoToken_WhenSavingANewProfile_ThenTheTokenIsAsked()
    {
        var state = TickedForm(Palette(AppState.Initial, "profile add").State);
        var form = state.Form! with { Name = "work", SiteUrl = _work.SiteUrl, Email = _work.Email };

        var result = Press(state with { Form = form }, "Ctrl-s");

        Assert.Equal(ProfileFormField.Token, result.State.Form!.Field);
        Assert.Empty(result.Effects);
    }

    [Fact]
    public void GivenATokenCheckedFromTheFile_WhenTheAnswerArrives_ThenTheMessageNamesTheFile()
    {
        var verified = new ProfileVerified(_work, true, false, "Connected as Me.", true) { FromFile = true };

        var result = _reducer.Reduce(WithProfiles(_work), verified);

        Assert.Equal("Profile work: token in the token file. Connected as Me.", result.State.Message);
    }

    private AppState TickedForm(AppState opened)
    {
        var checkedState = _reducer.Reduce(opened, new SecretStoreChecked("keyring locked", false, true)).State;

        return Press(checkedState, "Alt-k").State;
    }

    private static AppState WithProfiles(params Profile[] profiles)
    {
        var catalog = profiles.Aggregate(ProfileCatalog.Empty, (current, profile) => current.With(profile));

        return AppState.Initial with { Profiles = catalog };
    }

    [Fact]
    public void GivenEachProfileField_WhenMovingTheCaretAndTyping_ThenTextGoesInAtTheCaret()
    {
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = ProfileForm.Start };

        foreach (var field in new[] { ProfileFormField.Name, ProfileFormField.SiteUrl, ProfileFormField.Email })
        {
            state = state with { Form = state.Form! with { Field = field, Back = 0 } };
            state = Type(state, "ac").State;
            state = Press(state, "Left").State;
            state = Type(state, "b").State;
        }

        Assert.Equal("abc", state.Form!.Name);
        Assert.Equal("abc", state.Form.SiteUrl);
        Assert.Equal("abc", state.Form.Email);
        Assert.Equal(1, state.Form.Back);
    }

    [Fact]
    public void GivenAField_WhenUsingWordAndLineKeys_ThenTheyEditLikeThePrompt()
    {
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = ProfileForm.Start };

        state = Type(state, "one two").State;
        state = Press(state, "Ctrl-w").State;
        state = Press(state, "Home").State;
        state = Press(state, "Delete").State;
        state = Press(state, "End").State;

        Assert.Equal("ne ", state.Form!.Name);
        Assert.Equal(0, state.Form.Back);
    }

    [Fact]
    public void GivenTheTokenField_WhenEditingInTheMiddle_ThenTheSecretChangesAndNothingPrintsIt()
    {
        var state = AppState.Initial with
        {
            Mode = InputMode.Insert,
            Form = ProfileForm.Start with { Field = ProfileFormField.Token },
        };

        state = Type(state, "abcd").State;
        state = Press(state, "Left").State;
        state = Press(state, "Left").State;
        state = Type(state, "XY").State;
        state = Press(state, "Delete").State;
        state = Press(state, "Backspace").State;

        var form = state.Form!;

        Assert.Equal("abXd", form.Token.Reveal());
        Assert.Equal(1, form.Back);
        Assert.Equal(1, form.Token.ElementsAfter(form.Back));
        Assert.DoesNotContain("abXd", form.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheCaretMidToken_WhenSavingWithABadSite_ThenFocusMovesAndTheCaretIsAtTheEnd()
    {
        var form = ProfileForm.Start with
        {
            Field = ProfileFormField.Token,
            Name = "dev",
            SiteUrl = "http://x",
            Email = "a@b.test",
            Token = new SecretText("abcdef"),
            Back = 3,
        };

        var saved = _reducer.Reduce(AppState.Initial with { Mode = InputMode.Insert, Form = form }, new KeyPressed("Ctrl-s"));

        Assert.Equal(ProfileFormField.SiteUrl, saved.State.Form!.Field);
        Assert.Equal(0, saved.State.Form.Back);
    }

    [Fact]
    public void GivenATokenWithAnEmojiAndKeys_WhenMovingTheCaret_ThenTheMaskCaretStepsByLetter()
    {
        var state = AppState.Initial with
        {
            Mode = InputMode.Insert,
            Form = ProfileForm.Start with { Field = ProfileFormField.Token },
        };

        state = Type(state, "a\U0001F600b").State;
        state = Press(state, "Left").State;
        state = Press(state, "Left").State;

        Assert.Equal(2, state.Form!.Token.ElementsAfter(state.Form.Back));
        Assert.Equal(3, state.Form.Back);
    }

    [Fact]
    public void GivenANote_WhenOnlyMovingTheCaret_ThenTheNoteStays()
    {
        var form = ProfileForm.Start with { Name = "ab", Error = "bad", TestResult = "ok" };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = form };

        var moved = Press(state, "Left").State.Form!;

        Assert.Equal("bad", moved.Error);
        Assert.Equal("ok", moved.TestResult);
        Assert.Equal(1, moved.Back);
    }

    [Fact]
    public void GivenACaretInTheMiddle_WhenMovingToTheNextField_ThenTheCaretIsAtTheEnd()
    {
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = ProfileForm.Start };

        state = Type(state, "dev").State;
        state = Press(state, "Left").State;
        state = Press(state, "Tab").State;

        Assert.Equal(0, state.Form!.Back);
    }

    [Theory]
    [InlineData("Ctrl-j", ProfileFormField.SiteUrl)]
    [InlineData("Ctrl-Down", ProfileFormField.SiteUrl)]
    [InlineData("Ctrl-k", ProfileFormField.Token)]
    [InlineData("Ctrl-Up", ProfileFormField.Token)]
    public void GivenTheProfileFormFromTheList_WhenAFieldChordIsPressedWhileEditing_ThenTheFocusSteps(
        string key,
        ProfileFormField expected)
    {
        var form = Press(Palette(WithProfiles(_work), "profile list").State, "Ctrl-a").State;

        var moved = Press(form, key).State;

        Assert.Equal(expected, moved.Form!.Field);
        Assert.False(moved.Form.Navigating);
        Assert.Equal(string.Empty, moved.Form.Name);
    }

    [Fact]
    public void GivenTheProfileFormNavigating_WhenCtrlDownIsPressed_ThenTheNextFieldIsFocused()
    {
        var navigating = Press(Palette(WithProfiles(_work), "profile add").State, "Esc").State;

        var moved = Press(navigating, "Ctrl-Down").State;

        Assert.Equal(ProfileFormField.SiteUrl, moved.Form!.Field);
        Assert.True(moved.Form.Navigating);
    }

    [Theory]
    [InlineData("Ctrl-x")]
    [InlineData("Ctrl-a")]
    [InlineData("Ctrl-e")]
    public void GivenAProfileFormOverTheList_WhenAListChordIsPressed_ThenTheFormStaysAsItIs(string key)
    {
        var list = Palette(WithProfiles(_work), "profile list").State;
        var typed = Type(Press(list, "Ctrl-a").State, "abc").State;

        var after = Press(typed, key).State;

        Assert.Equal(InputMode.Insert, after.Mode);
        Assert.Equal("abc", after.Form!.Name);
    }

    private ReduceResult Press(AppState state, string key)
    {
        return _reducer.Reduce(state, new KeyPressed(key));
    }

    private ReduceResult Type(AppState state, string text)
    {
        var result = new ReduceResult(state, []);

        foreach (var character in text)
        {
            var key = character == ' ' ? KeyNotation.Space : character.ToString();

            result = Press(result.State, key);
        }

        return result;
    }

    private ReduceResult Palette(AppState state, string command)
    {
        var opened = Press(state, ":");
        var typed = Type(opened.State, command);

        return Press(typed.State, "Enter");
    }
}
