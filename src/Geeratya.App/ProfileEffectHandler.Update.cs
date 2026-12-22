using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Platform.Secrets;

namespace Geeratya.App;

/// <summary>Saving an edited profile.</summary>
public sealed partial class ProfileEffectHandler
{
    /// <summary>
    /// Saves an edited profile. A typed token is stored under the new key; a kept one is read from the old key and
    /// moved when the site or account changed, so the user never retypes it. The catalog is saved last: a failure
    /// before that leaves the old profile as it was.
    /// </summary>
    private async Task<Command> UpdateAsync(UpdateProfileEffect update, CancellationToken cancellationToken)
    {
        var store = _services.Tokens.Store;
        var keyChanged = update.Old.CredentialKey != update.New.CredentialKey;
        var token = update.NewToken?.Reveal();

        if (token is null && keyChanged)
        {
            token = await store.GetAsync(update.Old.CredentialKey, cancellationToken);

            if (token is null && !HasEnvironmentToken() && store.IsAvailable)
            {
                return NoTokenToMove(update);
            }
        }

        if (token is not null && !await StoreAsync(update.New.CredentialKey, token, cancellationToken))
        {
            return NotStored(update);
        }

        var rollback = token is not null && keyChanged;
        var failure = await SaveRollingBackAsync(update.Catalog, update.New, rollback);

        if (failure is not null)
        {
            return failure with { Reopen = update.Form };
        }

        var leftover = string.Empty;

        if (keyChanged && !update.OldKeyShared)
        {
            leftover = await CleanUpOldAsync(update, cancellationToken);
        }

        var replaced = update.NewToken is not null && update.Catalog.ActiveName == update.New.Name;

        if (token is not null)
        {
            var message = $"{UpdatedMessage(update)}{leftover}";

            return Saved(update.Catalog, message, update.New, true) with { Reconnect = replaced };
        }

        return await KeptAsync(update, leftover, cancellationToken);
    }

    // The site or account changed and there is no token to move: the form comes back asking for it.
    private static ProfileOperationFailed NoTokenToMove(UpdateProfileEffect update)
    {
        var message = "The profile was not changed: no API token is stored for it, so paste the token again.";
        var reopened = update.Form is { } form
            ? form with { Field = ProfileFormField.Token, Navigating = false, Back = 0, Error = message }
            : null;

        return new ProfileOperationFailed(message) { Reopen = reopened };
    }

    // Nothing was typed and the key is the same: say whether there is a token to keep.
    private async Task<Command> KeptAsync(
        UpdateProfileEffect update,
        string leftover,
        CancellationToken cancellationToken)
    {
        var name = update.New.Name;
        var found = await SourceOfAsync(update.New, update.Catalog.Profiles.Count == 1, cancellationToken);

        if (found == TokenSourceKind.EnvironmentVariable)
        {
            return new ProfilesChanged(update.Catalog, $"Updated profile {name}; the token is GEERATYA_TOKEN.{leftover}");
        }

        if (!_services.Tokens.Store.IsAvailable)
        {
            var saved = $"Updated profile {name}{leftover}";

            return WithoutToken(update.Catalog, saved, update.New);
        }

        // Found, or a store that could not be asked: either way nothing was changed.
        if (found is TokenSourceKind.SecretStore or TokenSourceKind.Unavailable)
        {
            return new ProfilesChanged(update.Catalog, $"Updated profile {name}; the stored token is kept.");
        }

        var missing = "No API token is stored for this profile: paste one (Ctrl-v) and save.";

        var message = $"Updated profile {name}. {missing}";
        var reopened = update.Form is { } form
            ? form with { EditingName = name, Field = ProfileFormField.Token, Navigating = false, Back = 0, Error = message }
            : null;

        return new ProfilesChanged(update.Catalog, message) { Reopen = reopened, Warning = true };
    }

    /// <summary>The profile is already saved: a failing cleanup is reported, not turned into a failed save.</summary>
    private async Task<string> CleanUpOldAsync(UpdateProfileEffect update, CancellationToken cancellationToken)
    {
        _services.Caches.Delete(update.Old);
        DeleteHistory(update.Old);

        try
        {
            await _services.Tokens.Store.DeleteAsync(update.Old.CredentialKey, cancellationToken);
        }
        catch (SecretStoreException)
        {
            return " The old token could not be deleted from the secret store.";
        }

        return string.Empty;
    }

    private static string UpdatedMessage(UpdateProfileEffect update)
    {
        return update.NewToken is null
            ? $"Updated profile {update.New.Name}; the stored token is kept."
            : $"Updated profile {update.New.Name}; the new token is in the secret store.";
    }
}
