using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>
/// The host saved the profile file (and token): the new catalog and a notice for the status line.
/// <paramref name="Reconnect"/> says the token of the active profile was replaced, so its connection is rebuilt.
/// </summary>
public sealed record ProfilesChanged(ProfileCatalog Catalog, string Message, bool Reconnect = false) : Command
{
    /// <summary>The saved profile whose credentials Jira is now asked about, or null when nothing was to check.</summary>
    public Profile? Verify { get; init; }

    /// <summary>The token of <see cref="Verify"/> is in the secret store (false: it comes from the environment).</summary>
    public bool Stored { get; init; }

    /// <summary>The message is a warning: the profile was saved, but it has no token.</summary>
    public bool Warning { get; init; }

    /// <summary>The form to show again, its error saying why the token was not stored.</summary>
    public ProfileForm? Reopen { get; init; }
}
