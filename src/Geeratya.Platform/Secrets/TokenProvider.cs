namespace Geeratya.Platform.Secrets;

/// <summary>Finds the API token for a credential key: the secret store first, then <c>GEERATYA_TOKEN</c>, then the token
/// file. The variable is one token for the whole process, so the caller allows it only where it cannot reach another
/// site.</summary>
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

    /// <summary>Whether <c>GEERATYA_TOKEN</c> is set (its value is never exposed here).</summary>
    public bool HasEnvironmentToken => _environment.Get(EnvironmentVariable) is not null;

    /// <summary>
    /// A secret store that fails (locked, refused, too slow) does not hide the fallbacks; its failure is thrown only
    /// when neither has a token, so it is never reported as "no token stored".
    /// </summary>
    public async Task<TokenResolution> ResolveAsync(
        string credentialKey,
        bool allowEnvironment,
        CancellationToken cancellationToken)
    {
        SecretStoreException? failure = null;
        string? stored = null;

        try
        {
            stored = await Store.GetAsync(credentialKey, cancellationToken);
        }
        catch (SecretStoreException exception)
        {
            failure = exception;
        }

        if (stored is not null)
        {
            return new TokenResolution(stored, TokenSource.SecretStore);
        }

        if (allowEnvironment && _environment.Get(EnvironmentVariable) is { } fromEnvironment)
        {
            return new TokenResolution(fromEnvironment, TokenSource.EnvironmentVariable);
        }

        if (await TokenFile.GetAsync(credentialKey, cancellationToken) is { } fromFile)
        {
            return new TokenResolution(fromFile, TokenSource.TokenFile);
        }

        if (failure is not null)
        {
            throw failure;
        }

        return new TokenResolution(null, TokenSource.None);
    }
}
