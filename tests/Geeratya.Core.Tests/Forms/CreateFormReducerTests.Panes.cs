using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Mouse;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Create.Models;

namespace Geeratya.Core.Tests.Forms;

/// <summary>The create form as panes (#708): field order, the two states, pane and field keys, Ctrl-f.</summary>
public partial class CreateFormReducerTests
{
    private const int WideColumns = 120;
    private const int NarrowColumns = 80;
    private const int BodyRows = 30;

    // Gives the Details sidebar 15 rows: five fields and the fold row fit, seven fields do not.
    private const int ShortBodyRows = 21;

    [Fact]
    public void GivenCreateMetadata_WhenMapped_ThenSummaryAndDescriptionLeadAndParentIsFirstOfTheRest()
    {
        CreateField[] fields =
        [
            new("duedate", "Due date", false, false, CreateFieldKind.Date, []),
            new("priority", "Priority", false, false, CreateFieldKind.SingleChoice, []),
            new("description", "Description", false, false, CreateFieldKind.RichText, []),
            new("summary", "Summary", true, false, CreateFieldKind.Text, []),
            new("customfield_9", "Sprint goal", true, false, CreateFieldKind.Text, []),
            new("parent", "Parent", true, false, CreateFieldKind.Parent, []),
            new("customfield_1", "Team", false, false, CreateFieldKind.Unsupported, []),
        ];

        var mapped = FormFieldMapper.FromCreate(fields, "A-1");

        Assert.Equal(
            ["summary", "description", "parent", "customfield_9", "duedate", "priority", "customfield_1"],
            mapped.Select(field => field.Id));
    }

    [Fact]
    public void GivenTheFieldsLoad_WhenTheCreateFormOpens_ThenItIsEditingTheSummary()
    {
        var state = Sized(ChosenForm(_task, false, SummaryField(), DescriptionField()), WideColumns);

        var form = state.Session.Tabs[0].Form!;

        Assert.True(form.Navigable);
        Assert.False(form.Navigating);
        Assert.Equal(0, form.Focus);
        Assert.True(CreatePanes.Applies(form));
    }

    [Fact]
    public void GivenEditing_WhenEscIsPressed_ThenTheFormNavigatesWithTheTextKeptAndEscAgainAsksToDiscard()
    {
        var state = Type(Sized(ChosenForm(_task, false, SummaryField(), DescriptionField()), WideColumns), "Draft");

        var navigating = Press(state, "Esc").State;
        var asked = Press(navigating, "Esc").State;

        Assert.True(navigating.Session.Tabs[0].Form!.Navigating);
        Assert.False(DiscardPrompts.Is(navigating.Confirm));
        Assert.Equal("Draft", navigating.Session.Tabs[0].Form!.Fields[0].Value.Text);
        Assert.True(DiscardPrompts.Is(asked.Confirm));
    }

    [Fact]
    public void GivenNavigatingAnUnchangedForm_WhenEscIsPressed_ThenTheFormClosesWithoutAsking()
    {
        var state = Navigating(WideForm());

        var closed = Press(state, "Esc").State;

        Assert.Null(closed.Session.Tabs[0].Form);
    }

    [Theory]
    [InlineData(false, "j")]
    [InlineData(false, "l")]
    [InlineData(false, "Ctrl-j")]
    [InlineData(false, "Ctrl-l")]
    [InlineData(true, "j")]
    [InlineData(true, "l")]
    [InlineData(true, "Ctrl-j")]
    [InlineData(true, "Ctrl-l")]
    public void GivenNavigating_WhenPressingAForwardKey_ThenTheFocusWalksEveryFieldInReadingOrderAndStopsAtTheEnd(
        bool narrow,
        string key)
    {
        var state = Navigating(WideForm(narrow ? NarrowColumns : WideColumns));
        var visited = new List<string> { FocusedId(state) };

        for (var step = 0; step < 6; step++)
        {
            state = Press(state, key).State;
            visited.Add(FocusedId(state));
        }

        Assert.Equal(["summary", "description", "parent", "priority", "assignee", "assignee", "assignee"], visited);
    }

    [Theory]
    [InlineData(false, "k")]
    [InlineData(false, "h")]
    [InlineData(false, "Ctrl-k")]
    [InlineData(false, "Ctrl-h")]
    [InlineData(true, "k")]
    [InlineData(true, "h")]
    [InlineData(true, "Ctrl-k")]
    [InlineData(true, "Ctrl-h")]
    public void GivenNavigating_WhenPressingABackwardKey_ThenTheFocusWalksEveryFieldBackAndStopsAtTheSummary(
        bool narrow,
        string key)
    {
        var state = Focused(Navigating(WideForm(narrow ? NarrowColumns : WideColumns)), "assignee");
        var visited = new List<string> { FocusedId(state) };

        for (var step = 0; step < 5; step++)
        {
            state = Press(state, key).State;
            visited.Add(FocusedId(state));
        }

        Assert.Equal(["assignee", "priority", "parent", "description", "summary", "summary"], visited);
    }

    [Fact]
    public void GivenNavigating_WhenPressingCtrlWThenJOrK_ThenTheFocusStepsTheFieldsLikeTheMotionKeys()
    {
        var state = Navigating(WideForm());

        var down = Press(Press(state, "Ctrl-w").State, "j").State;
        var up = Press(Press(down, "Ctrl-w").State, "k").State;

        Assert.Equal("description", FocusedId(down));
        Assert.Equal("summary", FocusedId(up));
    }

    [Fact]
    public void GivenNavigating_WhenPressingTabAndShiftTab_ThenTheFocusFollowsTheReadingOrderAndWraps()
    {
        var state = Navigating(WideForm());

        var second = Press(state, "Tab").State;
        var third = Press(second, "Tab").State;
        var wrapped = Press(state, "Shift-Tab").State;

        Assert.Equal("description", FocusedId(second));
        Assert.Equal("parent", FocusedId(third));
        Assert.Equal("assignee", FocusedId(wrapped));
    }

    [Fact]
    public void GivenEditing_WhenPressingCtrlJ_ThenTheNextFieldIsEdited()
    {
        var state = WideForm();

        var after = Press(state, "Ctrl-j").State;

        Assert.Equal(FocusedId(Press(state, "Tab").State), FocusedId(after));
        Assert.NotEqual("summary", FocusedId(after));
        Assert.False(after.Session.Tabs[0].Form!.Navigating);
    }

    [Fact]
    public void GivenEditingTheSummary_WhenPressingCtrlK_ThenItStaysThere()
    {
        var after = Press(WideForm(), "Ctrl-k").State;

        Assert.Equal("summary", FocusedId(after));
    }

    [Fact]
    public void GivenEditingTheLastField_WhenPressingCtrlJ_ThenItStaysThere()
    {
        var state = Sized(ChosenForm(_task, false, SummaryField(), DescriptionField()), WideColumns);
        var walked = state;
        for (var step = 0; step < state.Session.Tabs[0].Form!.Fields.Count + 5; step++)
        {
            walked = Press(walked, "Ctrl-j").State;
        }

        var after = Press(walked, "Ctrl-j").State;

        Assert.Equal(FocusedId(walked), FocusedId(after));
        Assert.NotEqual("summary", FocusedId(after));
    }

    [Fact]
    public void GivenNavigating_WhenPressingEnterOrI_ThenTheFocusedFieldIsEdited()
    {
        var state = Focused(Navigating(WideForm()), "priority");

        var byEnter = Press(state, "Enter").State.Session.Tabs[0].Form!;
        var byLetter = Press(state, "i").State.Session.Tabs[0].Form!;

        Assert.False(byEnter.Navigating);
        Assert.False(byLetter.Navigating);
    }

    [Fact]
    public void GivenEditingTheSummary_WhenEnterIsPressed_ThenTheFormNavigatesAndNothingIsSent()
    {
        var state = Type(WideForm(), "Title");

        var entered = Press(state, "Enter");

        Assert.DoesNotContain(entered.Effects, effect => effect is ExecuteWriteEffect);
        Assert.Empty(entered.State.Session.Operations);
        Assert.True(entered.State.Session.Tabs[0].Form!.Navigating);
        Assert.Equal("summary", FocusedId(entered.State));
    }

    [Fact]
    public void GivenTheFoldRowIsClicked_WhenTheCreateFormHasFoldedFields_ThenTheyShowAndASecondClickFoldsThem()
    {
        var state = Navigating(ManyFieldsForm());
        var click = new OverlayRowClicked(MouseTarget.FormMoreFields, 0, ActionIds.FormMoreFields, _start);

        var shown = _reducer.Reduce(state, click).State;
        var folded = _reducer.Reduce(shown, click).State;

        Assert.True(shown.Session.Tabs[0].Form!.ShowAllFields);
        Assert.False(folded.Session.Tabs[0].Form!.ShowAllFields);
    }

    [Fact]
    public void GivenNavigating_WhenPressingCtrlG_ThenOpenAfterToggles()
    {
        var state = Navigating(WideForm());

        var on = Press(state, "Ctrl-g").State.Session.Tabs[0].Form!;

        Assert.True(((CreateFormTarget)on.Target).OpenAfter);
        Assert.True(on.Navigating);
    }

    [Fact]
    public void GivenManyOptionalFields_WhenTheFormOpens_ThenOnlyTheFirstFiveDetailsShowAndCtrlFShowsTheRest()
    {
        var state = Navigating(ManyFieldsForm());
        var folded = state.Session.Tabs[0].Form!;

        var more = Press(state, "Ctrl-f").State.Session.Tabs[0].Form!;
        var fewer = Press(Press(state, "Ctrl-f").State, "Ctrl-f").State.Session.Tabs[0].Form!;

        Assert.Equal(["parent", "opt1", "opt2", "opt3", "opt4"], ShownIds(folded));
        Assert.Equal(["opt5", "opt6"], CreatePanes.Folded(folded).Select(index => folded.Fields[index].Id));
        Assert.Equal(7, CreatePanes.Shown(more, PaneIds.Details).Count);
        Assert.Equal(5, CreatePanes.Shown(fewer, PaneIds.Details).Count);
    }

    [Fact]
    public void GivenFoldedFields_WhenTabbingAround_ThenTheFoldedFieldsAreSkipped()
    {
        var state = Focused(Navigating(ManyFieldsForm()), "opt4");

        var next = Press(state, "Tab").State;

        Assert.Equal("summary", FocusedId(next));
    }

    [Fact]
    public void GivenAFocusedFieldThatFoldsAway_WhenCtrlFFoldsAgain_ThenTheFocusMovesToTheLastShownField()
    {
        var state = Press(Navigating(ManyFieldsForm()), "Ctrl-f").State;
        state = Focused(state, "opt6");

        var folded = Press(state, "Ctrl-f").State;

        Assert.Equal("opt4", FocusedId(folded));
    }

    [Fact]
    public void GivenAFoldedFieldWithAnError_WhenCheckingTheFold_ThenItStaysShown()
    {
        var form = Navigating(ManyFieldsForm()).Session.Tabs[0].Form!;
        var index = form.Fields.ToList().FindIndex(field => field.Id == "opt6");
        var fields = form.Fields.ToArray();

        fields[index] = fields[index] with { Error = "Invalid" };

        Assert.True(CreatePanes.IsFolded(form, index));
        Assert.False(CreatePanes.IsFolded(form with { Fields = fields }, index));
    }

    [Fact]
    public void GivenTheDetailsFieldsFitTheViewport_WhenTheFormOpens_ThenNoneIsFoldedAndCtrlFHasNothingToDo()
    {
        var tall = Sized(ManyFieldsForm(), WideColumns);

        var state = Navigating(tall);
        var form = state.Session.Tabs[0].Form!;
        var after = Press(state, "Ctrl-f").State.Session.Tabs[0].Form!;

        Assert.Empty(CreatePanes.Folded(form));
        Assert.False(CreatePanes.CanFold(form));
        Assert.False(after.ShowAllFields);
    }

    [Fact]
    public void GivenTheTerminalGrows_WhenTheViewportIsReported_ThenFoldedFieldsShowWithoutCtrlF()
    {
        var shortForm = Navigating(ManyFieldsForm());

        var grown = _reducer.Reduce(shortForm, new ViewportChanged(BodyRows + 2, WideColumns, BodyRows)).State;

        Assert.Equal(2, CreatePanes.Folded(shortForm.Session.Tabs[0].Form!).Count);
        Assert.Empty(CreatePanes.Folded(grown.Session.Tabs[0].Form!));
    }

    [Fact]
    public void GivenTheFocusIsOnALateField_WhenTheTerminalShrinks_ThenTheFocusMovesToAShownField()
    {
        var tall = Navigating(Sized(ManyFieldsForm(), WideColumns));
        var state = _reducer.Reduce(Focused(tall, "opt6"), new ViewportChanged(ShortBodyRows + 2, WideColumns, ShortBodyRows)).State;
        var form = state.Session.Tabs[0].Form!;

        Assert.Equal(2, CreatePanes.Folded(form).Count);
        Assert.Equal("opt4", FocusedId(state));
    }

    [Fact]
    public void GivenAFewFields_WhenCtrlFIsPressed_ThenNothingChanges()
    {
        var state = Navigating(WideForm());

        var after = Press(state, "Ctrl-f").State;

        Assert.False(after.Session.Tabs[0].Form!.ShowAllFields);
    }

    [Fact]
    public void GivenTheSummaryIsEmpty_WhenCreatingFromTheNavigateState_ThenTheErrorIsAtTheSummaryAndNothingIsSent()
    {
        var state = Navigating(WideForm());

        var submitted = Press(state, "Ctrl-s", _start);

        Assert.Empty(submitted.Effects);
        Assert.Equal(FormValidation.RequiredText, submitted.State.Session.Tabs[0].Form!.Fields[0].Error);
    }

    private AppState WideForm(int columns = WideColumns)
    {
        var state = ChosenForm(
            _task,
            false,
            SummaryField(),
            DescriptionField(),
            ParentField(true),
            FormField.Create("priority", "Priority", FormFieldKind.Select, false, []),
            FormField.Create("assignee", "Assignee", FormFieldKind.User, false, []));

        return Sized(state, columns);
    }

    private AppState ManyFieldsForm()
    {
        var optional = Enumerable.Range(1, 6)
            .Select(number => FormField.Create($"opt{number}", $"Optional {number}", FormFieldKind.Text, false, []));
        FormField[] fields = [SummaryField(), DescriptionField(), ParentField(true), .. optional];

        return Sized(ChosenForm(_task, false, fields), WideColumns, ShortBodyRows);
    }

    private static List<string> ShownIds(FormState form)
    {
        return [.. CreatePanes.Shown(form, PaneIds.Details).Select(index => form.Fields[index].Id)];
    }

    private static AppState Sized(AppState state, int columns, int bodyRows = BodyRows)
    {
        return state with { ViewportColumns = columns, ViewportBodyHeight = bodyRows };
    }

    private AppState Navigating(AppState state)
    {
        return Press(state, "Esc").State;
    }

    private static AppState Focused(AppState state, string id)
    {
        var form = state.Session.Tabs[0].Form!;

        return WithForm(state, form with { Focus = form.Fields.ToList().FindIndex(field => field.Id == id) });
    }

    private static string FocusedId(AppState state)
    {
        var form = state.Session.Tabs[0].Form!;

        return form.Fields[form.Focus].Id;
    }
}
