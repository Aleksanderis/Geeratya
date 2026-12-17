using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Transitions.Models;

namespace Geeratya.Core.Tests.Detail;

/// <summary>
/// One way to open a field (<c>docs/internal/ui-consistency.md</c>, component 3): every editable field of the Details
/// pane opens as a dropdown under its block, and the same field from a list key or the palette opens the same form
/// (the detail first, then the dropdown), whatever the route.
/// </summary>
[Trait("Os", "Independent")]
public class DetailFieldOpeningTests
{
    private static readonly DateTimeOffset _now = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly IssueStatus _todo = new("1", "To Do", "new");
    private static readonly IssueTypeSummary _story = new("10", "Story", 0, false);

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Theory]
    [InlineData(DetailFieldIds.Status)]
    [InlineData(DetailFieldIds.Priority)]
    [InlineData(DetailFieldIds.Assignee)]
    [InlineData(DetailFieldIds.Reporter)]
    [InlineData(DetailFieldIds.Labels)]
    [InlineData(DetailFieldIds.Estimate)]
    [InlineData(DetailFieldIds.Type)]
    public void GivenAnEditableField_WhenEnterIsPressedOnIt_ThenItOpensAsADropdownUnderTheField(string field)
    {
        var state = OnField(Opened(), field);

        var result = Press(state, "Enter");

        var form = Active(result.State).Form;
        Assert.NotNull(form);
        Assert.Equal(field, form.Dropdown);
        Assert.Equal(InputMode.Insert, result.State.Mode);
    }

    [Theory]
    [InlineData("Space i a", DetailFieldIds.Assignee)]
    [InlineData("Space w", DetailFieldIds.Assignee)]
    [InlineData("Space c", DetailFieldIds.Status)]
    [InlineData("Space i s", DetailFieldIds.Status)]
    [InlineData("Space i t", DetailFieldIds.Type)]
    public void GivenAListKey_WhenPressed_ThenTheDetailOpensAndTheSameDropdownHangsUnderTheField(
        string keys,
        string field)
    {
        var fromList = Keys(Listed(), keys.Split(' '));
        var fromDetails = Press(OnField(Opened(), field), "Enter");

        var list = Active(fromList);
        var details = Active(fromDetails.State);
        Assert.Single(list.Detail);
        Assert.Equal(field, list.Form!.Dropdown);
        Assert.Equal(details.Form!.Dropdown, list.Form.Dropdown);
        Assert.Equal(details.Form.Target.GetType(), list.Form.Target.GetType());
        Assert.Equal(details.Form.Target.Title, list.Form.Target.Title);
    }

    [Theory]
    [InlineData("priority", DetailFieldIds.Priority)]
    [InlineData("labels", DetailFieldIds.Labels)]
    [InlineData("estimate", DetailFieldIds.Estimate)]
    [InlineData("assign", DetailFieldIds.Assignee)]
    [InlineData("status", DetailFieldIds.Status)]
    [InlineData("type", DetailFieldIds.Type)]
    public void GivenAPaletteCommand_WhenRun_ThenTheDetailOpensAndTheSameDropdownHangsUnderTheField(
        string command,
        string field)
    {
        var opened = _reducer.Reduce(
            Listed() with { Mode = InputMode.Command, PaletteText = command },
            new KeyPressed("Enter"));

        var tab = Active(opened.State);
        Assert.Single(tab.Detail);
        Assert.Equal(field, tab.Form!.Dropdown);
    }

    [Fact]
    public void GivenAList_WhenTypeCommandRunsAndTheIssueLoads_ThenTheCursorStaysOnTheTypeRow()
    {
        var opened = _reducer.Reduce(
            Listed() with { Mode = InputMode.Command, PaletteText = "type" },
            new KeyPressed("Enter")).State;

        var tab = Active(opened);
        var request = tab.Detail[0].IssueRequest;
        var loaded = _reducer.Reduce(opened, new IssueDetailLoaded(tab.Id, request, Issue(), _now)).State;
        string[] editable = [DetailFieldIds.Priority, DetailFieldIds.Reporter, DetailFieldIds.Type];
        var known = _reducer.Reduce(loaded, new IssueEditableLoaded(tab.Id, "A-1", editable)).State;

        Assert.Equal(DetailFieldIds.Type, SideTarget(known));
        Assert.Equal(DetailFieldIds.Type, Active(known).Form!.Dropdown);
    }

    [Fact]
    public void GivenAnOrdinaryIssue_WhenParentCommandRuns_ThenTheDropdownHangsUnderTheEpicRow()
    {
        var opened = _reducer.Reduce(
            Opened() with { Mode = InputMode.Command, PaletteText = "parent" },
            new KeyPressed("Enter"));

        var tab = Active(opened.State);
        Assert.Equal(DetailFieldIds.Epic, tab.Form!.Dropdown);
        Assert.Equal(DetailFieldIds.Epic, SideTarget(opened.State));
    }

    [Fact]
    public void GivenAnOrdinaryIssue_WhenTheParentKeyIsPressed_ThenTheDropdownHangsUnderTheEpicRow()
    {
        var pressed = Keys(Opened(), ["Space", "i", "p"]);

        Assert.Equal(DetailFieldIds.Epic, Active(pressed).Form!.Dropdown);
        Assert.Equal(DetailFieldIds.Epic, SideTarget(pressed));
    }

    [Fact]
    public void GivenAList_WhenTheParentKeyIsPressedAndTheIssueLoads_ThenTheDropdownMovesUnderTheEpicRow()
    {
        var pressed = Keys(Listed(), ["Space", "i", "p"]);

        var tab = Active(pressed);
        var request = tab.Detail[0].IssueRequest;
        var loaded = _reducer.Reduce(pressed, new IssueDetailLoaded(tab.Id, request, Issue(), _now)).State;
        string[] editable = [DetailFieldIds.Parent];
        var known = _reducer.Reduce(loaded, new IssueEditableLoaded(tab.Id, "A-1", editable)).State;

        Assert.Equal(DetailFieldIds.Epic, Active(known).Form!.Dropdown);
        Assert.Equal(DetailFieldIds.Epic, SideTarget(known));
    }

    [Fact]
    public void GivenABoard_WhenTheParentKeyIsPressed_ThenTheFormOpensOverTheCard()
    {
        var pressed = Keys(Listed(ViewLayout.Columns), ["Space", "i", "p"]);

        Assert.Empty(Active(pressed).Detail);
        var target = Assert.IsType<EditFormTarget>(Active(pressed).Form!.Target);
        Assert.Equal(FormFieldIds.Parent, target.OnlyId);
    }

    [Fact]
    public void GivenABoard_WhenTheTypeKeyIsPressed_ThenTheDetailOpensWithTheTypeDropdown()
    {
        var pressed = Keys(Listed(ViewLayout.Columns), ["Space", "i", "t"]);

        Assert.Single(Active(pressed).Detail);
        Assert.Equal(DetailFieldIds.Type, Active(pressed).Form!.Dropdown);
    }

    [Fact]
    public void GivenEditMetadataWithoutParent_WhenParentCommandRuns_ThenNothingOpensAndItSaysSo()
    {
        var state = Opened();
        var tab = Active(state);
        var refused = _reducer.Reduce(state, new IssueEditableLoaded(tab.Id, "A-1", [DetailFieldIds.Priority])).State;

        var result = _reducer.Reduce(
            refused with { Mode = InputMode.Command, PaletteText = "parent" },
            new KeyPressed("Enter"));

        Assert.Null(Active(result.State).Form);
        Assert.Equal("Parent cannot be edited on this issue.", result.State.Message);
    }

    [Fact]
    public void GivenASubtask_WhenTypeCommandRuns_ThenPickingATypeAsksAndSendsAConversion()
    {
        var shown = Press(Listed(), "Enter").State;
        var detail = Active(shown).Detail[0];
        var subtask = Issue() with
        {
            IssueType = new IssueTypeSummary("11", "Sub-task", -1, true),
            Parent = new IssueStub("A-9", "Parent", Issue().Status, Issue().IssueType),
        };
        var loaded = _reducer.Reduce(
            shown,
            new IssueDetailLoaded(Active(shown).Id, detail.IssueRequest, subtask, _now)).State;

        var result = _reducer.Reduce(
            loaded with { Mode = InputMode.Command, PaletteText = "type" },
            new KeyPressed("Enter"));

        var tab = Active(result.State);
        var field = FormField.Create(
            FormFieldIds.IssueType,
            "Issue Type",
            FormFieldKind.Select,
            true,
            [new FieldOption("10008", "Story")]);
        var listed = _reducer.Reduce(result.State, new FormMetadataLoaded(tab.Id, tab.Form!.RequestId, [field])).State;
        var asked = Press(listed, "Enter").State;

        var saved = Press(asked, "y");

        var request = Assert.IsType<ConvertSubtaskRequest>(
            Assert.Single(saved.Effects.OfType<ExecuteWriteEffect>()).Request);
        Assert.Equal(subtask.Parent?.Key, request.ParentKey);
        Assert.NotNull(request.ParentKey);
    }

    private AppState OnField(AppState state, string field)
    {
        var side = Press(state, "Ctrl-l").State;

        for (var step = 0; step < 30 && SideTarget(side) != field; step++)
        {
            side = Press(side, "j").State;
        }

        Assert.Equal(field, SideTarget(side));

        return side;
    }

    private static string? SideTarget(AppState state)
    {
        var detail = Active(state).Detail[^1];

        return detail.Document!.Side!.Targets[detail.SideCursor!.Value]?.Value;
    }

    private static TabState Active(AppState state)
    {
        return state.Session.Tabs.Single(tab => tab.Id == state.Session.Active);
    }

    private ReduceResult Press(AppState state, string key)
    {
        return _reducer.Reduce(state, new KeyPressed(key));
    }

    private AppState Keys(AppState state, string[] keys)
    {
        return Keys(new ReduceResult(state, []), keys).State;
    }

    private ReduceResult Keys(ReduceResult start, string[] keys)
    {
        var result = start;

        foreach (var key in keys)
        {
            result = Press(result.State, key);
        }

        return result;
    }

    private AppState Opened()
    {
        var shown = Press(Listed(), "Enter").State;
        var detail = Active(shown).Detail[0];
        var loaded = _reducer.Reduce(
            shown,
            new IssueDetailLoaded(Active(shown).Id, detail.IssueRequest, Issue() with { Estimate = 3 }, _now)).State;
        string[] editable =
        [
            DetailFieldIds.Priority,
            DetailFieldIds.Assignee,
            DetailFieldIds.Labels,
            DetailFieldIds.Reporter,
            DetailFieldIds.Parent,
            DetailFieldIds.Type,
        ];

        return _reducer.Reduce(loaded, new IssueEditableLoaded(Active(loaded).Id, "A-1", editable)).State;
    }

    private AppState Listed()
    {
        return Listed(ViewLayout.List);
    }

    private AppState Listed(ViewLayout layout)
    {
        var profiles = ProfileCatalog.Empty.With(_work);
        var start = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profiles.Active) };
        var sized = _reducer.Reduce(start, new ViewportChanged(30, 120)).State;
        var definition = new ViewDefinition(ViewSourceKind.Jql, "project = A", layout, "project = A");
        var opened = _reducer.Reduce(sized, new ViewOpenRequested(definition));
        var tab = Active(opened.State);
        var row = new IssueSummary("1", "A-1", "Issue 1", _todo, _story, null, null, [], null, null, "A");

        return _reducer.Reduce(
            opened.State,
            new ViewPageLoaded(tab.Id, tab.RequestId, new IssuePage([row], null, null), _now)).State;
    }

    private static IssueDetail Issue()
    {
        return new IssueDetail(
            "1",
            "A-1",
            "Issue 1",
            _todo,
            _story,
            "Medium",
            new IssueAssignee("acc-eve", "Eve Example"),
            new IssueAssignee("acc-ola", "Ola Nordmann"),
            ["backend"],
            _now.AddDays(-3),
            _now.AddHours(-1),
            "A",
            null,
            null,
            [],
            [],
            []);
    }
}
