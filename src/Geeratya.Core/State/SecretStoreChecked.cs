namespace Geeratya.Core.State;

/// <summary>
/// Why no token can be stored on this system (null when the secret store works), whether <c>GEERATYA_TOKEN</c> is set
/// and whether the token file can be offered instead.
/// </summary>
public sealed record SecretStoreChecked(
    string? Problem,
    bool HasEnvironmentToken = false,
    bool TokenFileOffered = false) : Command;
