using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>
/// What Jira said about a saved profile: <paramref name="Message"/> is the account or the reason, <paramref name="Refused"/>
/// that Jira rejected the credentials (as opposed to not answering).
/// </summary>
public sealed record ProfileVerified(Profile Profile, bool Succeeded, bool Refused, string Message, bool Stored)
    : Command
{
    /// <summary>The ticket of the <see cref="VerifyProfileEffect"/> this answers.</summary>
    public long Ticket { get; init; }

    /// <summary>The checked token came from the token file.</summary>
    public bool FromFile { get; init; }
}
