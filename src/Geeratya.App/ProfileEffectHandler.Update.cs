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
        var filed = await FiledTokenAsync(update.Old.CredentialKey, cancellationToken);

        if (token is null && keyChanged)
        {
            token = await TokenToMoveAsync(update.Old.CredentialKey, filed, cancellationToken);

            if (token is null && !HasEnvironmentToken() && store.IsAvailable)
            {
                return NoTokenToMove(update);
            }
        }

        var kept = new KeptToken(TokenSourceKind.None);

        if (token is not null)
        {
            // A profile whose token is in the file chose the file before.
            var allowFile = update.KeepInFile || filed is not null;

            kept = await KeepAsync(update.New.CredentialKey, token, allowFile, cancellationToken);

            if (kept.Place == TokenSourceKind.None)
            {
                return NotStored(update);
            }
        }

        var rollback = keyChanged ? kept.Place : TokenSourceKind.None;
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

        if (kept.Place != TokenSourceKind.None)
        {
            var overrides = VariableOverrides(kept, update.Catalog);
            var message = $"{UpdatedMessage(update, kept)}{overrides}{leftover}";

            return Saved(update.Catalog, message, update.New, true) with { Reconnect = replaced };
        }

        return await KeptAsync(update, leftover, cancellationToken);
    }

    // The token of the old key, wherever it is; a failing secret store matters only when the file has none.
    private async Task<string?> TokenToMoveAsync(string key, string? filed, CancellationToken cancellationToken)
    {
        try
        {
            return await _services.Tokens.Store.GetAsync(key, cancellationToken) ?? filed;
        }
        catch (SecretStoreException) when (filed is not null)
        {
            return filed;
        }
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

        if (found == TokenSourceKind.TokenFile)
        {
            var filed = $"Updated profile {name}; the token in the token file is kept.{leftover}";

            return new ProfilesChanged(update.Catalog, filed);
        }

        if (!_services.Tokens.Store.IsAvailable)
        {
            var saved = $"Updated profile {name}{leftover}";

            return WithoutToken(update.Catalog, saved, update.New);
        }

        // Found, or a store that could not be asked: either way nothing was changed.
        if (found is TokenSourceKind.SecretStore or TokenSourceKind.Unavailable
            or TokenSourceKind.TokenFileUnreadable)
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

        return await DeleteTokenAsync(update.Old.CredentialKey, "The old token", cancellationToken);
    }

    private static string UpdatedMessage(UpdateProfileEffect update, KeptToken kept)
    {
        var name = update.New.Name;

        if (update.NewToken is not null)
        {
            return $"Updated profile {name}; the new token is in {PlaceText(kept.Place)}.{kept.Note}";
        }

        return $"Updated profile {name}; the stored token is kept in {PlaceText(kept.Place)}.{kept.Note}";
    }
}
