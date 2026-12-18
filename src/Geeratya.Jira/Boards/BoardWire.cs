using Geeratya.Jira.Search;

namespace Geeratya.Jira.Boards;

/// <summary>The JSON shapes of the agile board endpoints as Jira sends them. Every member is optional.</summary>
internal static class BoardWire
{
    internal sealed record BoardList(List<Board>? Values, int? StartAt, int? MaxResults, int? Total, bool? IsLast);

    internal sealed record Board(long? Id, string? Name, string? Type, Location? Location);

    internal sealed record Location(string? ProjectKey);

    internal sealed record Configuration(
        long? Id,
        string? Name,
        string? Type,
        ColumnConfig? ColumnConfig,
        FilterRef? Filter,
        SubQuery? SubQuery,
        Ranking? Ranking,
        Estimation? Estimation);

    internal sealed record ColumnConfig(List<Column>? Columns, string? ConstraintType);

    internal sealed record Column(string? Name, List<StatusRef>? Statuses);

    internal sealed record StatusRef(string? Id);

    internal sealed record FilterRef(string? Id);

    internal sealed record SubQuery(string? Query);

    internal sealed record Ranking(long? RankCustomFieldId);

    internal sealed record Estimation(EstimationField? Field);

    internal sealed record EstimationField(string? FieldId, string? DisplayName);

    /// <summary>The part of the board's edit model (greenhopper, undocumented) that holds the swimlanes (#1134).</summary>
    internal sealed record EditModel(SwimlanesConfig? SwimlanesConfig);

    internal sealed record SwimlanesConfig(string? SwimlaneStrategy, List<Swimlane?>? Swimlanes);

    internal sealed record Swimlane(long? Id, string? Name, string? Query, bool? IsDefault, int? Position);

    internal sealed record QuickFilterList(
        List<QuickFilterItem>? Values,
        int? StartAt,
        int? MaxResults,
        int? Total,
        bool? IsLast);

    internal sealed record QuickFilterItem(long? Id, string? Name, string? Jql, string? Description, int? Position);

    /// <summary>Board issues and backlog: issues with <c>startAt</c> and <c>total</c>.</summary>
    internal sealed record IssuePage(List<SearchWire.Issue>? Issues, int? StartAt, int? MaxResults, int? Total);
}
