namespace Geeratya.Core.State;

/// <summary>A profile operation did not complete; the catalog in the state stays as it was.</summary>
public sealed record ProfileOperationFailed(string Message) : Command
{
    /// <summary>The form to show again with what was typed, so a failed save loses nothing.</summary>
    public ProfileForm? Reopen { get; init; }

    /// <summary>Why the secret store could not keep the token, when that is what failed.</summary>
    public string? StoreProblem { get; init; }
}
