using Geeratya.Core.Profiles;

namespace Geeratya.App;

/// <summary>
/// Where a saved token went (<see cref="TokenSourceKind.None"/>: nowhere) and what to add to the message about it.
/// </summary>
public sealed record KeptToken(TokenSourceKind Place, string Note = "");
