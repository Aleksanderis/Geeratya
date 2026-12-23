using Geeratya.Core.Detail;
using Geeratya.Core.Forms;
using Geeratya.Core.Keymap;
using Geeratya.Core.Menus;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Core.Writes;
using Geeratya.Jira.Comments.Models;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Paging;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Transport;
using Geeratya.Jira.Writes.Models;

namespace Geeratya.Core.Tests.Detail;

/// <summary>The issue keys act on the child issue row under the cursor of an epic (#1148).</summary>
[Trait("Os", "Independent")]
public partial class ChildRowTargetTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Profile _work = new("work", "https://work.atlassian.net", "me@work.test");
    private static readonly IssueStatus _todo = new("1", "To Do", "new");
    private static readonly IssueTypeSummary _epic = new("9", "Epic", 1, false);
    private static readonly IssueTypeSummary _story = new("10", "Story", 0, false);
    private static readonly IssueAssignee _eve = new("acc-eve", "Eve Example");

    private readonly AppReducer _reducer = new(DefaultKeymap.Load());

    [Fact]
    public void GivenTheCursorOnAChild_WhenAskingForTheTarget_ThenItIsTheChild()
    {
        var target = IssueTargets.Of(OnLine(Opened(), "A-2"));

        // Both take a child issue: the row of an epic stands for the epic there.
        Assert.Equal(new IssueTarget("A-2", false) { TakesChildren = true }, target);
        Assert.Equal(new IssueTarget("A-1", false) { TakesChildren = true }, IssueTargets.Of(Opened()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenTheMenuOfAnOpenIssue_WhenItIsAnEpicOrNot_ThenCreateChildIsOfferedOnlyOnTheEpic(bool epic)
    {
        var state = Opened();

        if (!epic)
        {
            var tab = Active(state);
            var issue = Top(state).Issue! with { IssueType = _story };
            var detail = Top(state) with { Issue = issue, Children = null };

            state = state with
            {
                Session = state.Session with { Tabs = [tab with { Detail = [detail] }] },
            };
        }

        var menu = ContextMenus.For(state)!;

        Assert.Equal(epic, menu.Items.Any(item => item.Action == ActionIds.IssueCreateChild));
    }

    [Fact]
    public void GivenTheCursorOnAChild_WhenPressingTheStatusKey_ThenThePickerOpensForTheChildAndNamesIt()
    {
        var result = Press(OnLine(Opened(), "A-2"), "Space", "i", "s");

        var effect = Assert.IsType<LoadFormMetadataEffect>(Assert.Single(result.Effects));
        Assert.Equal("A-2", effect.Target.IssueKey);
        Assert.Contains("Child work", effect.Target.Title);
    }

    [Fact]
    public void GivenTheCursorOnAChild_WhenPressingTheAssignKey_ThenThePeoplePickerStartsOnItsAssignee()
    {
        var result = Press(OnLine(Opened(), "A-2"), "Space", "i", "a");

        var target = Assert.IsType<AssignFormTarget>(Active(result.State).Form!.Target);
        Assert.Equal("A-2", target.Key);
        Assert.Equal(_eve, target.Current);
    }

    [Fact]
    public void GivenTheCursorOnAChild_WhenAssigningToMe_ThenTheChildIsWrittenAndTheEpicReloads()
    {
        var asked = Press(OnLine(Opened(), "A-2"), "Space", "i", "m");

        var write = Assert.IsType<ExecuteWriteEffect>(Assert.Single(asked.Effects, effect => effect is ExecuteWriteEffect));
        Assert.Equal("A-2", Assert.IsType<AssignRequest>(write.Request).Key);

        var operation = Assert.Single(asked.State.Session.Operations);
        var done = _reducer.Reduce(asked.State, new WriteSucceeded(operation.Id, _now, []));

        Assert.Contains(done.Effects, effect => effect is LoadIssueDetailEffect { Key: "A-1" });
    }

    [Theory]
    [InlineData("e")]
    [InlineData("p")]
    [InlineData("l")]
    [InlineData("t")]
    public void GivenTheCursorOnAChild_WhenPressingAnEditKey_ThenTheChildOpensAndTheFormTargetsIt(string key)
    {
        var result = Press(OnLine(Opened(), "A-2"), "Space", "i", key);

        Assert.Equal("A-2", Active(result.State).Detail[^1].Key);
        Assert.Equal("A-2", Active(result.State).Form!.Target.IssueKey);
    }

    [Fact]
    public void GivenTheCursorOnAChild_WhenCreatingASubtask_ThenTheChildIsItsParent()
    {
        var result = Press(OnLine(Opened(), "A-2"), "Space", "i", "C");

        var target = Assert.IsType<CreateFormTarget>(Active(result.State).Form!.Target);
        Assert.Equal("A-2", target.ParentKey);
    }

    [Fact]
    public void GivenAChildDeletedFromItsEpic_WhenJiraConfirms_ThenTheEpicReloads()
    {
        var asked = Press(OnLine(Opened(), "A-2"), "Space", "i", "d");
        var pending = asked.State.Session.PendingDelete!;
        Assert.Equal("A-2", pending.Key);

        var counted = _reducer.Reduce(asked.State, new SubtasksCounted(pending.RequestId, 0, false, _now));
        var confirmed = Press(counted.State, "y");
        var operation = Assert.Single(confirmed.State.Session.Operations);
        var done = _reducer.Reduce(confirmed.State, new WriteSucceeded(operation.Id, _now, []));

        Assert.Contains(done.Effects, effect => effect is LoadIssueDetailEffect { Key: "A-1" });
    }

    [Fact]
    public void GivenAWriteOnAChild_WhenTheEpicAndItsChildrenReload_ThenTheChildStaysTheTarget()
    {
        var (state, epic, children) = Reloading();

        var reloaded = _reducer.Reduce(state, epic).State;
        Assert.Equal("A-2", IssueTargets.Of(reloaded)!.Key);

        var listed = _reducer.Reduce(reloaded, children(Top(reloaded).ChildrenRequest)).State;
        Assert.Equal("A-2", IssueTargets.Of(listed)!.Key);
    }

    [Fact]
    public void GivenAWriteOnAChild_WhenTheChildrenReloadFails_ThenTheRowsStayWithTheErrorLine()
    {
        var (state, epic, _) = Reloading();
        var reloaded = _reducer.Reduce(state, epic).State;
        var error = new JiraError(JiraErrorKind.Unexpected, null, "Search broke");

        var failed = _reducer.Reduce(reloaded, new IssueDetailFailed(Active(reloaded).Id, Top(reloaded).ChildrenRequest, error)).State;

        Assert.Equal("A-2", IssueTargets.Of(failed)!.Key);
        Assert.Contains(Top(failed).Document!.Lines, line => line.PlainText.Contains("Search broke", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAWriteOnAChild_WhenTheEpicHasNotReloadedYet_ThenTheChildRowHoldsTheNewValue()
    {
        var (state, _, _) = Reloading();

        var picker = Press(state, "Space", "i", "a");

        var target = Assert.IsType<AssignFormTarget>(Active(picker.State).Form!.Target);
        Assert.Equal("acc-me", target.Current!.AccountId);
    }

    [Fact]
    public void GivenAWriteOnAChildThatJiraRefuses_WhenItRollsBack_ThenTheChildRowHoldsTheOldValue()
    {
        var asked = Press(OnLine(Opened(), "A-2"), "Space", "i", "m");
        var operation = Assert.Single(asked.State.Session.Operations);
        var error = new WriteError(WriteErrorKind.Permission, 403, "No", [], []);

        var failed = _reducer.Reduce(asked.State, new WriteFailed(operation.Id, _now, error)).State;

        Assert.Equal(_eve, Assert.Single(Top(failed).Children!).Assignee);
    }

    [Fact]
    public void GivenAChildDeleted_WhenTheEpicHasNotReloadedYet_ThenItsRowIsGone()
    {
        var asked = Press(OnLine(Opened(), "A-2"), "Space", "i", "d");
        var counted = _reducer.Reduce(asked.State, new SubtasksCounted(asked.State.Session.PendingDelete!.RequestId, 0, false, _now));
        var confirmed = Press(counted.State, "y");
        var operation = Assert.Single(confirmed.State.Session.Operations);

        var done = _reducer.Reduce(confirmed.State, new WriteSucceeded(operation.Id, _now, [])).State;

        Assert.Empty(Top(done).Children!);
        Assert.DoesNotContain(Top(done).Document!.Lines, line => line.PlainText.Contains("A-2", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheCursorOnAChild_WhenPressingTheLabelsKey_ThenTheFormStartsFromItsLabels()
    {
        var result = Press(OnLine(Opened(), "A-2"), ":", "l", "a", "b", "e", "l", "s", "Enter");

        var target = Assert.IsType<EditFormTarget>(Active(result.State).Form!.Target);
        Assert.Equal("A-2", target.Key);
        Assert.Equal(["kept"], target.Known[FormFieldIds.Labels].Chosen);
    }

    // Assign to me on the child, confirmed by Jira: the state waits for the epic, the returned replies answer it.
    private (AppState State, IssueDetailLoaded Epic, Func<long, IssueChildrenLoaded> Children) Reloading()
    {
        var asked = Press(OnLine(Opened(), "A-2"), "Space", "i", "m");
        var operation = Assert.Single(asked.State.Session.Operations);
        var done = _reducer.Reduce(asked.State, new WriteSucceeded(operation.Id, _now, []));
        var load = Assert.Single(done.Effects.OfType<LoadIssueDetailEffect>());
        var tab = Active(done.State).Id;
        var page = new IssuePage([Summary("A-2", "Child work", _story, _eve)], null, null);

        return (
            done.State,
            new IssueDetailLoaded(tab, load.RequestId, Epic(), _now),
            request => new IssueChildrenLoaded(tab, request, page, _now));
    }

    private static IssueDetail Epic()
    {
        return new IssueDetail(
            "1", "A-1", "Big work", _todo, _epic, "High", null, _eve, [], _now.AddDays(-3), _now.AddHours(-1), "A", null, null, [], [], []);
    }

    private static TabState Active(AppState state)
    {
        return state.Session.Tabs.Single(tab => tab.Id == state.Session.Active);
    }

    private static DetailState Top(AppState state)
    {
        return Active(state).Detail[^1];
    }

    private AppState OnLine(AppState state, string text)
    {
        var steps = 0;

        while (!Top(state).Document!.Lines[Top(state).Cursor].PlainText.Contains(text, StringComparison.Ordinal)
            && steps++ < Top(state).Document!.Lines.Count + 100)
        {
            state = Press(state, "j").State;
        }

        Assert.Contains(text, Top(state).Document!.Lines[Top(state).Cursor].PlainText, StringComparison.Ordinal);

        return state;
    }

    private ReduceResult Press(AppState state, params string[] keys)
    {
        var result = new ReduceResult(state, []);
        var effects = new List<Effect>();

        foreach (var key in keys)
        {
            result = _reducer.Reduce(result.State, new KeyPressed(key));
            effects.AddRange(result.Effects);
        }

        return new ReduceResult(result.State, effects);
    }

    private AppState Opened()
    {
        var profiles = ProfileCatalog.Empty.With(_work);
        var session = SiteSession.Empty(profiles.Active) with { Connection = new Connected("Me Myself", "acc-me") };
        var start = AppState.Initial with { Profiles = profiles, Session = session };
        var sized = _reducer.Reduce(start, new ViewportChanged(9, 80)).State;
        var definition = new ViewDefinition(ViewSourceKind.Jql, "project = A", ViewLayout.List, "project = A");
        var opened = _reducer.Reduce(sized, new ViewOpenRequested(definition));
        var tab = Active(opened.State);
        var row = Summary("A-1", "Big work", _epic, null);
        var listed = _reducer.Reduce(opened.State, new ViewPageLoaded(tab.Id, tab.RequestId, new IssuePage([row], null, null), _now)).State;
        var shown = Press(listed, "Enter").State;
        var detail = Active(shown).Detail[0];
        var loaded = _reducer.Reduce(shown, new IssueDetailLoaded(tab.Id, detail.IssueRequest, Epic(), _now)).State;
        var commentPage = new OffsetPage<IssueComment>([], 0, DetailPaging.CommentPageSize, 0, true);
        var commented = _reducer.Reduce(loaded, new IssueCommentsLoaded(tab.Id, detail.CommentsRequest, commentPage, _now)).State;
        var children = new IssuePage([Summary("A-2", "Child work", _story, _eve)], null, null);

        return _reducer.Reduce(commented, new IssueChildrenLoaded(tab.Id, Active(commented).Detail[0].ChildrenRequest, children, _now)).State;
    }

    private static IssueSummary Summary(string key, string summary, IssueTypeSummary type, IssueAssignee? assignee)
    {
        return new IssueSummary("1", key, summary, _todo, type, null, assignee, ["kept"], null, null, "A");
    }
}
