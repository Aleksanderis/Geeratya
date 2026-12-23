using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Create.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Detail;

/// <summary>A created child issue or sub-task is listed under its parent at once (#1170).</summary>
public partial class ChildRowTargetTests
{
    private static readonly IssueTypeSummary _subtaskType = new("12", "Sub-task", -1, true);

    [Fact]
    public void GivenTheOpenEpic_WhenAChildIssueIsCreated_ThenItsRowIsListedAndStaysWhenTheSearchMissesIt()
    {
        var done = Created(Opened(), Summary("A-9", "New story", _story, null), "Space", "i", "n");

        Assert.Equal(["A-2", "A-9"], Top(done.State).Children!.Select(row => row.Key));
        Assert.Contains("New story", Text(done.State));
        Assert.Contains("To Do", Line(done.State, "New story"));

        var load = Assert.Single(done.Effects.OfType<LoadIssueDetailEffect>());
        var tab = Active(done.State).Id;
        var reloaded = _reducer.Reduce(done.State, new IssueDetailLoaded(tab, load.RequestId, Epic(), _now)).State;
        var stale = new IssuePage([Summary("A-2", "Child work", _story, _eve)], null, null);
        var listed = _reducer
            .Reduce(reloaded, new IssueChildrenLoaded(tab, Top(reloaded).ChildrenRequest, stale, _now))
            .State;

        Assert.Equal(["A-2", "A-9"], Top(listed).Children!.Select(row => row.Key));
    }

    [Fact]
    public void GivenACreatedChild_WhenAReplyComesAfterTheLagWindow_ThenTheSearchIsTheTruthAgain()
    {
        var done = Created(Opened(), Summary("A-9", "New story", _story, null), "Space", "i", "n");
        var load = Assert.Single(done.Effects.OfType<LoadIssueDetailEffect>());
        var tab = Active(done.State).Id;
        var later = _now + CreatedIssues.Lag + TimeSpan.FromSeconds(1);
        var reloaded = _reducer.Reduce(done.State, new IssueDetailLoaded(tab, load.RequestId, Epic(), later)).State;
        var page = new IssuePage([Summary("A-2", "Child work", _story, _eve)], null, null);

        var listed = _reducer
            .Reduce(reloaded, new IssueChildrenLoaded(tab, Top(reloaded).ChildrenRequest, page, later))
            .State;

        Assert.Equal(["A-2"], Top(listed).Children!.Select(row => row.Key));
        Assert.Empty(listed.Session.Created);
    }

    [Fact]
    public void GivenASubtaskOfTheEpic_WhenCreated_ThenItIsOnlyInTheSubtaskPaneWithItsCount()
    {
        var row = Summary("A-9", "Small step", _subtaskType, null);

        var done = Created(Opened(), row, "Space", "i", "C");

        Assert.Contains("Sub-tasks 1", Text(done.State));
        Assert.Contains("0 of 1 done", Text(done.State));
        Assert.Contains("Child issues 1", Text(done.State));
        var lines = Top(done.State).Document!.Lines;

        Assert.Single(lines, line => line.PlainText.Contains("Small step", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheFocusedChildRow_WhenASubtaskIsCreated_ThenItIsOnTheChild()
    {
        var row = Summary("A-9", "Small step", _subtaskType, null);

        var done = Created(OnLine(Opened(), "A-2"), row, "Space", "i", "C");

        Assert.Equal("A-2", Assert.Single(done.State.Session.Created).ParentKey);
    }

    [Fact]
    public void GivenTwoTabsShowingTheEpic_WhenAChildIsCreated_ThenBothListItAndADeleteForgetsIt()
    {
        var state = Opened();
        var other = Active(state) with { Id = new TabId(999) };
        var two = state with { Session = state.Session with { Tabs = [.. state.Session.Tabs, other] } };

        var done = Created(two, Summary("A-9", "New story", _story, null), "Space", "i", "n").State;

        Assert.All(done.Session.Tabs, tab => Assert.Contains(tab.Detail[^1].Children!, row => row.Key == "A-9"));

        var removed = WriteRemoval.Apply(done, ["A-9"]);

        Assert.Empty(removed.Session.Created);
        Assert.All(
            removed.Session.Tabs,
            tab => Assert.DoesNotContain(tab.Detail[^1].Children!, row => row.Key == "A-9"));
    }

    [Fact]
    public void GivenABoardCardOfTheParent_WhenASubtaskIsRemembered_ThenTheCardListsItOnce()
    {
        var opened = Opened();
        var tab = Active(opened);
        var definition = tab.Definition with { Source = ViewSourceKind.Board, Layout = ViewLayout.Columns };
        var tabs = new[] { tab with { Definition = definition } };
        var board = opened with { Session = opened.Session with { Tabs = tabs } };
        var created = new CreatedChild("A-1", Summary("A-9", "Small step", _subtaskType, null), _now);

        var listed = CreatedIssues.Apply(CreatedIssues.Remember(board, created), _now);

        Assert.Equal("A-9", Assert.Single(Active(listed).Rows[0].Subtasks).Key);
    }

    [Fact]
    public void GivenTheCursorOnTheNewRow_WhenALaggingReplyArrives_ThenTheCursorStaysOnIt()
    {
        var done = Created(Opened(), Summary("A-9", "New story", _story, null), "Space", "i", "n");
        var load = Assert.Single(done.Effects.OfType<LoadIssueDetailEffect>());
        var tab = Active(done.State).Id;
        var reloaded = _reducer.Reduce(done.State, new IssueDetailLoaded(tab, load.RequestId, Epic(), _now)).State;
        var onRow = OnLine(reloaded, "A-9");
        var stale = new IssuePage([Summary("A-2", "Child work", _story, _eve)], null, null);

        var listed = _reducer
            .Reduce(onRow, new IssueChildrenLoaded(tab, Top(onRow).ChildrenRequest, stale, _now))
            .State;

        Assert.Equal("A-9", IssueTargets.Of(listed)!.Key);
    }

    [Theory]
    [InlineData("parent")]
    [InlineData("issuetype")]
    public void GivenACreatedChild_WhenItsParentOrTypeIsChanged_ThenItIsForgotten(string field)
    {
        var done = Created(Opened(), Summary("A-9", "New story", _story, null), "Space", "i", "n").State;
        var change = new FieldChange(field, FormFieldKind.Text, FormValue.OfText("x"));

        var written = Written(done, new EditRequest("A-9", [change]));

        Assert.Empty(written.Session.Created);
    }

    [Fact]
    public void GivenACreatedSubtask_WhenItIsConverted_ThenItIsForgotten()
    {
        var done = Created(Opened(), Summary("A-9", "Small step", _subtaskType, null), "Space", "i", "C").State;

        var written = Written(done, new ConvertSubtaskRequest("A-9", "10", "Story", "A-1"));

        Assert.Empty(written.Session.Created);
    }

    [Fact]
    public void GivenABoardCardOfTheParent_WhenAPageMissesTheNewSubtask_ThenTheCardStillListsIt()
    {
        var profiles = ProfileCatalog.Empty.With(_work);
        var start = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profiles.Active) };
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var created = new CreatedChild("A-1", Summary("A-9", "Small step", _subtaskType, null), _now);
        var remembered = CreatedIssues.Remember(opened, created);
        var tab = Active(remembered);
        var page = new IssuePage([Summary("A-1", "Big work", _story, null)], null, null);

        var loaded = _reducer.Reduce(remembered, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;

        Assert.Equal("A-9", Assert.Single(Active(loaded).Rows[0].Subtasks).Key);
    }

    [Fact]
    public void GivenTheCursorOnANewSubtask_WhenTheReloadedIssueOmitsIt_ThenTheCursorStaysOnIt()
    {
        var done = Created(Opened(), Summary("A-9", "Small step", _subtaskType, null), "Space", "i", "C");
        var load = Assert.Single(done.Effects.OfType<LoadIssueDetailEffect>());
        var onRow = OnLine(done.State, "A-9");
        var reply = new IssueDetailLoaded(Active(onRow).Id, load.RequestId, Epic(), _now);

        var reloaded = _reducer.Reduce(onRow, reply).State;

        Assert.Equal("A-9", IssueTargets.Of(reloaded)!.Key);
    }

    [Fact]
    public void GivenABoardCardWithANewSubtask_WhenAWriteReadsTheCardBackWithoutIt_ThenTheCardStillListsIt()
    {
        var profiles = ProfileCatalog.Empty.With(_work);
        var start = AppState.Initial with { Profiles = profiles, Session = SiteSession.Empty(profiles.Active) };
        var definition = new ViewDefinition(ViewSourceKind.Board, "4", ViewLayout.Columns, "Board");
        var opened = _reducer.Reduce(start, new ViewOpenRequested(definition)).State;
        var tab = Active(opened);
        var card = Summary("A-1", "Big work", _story, null);
        var page = new IssuePage([card], null, null);
        var loaded = _reducer.Reduce(opened, new ViewPageLoaded(tab.Id, tab.RequestId, page, _now)).State;
        var created = new CreatedChild("A-1", Summary("A-9", "Small step", _subtaskType, null), _now);
        var remembered = CreatedIssues.Remember(loaded, created);
        var change = new FieldChange("summary", FormFieldKind.Text, FormValue.OfText("Bigger work"));

        var written = Written(remembered, new EditRequest("A-1", [change]), card with { Summary = "Bigger work" });

        Assert.Equal("Bigger work", Active(written).Rows[0].Summary);
        Assert.Equal("A-9", Assert.Single(Active(written).Rows[0].Subtasks).Key);
    }

    // A write of the request, confirmed by Jira with the rows it read back.
    private AppState Written(AppState state, WriteRequest request, params IssueSummary[] rows)
    {
        var sent = _reducer.Reduce(state, new WriteRequested(Active(state).Id, request, _now, true)).State;
        var operation = Assert.Single(sent.Session.Operations);

        return _reducer.Reduce(sent, new WriteSucceeded(operation.Id, _now, rows)).State;
    }

    private static string Text(AppState state)
    {
        return string.Join('\n', Top(state).Document!.Lines.Select(line => line.PlainText));
    }

    private static string Line(AppState state, string text)
    {
        var lines = Top(state).Document!.Lines;

        return lines.First(line => line.PlainText.Contains(text, StringComparison.Ordinal)).PlainText;
    }

    // Opens the create form with the keys, chooses the first type, types a summary, submits, and confirms the write.
    private ReduceResult Created(AppState state, IssueSummary row, params string[] keys)
    {
        var opened = Press(state, keys);
        var tab = Active(opened.State);
        CreateIssueType[] types =
        [
            new("10", "Story", string.Empty, 0, false),
            new("12", "Sub-task", string.Empty, -1, true),
        ];
        var chosen = _reducer.Reduce(opened.State, new FormTypesLoaded(tab.Id, tab.Form!.RequestId, types));
        var picked = Press(chosen.State, "Enter").State;
        var summary = FormField.Create(FormFieldIds.Summary, "Summary", FormFieldKind.Text, true, []);
        var parent = FormField.Create(FormFieldIds.Parent, "Parent", FormFieldKind.Parent, false, []);
        var request = Active(picked).Form!.RequestId;
        var loaded = _reducer.Reduce(picked, new FormMetadataLoaded(tab.Id, request, [summary, parent])).State;
        var submitted = Press(loaded, "x", "Ctrl-s").State;
        var operation = Assert.Single(submitted.Session.Operations);

        return _reducer.Reduce(submitted, new WriteSucceeded(operation.Id, _now, [row], CreatedKey: row.Key));
    }
}
