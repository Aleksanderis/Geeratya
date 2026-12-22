using Geeratya.Core.BoardKinds;
using Geeratya.App.Tokens;
using Geeratya.Core.Cache;
using Geeratya.Core.History;
using Geeratya.Core.Keymap;
using Geeratya.Core.Profiles;
using Geeratya.Core.SavedViews;
using Geeratya.Core.Settings;
using Geeratya.Core.Startup;
using Geeratya.Platform;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Files;
using Geeratya.Platform.Processes;
using Geeratya.Platform.Secrets;

namespace Geeratya.App;

/// <summary>
/// The profile file, token lookup and per-profile caches, wired once in the composition root and used by the shell.
/// </summary>
// ReSharper disable NotAccessedPositionalProperty.Global
public sealed record ProfileServices(
    ProfileStore Store,
    TokenProvider Tokens,
    SiteCaches Caches,
    HistoryStore Histories,
    BoardKindStore BoardKinds,
    UserKeymapStore? Keymap = null,
    SettingsStore? Settings = null,
    string? ThemesDirectory = null,
    SavedViewStore? SavedViews = null,
    RememberedTabsStore? Tabs = null,
    string? StateDirectory = null)
{
    /// <summary>
    /// Wires the services for the running process; throws <see cref="InvalidOperationException"/> with a readable
    /// message when no home directory can be found.
    /// </summary>
    public static ProfileServices CreateForProcess()
    {
        return Create(
            ApplicationDirectories.DetectOperatingSystem(),
            EnvironmentReader.ForProcess(),
            PlatformFolders.ForCurrentUser());
    }

    public static ProfileServices Create(
        OperatingSystemKind operatingSystem,
        EnvironmentReader environment,
        PlatformFolders folders)
    {
        var directories = new ApplicationDirectories(operatingSystem, environment, folders);
        var secretStore = SecretStores.Create(operatingSystem, new ProcessRunner());

        var permissions = new PrivateFilePermissions(new PrivateFiles(operatingSystem));

        return new ProfileServices(
            new ProfileStore(directories.ConfigDirectory),
            new TokenProvider(secretStore, environment, new TokenFile(directories.StateDirectory, operatingSystem)),
            new SiteCaches(directories.CacheDirectory, permissions),
            new HistoryStore(directories.StateDirectory, permissions),
            new BoardKindStore(directories.StateDirectory, permissions),
            new UserKeymapStore(directories.ConfigDirectory),
            new SettingsStore(directories.ConfigDirectory),
            Path.Combine(directories.ConfigDirectory, "themes"),
            new SavedViewStore(directories.StateDirectory, permissions),
            new RememberedTabsStore(directories.StateDirectory, permissions),
            directories.StateDirectory);
    }
}
