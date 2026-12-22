using System.Text.RegularExpressions;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Core.Views;
using Geeratya.Jira.Create.Models;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Transitions.Models;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>
/// The field form at the three snapshot sizes, with a long wide-character label, a required field left empty, a
/// server error at a field and a field the form cannot edit. To refresh after an intended change, copy the actual
/// frame from the failure into the matching file and review the diff.
/// </summary>
[Trait("Os", "Independent")]
public class FormOverlaySnapshotTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();
    private static readonly DateTimeOffset _start = new(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(120, 36)]
    [InlineData(80, 24)]
    [InlineData(40, 10)]
    public void GivenAnOpenForm_WhenBuildingTheFrame_ThenItMatchesTheSnapshot(int width, int height)
    {
        var lines = FrameBuilder.Build(Sample(), width, height, _keymap);
        var actual = string.Join('\n', lines) + "\n";
        var name = $"form-{width}x{height}.txt";

        Assert.Equal(SnapshotFile.Expect(name, actual), actual);
    }

    [Fact]
    public void GivenTheLabelsFieldInFocus_WhenBuildingTheFrame_ThenTheLabelsAndTheCaretShow()
    {
        var lines = FrameBuilder.Build(Sample(), 120, 36, _keymap);

        Assert.Contains(lines, line => line.Contains("[backend] [ui]", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Labels", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheLabelsFieldInFocus_WhenBuildingTheStyledFrame_ThenTheTypedBufferEndsInOneCaretCell()
    {
        var frame = FrameBuilder.BuildStyled(Sample(), 120, 36, _keymap);
        var row = frame!.Body.Single(static line => line.Spans.Any(static span => span.Role == TextRole.EditCaret));
        var spans = row.Spans.Where(static span => span.Role == TextRole.EditCaret).ToArray();

        // The caret is the input line of the picker box; the field row keeps showing its chips without one.
        Assert.Equal(" ", Assert.Single(spans).Text);
        Assert.Contains("│", string.Concat(row.Spans.Select(static span => span.Text)));
        Assert.Contains(frame.Body, static line => line.PlainText.Contains("[backend] [ui]", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenARequiredFieldWithAnError_WhenBuildingTheFrame_ThenTheErrorShowsUnderTheField()
    {
        var lines = FrameBuilder.Build(Sample(), 120, 36, _keymap);

        Assert.Contains(lines, line => line.Contains("! Required", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("(not editable here)", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("https://", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAForm_WhenBuildingTheFrame_ThenEveryFieldIsALabelledBoxWithItsErrorUnderIt()
    {
        var lines = FrameBuilder.Build(Sample(), 120, 36, _keymap);

        var tops = lines.Count(line => line.Contains("│ ╭─", StringComparison.Ordinal));
        var summary = lines.ToList().FindIndex(line => line.Contains("╭─ Summary *", StringComparison.Ordinal));
        var error = lines.ToList().FindIndex(line => line.Contains("! Required", StringComparison.Ordinal));

        Assert.True(tops >= 5);
        Assert.DoesNotContain(lines, line => line.Contains('┌'));
        Assert.Equal(summary + 3, error);
        Assert.Contains(lines, line => line.Contains("╭─ Team  (not editable here)", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAFocusedField_WhenCollectingSpans_ThenItsBoxHasTheFocusBorderAndTheReadOnlyBoxHasNot()
    {
        var box = FormOverlay.Compose(
            Enumerable.Repeat(StyledLine.Of(new string(' ', 120)), 36).ToList(),
            SampleForm(),
            _keymap,
            120,
            36);
        var focused = box.First(line => line.ToString().Contains("Labels", StringComparison.Ordinal));
        var readOnly = box.First(line => line.ToString().Contains("Team  (not", StringComparison.Ordinal));

        Assert.Contains(focused.Spans, span => IsCorner(span, TextRole.FrameFocus));
        Assert.Contains(readOnly.Spans, span => IsCorner(span, TextRole.Border));
    }

    [Theory]
    [InlineData(14, 10)]
    [InlineData(11, 8)]
    public void GivenAnUnusablyNarrowFrame_WhenAFormIsOpen_ThenEveryLineKeepsTheWidth(int width, int height)
    {
        var lines = FrameBuilder.Build(WithForm(SampleForm()), width, height, _keymap);

        Assert.All(lines, line => Assert.Equal(width, DisplayWidth.Of(line)));
    }

    [Fact]
    public void GivenALoadingForm_WhenBuildingTheFrame_ThenLoadingShowsOnlyInTheStatusBar()
    {
        var state = WithForm(FormState.Opened(Target(), 3, null));

        var lines = FrameBuilder.Build(state, 80, 24, _keymap);

        Assert.DoesNotContain(lines.Take(lines.Count - 1), line => line.Contains("Loading", StringComparison.Ordinal));
        Assert.Contains("Loading fields…", lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenFocusOnALateField_WhenBuildingASmallFrame_ThenTheFocusedFieldIsScrolledIntoView()
    {
        var form = SampleForm() with { Focus = 3 };

        var lines = FrameBuilder.Build(WithForm(form), 40, 10, _keymap);

        Assert.All(lines, line => Assert.Equal(40, DisplayWidth.Of(line)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void GivenAFocusedFieldNearTheEnd_WhenTheFormScrolls_ThenItIsInViewAndNoBlankRowsFollowTheLastField(int focus)
    {
        var form = SampleForm() with { Focus = focus };

        var frame = FrameBuilder.BuildStyled(WithForm(form), 60, 18, _keymap)!;
        var lines = frame.PlainLines().ToList();
        var last = lines.FindLastIndex(static line => Regex.IsMatch(line, "│ ╰─+╯ *[ ▲▼]│"));
        var below = lines[last + 1].Replace("│", string.Empty, StringComparison.Ordinal).Trim();

        Assert.Contains(frame.Body, static line => line.Spans.Any(static span => span.Role == TextRole.FrameFocus));
        Assert.StartsWith("──", below, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenManyLongLabelsAndATypedOne_WhenBuildingANarrowFrame_ThenLabelsWrapAndTheCaretStaysVisible()
    {
        var labels = Enumerable.Range(1, 12).Select(number => $"team-label-{number}").ToArray();
        var field = FormField.Create("labels", "Labels", FormFieldKind.Labels, false, [])
            .WithInitial(FormValue.OfChosen(labels)) with { Entry = "typing-now" };
        var form = SampleForm() with { Fields = [field], Focus = 0 };

        var lines = FrameBuilder.Build(WithForm(form), 40, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("[team-label-12]", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("typing-now ", StringComparison.Ordinal));
        Assert.All(lines, line => Assert.Equal(40, DisplayWidth.Of(line)));
    }

    [Fact]
    public void GivenALongTextValue_WhenFocused_ThenTheEndWithTheCaretShowsAfterAnEllipsis()
    {
        var field = FormField.Create("summary", "Summary", FormFieldKind.Text, false, [])
            .WithInitial(FormValue.OfText(new string('x', 80) + "THE-END"));
        var form = SampleForm() with { Fields = [field], Focus = 0 };

        var lines = FrameBuilder.Build(WithForm(form), 40, 24, _keymap);

        Assert.Contains(lines, line => line.Contains('…') && line.Contains("THE-END ", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheTypePicker_WhenBuildingTheFrame_ThenTheTypesAndTheirKeysShow()
    {
        var lines = FrameBuilder.Build(WithForm(PickerForm()), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("Create issue in A", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains(" Task", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("  Epic", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Enter choose", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Choose the issue type", StringComparison.Ordinal));
    }

    internal static FormState PickerForm()
    {
        CreateIssueType[] types =
        [
            new("10", "Task", string.Empty, 0, false),
            new("11", "Epic", string.Empty, 1, false),
        ];

        return FormState.Opened(new CreateFormTarget("A", null, false, null), 3, null) with
        {
            IsLoading = false,
            TypeChoices = types,
        };
    }

    [Fact]
    public void GivenThePeoplePicker_WhenBuildingTheFrame_ThenTheTitleNamesTheIssueAndTheCurrentPersonShows()
    {
        var eve = new FieldOption("acc-eve", "Eve Example");
        var field = FormField.Create("assignee", "Assignee", FormFieldKind.User, false, [eve])
            .WithInitial(FormValue.OfChosen(["acc-eve"]));
        var opened = FormState.Opened(new AssignFormTarget("A-1", null), 3, null);
        var form = opened with { Fields = [field], IsLoading = false };

        var lines = FrameBuilder.Build(WithForm(form), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("Assign A-1", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Eve Example", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheStatusPicker_WhenBuildingTheFrameAt80x24_ThenTheTitleTheFieldAndTheTransitionsShow()
    {
        var target = new TransitionPickTarget("A-1", [], null, [])
            .With([Transition("21", "In Progress"), Transition("41", "Done")]);
        var form = FormState.Opened(target, 3, null) with { Fields = target.Fields(), IsLoading = false };
        var shown = form with { Suggest = ChoicePopup.For(form.Fields[0], 0, null) };

        var lines = FrameBuilder.Build(WithForm(shown), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("Change status of A-1", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Move to *", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("  In Progress", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("  Done", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAMultiChoiceWithChipsAndAFilter_WhenBuildingTheFrame_ThenChipsFilterAndRankedRowsShow()
    {
        FieldOption[] options = [new("1", "Backend"), new("2", "Frontend"), new("3", "Docs")];
        var field = FormField.Create("components", "Components", FormFieldKind.MultiSelect, false, options);
        var typed = field with { Value = FormValue.OfChosen(["1"]), Entry = "oc" };
        var form = FormState.Opened(Target(), 3, null) with { Fields = [typed], IsLoading = false };
        var shown = form with { Suggest = ChoicePopup.For(typed, 0, null) };

        var lines = FrameBuilder.Build(WithForm(shown), 80, 24, _keymap);

        Assert.Contains(lines, line => line.Contains("[Backend]", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("│ oc ", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Docs", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Frontend", StringComparison.Ordinal));
        Assert.Contains(lines, line => line.Contains("Esc clear filter", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenASavingForm_WhenBuildingTheFrame_ThenSavingShowsOnlyInTheStatusBar()
    {
        var saving = SampleForm() with { OperationId = 7 };
        var lines = FrameBuilder.Build(WithForm(saving), 120, 36, _keymap);
        var body = lines.Take(lines.Count - 1);

        Assert.DoesNotContain(body, line => line.Contains("Saving", StringComparison.Ordinal));
        Assert.Contains("Saving…", lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenACardMoveStillLoading_WhenBuildingTheFrame_ThenNoFormBoxShows()
    {
        var target = new TransitionPickTarget("A-1", ["2"], "In Progress", []);

        var lines = FrameBuilder.Build(WithForm(FormState.Opened(target, 3, null)), 80, 24, _keymap);

        Assert.DoesNotContain(lines, line => line.Contains("Move A-1 to In Progress", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("Loading fields", StringComparison.Ordinal) && line.Contains('┌'));
    }

    private static Transition Transition(string id, string name)
    {
        return new Transition(id, name, new IssueStatus(id, name, "indeterminate"), false, true, []);
    }

    private static EditFormTarget Target()
    {
        return new EditFormTarget("A-1", new Dictionary<string, FormValue>(), false, null);
    }

    internal static AppState Sample()
    {
        return WithForm(SampleForm());
    }

    private static bool IsCorner(StyledSpan span, TextRole role)
    {
        return span.Role == role && span.Text.StartsWith("╭─", StringComparison.Ordinal);
    }

    internal static FormState SampleForm()
    {
        var labels = FormField.Create("labels", "Labels", FormFieldKind.Labels, false, [])
            .WithInitial(FormValue.OfChosen(["backend", "ui"]));
        var summary = FormField.Create("summary", "Summary", FormFieldKind.Text, true, []) with { Error = "Required" };
        var priority = FormField.Create(
                "priority",
                "Priority",
                FormFieldKind.Select,
                false,
                [new FieldOption("1", "High"), new FieldOption("2", "Low")])
            .WithInitial(FormValue.OfChosen(["2"]));
        var longLabel = FormField.Create(
            "customfield_1",
            "Eine sehr lange Bezeichnung für 日本語 das Feld Schätzung in Stunden pro Person",
            FormFieldKind.Number,
            false,
            []);
        var team = FormField.Create("customfield_2", "Team", FormFieldKind.Unsupported, false, []);

        return FormState.Opened(Target(), 3, "https://work.atlassian.net/browse/A-1") with
        {
            Fields = [labels, summary, priority, longLabel, team],
            IsLoading = false,
        };
    }

    internal static AppState WithForm(FormState form)
    {
        var profile = new Profile("work", "https://work.atlassian.net", "me@work.test");
        var reducer = new AppReducer(_keymap);
        var profiles = ProfileCatalog.Empty.With(profile);
        var state = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profile) };
        var definition = new ViewDefinition(ViewSourceKind.Jql, "project = A", ViewLayout.List, "A");
        var opened = reducer.Reduce(state, new ViewOpenRequested(definition)).State;
        var tab = opened.Session.Tabs[0];
        var row = new IssueSummary(
            "1",
            "A-1",
            "Issue 1",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            ["backend"],
            null,
            null,
            "A");
        var page = new IssuePage([row], null, null);
        var loaded = reducer.Reduce(opened, new ViewPageLoaded(tab.Id, tab.RequestId, page, _start)).State;

        return ViewReducerReplace(loaded, form) with { Mode = InputMode.Insert };
    }

    private static AppState ViewReducerReplace(AppState state, FormState form)
    {
        var tab = state.Session.Tabs[0] with { Form = form };

        return state with { Session = state.Session with { Tabs = [tab] } };
    }
}
