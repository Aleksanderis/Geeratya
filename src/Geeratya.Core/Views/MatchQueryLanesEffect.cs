using Geeratya.Core.State;
using Geeratya.Jira.Boards.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Views;

/// <summary>
/// Find the query lane of each of the tab's cards by running the lane queries (#1134). The host answers with
/// <see cref="QueryLanesMatched"/> carrying <paramref name="Rows"/> back. <paramref name="Background"/> is set when the
/// lanes are already shown, so the search yields to what the user asks for.
/// </summary>
public sealed record MatchQueryLanesEffect(
    TabId Tab,
    IReadOnlyList<QueryLane> Lanes,
    IReadOnlyList<IssueSummary> Rows,
    bool Background) : Effect;
