using Geeratya.Jira.Boards;
using Geeratya.Jira.Jql;
using Geeratya.Jira.Search;

namespace Geeratya.Jira.Tests.Live;

[Trait("Os", "Independent")]
public class LiveQueryLaneTests
{
    private const long CompanyManagedBoard = 4;
    private const long TeamManagedBoard = 3;

    [LiveFact]
    public async Task GivenDevSiteBoards_WhenReadingQueryLanesAndRunningThem_ThenOnlyTheCompanyBoardHasLanes()
    {
        var environment = LiveEnvironment.Load();
        using var transport = environment.CreateTransport();
        var boards = new BoardClient(transport);

        var company = await boards.GetQueryLanesAsync(CompanyManagedBoard, CancellationToken.None);
        var team = await boards.GetQueryLanesAsync(TeamManagedBoard, CancellationToken.None);

        Assert.True(company.IsSuccess, company.IsSuccess ? null : $"Jira replied {company.Error.Kind}.");
        Assert.True(team.IsSuccess, team.IsSuccess ? null : $"Jira replied {team.Error.Kind}.");
        Assert.Empty(team.Value);
        Assert.Contains(company.Value, lane => !lane.IsDefault);

        foreach (var lane in company.Value.Where(lane => !lane.IsDefault))
        {
            var jql = JqlBuilder.And($"({lane.Jql})", JqlBuilder.KeyIn(["GCM-1", "GCM-6"]));
            var keys = await new JiraSearchClient(transport).SearchKeysAsync(jql, CancellationToken.None);

            Assert.True(keys.IsSuccess, keys.IsSuccess ? null : $"Jira replied {keys.Error.Kind}.");
        }
    }
}
