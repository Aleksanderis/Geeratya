using Geeratya.Jira.Boards;
using Geeratya.Jira.Search;
using Geeratya.Jira.Tests.Fakes;
using Geeratya.Jira.Transport;

namespace Geeratya.Jira.Tests.Boards;

[Trait("Os", "Independent")]
public sealed class QueryLaneClientTests
{
    [Fact]
    public async Task GivenACompanyManagedBoardWithQueryLanes_WhenReading_ThenTheyComeInPositionOrder()
    {
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, BoardClient.EditModelPath, FakeResponse.Ok(FixtureFiles.Read("boards/board-gcm-editmodel.json")));

        var result = await new BoardClient(fixture.Transport).GetQueryLanesAsync(4, CancellationToken.None);

        Assert.Equal(["Expedite", "Everything Else"], result.Value.Select(lane => lane.Name));
        Assert.Equal("priority = Highest", result.Value[0].Jql);
        Assert.False(result.Value[0].IsDefault);
        Assert.True(result.Value[1].IsDefault);
        var request = Assert.Single(fixture.Handler.Requests);
        Assert.Equal($"{BoardClient.EditModelPath}?rapidViewId=4", request.PathAndQuery);
    }

    [Fact]
    public async Task GivenATeamManagedBoard_WhenReading_ThenThereAreNoQueryLanes()
    {
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, BoardClient.EditModelPath, FakeResponse.Ok(FixtureFiles.Read("boards/board-gtm-editmodel.json")));

        var result = await new BoardClient(fixture.Transport).GetQueryLanesAsync(3, CancellationToken.None);

        Assert.Empty(result.Value);
    }

    [Theory]
    [InlineData("""{"id":4}""")]
    [InlineData("""{"swimlanesConfig":{"swimlanes":[]}}""")]
    [InlineData("""{"swimlanesConfig":{"swimlaneStrategy":"custom"}}""")]
    [InlineData(
        """{"swimlanesConfig":{"swimlaneStrategy":"custom","swimlanes":[{"id":1,"name":"A","query":"x","position":0,"isDefault":false},{"id":1,"name":"B","position":1,"isDefault":true}]}}""")]
    [InlineData("""{"swimlanesConfig":{"swimlaneStrategy":"custom","swimlanes":[{"id":1,"position":0}]}}""")]
    [InlineData(
        """{"swimlanesConfig":{"swimlaneStrategy":"custom","swimlanes":[{"id":1,"name":"A","position":0,"isDefault":false}]}}""")]
    public async Task GivenAnUnknownShape_WhenReading_ThenItIsAnInvalidResponse(string body)
    {
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, BoardClient.EditModelPath, FakeResponse.Ok(body));

        var result = await new BoardClient(fixture.Transport).GetQueryLanesAsync(4, CancellationToken.None);

        Assert.Equal(JiraErrorKind.InvalidResponse, result.Error.Kind);
    }

    [Fact]
    public async Task GivenRecordedLaneSearch_WhenAskingForKeys_ThenOnlyKeysAreRequestedAndReturned()
    {
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Post, JiraSearchClient.SearchPath, FakeResponse.Ok(FixtureFiles.Read("boards/search-lane-keys-gcm.json")));

        var result = await new JiraSearchClient(fixture.Transport)
            .SearchKeysAsync("(priority = Medium) AND key in (GCM-1, GCM-6)", CancellationToken.None);

        Assert.Equal(["GCM-6", "GCM-1"], result.Value);
        var body = Assert.Single(fixture.Handler.Requests).Body;
        Assert.Contains("\"fields\":[\"key\"]", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenSeveralPages_WhenAskingForKeys_ThenEveryPageIsRead()
    {
        using var fixture = new TransportFixture();
        fixture.Handler.Script(
            HttpMethod.Post,
            JiraSearchClient.SearchPath,
            FakeResponse.Ok("""{"issues":[{"key":"X-1"}],"nextPageToken":"t","isLast":false}"""),
            FakeResponse.Ok("""{"issues":[{"key":"X-2"},{}],"isLast":true}"""));

        var result = await new JiraSearchClient(fixture.Transport).SearchKeysAsync("x", CancellationToken.None);

        Assert.Equal(["X-1", "X-2"], result.Value);
    }
}
