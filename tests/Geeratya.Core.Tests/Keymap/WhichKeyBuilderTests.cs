using Geeratya.Core.Detail;
using Geeratya.Core.Keymap;

namespace Geeratya.Core.Tests.Keymap;

[Trait("Os", "Independent")]
public class WhichKeyBuilderTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Fact]
    public void GivenSpaceI_WhenBuildingRows_ThenIssueActionsAreGroupedByPurposeAlphabetically()
    {
        var rows = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space i");
        var headers = rows.Where(row => row.IsHeader).Select(row => row.Label).ToList();

        Assert.Equal(["Create", "Delete", "Edit", "Links", "People", "Workflow"], headers);
        Assert.Equal(
            ["Change status"],
            rows.SkipWhile(row => row.Label != "Workflow").Skip(1).TakeWhile(row => !row.IsBlank).Select(row => row.Label));
    }

    [Fact]
    public void GivenTheHintGroups_WhenComparedWithTheCatalog_ThenEveryGroupedIdExists()
    {
        var ids = ActionCatalog.All.Select(definition => definition.Id).ToHashSet();

        Assert.All(HintGroups.Ids, id => Assert.Contains(id, ids));
    }

    [Fact]
    public void GivenTheDefaultKeymap_WhenListingTheIssueGroup_ThenEveryActionHasAHeading()
    {
        var actions = _keymap.NextKeys(InputMode.Normal, "Space i").Select(next => next.Action!);

        Assert.All(actions, action => Assert.NotNull(HintGroups.Of(action)));
    }

    [Fact]
    public void GivenAGroupedAction_WhenItsKeyIsRemapped_ThenItStaysInItsGroup()
    {
        var keymap = new KeymapTable(
        [
            new KeyBinding(InputMode.Normal, "Space i Z", "issue.transition"),
            new KeyBinding(InputMode.Normal, "Space i a", "issue.assign"),
            new KeyBinding(InputMode.Normal, "Space i m", "issue.assign-me"),
            new KeyBinding(InputMode.Normal, "Space i c", "issue.create"),
            new KeyBinding(InputMode.Normal, "Space i d", "issue.delete"),
        ]);
        var rows = WhichKeyBuilder.Build(keymap, InputMode.Normal, "Space i");

        Assert.Equal(["Z"], rows.SkipWhile(row => row.Label != "Workflow").Skip(1).Select(row => row.Key));
    }

    [Fact]
    public void GivenFewerThanFiveRows_WhenBuilding_ThenTheListIsFlat()
    {
        var keymap = new KeymapTable(
        [
            new KeyBinding(InputMode.Normal, "Space i c", "issue.create"),
            new KeyBinding(InputMode.Normal, "Space i a", "issue.assign"),
            new KeyBinding(InputMode.Normal, "Space i d", "issue.delete"),
            new KeyBinding(InputMode.Normal, "Space i s", "issue.transition"),
        ]);
        var rows = WhichKeyBuilder.Build(keymap, InputMode.Normal, "Space i");

        Assert.All(rows, row => Assert.False(row.IsHeader || row.IsBlank));
        Assert.Equal(4, rows.Count);
    }

    [Fact]
    public void GivenSpace_WhenBuildingRows_ThenPlainClustersComeBeforeGroupsAndLoneActionsAreLast()
    {
        var rows = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space");
        var firstGroup = rows.ToList().FindIndex(row => row.Label.StartsWith('+'));
        var lastHeader = rows.ToList().FindLastIndex(row => row.IsHeader);

        Assert.True(firstGroup > 0);
        Assert.True(rows.Take(firstGroup).All(row => !row.Label.StartsWith('+')));
        Assert.Equal("More", rows[firstGroup - 1].Label);
        Assert.True(rows[firstGroup - 1].IsHeader);
        Assert.True(lastHeader < firstGroup);
        var issueCount = _keymap.NextKeys(InputMode.Normal, "Space").First(next => next.Key == "i").Count;

        Assert.Contains(rows, row => row.Label == $"+issue ({issueCount})");
        Assert.Contains(rows, row => row.Label.StartsWith("+comment (", StringComparison.Ordinal));
        Assert.Contains(rows, row => row.Label.StartsWith("+rank (", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenNoIssue_WhenBuildingTheIssueGroup_ThenNothingIsListed()
    {
        var context = ActionContext.Everything with { Issues = new IssueKeyScope(null) };

        var keys = _keymap.NextKeys(InputMode.Normal, "Space i", CommandLevel.Advanced, context);

        Assert.Empty(keys);
    }

    [Fact]
    public void GivenMarkedRows_WhenBuildingTheIssueGroup_ThenOnlyCreateIsListed()
    {
        var context = ActionContext.Everything with { Issues = new IssueKeyScope(null) { RowsMarked = true } };

        var keys = _keymap.NextKeys(InputMode.Normal, "Space i", CommandLevel.Advanced, context);

        Assert.Equal("issue.create", Assert.Single(keys).Action);
    }

    [Theory]
    [InlineData(false, false, "issue.create-subtask", true)]
    [InlineData(true, false, "issue.create-subtask", false)]
    [InlineData(true, false, "issue.type", true)]
    [InlineData(true, false, "issue.parent", true)]
    [InlineData(false, false, "issue.unlink", false)]
    [InlineData(false, true, "issue.unlink", true)]
    public void GivenATarget_WhenAskingWhatWorksOnIt_ThenOnlyThoseActionsAreAllowed(
        bool isSubtask,
        bool onLink,
        string action,
        bool allowed)
    {
        var scope = new IssueKeyScope(new IssueTarget("A-1", isSubtask, onLink));

        Assert.Equal(allowed, scope.Allows(action));
    }

    [Fact]
    public void GivenAGroupWithMixedActionIds_WhenBuildingRows_ThenItsNounIsTheLastSharedWord()
    {
        var keymap = new KeymapTable(
        [
            new KeyBinding(InputMode.Normal, "Space g a", "issue.link-add"),
            new KeyBinding(InputMode.Normal, "Space g d", "issue.link-delete"),
            new KeyBinding(InputMode.Normal, "Space h a", "issue.assign"),
            new KeyBinding(InputMode.Normal, "Space h c", "comment.add"),
        ]);

        var labels = WhichKeyBuilder.Build(keymap, InputMode.Normal, "Space").Select(row => row.Label).ToList();

        Assert.Contains("+link (2)", labels);
        Assert.Contains("+issue (2)", labels);
    }

    [Fact]
    public void GivenAnActionListWithSharedPrefixes_WhenBuilding_ThenEachClusterHasAHeaderAndABlankRowBeforeIt()
    {
        var keymap = new KeymapTable(
        [
            new KeyBinding(InputMode.Normal, "Space b", "rank.top"),
            new KeyBinding(InputMode.Normal, "Space a", "rank.bottom"),
            new KeyBinding(InputMode.Normal, "Space c", "issue.open-parent"),
            new KeyBinding(InputMode.Normal, "Space d", "issue.open-in-browser"),
            new KeyBinding(InputMode.Normal, "Space z", "tab.new"),
        ]);
        var rows = WhichKeyBuilder.Build(keymap, InputMode.Normal, "Space");

        Assert.Equal(["", "d", "c", "", "", "a", "b", "", "", "z"], rows.Select(row => row.Key));
        Assert.Equal(["Issue", "Rank", "Other"], rows.Where(row => row.IsHeader).Select(row => row.Label));
    }

    [Fact]
    public void GivenOnlyOnePart_WhenBuilding_ThenNoHeaderShows()
    {
        var keymap = new KeymapTable(
        [
            new KeyBinding(InputMode.Normal, "Space b", "rank.top"),
            new KeyBinding(InputMode.Normal, "Space a", "rank.bottom"),
        ]);

        Assert.DoesNotContain(WhichKeyBuilder.Build(keymap, InputMode.Normal, "Space"), row => row.IsHeader);
    }

    [Fact]
    public void GivenEverydayLevel_WhenBuildingSpace_ThenAGroupOfOnlyAdvancedActionsDisappears()
    {
        var everyday = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space", CommandLevel.Everyday);
        var advanced = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space");

        Assert.DoesNotContain(everyday, row => row.Label.StartsWith("+rank (", StringComparison.Ordinal));
        Assert.Contains(advanced, row => row.Label.StartsWith("+rank (", StringComparison.Ordinal));
        Assert.Contains(everyday, row => row.Label.StartsWith("+issue (", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenEverydayLevel_WhenBuildingSpaceI_ThenAdvancedActionsAreLeftOut()
    {
        var everyday = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space i", CommandLevel.Everyday);
        var advanced = WhichKeyBuilder.Build(_keymap, InputMode.Normal, "Space i");
        var deleteTitle = ActionCatalog.FindTitle(ActionIds.IssueDelete);

        Assert.DoesNotContain(everyday, row => row.Label == deleteTitle);
        Assert.Contains(advanced, row => row.Label == deleteTitle);
    }

    [Fact]
    public void GivenEverydayLevel_WhenAskingForNextKeysUnderAnAllAdvancedGroup_ThenTheListIsEmpty()
    {
        Assert.Empty(_keymap.NextKeys(InputMode.Normal, "Space k", CommandLevel.Everyday));
        Assert.NotEmpty(_keymap.NextKeys(InputMode.Normal, "Space k"));
    }
}
