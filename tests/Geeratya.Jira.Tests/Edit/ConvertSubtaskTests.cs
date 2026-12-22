using System.Net;
using System.Text.Json;
using Geeratya.Jira.Edit;
using Geeratya.Jira.Tests.Fakes;
using Geeratya.Jira.Writes.Models;

namespace Geeratya.Jira.Tests.Edit;

[Trait("Os", "Independent")]
public sealed class ConvertSubtaskTests
{
    private const string MovePath = "/rest/api/3/bulk/issues/move";
    private const string TaskPath = "/rest/api/3/bulk/queue/11094";
    private const string Started = "writes/bulk-move-started.json";
    private const string Enqueued = "writes/bulk-move-enqueued.json";
    private const string Complete = "writes/bulk-move-complete.json";

    [Fact]
    public async Task GivenASubtask_WhenConverting_ThenOneMoveIsSentAndTheTaskIsFollowedToItsEnd()
    {
        using var fixture = Starting();
        fixture.Handler.Script(HttpMethod.Get, TaskPath, Reply(Enqueued), Reply(Complete));

        var result = await Client(fixture).ConvertSubtaskAsync("GTM-54", "10013", CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(
            [HttpMethod.Post, HttpMethod.Get, HttpMethod.Get],
            fixture.Handler.Requests.Select(request => request.Method));
        using var body = JsonDocument.Parse(fixture.Handler.Requests.First().Body!);
        var target = body.RootElement.GetProperty("targetToSourcesMapping").GetProperty("GTM,10013");
        Assert.Equal("GTM-54", Assert.Single(target.GetProperty("issueIdsOrKeys").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task GivenJiraRefusesTheType_WhenConverting_ThenItFailsAndNoTaskIsRead()
    {
        using var fixture = new TransportFixture();
        var refusal = FixtureFiles.Read("writes/bulk-move-400-bad-type.json");
        fixture.Handler.Serve(HttpMethod.Post, MovePath, FakeResponse.WithStatus(HttpStatusCode.BadRequest, refusal));

        var result = await Client(fixture).ConvertSubtaskAsync("GCM-1", "999999", CancellationToken.None);

        Assert.Equal(WriteErrorKind.Validation, result.Error.Kind);
        Assert.Single(fixture.Handler.Requests);
    }

    [Fact]
    public async Task GivenTheTaskFailsForTheIssue_WhenConverting_ThenTheFailureNamesIt()
    {
        using var fixture = Starting();
        fixture.Handler.Serve(HttpMethod.Get, TaskPath, Reply("writes/synthetic-bulk-move-failed-issue.json"));

        var result = await Client(fixture).ConvertSubtaskAsync("GTM-54", "10013", CancellationToken.None);

        Assert.Equal(WriteErrorKind.Validation, result.Error.Kind);
        Assert.Equal("Jira could not convert GTM-54. The issue could not be moved.", result.Error.Message);
    }

    [Fact]
    public async Task GivenATaskThatNeverEnds_WhenConverting_ThenTheOutcomeIsUnknown()
    {
        using var fixture = Starting();
        fixture.Handler.Serve(HttpMethod.Get, TaskPath, Reply(Enqueued));

        var result = await Client(fixture).ConvertSubtaskAsync("GTM-54", "10013", CancellationToken.None);

        Assert.True(result.Error.IsOutcomeUnknown);
        Assert.Single(fixture.Handler.Requests, request => request.Method == HttpMethod.Post);
    }

    [Theory]
    [InlineData("""{"status":"CANCEL_REQUESTED"}""")]
    [InlineData("""{"status":"SOMETHING_NEW"}""")]
    [InlineData("{}")]
    public async Task GivenAStatusThatIsNotFinal_WhenConverting_ThenItIsNotReportedAsAFailure(string reply)
    {
        using var fixture = Starting();
        fixture.Handler.Script(HttpMethod.Get, TaskPath, FakeResponse.Ok(reply), Reply(Complete));

        var result = await Client(fixture).ConvertSubtaskAsync("GTM-54", "10013", CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [InlineData("FAILED")]
    [InlineData("CANCELLED")]
    [InlineData("DEAD")]
    public async Task GivenATaskThatEndsWithoutCompleting_WhenConverting_ThenItIsAFailure(string status)
    {
        using var fixture = Starting();
        fixture.Handler.Serve(HttpMethod.Get, TaskPath, FakeResponse.Ok($$"""{"status":"{{status}}"}"""));

        var result = await Client(fixture).ConvertSubtaskAsync("GTM-54", "10013", CancellationToken.None);

        Assert.Equal(WriteErrorKind.Validation, result.Error.Kind);
    }

    [Theory]
    [InlineData("not a key", "10013")]
    [InlineData("GTM-54", "Story")]
    public async Task GivenInputThatCannotBeValid_WhenConverting_ThenNothingIsSent(string key, string typeId)
    {
        using var fixture = new TransportFixture();

        var result = await Client(fixture).ConvertSubtaskAsync(key, typeId, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Empty(fixture.Handler.Requests);
    }

    private static TransportFixture Starting()
    {
        var fixture = new TransportFixture();
        var started = FakeResponse.WithStatus(HttpStatusCode.Created, FixtureFiles.Read(Started));
        fixture.Handler.Serve(HttpMethod.Post, MovePath, started);

        return fixture;
    }

    private static FakeResponse Reply(string fixture)
    {
        return FakeResponse.Ok(FixtureFiles.Read(fixture));
    }

    private static EditClient Client(TransportFixture fixture)
    {
        return new EditClient(fixture.Transport) { Delay = (_, _) => Task.CompletedTask };
    }
}
