namespace Geeratya.App;

/// <summary>What Jira said to a profile's credentials: the account or the reason, and whether it refused them.</summary>
public sealed record JiraAnswer(bool Succeeded, bool Refused, string Message);
