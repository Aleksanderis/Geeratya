using Geeratya.Core.Profiles;
using Geeratya.Platform.Secrets;

namespace Geeratya.App;

/// <summary>Where a token is put and removed: the secret store, and the token file the user may choose.</summary>
public sealed partial class ProfileEffectHandler
{
    private const string SecretStoreName = "the secret store";
    private const string TokenFileName = "the token file";
    private const string StaleFileMessage =
        "the old token in it could not be deleted and would be used instead of the new one.";

    private const string TickFileHint = "Tick \"Keep the token in a file\" (not encrypted)";

    private const string FileCopyLeftMessage = " The old copy in the token file could not be deleted.";

    /// <summary>
    /// The secret store whenever it works; the token file only when it does not and the user chose the file. A token
    /// that reaches the store is removed from the file. A store that fails throws unless the file takes over.
    /// </summary>
    private async Task<KeptToken> KeepAsync(
        string key,
        string token,
        bool allowFile,
        CancellationToken cancellationToken)
    {
        // A lookup deleting the store's stale copy must not run between these writes.
        await _services.Tokens.Gate.WaitAsync(cancellationToken);

        try
        {
            return await WriteAsync(key, token, allowFile, cancellationToken);
        }
        finally
        {
            _services.Tokens.Gate.Release();
        }
    }

    private async Task<KeptToken> WriteAsync(
        string key,
        string token,
        bool allowFile,
        CancellationToken cancellationToken)
    {
        var file = _services.Tokens.TokenFile;
        var useFile = allowFile && file.IsAvailable;

        var stored = false;

        // Asked before the store is written: a file that cannot be read may hold an older token that would win.
        await EnsureFileReadableAsync(key, cancellationToken);

        try
        {
            stored = await StoreAsync(key, token, cancellationToken);
        }
        catch (SecretStoreException) when (useFile)
        {
            // The user chose the file for exactly this.
        }

        if (stored)
        {
            return await DropFiledAsync(key, token, cancellationToken);
        }

        if (useFile && await file.SetAsync(key, token, cancellationToken))
        {
            return new KeptToken(TokenSourceKind.TokenFile);
        }

        return new KeptToken(TokenSourceKind.None);
    }

    /// <summary>Throws for a file that cannot be read; a damaged one holds no usable token and passes.</summary>
    private async Task EnsureFileReadableAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await _services.Tokens.TokenFile.GetAsync(key, cancellationToken);
        }
        catch (TokenFileException exception) when (exception.IsDamaged)
        {
            // Saving to the file replaces it, saving to the store does not need it.
        }
    }

    /// <summary>
    /// Removes the file's copy of a token that reached the secret store. A filed token wins over the store, so one that
    /// stays behind with another value fails the save, and the new token is taken out of the store again. One with the
    /// same value is where the token is then used from.
    /// </summary>
    private async Task<KeptToken> DropFiledAsync(string key, string token, CancellationToken cancellationToken)
    {
        if (await TryDeleteAsync(_services.Tokens.TokenFile, key, cancellationToken))
        {
            return new KeptToken(TokenSourceKind.SecretStore);
        }

        var left = await FiledTokenAsync(key, cancellationToken);

        if (left is null)
        {
            return new KeptToken(TokenSourceKind.SecretStore, FileCopyLeftMessage);
        }

        if (left == token)
        {
            return new KeptToken(TokenSourceKind.TokenFile, " It could not be removed from the file.");
        }

        await TryDeleteAsync(_services.Tokens.Store, key, cancellationToken);

        throw new TokenFileException(StaleFileMessage);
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

    /// <summary>False when the store failed; its failure is for the caller to report.</summary>
    private static async Task<bool> TryDeleteAsync(
        ISecretStore store,
        string key,
        CancellationToken cancellationToken)
    {
        try
        {
            await store.DeleteAsync(key, cancellationToken);

            return true;
        }
        catch (SecretStoreException)
        {
            return false;
        }
    }

    /// <summary>Removes the token from both places; returns the sentences about what stayed behind.</summary>
    private async Task<string> DeleteTokenAsync(string key, string what, CancellationToken cancellationToken)
    {
        var left = string.Empty;

        if (!await TryDeleteAsync(_services.Tokens.Store, key, cancellationToken))
        {
            left = $" {what} could not be deleted from {SecretStoreName}.";
        }

        if (!await TryDeleteAsync(_services.Tokens.TokenFile, key, cancellationToken))
        {
            left = $"{left} {what} could not be deleted from {TokenFileName}.";
        }

        return left;
    }

    /// <summary>The token file's entry for the key, or null; a damaged file counts as none here.</summary>
    private async Task<string?> FiledTokenAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            return await _services.Tokens.TokenFile.GetAsync(key, cancellationToken);
        }
        catch (TokenFileException)
        {
            return null;
        }
    }

    // What to do about a token that could not be stored, shown with the form that comes back.
    private string NotStoredHint()
    {
        return _services.Tokens.TokenFile.IsAvailable ? $"{TickFileHint}. {OrVariableHint}" : OrVariableHint;
    }

    private static string PlaceText(TokenSourceKind place)
    {
        return place == TokenSourceKind.TokenFile ? "the token file (not encrypted)" : SecretStoreName;
    }

    // GEERATYA_TOKEN is looked up before the file, so say which one connects.
    private string VariableOverrides(KeptToken kept, ProfileCatalog catalog)
    {
        var overrides = kept.Place == TokenSourceKind.TokenFile && catalog.Profiles.Count == 1 && HasEnvironmentToken();

        return overrides ? " GEERATYA_TOKEN is used instead of the file while it is set." : string.Empty;
    }
}
