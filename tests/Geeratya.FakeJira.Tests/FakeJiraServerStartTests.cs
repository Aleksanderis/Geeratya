using System.Diagnostics;

namespace Geeratya.FakeJira.Tests;

/// <summary>The OS dependent part of the server: finding the fixture folder, binding a port and the timer.</summary>
[Trait("Os", "Platform")]
public sealed class FakeJiraServerStartTests : IDisposable
{
    private readonly HttpClient _client = new();
    private FakeJiraServer? _server;

    [Fact]
    public async Task GivenFixtures_WhenMyselfRequested_ThenRecordedAccountIsServed()
    {
        var baseUrl = StartServer(0, 0, 0);

        var body = await _client.GetStringAsync($"{baseUrl}/rest/api/3/myself");

        Assert.Contains("fake-account-1", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenLatency_WhenRequested_ThenReplyIsDelayed()
    {
        var baseUrl = StartServer(0, 300, 0);
        var started = Stopwatch.StartNew();

        await _client.GetStringAsync($"{baseUrl}/rest/api/3/myself");

        Assert.True(started.ElapsedMilliseconds >= 250, $"Took {started.ElapsedMilliseconds} ms.");
    }

    [Fact]
    public void GivenBadNumber_WhenParsing_ThenErrorIsReported()
    {
        var options = FakeJiraOptionsParser.TryParse([FakeJiraOptionsParser.IssuesFlag, "many"], out var error);

        Assert.Null(options);
        Assert.Contains("--issues", error, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _server?.Dispose();
        _client.Dispose();
    }

    private string StartServer(int issues, int latency, int rateLimitEvery)
    {
        var fixtures = FakeJiraOptionsParser.TryParse([], out var error);
        Assert.True(fixtures is not null, error);
        _server = new FakeJiraServer(fixtures with
        {
            GeneratedIssues = issues,
            LatencyMilliseconds = latency,
            RateLimitEvery = rateLimitEvery,
        });

        return _server.Start();
    }
}
