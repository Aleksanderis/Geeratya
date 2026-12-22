namespace Geeratya.Platform.Secrets;

/// <summary>Finds the API token for a credential key: the secret store first, then <c>GEERATYA_TOKEN</c>, then the token
/// file. A token file entry is only written when the store did not take the token, so it is newer than any copy in the
/// store: that copy is skipped, and removed once the store can be reached. The variable is one token for the whole
/// process, so the caller allows it only where it cannot reach another site.</summary>
public sealed class TokenProvider
{
    public const string EnvironmentVariable = "GEERATYA_TOKEN";

    private readonly EnvironmentReader _environment;

    public TokenProvider(ISecretStore store, EnvironmentReader environment, ISecretStore? tokenFile = null)
    {
        Store = store;
        TokenFile = tokenFile ?? new UnsupportedSecretStore();
        _environment = environment;
    }

    public ISecretStore Store { get; }

    /// <summary>The fallback file; not available where it is not offered.</summary>
    public ISecretStore TokenFile { get; }

    /// <summary>
    /// Held while a token is written, and while a lookup deletes the store's stale copy, so that the delete never takes
    /// a token that was just saved.
    /// </summary>
    public SemaphoreSlim Gate { get; } = new(1, 1);

    /// <summary>Whether <c>GEERATYA_TOKEN</c> is set (its value is never exposed here).</summary>
    public bool HasEnvironmentToken => _environment.Get(EnvironmentVariable) is not null;

    /// <summary>
    /// A secret store or token file that fails (locked, refused, too slow, unreadable) does not hide the other sources;
    /// its failure is thrown only when none has a token, so it is never reported as "no token stored".
    /// </summary>
    public async Task<TokenResolution> ResolveAsync(
        string credentialKey,
        bool allowEnvironment,
        CancellationToken cancellationToken)
    {
        SecretStoreException? failure = null;
        string? filed;

        try
        {
            filed = await TokenFile.GetAsync(credentialKey, cancellationToken);

            if (filed is not null)
            {
                filed = await RemoveStaleAsync(credentialKey, cancellationToken);
            }
        }
        catch (SecretStoreException exception)
        {
            failure = exception;
            filed = null;
        }

        if (filed is null)
        {
            try
            {
                if (await Store.GetAsync(credentialKey, cancellationToken) is { } stored)
                {
                    return new TokenResolution(stored, TokenSource.SecretStore);
                }
            }
            catch (SecretStoreException exception)
            {
                failure ??= exception;
            }
        }

        if (allowEnvironment && _environment.Get(EnvironmentVariable) is { } fromEnvironment)
        {
            return new TokenResolution(fromEnvironment, TokenSource.EnvironmentVariable);
        }

        if (filed is not null)
        {
            return new TokenResolution(filed, TokenSource.TokenFile);
        }

        if (failure is not null)
        {
            throw failure;
        }

        return new TokenResolution(null, TokenSource.None);
    }

    // The store's copy is older than the filed token. A store that still cannot be reached is tried again next time.
    // The file is read again under the gate: a save may have moved the token to the store meanwhile.
    private async Task<string?> RemoveStaleAsync(string credentialKey, CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);

        try
        {
            var filed = await TokenFile.GetAsync(credentialKey, cancellationToken);

            if (filed is not null)
            {
                await TryDeleteStoredAsync(credentialKey, cancellationToken);
            }

            return filed;
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task TryDeleteStoredAsync(string credentialKey, CancellationToken cancellationToken)
    {
        try
        {
            await Store.DeleteAsync(credentialKey, cancellationToken);
        }
        catch (SecretStoreException)
        {
            // The filed token is used either way.
        }
    }
}
