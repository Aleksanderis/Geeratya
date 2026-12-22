using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Platform.Secrets;

namespace Geeratya.App;

/// <summary>
/// Runs the profile effects of the reducer (secret store and profile file) and answers with the command that
/// reports the result. Tokens are only handed to the store; no message ever contains one.
/// </summary>
public sealed partial class ProfileEffectHandler : ILocalEffectHandler
{
    private const string OrVariableHint = "Or empty the Token field and use GEERATYA_TOKEN (one profile only).";
    private const string SetVariableHint = "Set GEERATYA_TOKEN to connect.";

    private const string VariableForOneHint =
        "It cannot connect: GEERATYA_TOKEN works with one profile only.";

    // A key no profile has: looking it up only shows whether the store's program is there and answers.
    private const string ProbeKey = "probe";

    private const string NotReturnedMessage =
        "the secret store took the token but did not return it (locked keyring?)";

    private const string CacheLeftMessage = "Its cache folder could not be deleted completely.";

    private const string NoStoredTokenMessage = "Failed: no API token is stored for this profile; type one.";

    private static readonly TimeSpan _testTimeout = TimeSpan.FromSeconds(15);

    private readonly ProfileServices _services;
    private readonly ITransportFactory _transports;

    public ProfileEffectHandler(ProfileServices services, ITransportFactory? transports = null)
    {
        _services = services;
        _transports = transports ?? new DefaultTransportFactory();
    }

    public bool CanRun(Effect effect)
    {
        return effect is AddProfileEffect or RemoveProfileEffect or SaveProfilesEffect or UpdateProfileEffect
            or TestProfileEffect or LoadTokenSourcesEffect or VerifyProfileEffect or CheckSecretStoreEffect;
    }

    /// <summary>The command that reports the outcome, or null when the effect is not a profile effect.</summary>
    public async Task<Command?> RunAsync(Effect effect, CancellationToken cancellationToken)
    {
        try
        {
            return effect switch
            {
                AddProfileEffect add => await AddAsync(add, cancellationToken),
                RemoveProfileEffect remove => await RemoveAsync(remove, cancellationToken),
                SaveProfilesEffect save => Save(save),
                UpdateProfileEffect update => await UpdateAsync(update, cancellationToken),
                TestProfileEffect test => await TestAsync(test, cancellationToken),
                LoadTokenSourcesEffect sources => await TokenSourcesAsync(sources, cancellationToken),
                VerifyProfileEffect verify => await VerifyAsync(verify, cancellationToken),
                CheckSecretStoreEffect => await CheckStoreAsync(cancellationToken),
                _ => null,
            };
        }
        catch (SecretStoreException exception)
        {
            var failed = Failed(effect, $"The secret store failed: {exception.Message}", "Profile not saved");

            return failed with { StoreProblem = exception.Message };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Failed(effect, $"Could not write the profiles file: {exception.Message}", "Not saved");
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exception)
        {
            return new ProfileOperationFailed($"The profile change failed: {exception.GetType().Name}.");
        }
    }

    private async Task<Command> AddAsync(AddProfileEffect add, CancellationToken cancellationToken)
    {
        var stored = false;

        if (!add.Token.IsEmpty)
        {
            stored = await StoreAsync(add.Profile.CredentialKey, add.Token.Reveal(), cancellationToken);

            if (!stored)
            {
                return NotStored(add);
            }
        }

        var failure = await SaveRollingBackAsync(add.Catalog, add.Profile, stored);

        if (failure is not null)
        {
            return failure with { Reopen = add.Form };
        }

        if (stored)
        {
            return Saved(add.Catalog, AddedMessage(add), add.Profile, true);
        }

        return WithoutToken(add.Catalog, $"Added profile {add.Profile.Name}", add.Profile);
    }

    /// <summary>
    /// Stores the token and reads it back, so "stored" is only said of a token that is found again. False when the
    /// system has no secret store; a store that fails, or loses the value, throws.
    /// </summary>
    private async Task<bool> StoreAsync(string key, string token, CancellationToken cancellationToken)
    {
        var store = _services.Tokens.Store;

        if (!await store.SetAsync(key, token, cancellationToken))
        {
            return false;
        }

        if (await store.GetAsync(key, cancellationToken) != token)
        {
            throw new SecretStoreException(NotReturnedMessage);
        }

        return true;
    }

    /// <summary>A saved profile with a token: Jira is asked about it next.</summary>
    private static ProfilesChanged Saved(ProfileCatalog catalog, string message, Profile profile, bool stored)
    {
        return new ProfilesChanged(catalog, $"{message} Checking it with Jira...") { Verify = profile, Stored = stored };
    }

    // A typed token that cannot be kept is never thrown away: nothing is saved and the form says why.
    private ProfileOperationFailed NotStored(Effect effect)
    {
        var reason = _services.Tokens.Store.UnavailableReason;

        var failed = Failed(effect, $"{reason}. {OrVariableHint}", "Token NOT stored, profile not saved");

        return failed with { StoreProblem = reason };
    }

    // The user saved with an empty token field where no token can be stored: the environment's is used, if any.
    private ProfilesChanged WithoutToken(ProfileCatalog catalog, string saved, Profile profile)
    {
        if (catalog.Profiles.Count == 1 && HasEnvironmentToken())
        {
            var used = $"{saved}; the token is GEERATYA_TOKEN.";

            return new ProfilesChanged(catalog, $"{used} Checking it with Jira...") { Verify = profile };
        }

        var next = catalog.Profiles.Count == 1 ? SetVariableHint : VariableForOneHint;

        return new ProfilesChanged(catalog, $"{saved} WITHOUT a token. {next}") { Warning = true };
    }

    private static ProfileOperationFailed Failed(Effect effect, string message, string outcome)
    {
        var form = effect switch
        {
            AddProfileEffect add => add.Form,
            UpdateProfileEffect update => update.Form,
            _ => null,
        };

        if (form is null)
        {
            return new ProfileOperationFailed(message);
        }

        return new ProfileOperationFailed(message) { Reopen = form with { Error = $"{outcome}: {message}" } };
    }

    /// <summary>
    /// Saves the catalog. When the file cannot be written and a token was just stored under the profile's key, the
    /// token would belong to no profile, so it is deleted again unless another profile of the catalog uses the same
    /// key. Returns the failure to report, or null when the catalog was saved.
    /// </summary>
    private async Task<ProfileOperationFailed?> SaveRollingBackAsync(
        ProfileCatalog catalog,
        Profile profile,
        bool tokenStored)
    {
        try
        {
            _services.Store.Save(catalog);

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var left = tokenStored && !await TryDeleteOrphanTokenAsync(catalog, profile);
            var hint = left ? " (a token stored for this profile stays in the secret store)" : string.Empty;

            return new ProfileOperationFailed($"Could not write the profiles file: {exception.Message}{hint}");
        }
    }

    /// <summary>True when no orphan token is left: deleted, or kept because another profile shares the key.</summary>
    private async Task<bool> TryDeleteOrphanTokenAsync(ProfileCatalog catalog, Profile profile)
    {
        var key = profile.CredentialKey;

        if (catalog.Profiles.Any(other => other.Name != profile.Name && other.CredentialKey == key))
        {
            return true;
        }

        using var timeout = new CancellationTokenSource(_testTimeout);

        try
        {
            await _services.Tokens.Store.DeleteAsync(key, timeout.Token);

            return true;
        }
        catch (Exception exception) when (exception is SecretStoreException or OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>
    /// Finds where each profile's token comes from for the profile manager. The token is read and dropped here: only
    /// its source goes back. The environment variable counts for a single profile only, as for the connection.
    /// </summary>
    private async Task<Command> TokenSourcesAsync(LoadTokenSourcesEffect effect, CancellationToken cancellationToken)
    {
        var allowEnvironment = effect.Profiles.Count == 1;
        var sources = new Dictionary<string, TokenSourceKind>();

        foreach (var profile in effect.Profiles)
        {
            sources[profile.CredentialKey] = await SourceOfAsync(profile, allowEnvironment, cancellationToken);
        }

        return new TokenSourcesLoaded(sources);
    }

    /// <summary>A failing secret store is not a failed profile operation: the pane says the source is unavailable.</summary>
    private async Task<TokenSourceKind> SourceOfAsync(
        Profile profile,
        bool allowEnvironment,
        CancellationToken cancellationToken)
    {
        try
        {
            var resolved = await _services.Tokens.ResolveAsync(profile.CredentialKey, allowEnvironment, cancellationToken);

            return resolved.Source switch
            {
                TokenSource.SecretStore => TokenSourceKind.SecretStore,
                TokenSource.EnvironmentVariable => TokenSourceKind.EnvironmentVariable,
                _ when !_services.Tokens.Store.IsAvailable => TokenSourceKind.Unavailable,
                _ => TokenSourceKind.None,
            };
        }
        catch (SecretStoreException)
        {
            return TokenSourceKind.Unavailable;
        }
    }

    private async Task<Command> RemoveAsync(RemoveProfileEffect remove, CancellationToken cancellationToken)
    {
        _services.Store.Save(remove.Catalog);

        var tokenLeft = false;

        if (remove.DeleteToken)
        {
            try
            {
                await _services.Tokens.Store.DeleteAsync(remove.Profile.CredentialKey, cancellationToken);
            }
            catch (SecretStoreException)
            {
                tokenLeft = true;
            }
        }

        var cacheDeleted = _services.Caches.Delete(remove.Profile);

        DeleteHistory(remove.Profile);

        var message = RemovedMessage(remove);

        if (tokenLeft)
        {
            message = $"{message} Its token could not be deleted from the secret store.";
        }

        return new ProfilesChanged(remove.Catalog, cacheDeleted ? message : $"{message} {CacheLeftMessage}");
    }

    /// <summary>The history and board kinds are conveniences: a file that cannot be deleted is not reported.</summary>
    private void DeleteHistory(Profile profile)
    {
        DeleteQuietly(() => _services.BoardKinds.Delete(profile));
        DeleteQuietly(() => _services.Histories.Delete(profile));
        DeleteQuietly(() => _services.SavedViews?.Delete(profile));
        DeleteQuietly(() => _services.Tabs?.Delete(profile));
    }

    private bool HasEnvironmentToken()
    {
        return _services.Tokens.HasEnvironmentToken;
    }

    private static void DeleteQuietly(Action delete)
    {
        try
        {
            delete();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind in a hashed folder of the state directory; nothing else depends on it.
        }
    }

    private static string RemovedMessage(RemoveProfileEffect remove)
    {
        if (!remove.WasActive)
        {
            return $"Removed profile {remove.Profile.Name}.";
        }

        var next = remove.Catalog.ActiveName;

        return next is null
            ? $"Removed profile {remove.Profile.Name}. No profile is active."
            : $"Removed profile {remove.Profile.Name}. {next} is now the active profile.";
    }

    private ProfilesChanged Save(SaveProfilesEffect save)
    {
        _services.Store.Save(save.Catalog);

        return new ProfilesChanged(save.Catalog, save.Message);
    }

    private static string AddedMessage(AddProfileEffect add)
    {
        return $"Added profile {add.Profile.Name}; the token is in the secret store.";
    }
}
