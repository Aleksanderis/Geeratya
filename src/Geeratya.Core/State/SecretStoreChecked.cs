namespace Geeratya.Core.State;

/// <summary>Why no token can be stored on this system, or null when the secret store works.</summary>
public sealed record SecretStoreChecked(string? Problem) : Command;
