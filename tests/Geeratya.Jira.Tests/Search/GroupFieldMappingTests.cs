using Geeratya.Jira.Search;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Tests.Fakes;

namespace Geeratya.Jira.Tests.Search;

[Trait("Os", "Independent")]
public sealed class GroupFieldMappingTests
{
    private const string SearchPath = JiraSearchClient.SearchPath;

    [Fact]
    public async Task GivenComponentsAsked_WhenSearching_ThenEachComponentNameIsAValueAndTheFieldIsRequested()
    {
        const string body = """
            {"issues":[
              {"id":"1","key":"X-1","fields":{"components":[{"id":"10000","name":"Web"},{"id":"10001","name":"API"}]}},
              {"id":"2","key":"X-2","fields":{"components":[]}},
              {"id":"3","key":"X-3","fields":{"components":[{"id":"1"},"junk",null]}}],
             "isLast":true}
            """;
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, SearchPath, FakeResponse.Ok(body));
        var query = new IssueSearchQuery("project = X") { Extras = Asking(IssueFields.Components) };

        var result = await new JiraSearchClient(fixture.Transport).SearchAsync(query, null, CancellationToken.None);

        Assert.Equal(["Web", "API"], result.Value.Items[0].GroupValues);
        Assert.Empty(result.Value.Items[1].GroupValues);
        Assert.Empty(result.Value.Items[2].GroupValues);
        var path = Assert.Single(fixture.Handler.Requests).PathAndQuery;
        Assert.Contains("components", path, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenFixVersionsAsked_WhenSearching_ThenTheVersionNamesAreReadAndOtherShapesAreNot()
    {
        const string body = """
            {"issues":[
              {"id":"1","key":"X-1","fields":{"fixVersions":[{"id":"10","name":"1.0"},{"id":"11","name":"2.0"}]}},
              {"id":"2","key":"X-2","fields":{"fixVersions":{"name":"1.0"}}},
              {"id":"3","key":"X-3","fields":{"fixVersions":null}}],
             "isLast":true}
            """;
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, SearchPath, FakeResponse.Ok(body));
        var query = new IssueSearchQuery("project = X") { Extras = Asking(IssueFields.FixVersions) };

        var result = await new JiraSearchClient(fixture.Transport).SearchAsync(query, null, CancellationToken.None);

        Assert.Equal(["1.0", "2.0"], result.Value.Items[0].GroupValues);
        Assert.Empty(result.Value.Items[1].GroupValues);
        Assert.Empty(result.Value.Items[2].GroupValues);
    }

    [Fact]
    public async Task GivenNoGroupFieldAsked_WhenSearching_ThenTheFieldIsNeitherRequestedNorKept()
    {
        const string body = """
            {"issues":[{"id":"1","key":"X-1","fields":{"components":[{"name":"Web"}]}}],"isLast":true}
            """;
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, SearchPath, FakeResponse.Ok(body));
        var query = new IssueSearchQuery("project = X");

        var result = await new JiraSearchClient(fixture.Transport).SearchAsync(query, null, CancellationToken.None);

        Assert.Empty(result.Value.Items[0].GroupValues);
        var path = Assert.Single(fixture.Handler.Requests).PathAndQuery;
        Assert.DoesNotContain("components", path, StringComparison.Ordinal);
    }

    private static IssueExtraFields Asking(string fieldId)
    {
        return IssueExtraFields.None with { GroupFieldId = fieldId };
    }
}
