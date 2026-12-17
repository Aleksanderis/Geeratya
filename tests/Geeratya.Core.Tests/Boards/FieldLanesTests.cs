using Geeratya.Core.Boards;
using Geeratya.Jira.Fields;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Tests.Boards;

[Trait("Os", "Independent")]
public class FieldLanesTests
{
    [Fact]
    public void GivenCardsWithSeveralComponents_WhenGroupingByComponents_ThenACardIsInEachLaneAndNoComponentsIsLast()
    {
        var rows = new[]
        {
            Row("A-1", values: ["Web", "API"]),
            Row("A-2"),
            Row("A-3", values: ["API", "API"]),
        };

        var lanes = Swimlanes.Lanes(SwimlaneKind.Components, rows);

        Assert.Equal(["Web", "API", ""], lanes.Select(lane => lane.Key));
        Assert.Equal([1, 2, 1], lanes.Select(lane => lane.Count));
        Assert.Equal(Swimlanes.NoComponentsName, lanes[2].Name);
        Assert.Equal(["A-1", "A-3"], Swimlanes.Filter(SwimlaneKind.Components, "API", rows).Select(row => row.Key));
        Assert.Equal(["A-2"], Swimlanes.Filter(SwimlaneKind.Components, "", rows).Select(row => row.Key));
    }

    [Fact]
    public void GivenFixVersions_WhenGroupingByThem_ThenTheLeftoverLaneIsNamedForVersions()
    {
        var rows = new[] { Row("A-1", values: ["1.0"]), Row("A-2") };

        var lanes = Swimlanes.Lanes(SwimlaneKind.FixVersions, rows);

        Assert.Equal(["1.0", Swimlanes.NoFixVersionsName], lanes.Select(lane => lane.Name));
    }

    [Fact]
    public void GivenACustomField_WhenGroupingByIt_ThenTheLeftoverLaneIsNamedAfterTheField()
    {
        var rows = new[] { Row("A-1", values: ["Alpha"]), Row("A-2", values: [" "]) };

        var lanes = Swimlanes.Lanes(SwimlaneKind.Field, rows, "Agent");

        Assert.Equal(["Alpha", "No Agent"], lanes.Select(lane => lane.Name));
        Assert.Equal(["A-2"], Swimlanes.Filter(SwimlaneKind.Field, "", rows).Select(row => row.Key));
    }

    [Fact]
    public void GivenSubtasksAndTheirParent_WhenGroupingByParent_ThenTheParentCardIsInItsOwnLane()
    {
        var rows = new[]
        {
            Row("A-2", parent: new IssueParent("A-1", "Parent one")),
            Row("A-1"),
            Row("A-3"),
            Row("A-4", parent: new IssueParent("A-1", "Parent one")),
            Row("A-5", parent: new IssueParent("E-1", "Epic", true)),
        };

        var lanes = Swimlanes.Lanes(SwimlaneKind.Parent, rows);

        Assert.Equal(["A-1", ""], lanes.Select(lane => lane.Key));
        Assert.Equal(["A-1 Parent one", Swimlanes.NoParentName], lanes.Select(lane => lane.Name));
        Assert.Equal([3, 2], lanes.Select(lane => lane.Count));
        Assert.Equal(["A-2", "A-1", "A-4"], Swimlanes.Filter(SwimlaneKind.Parent, "A-1", rows).Select(row => row.Key));
        Assert.Equal(["A-3", "A-5"], Swimlanes.Filter(SwimlaneKind.Parent, "", rows).Select(row => row.Key));
    }

    [Fact]
    public void GivenAGrouping_WhenAskingForTheFieldToLoad_ThenOnlyFieldGroupingsNameOne()
    {
        var field = new GroupField("customfield_10042", "Agent");

        Assert.Equal("components", Swimlanes.FieldIdOf(SwimlaneKind.Components, null));
        Assert.Equal("fixVersions", Swimlanes.FieldIdOf(SwimlaneKind.FixVersions, null));
        Assert.Equal("customfield_10042", Swimlanes.FieldIdOf(SwimlaneKind.Field, field));
        Assert.Null(Swimlanes.FieldIdOf(SwimlaneKind.Field, null));
        Assert.Null(Swimlanes.FieldIdOf(SwimlaneKind.Labels, field));
        Assert.Null(Swimlanes.FieldIdOf(SwimlaneKind.Parent, field));
    }

    private static IssueSummary Row(string key, string[]? values = null, IssueParent? parent = null)
    {
        return new IssueSummary(
            key,
            key,
            $"Summary {key}",
            new IssueStatus("1", "To Do", "new"),
            new IssueTypeSummary("10", "Task", 0, false),
            null,
            null,
            [],
            parent,
            null,
            "A")
        {
            GroupValues = values ?? [],
        };
    }
}
