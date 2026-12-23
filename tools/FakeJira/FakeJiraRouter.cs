using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Geeratya.FakeJira;

/// <summary>Maps a request (method, path, query, body) to a reply built from recorded fixtures or generated data.</summary>
public sealed partial class FakeJiraRouter
{
    private const string SearchPath = "/rest/api/3/search/jql";
    private const string EditModelPath = "/rest/greenhopper/1.0/rapidviewconfig/editmodel.json";
    private const string BoardIdName = "rapidViewId";
    private const string SprintPrefix = "/rest/agile/1.0/sprint/";
    private const string BoardPrefix = "/rest/agile/1.0/board/";
    private const string BoardIssuesPath = "/rest/agile/1.0/board/4/issue";
    private const string TeamBoardIssuesPath = "/rest/agile/1.0/board/3/issue";
    private const string StartAtName = "startAt";
    private const string OrderByName = "orderBy";
    private const string NewestFirstOrder = "-created";
    private const string MyselfPath = "myself/myself.json";
    private const int BoardPageSize = 10;
    private const string CountPath = "/rest/api/3/search/approximate-count";
    private const string NotFoundFixture = "errors/issue-404.json";
    private const string FilterPrefix = "/rest/api/3/filter/";
    private const string MissingFilterFixture = "filters/filter-get-missing.json";
    private const string MaxResultsName = "maxResults";
    private const string PageTokenName = "nextPageToken";
    private const string JqlName = "jql";
    private const string PickerPath = "/rest/api/3/issue/picker";
    private const string PickerScopeName = "currentJQL";
    private const string PickerEpicsFixture = "suggestions/recorded-issue-picker-epics.json";
    private const string EpicName = "Epic";
    private const string GeneratedIssuePrefix = "/rest/api/3/issue/GEN-";
    private const string RemoteLinkPart = "remotelink";
    private const string IssuePrefix = "/rest/api/3/issue/";
    private const string Get = "GET";
    private const string Post = "POST";
    private const string Put = "PUT";
    private const string Delete = "DELETE";
    private const string RankPath = "/rest/agile/1.0/issue/rank";
    private const string CreatePath = "/rest/api/3/issue";
    private const string LinkPath = "/rest/api/3/issueLink";
    private const string LinkPrefix = "/rest/api/3/issueLink/";
    private const string CommentPart = "comment";
    private const string TransitionsPart = "transitions";
    private const string AssigneePart = "assignee";
    private const string AssignableUsersPath = "/rest/api/3/user/assignable/search";
    private const string AssignableUsersFixture = "suggestions/users-assignable-gcm.json";
    private const string QueryName = "query";
    private const string DisplayName = "displayName";
    private const string AccountIdName = "accountId";
    private const string EditMetaPart = "editmeta";
    private const string TeamManagedPrefix = "GTM-";
    private const string EditMetaGcmFixture = "metadata/editmeta-gcm-26.json";
    private const string EditMetaGtmFixture = "metadata/editmeta-gtm-11.json";
    private const string EditMetaGcsFixture = "metadata/synthetic-editmeta-gcs-story.json";
    private const string EditMetaGtsFixture = "metadata/synthetic-editmeta-gts-task.json";
    private const string SummaryFieldId = "summary";
    private const string CompanyScrumPrefix = "GCS-";
    private const string TeamScrumPrefix = "GTS-";
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 5000;

    private static readonly byte[] _emptyPage = Encoding.UTF8.GetBytes("{\"isLast\":true,\"issues\":[]}");

    private static readonly Dictionary<string, string> _routes = new()
    {
        ["/rest/api/3/myself"] = "myself/myself.json",
        ["/rest/api/3/project/search"] = "projects/project-search.json",
        ["/rest/api/3/field"] = "metadata/field-list.json",
        ["/rest/api/3/issueLinkType"] = "links/issuelink-types.json",
        ["/rest/api/3/issuetype"] = "metadata/issuetype-list.json",
        ["/rest/api/3/filter/my"] = "filters/filter-my.json",
        ["/rest/api/3/filter/search"] = "filters/filter-search.json",
        ["/rest/api/3/filter/favourite"] = "filters/filter-favourite-empty.json",
        ["/rest/agile/1.0/board/3"] = "boards/board-gtm.json",
        ["/rest/agile/1.0/board/4"] = "boards/board-gcm.json",
        ["/rest/agile/1.0/board/3/configuration"] = "boards/board-gtm-config.json",
        ["/rest/agile/1.0/board/4/configuration"] = "boards/board-gcm-config.json",
        ["/rest/agile/1.0/board/4/backlog"] = "boards/board-gcm-backlog.json",
        ["/rest/agile/1.0/board/3/quickfilter"] = "scrum/quickfilters-gts.json",
        ["/rest/agile/1.0/board/4/quickfilter"] = "scrum/quickfilters-gcs.json",
        ["/rest/agile/1.0/board/3/issue"] = "hierarchy/agile-board-gtm-issues.json",
        ["/rest/agile/1.0/board/3/backlog"] = "hierarchy/agile-board-gtm-backlog.json",
        ["/rest/agile/1.0/board/3/epic"] = "hierarchy/agile-board-epics-gtm.json",
        ["/rest/agile/1.0/board/4/epic"] = "hierarchy/agile-board-epics-gcm.json",
        ["/rest/api/3/filter/10001"] = "filters/filter-get.json",
        ["/rest/api/3/label"] = "suggestions/recorded-labels.json",
        ["/rest/api/3/user/viewissue/search"] = "suggestions/recorded-users-viewissue-gcm.json",
        ["/rest/api/3/issue/picker"] = "suggestions/recorded-issue-picker.json",
        ["/rest/api/3/issue/GTM-9"] = "issues/issue-gtm9.json",
        ["/rest/api/3/issue/GTM-11"] = "issues/issue-gtm11.json",
        ["/rest/api/3/issue/GTM-20"] = "issues/issue-gtm20.json",
        ["/rest/api/3/issue/GCM-2"] = "issues/issue-gcm2.json",
        ["/rest/api/3/issue/GCM-6"] = "issues/issue-gcm6.json",
        ["/rest/api/3/issue/GCM-8"] = "issues/issue-gcm8.json",
        ["/rest/api/3/issue/GCM-10"] = "issues/issue-gcm10.json",
        ["/rest/api/3/issue/GCM-24"] = "issues/issue-gcm24.json",
        ["/rest/api/3/issue/GTM-5/comment"] = "adf/comments-gtm5.json",
        ["/rest/api/3/issue/GCM-6/comment"] = "comments/comments-gcm6.json",
        ["/rest/api/3/issue/GCM-2/comment"] = "comments/comments-empty.json",
        ["/rest/api/3/issue/GTM-5/remotelink"] = "links/remotelink-list-gtm5.json",
        ["/rest/api/3/issue/GCM-6/remotelink"] = "links/remotelink-list-gcm6.json",
        ["/rest/api/3/issue/GCM-2/remotelink"] = "links/remotelink-list-empty.json",
        ["/rest/api/3/issue/GTM-9/remotelink"] = "links/remotelink-list-empty.json",
        ["/rest/api/3/issue/GTM-11/remotelink"] = "links/remotelink-list-gtm5.json",
        ["/rest/api/3/issue/GCM-8/remotelink"] = "links/remotelink-list-empty.json",
        ["/rest/api/3/issue/GCM-10/remotelink"] = "links/remotelink-list-gcm6.json",
        ["/rest/api/3/issue/GTM-9/comment"] = "comments/comments-empty.json",
        ["/rest/api/3/issue/GTM-11/comment"] = "adf/comments-gtm5.json",
        ["/rest/api/3/issue/GCM-8/comment"] = "comments/comments-empty.json",
        ["/rest/api/3/issue/GCM-10/comment"] = "comments/comments-gcm6.json",
    };

    /// <summary>Children of an epic (<c>parent = KEY</c>) by key: one team-managed, one company-managed.</summary>
    private static readonly Dictionary<string, string> _childrenSearches = new()
    {
        ["GTM-9"] = "hierarchy/search-epic-children-gtm.json",
        ["GCM-8"] = "hierarchy/search-epic-children-gcm.json",
    };

    /// <summary>The recorded pages of the company-managed board's issues, 10 per page, by <c>startAt</c>.</summary>
    private static readonly string[] _boardIssuePages =
    [
        "boards/rows-gcm-issues-page1.json",
        "boards/rows-gcm-issues-page2.json",
        "boards/rows-gcm-issues-page3-last.json",
    ];

    private static readonly string[] _searchPages =
    [
        "search/search-page1.json",
        "search/search-page2.json",
        "search/search-page3-last.json",
    ];

    private readonly FakeJiraOptions _options;
    private readonly Dictionary<string, byte[]> _fixtureCache = [];
    private readonly Lock _cacheLock = new();
    private readonly FakeJiraWriteStore _writes;
    private readonly FakeScrumStore _scrum;
    private readonly DemoJira? _demo;
    private HashSet<string>? _listedKeys;

    public FakeJiraRouter(FakeJiraOptions options)
    {
        _options = options;
        _writes = new FakeJiraWriteStore(ReadFixture, IsRecordedIssue, IsListedIssue);
        _demo = options.Demo ? new DemoJira() : null;
        _scrum = new FakeScrumStore(ReadFixture, options.GeneratedIssues, options.NoActiveSprint);
    }

    /// <summary>True for the verbs that change data; the server may drop the connection after reading one.</summary>
    public static bool IsWrite(string method) => method is Post or Put or Delete;

    public FakeReply Route(string method, string path, IReadOnlyDictionary<string, string> query, string body)
    {
        if (_demo?.TryRoute(method, path, query, body) is { } demo)
        {
            return demo;
        }

        if (path == SearchPath && (method == Get || method == Post))
        {
            return Search(method, query, body);
        }

        if (method == Get && path == EditModelPath)
        {
            return EditModel(query);
        }

        if (path == CountPath && _options.GeneratedIssues > 0)
        {
            return new FakeReply(200, GeneratedIssues.Count(_options.GeneratedIssues));
        }

        if (method == Get && path == AssignableUsersPath)
        {
            return AssignableUsers(query);
        }

        if (FakeGateway.TryRoute(method, path, body, ReadFixture) is { } gateway)
        {
            return gateway;
        }

        if (_scrum.TryRoute(method, path, query, body) is { } scrum)
        {
            return method == Get && IsScrumIssueList(path) ? _writes.Ranked(scrum) : scrum;
        }

        if (TryWrite(method, path, body) is { } written)
        {
            return written;
        }

        if (method == Get && TryCreateMeta(path) is { } meta)
        {
            return meta;
        }

        if (method == Get && TryStoredRead(path, query) is { } stored)
        {
            return stored;
        }

        if (method == Get && path == BoardIssuesPath)
        {
            return _writes.Ranked(WithSubtasks(BoardIssues(query)));
        }

        if (method == Get && _options.GeneratedIssues > 0 && TryGeneratedIssue(path, query) is { } generated)
        {
            return generated;
        }

        if (method == Get && path == PickerPath && IsEpicScope(query))
        {
            return new FakeReply(200, ReadFixture(PickerEpicsFixture));
        }

        if (method == Get && _routes.TryGetValue(path, out var fixture))
        {
            var reply = new FakeReply(200, ReadFixture(fixture));

            if (path == TeamBoardIssuesPath)
            {
                return _writes.Ranked(FakeSubtaskStubs.AddTo(reply, [reply.Body]));
            }

            if (path.EndsWith($"/{CommentPart}", StringComparison.Ordinal) && IsNewestFirst(query))
            {
                return new FakeReply(200, FakeJiraWriteStore.ReverseComments(reply.Body));
            }

            return IsIssueList(path) ? _writes.Ranked(reply) : reply;
        }

        if (method == Get && path.StartsWith(FilterPrefix, StringComparison.Ordinal)
            && long.TryParse(
                path.AsSpan(FilterPrefix.Length),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out _))
        {
            return new FakeReply(404, ReadFixture(MissingFilterFixture));
        }

        return new FakeReply(404, ReadFixture(NotFoundFixture));
    }

    private FakeReply WithSubtasks(FakeReply reply)
    {
        return FakeSubtaskStubs.AddTo(reply, _boardIssuePages.Select(ReadFixture));
    }

    /// <summary>
    /// True when the issue picker is scoped to epics (the parent chooser of a story): the fake answers the recorded
    /// epics, because it does not run the JQL of <c>currentJQL</c>.
    /// </summary>
    private static bool IsEpicScope(IReadOnlyDictionary<string, string> query)
    {
        return query.TryGetValue(PickerScopeName, out var scope)
            && scope.Contains(EpicName, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The Scrum lists whose order is the rank: a sprint's issues and the board lists.</summary>
    private static bool IsScrumIssueList(string path)
    {
        var sprintIssues = path.StartsWith(SprintPrefix, StringComparison.Ordinal)
            && path.EndsWith("/issue", StringComparison.Ordinal);

        return IsIssueList(path) || sprintIssues;
    }

    /// <summary>The agile lists whose order is the rank: a board's backlog and issues.</summary>
    private static bool IsIssueList(string path)
    {
        return path.StartsWith(BoardPrefix, StringComparison.Ordinal)
            && (path.EndsWith("/backlog", StringComparison.Ordinal) || path.EndsWith("/issue", StringComparison.Ordinal));
    }

    // The generated detail of a key (GEN-n within the dataset) as the recorded reply to lay edits over;
    // null for any other key.
    private byte[]? GeneratedDetail(string key)
    {
        if (!key.StartsWith("GEN-", StringComparison.Ordinal)
            || !int.TryParse(key.AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            return null;
        }

        return number >= 1 && number <= _options.GeneratedIssues ? GeneratedIssues.Detail(number) : null;
    }

    /// <summary>
    /// The detail, comments and remote links of a generated issue (<c>GEN-n</c>, n within the dataset); null for any
    /// other path.
    /// </summary>
    private FakeReply? TryGeneratedIssue(string path, IReadOnlyDictionary<string, string> query)
    {
        if (!path.StartsWith(GeneratedIssuePrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = path[GeneratedIssuePrefix.Length..].Split('/');

        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number < 1
            || number > _options.GeneratedIssues)
        {
            return null;
        }

        return parts.Length switch
        {
            1 => new FakeReply(200, GeneratedIssues.Detail(number)),
            2 when parts[1] == "comment" => new FakeReply(
                200,
                GeneratedIssues.Comments(
                    number,
                    IntOf(query, StartAtName, 0),
                    IntOf(query, MaxResultsName, DefaultPageSize),
                    IsNewestFirst(query))),
            2 when parts[1] == RemoteLinkPart => new FakeReply(200, GeneratedIssues.RemoteLinks(number)),
            _ => null,
        };
    }

    private byte[]? RecordedComments(string key)
    {
        return _routes.TryGetValue($"{IssuePrefix}{key}/{CommentPart}", out var fixture) ? ReadFixture(fixture) : null;
    }

    /// <summary>Create, edit, delete, transition, comment, rank and issue link calls; null for any other request.</summary>
    private FakeReply? TryWrite(string method, string path, string body)
    {
        if (method == Put && path == RankPath)
        {
            return _writes.Rank(body);
        }

        if (method == Post && path == CreatePath)
        {
            return _writes.Create(body);
        }

        if (method == Post && path == LinkPath)
        {
            return _writes.CreateLink(body);
        }

        if (method == Delete && path.StartsWith(LinkPrefix, StringComparison.Ordinal))
        {
            return _writes.DeleteLink(path[LinkPrefix.Length..]);
        }

        if (!IsWrite(method) || !path.StartsWith(IssuePrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = path[IssuePrefix.Length..].Split('/');
        var key = parts[0];

        return (method, parts.Length) switch
        {
            (Put, 1) => _writes.Edit(key, body),
            (Delete, 1) => _writes.Delete(key),
            (Put, 2) when parts[1] == AssigneePart => _writes.Assign(key, body),
            (Post, 2) when parts[1] == TransitionsPart => _writes.Transition(key, body),
            (Post, 2) when parts[1] == CommentPart => _writes.AddComment(key, body),
            (Put, 3) when parts[1] == CommentPart => _writes.EditComment(key, parts[2], body, RecordedComments(key)),
            (Delete, 3) when parts[1] == CommentPart => _writes.DeleteComment(key, parts[2], RecordedComments(key)),
            _ => null,
        };
    }

    /// <summary>
    /// The create metadata of the two sample projects: the issue types of a project and the fields of one type
    /// (<c>/issue/createmeta/KEY/issuetypes[/ID]</c>), from the recorded fixtures. Null for any other path; an
    /// unknown project or type answers 404.
    /// </summary>
    private FakeReply? TryCreateMeta(string path)
    {
        if (CreateMetaPath().Match(path) is not { Success: true } match)
        {
            return null;
        }

        var project = match.Groups[1].Value;
        var typeId = match.Groups[2].Value;

        if (typeId.Length == 0)
        {
            var listed = FakeIssueTypes.All.Any(type => type.ProjectKey == project);

            return listed
                ? new FakeReply(200, ReadFixture($"metadata/createmeta-issuetypes-{project.ToLowerInvariant()}.json"))
                : new FakeReply(404, ReadFixture(NotFoundFixture));
        }

        var known = FakeIssueTypes.Find(project, typeId, null);

        return known is null
            ? new FakeReply(404, ReadFixture(NotFoundFixture))
            : new FakeReply(200, ReadFixture(known.FieldsFixture));
    }

    /// <summary>
    /// The reads the write store changes: an issue (created, edited or transitioned), its comments and its
    /// transitions. Null when the store holds nothing for the path, so the recorded route answers.
    /// </summary>
    private FakeReply? TryStoredRead(string path, IReadOnlyDictionary<string, string> query)
    {
        if (!path.StartsWith(IssuePrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = path[IssuePrefix.Length..].Split('/');
        var key = parts[0];
        var recorded = _routes.TryGetValue(path, out var fixture) ? ReadFixture(fixture) : null;

        recorded ??= parts.Length == 1 ? GeneratedDetail(key) : null;

        if (parts.Length == 1 && _scrum.IssueDetail(key) is { } scrumIssue)
        {
            return new FakeReply(200, scrumIssue);
        }

        if (parts.Length == 2 && _scrum.IssueDetail(key) is not null && !_writes.Knows(key))
        {
            if (parts[1] == CommentPart)
            {
                return new FakeReply(200, ReadFixture("comments/comments-empty.json"));
            }

            if (parts[1] == RemoteLinkPart)
            {
                return new FakeReply(200, ReadFixture("links/remotelink-list-empty.json"));
            }
        }

        if (parts.Length == 1)
        {
            return _writes.Issue(key, recorded) is { } issue ? new FakeReply(200, issue) : null;
        }

        if (parts.Length != 2)
        {
            return null;
        }

        if (parts[1] == EditMetaPart)
        {
            return new FakeReply(200, EditMetaOf(key));
        }

        if (parts[1] == TransitionsPart && (IsRecordedIssue(key) || IsListedIssue(key) || _writes.Knows(key)))
        {
            return _writes.Transitions(key);
        }

        return parts[1] == CommentPart && _writes.Comments(key, recorded, IsNewestFirst(query)) is { } comments
            ? new FakeReply(200, comments)
            : null;
    }

    /// <summary>
    /// <c>GET user/assignable/search</c>: the recorded users whose name contains the query (those without an account
    /// id or a name are left out), as Jira's search does.
    /// </summary>
    private FakeReply AssignableUsers(IReadOnlyDictionary<string, string> query)
    {
        var text = query.TryGetValue(QueryName, out var typed) ? typed.Trim() : string.Empty;
        var matches = new JsonArray();

        if (JsonNode.Parse(ReadFixture(AssignableUsersFixture)) is JsonArray users)
        {
            foreach (var user in users.OfType<JsonObject>())
            {
                var name = user[DisplayName]?.GetValue<string>();

                if (name is not null && user[AccountIdName] is not null
                    && name.Contains(text, StringComparison.OrdinalIgnoreCase))
                {
                    matches.Add(user.DeepClone());
                }
            }
        }

        return new FakeReply(200, Encoding.UTF8.GetBytes(matches.ToJsonString()));
    }

    /// <summary>
    /// The edit metadata of a key's project kind (the recorded GCM or GTM list). The Scrum projects (<c>GCS</c>,
    /// <c>GTS</c>) add the story point field that the Estimate form edits, taken from the synthetic Scrum fixtures,
    /// so the other fields stay editable there.
    /// </summary>
    private byte[] EditMetaOf(string key)
    {
        var teamManaged = key.StartsWith(TeamManagedPrefix, StringComparison.Ordinal)
            || key.StartsWith(TeamScrumPrefix, StringComparison.Ordinal);
        var baseFixture = teamManaged ? EditMetaGtmFixture : EditMetaGcmFixture;
        var scrumFixture = ScrumEditMetaFixture(key);

        if (scrumFixture is null || JsonNode.Parse(ReadFixture(baseFixture)) is not { } meta
            || meta["fields"] is not JsonObject fields)
        {
            return ReadFixture(baseFixture);
        }

        var estimate = JsonNode.Parse(ReadFixture(scrumFixture))?["fields"] as JsonObject ?? [];

        foreach (var (id, field) in estimate.Where(pair => pair.Key != SummaryFieldId))
        {
            fields[id] = field?.DeepClone();
        }

        return Encoding.UTF8.GetBytes(meta.ToJsonString());
    }

    private static string? ScrumEditMetaFixture(string key)
    {
        if (key.StartsWith(CompanyScrumPrefix, StringComparison.Ordinal))
        {
            return EditMetaGcsFixture;
        }

        return key.StartsWith(TeamScrumPrefix, StringComparison.Ordinal) ? EditMetaGtsFixture : null;
    }

    /// <summary>True for an issue that a board or backlog list serves, so it can be ranked.</summary>
    private bool IsListedIssue(string key)
    {
        lock (_cacheLock)
        {
            _listedKeys ??= ReadListedKeys();

            return _listedKeys.Contains(key) || _scrum.Knows(key);
        }
    }

    private HashSet<string> ReadListedKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var fixtures = _routes.Where(route => IsIssueList(route.Key)).Select(route => route.Value)
            .Concat(_boardIssuePages);

        foreach (var fixture in fixtures)
        {
            var issues = JsonNode.Parse(ReadFixture(fixture))?["issues"] as JsonArray ?? [];

            foreach (var issue in issues)
            {
                if (issue?["key"]?.GetValue<string>() is { } key)
                {
                    keys.Add(key);
                }
            }
        }

        return keys;
    }

    private static bool IsRecordedIssue(string key) => _routes.ContainsKey($"{IssuePrefix}{key}");

    /// <summary>True when the comment call asks for the newest comment first (<c>orderBy=-created</c>).</summary>
    private static bool IsNewestFirst(IReadOnlyDictionary<string, string> query)
    {
        return query.TryGetValue(OrderByName, out var order) && order == NewestFirstOrder;
    }

    private static int IntOf(IReadOnlyDictionary<string, string> query, string name, int fallback)
    {
        return query.TryGetValue(name, out var text) && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }

    private static Dictionary<string, string> ReadBody(string body)
    {
        var result = new Dictionary<string, string>();

        if (string.IsNullOrWhiteSpace(body))
        {
            return result;
        }

        try
        {
            using var document = JsonDocument.Parse(body);

            foreach (var property in document.RootElement.EnumerateObject())
            {
                result[property.Name] = property.Value.ToString();
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return result;
        }

        return result;
    }

    private FakeReply Search(string method, IReadOnlyDictionary<string, string> query, string body)
    {
        var parameters = method == Post ? ReadBody(body) : query;
        var token = parameters.GetValueOrDefault(PageTokenName);

        var jql = parameters.GetValueOrDefault(JqlName);

        if (SubtasksOf(jql) is { } subtasks)
        {
            return subtasks;
        }

        if (ChildrenFixtureOf(jql) is { } children)
        {
            return new FakeReply(200, ReadFixture(children));
        }

        if (RecordedIssueOf(jql) is { } recorded)
        {
            return recorded;
        }

        if (LaneMatchesOf(jql) is { } laneMatches)
        {
            return laneMatches;
        }

        if (KeyListIssuesOf(jql) is { } keyList)
        {
            return keyList;
        }

        if (_options.GeneratedIssues > 0)
        {
            if (jql is not null && ParentJql().Match(jql) is { Success: true } parent
                && GeneratedIssues.ChildrenPage(_options.GeneratedIssues, parent.Groups[1].Value) is { } generated)
            {
                return new FakeReply(200, generated);
            }

            return GeneratedPage(parameters, token);
        }

        var page = token is null ? 0 : FixturePageOf(token);

        return new FakeReply(200, ReadFixture(_searchPages[page]));
    }

    // The recorded swimlane settings: company-managed board 4 has query lanes, team-managed board 3 has none.
    private FakeReply EditModel(IReadOnlyDictionary<string, string> query)
    {
        return query.GetValueOrDefault(BoardIdName) switch
        {
            "3" => new FakeReply(200, ReadFixture("boards/board-gtm-editmodel.json")),
            "4" => new FakeReply(200, ReadFixture("boards/board-gcm-editmodel.json")),
            _ => new FakeReply(404, ReadFixture(NotFoundFixture)),
        };
    }

    /// <summary>
    /// The search of one query lane (<c>(priority = X) AND key in (A, B)</c>): the listed cards of the recorded board
    /// pages with that priority. Null for any other JQL.
    /// </summary>
    private FakeReply? LaneMatchesOf(string? jql)
    {
        if (jql is null || LaneJql().Match(jql) is not { Success: true } match)
        {
            return null;
        }

        var priority = match.Groups[1].Value;
        var wanted = match.Groups[2].Value
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var found = new JsonArray();

        foreach (var pagePath in _boardIssuePages)
        {
            foreach (var issue in JsonNode.Parse(ReadFixture(pagePath))!["issues"]!.AsArray())
            {
                var key = issue!["key"]!.GetValue<string>();

                if (wanted.Contains(key) && issue["fields"]?["priority"]?["name"]?.GetValue<string>() == priority)
                {
                    found.Add((JsonNode)new JsonObject { ["key"] = key });
                }
            }
        }

        var page = new JsonObject { ["isLast"] = true, ["issues"] = found };

        return new FakeReply(200, Encoding.UTF8.GetBytes(page.ToJsonString()));
    }

    /// <summary>
    /// The board's issues by offset: the recorded page that starts at <c>startAt</c>, the last one past the end.
    /// </summary>
    private FakeReply BoardIssues(IReadOnlyDictionary<string, string> query)
    {
        var start = 0;

        if (query.TryGetValue(StartAtName, out var text) && (!int.TryParse(text, out start) || start < 0))
        {
            start = 0;
        }

        if (query.TryGetValue(JqlName, out var jql) && FakeQuickFilters.Applies(jql))
        {
            return NarrowedBoardIssues(jql, start);
        }

        var page = Math.Min(start / BoardPageSize, _boardIssuePages.Length - 1);

        return new FakeReply(200, ReadFixture(_boardIssuePages[page]));
    }

    /// <summary>
    /// The board's issues narrowed by the quick filter clauses of <paramref name="jql"/> over every recorded page, cut
    /// again into pages of <see cref="BoardPageSize"/> from <paramref name="start"/> (the agile <c>total</c> is the
    /// narrowed count).
    /// </summary>
    private FakeReply NarrowedBoardIssues(string jql, int start)
    {
        var account = JsonNode.Parse(ReadFixture(MyselfPath))!["accountId"]!.GetValue<string>();
        var matching = new List<JsonNode>();
        var first = JsonNode.Parse(ReadFixture(_boardIssuePages[0]))!.AsObject();

        foreach (var pagePath in _boardIssuePages)
        {
            var issues = JsonNode.Parse(ReadFixture(pagePath))!["issues"]!.AsArray();

            matching.AddRange(
                issues.Where(issue => FakeQuickFilters.Matches(issue!, jql, account, DateTimeOffset.UtcNow))
                    .Select(issue => issue!.DeepClone()));
        }

        var window = new JsonArray();

        foreach (var issue in matching.Skip(start).Take(BoardPageSize))
        {
            window.Add(issue);
        }

        first["issues"] = window;
        first["startAt"] = start;
        first["total"] = matching.Count;

        return new FakeReply(200, Encoding.UTF8.GetBytes(first.ToJsonString()));
    }

    private FakeReply GeneratedPage(IReadOnlyDictionary<string, string> parameters, string? token)
    {
        var pageSize = DefaultPageSize;

        if (parameters.TryGetValue(MaxResultsName, out var text) && int.TryParse(text, out var requested)
            && requested > 0)
        {
            pageSize = Math.Min(requested, MaxPageSize);
        }

        var start = 0;

        if (token is not null && (!int.TryParse(token, out start) || start < 0))
        {
            return new FakeReply(400, Encoding.UTF8.GetBytes("{\"errorMessages\":[\"Invalid page token.\"]}"));
        }

        return new FakeReply(200, GeneratedIssues.Page(_options.GeneratedIssues, start, pageSize));
    }

    /// <summary>
    /// The sub-task question of the delete confirm (<c>parent = KEY AND issuetype in subTaskIssueTypes()</c>). The
    /// fake has no sub-task data of its own: it answers with the recorded children of the key (an approximation, an
    /// epic's children are not sub-tasks in Jira) and with an empty page for any other issue.
    /// </summary>
    private FakeReply? SubtasksOf(string? jql)
    {
        if (jql is null || SubtaskJql().Match(jql) is not { Success: true } match)
        {
            return null;
        }

        var recorded = _childrenSearches.GetValueOrDefault(match.Groups[1].Value);

        return new FakeReply(200, recorded is null ? _emptyPage : ReadFixture(recorded));
    }

    /// <summary>The fixture for a <c>parent = KEY</c> search of a known epic; null for any other JQL.</summary>
    private static string? ChildrenFixtureOf(string? jql)
    {
        if (jql is null || ParentJql().Match(jql) is not { Success: true } match)
        {
            return null;
        }

        return _childrenSearches.GetValueOrDefault(match.Groups[1].Value);
    }

    /// <summary>
    /// A search for one recorded issue (<c>key = KEY</c>) answers a single-issue page built from its detail fixture,
    /// so a view can open issues that have relations; null for any other JQL or an unrouted key.
    /// </summary>
    private FakeReply? RecordedIssueOf(string? jql)
    {
        if (jql is null || KeyJql().Match(jql) is not { Success: true } match)
        {
            return null;
        }

        var key = match.Groups[1].Value;
        var recorded = _routes.TryGetValue(IssuePrefix + key, out var fixture) ? ReadFixture(fixture) : null;

        recorded ??= _scrum.IssueDetail(key) ?? GeneratedDetail(key);

        if ((_writes.Issue(key, recorded) ?? recorded) is not { } bytes)
        {
            return null;
        }

        var issue = Encoding.UTF8.GetString(bytes);

        return new FakeReply(200, Encoding.UTF8.GetBytes($"{{\"isLast\":true,\"issues\":[{issue}]}}"));
    }

    /// <summary>
    /// A key-list search (<c>key in (A, B)</c>, the suggestion client's issue type lookup) answers the issues found
    /// among the recorded board pages, each reduced to its key and <c>issuetype</c> (a one-key list of a routed issue is answered by <see cref="RecordedIssueOf"/> with the full issue); unknown
    /// keys are left out, as Jira does for keys it cannot show. Null for any other JQL.
    /// </summary>
    private FakeReply? KeyListIssuesOf(string? jql)
    {
        if (jql is null || KeyListJql().Match(jql) is not { Success: true } match)
        {
            return null;
        }

        var wanted = match.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var found = new JsonArray();

        foreach (var key in wanted)
        {
            if (TypeOfKey(key.Trim('"')) is { } issue)
            {
                found.Add((JsonNode)issue);
            }
        }

        var page = new JsonObject { ["isLast"] = true, ["issues"] = found };

        return new FakeReply(200, Encoding.UTF8.GetBytes(page.ToJsonString()));
    }

    private JsonObject? TypeOfKey(string key)
    {
        foreach (var pagePath in _boardIssuePages)
        {
            foreach (var issue in JsonNode.Parse(ReadFixture(pagePath))!["issues"]!.AsArray())
            {
                if (string.Equals(issue?["key"]?.GetValue<string>(), key, StringComparison.OrdinalIgnoreCase)
                    && issue?["fields"]?["issuetype"] is { } type)
                {
                    return new JsonObject { ["key"] = key.ToUpperInvariant(), ["fields"] = new JsonObject { ["issuetype"] = type.DeepClone() } };
                }
            }
        }

        return null;
    }

    [GeneratedRegex(@"^\(priority = (\w+)\) AND key in \(([^)]+)\)$")]
    private static partial Regex LaneJql();

    [GeneratedRegex(@"^\s*(?:issue)?key\s+in\s*\(([^)]+)\)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex KeyListJql();

    [GeneratedRegex(@"^/rest/api/3/issue/createmeta/([A-Z][A-Z0-9_]*)/issuetypes(?:/(\d+))?$")]
    private static partial Regex CreateMetaPath();

    [GeneratedRegex(
        @"^\s*(?:issue)?key\s*(?:=\s*|in\s*\(\s*)""?([A-Za-z][A-Za-z0-9_]*-\d+)""?\s*\)?\s*$",
        RegexOptions.IgnoreCase)]
    private static partial Regex KeyJql();

    [GeneratedRegex(
        @"^\s*parent\s*=\s*""?([A-Za-z][A-Za-z0-9_]*-\d+)""?\s+AND\s+issuetype\s+in\s+subTaskIssueTypes\(\)\s*(?:order\s+by.*)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex SubtaskJql();

    [GeneratedRegex(
        @"^\s*parent\s*=\s*""?([A-Za-z][A-Za-z0-9_]*-\d+)""?\s*(?:order\s+by.*)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex ParentJql();

    private int FixturePageOf(string token)
    {
        for (var index = 0; index < _searchPages.Length - 1; index++)
        {
            var text = Encoding.UTF8.GetString(ReadFixture(_searchPages[index]));

            if (text.Contains($"\"{PageTokenName}\": \"{token}\"", StringComparison.Ordinal))
            {
                return index + 1;
            }
        }

        return _searchPages.Length - 1;
    }

    private byte[] ReadFixture(string relativePath)
    {
        lock (_cacheLock)
        {
            if (!_fixtureCache.TryGetValue(relativePath, out var bytes))
            {
                bytes = File.ReadAllBytes(Path.Combine(_options.FixturesDirectory, relativePath));
                _fixtureCache[relativePath] = bytes;
            }

            return bytes;
        }
    }
}
