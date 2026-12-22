namespace Geeratya.Core.State;

/// <summary>
/// Why no token can be stored on this system (null when the secret store works), and whether <c>GEERATYA_TOKEN</c> is
/// set.
/// </summary>
public sealed record SecretStoreChecked(string? Problem, bool HasEnvironmentToken = false) : Command;
