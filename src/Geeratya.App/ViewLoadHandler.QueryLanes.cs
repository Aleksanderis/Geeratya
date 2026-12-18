using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Jira.Jql;
using Geeratya.Jira.Transport;

namespace Geeratya.App;

public sealed partial class ViewLoadHandler
{
    /// <summary>The most card keys in one lane search.</summary>
    internal const int LaneKeyChunk = 500;

    /// <summary>
    /// Reads the query swimlanes of the tab's board (#1134) and posts them; a failure posts the message for the status
    /// line. Only asked for when the grouping needs them, so opening a board costs no extra request.
    /// </summary>
    public Task StartQueryLanesAsync(LoadQueryLanesEffect effect)
    {
        return _runner.Start(
            QueryLaneScope(effect.Tab),
            (services, token) => QueryLanesAsync(services, effect, token),
            () => new QueryLanesLoaded(effect.Tab, [], NoConnectionMessage));
    }

    /// <summary>
    /// Finds each card's query lane: the lane queries in position order over the cards no earlier lane took, so the
    /// first matching lane wins (#1134). Posts the answer with the rows it was asked for.
    /// </summary>
    public Task StartQueryMatchAsync(MatchQueryLanesEffect effect)
    {
        return _runner.Start(
            QueryLaneScope(effect.Tab),
            (services, token) => QueryMatchAsync(services, effect, token),
            () => Unmatched(effect, NoConnectionMessage));
    }

    /// <summary>
    /// The runner scope of a tab's lane requests. Not the tab's own one: a reload of the tab cancels that, and a
    /// dropped answer would be waited for for ever. Cancelled when the tab is closed.
    /// </summary>
    public static long QueryLaneScope(TabId tab)
    {
        return -tab.Value;
    }

    private static async Task<Command?> QueryLanesAsync(
        JiraServices services,
        LoadQueryLanesEffect effect,
        CancellationToken token)
    {
        if (!TryBoardId(effect.Definition, out var id))
        {
            return new QueryLanesLoaded(effect.Tab, [], InvalidBoardMessage);
        }

        try
        {
            var result = await services.Boards.GetQueryLanesAsync(id, token);

            return result.IsSuccess
                ? new QueryLanesLoaded(effect.Tab, result.Value)
                : new QueryLanesLoaded(effect.Tab, [], $"Query lanes unavailable: {LoadErrorText.For(result.Error)}");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var text = $"Query lanes unavailable: unexpected failure ({exception.GetType().Name}).";

            return new QueryLanesLoaded(effect.Tab, [], text);
        }
    }

    private static async Task<Command?> QueryMatchAsync(
        JiraServices services,
        MatchQueryLanesEffect effect,
        CancellationToken token)
    {
        try
        {
            var priority = effect.Background ? JiraPriority.Background : JiraPriority.User;
            var remaining = effect.Rows.Select(row => row.Key).Distinct(StringComparer.Ordinal).ToList();
            var matched = new Dictionary<string, long>(StringComparer.Ordinal);
            var refused = new List<string>();

            foreach (var lane in effect.Lanes.Where(lane => !lane.IsDefault))
            {
                var found = new HashSet<string>(StringComparer.Ordinal);

                foreach (var keys in remaining.Chunk(LaneKeyChunk))
                {
                    var jql = JqlBuilder.And($"({lane.Jql})", JqlBuilder.KeyIn(keys));
                    var result = await services.Search.SearchKeysAsync(jql, token, priority);

                    if (result.IsSuccess)
                    {
                        found.UnionWith(result.Value);

                        continue;
                    }

                    if (result.Error.Kind != JiraErrorKind.BadRequest)
                    {
                        return Unmatched(effect, $"Query lanes not read: {LoadErrorText.For(result.Error)}");
                    }

                    refused.Add(lane.Name);

                    break;
                }

                foreach (var key in found)
                {
                    matched[key] = lane.Id;
                }

                remaining.RemoveAll(found.Contains);
            }

            var warning = refused.Count == 0
                ? null
                : $"Jira refused the query of lane {string.Join(", ", refused)}: its cards are in other lanes.";

            return new QueryLanesMatched(effect.Tab, effect.Rows, matched, null, warning);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return Unmatched(effect, $"Query lanes not read: unexpected failure ({exception.GetType().Name}).");
        }
    }

    private static QueryLanesMatched Unmatched(MatchQueryLanesEffect effect, string failure)
    {
        return new QueryLanesMatched(effect.Tab, effect.Rows, new Dictionary<string, long>(), failure);
    }
}
