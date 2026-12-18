namespace Geeratya.Jira.Boards.Models;

/// <summary>One query swimlane of a company-managed board (#1134).</summary>
/// <param name="Id">The lane's id on the board.</param>
/// <param name="Name">The name Jira shows.</param>
/// <param name="Jql">The lane's query; empty for the default lane.</param>
/// <param name="IsDefault">The lane of the cards no other lane matches.</param>
/// <param name="Position">The lane's place, top first.</param>
public sealed record QueryLane(long Id, string Name, string Jql, bool IsDefault, int Position);
