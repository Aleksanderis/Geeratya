using Geeratya.Jira.Fields;
using Geeratya.Jira.Search;
using Geeratya.Jira.Search.Models;
using Geeratya.Jira.Tests.Fakes;

namespace Geeratya.Jira.Tests.Search;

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
    public async Task GivenSingleAndMultiSelectFields_WhenSearching_ThenTheOptionValuesAreRead()
    {
        const string body = """
            {"issues":[
              {"id":"1","key":"X-1","fields":{"customfield_10042":{"self":"u","value":"Alpha","id":"10"}}},
              {"id":"2","key":"X-2","fields":{"customfield_10042":null}},
              {"id":"3","key":"X-3","fields":{"customfield_10042":[
                {"value":"One","id":"1"},{"value":"Two","id":"2"}]}}],
             "isLast":true}
            """;
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, SearchPath, FakeResponse.Ok(body));
        var query = new IssueSearchQuery("project = X") { Extras = Asking("customfield_10042") };

        var result = await new JiraSearchClient(fixture.Transport).SearchAsync(query, null, CancellationToken.None);

        Assert.Equal(["Alpha"], result.Value.Items[0].GroupValues);
        Assert.Empty(result.Value.Items[1].GroupValues);
        Assert.Equal(["One", "Two"], result.Value.Items[2].GroupValues);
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

    [Fact]
    public async Task GivenTheSiteFieldList_WhenReading_ThenOnlySelectTypeCustomFieldsAreOffered()
    {
        const string json = """
            [{"id":"customfield_10042","name":"Agent",
              "schema":{"custom":"com.atlassian.jira.plugin.system.customfieldtypes:select"}},
             {"id":"customfield_10043","name":" Teams ",
               "schema":{"custom":"com.atlassian.jira.plugin.system.customfieldtypes:multiselect"}},
             {"id":"customfield_10044","name":"Notes",
               "schema":{"custom":"com.atlassian.jira.plugin.system.customfieldtypes:textarea"}},
             {"id":"customfield_10045",
               "schema":{"custom":"com.atlassian.jira.plugin.system.customfieldtypes:select"}},
             {"id":"components","name":"Components","schema":{"type":"array"}}]
            """;
        using var fixture = new TransportFixture();
        fixture.Handler.Serve(HttpMethod.Get, FieldClient.FieldPath, FakeResponse.Ok(json));

        var result = await new FieldClient(fixture.Transport).GetExtraFieldsAsync(CancellationToken.None);

        Assert.Equal(
            [new GroupField("customfield_10042", "Agent"), new GroupField("customfield_10043", "Teams")],
            result.Value.GroupFields);
    }

    private static IssueExtraFields Asking(string fieldId)
    {
        return IssueExtraFields.None with { GroupFieldId = fieldId };
    }
}
