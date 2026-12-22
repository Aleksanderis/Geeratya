using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>
/// Ask Jira who the account of a profile that was just saved is, with the token it now resolves to. Answered by
/// <see cref="ProfileVerified"/>.
/// </summary>
public sealed record VerifyProfileEffect(Profile Profile, bool AllowEnvironment, bool Stored, long Ticket) : Effect;
