using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Jira;
using Geeratya.Jira.Transport;
using Geeratya.Jira.Users;
using Geeratya.Platform.Secrets;

namespace Geeratya.App;

/// <summary>What asks the secret store and Jira about a token: the store check, the test and the check after a save.</summary>
public sealed partial class ProfileEffectHandler
{
    /// <summary>Whether a token can be kept here, asked before the user types one.</summary>
    private async Task<Command> CheckStoreAsync(CancellationToken cancellationToken)
    {
        var store = _services.Tokens.Store;

        try
        {
            await store.GetAsync(ProbeKey, cancellationToken);
        }
        catch (SecretStoreException exception)
        {
            return new SecretStoreChecked(exception.Message, HasEnvironmentToken());
        }

        var problem = store.IsAvailable ? null : store.UnavailableReason;

        return new SecretStoreChecked(problem, HasEnvironmentToken());
    }

    private async Task<Command> TestAsync(TestProfileEffect test, CancellationToken cancellationToken)
    {
        var token = test.Token?.Reveal();

        if (token is null && test.StoredKey is not null)
        {
            var resolved = await _services.Tokens.ResolveAsync(
                test.StoredKey,
                test.AllowEnvironment,
                cancellationToken);

            token = resolved.Token;
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return new ProfileTested(test.Profile, false, NoStoredTokenMessage);
        }

        var answer = await AskJiraAsync(test.Profile, token, cancellationToken);
        var message = answer.Succeeded ? answer.Message : $"Failed: {answer.Message}";

        return new ProfileTested(test.Profile, answer.Succeeded, message);
    }

    // The token is resolved the way the connection resolves it, so the answer is what the next start would get.
    private async Task<Command> VerifyAsync(VerifyProfileEffect verify, CancellationToken cancellationToken)
    {
        var profile = verify.Profile;
        JiraAnswer answer;

        try
        {
            var resolved = await _services.Tokens.ResolveAsync(
                profile.CredentialKey,
                verify.AllowEnvironment,
                cancellationToken);

            answer = string.IsNullOrWhiteSpace(resolved.Token)
                ? new JiraAnswer(false, false, "no token was found for it.")
                : await AskJiraAsync(profile, resolved.Token, cancellationToken);
        }
        catch (SecretStoreException exception)
        {
            answer = new JiraAnswer(false, false, $"the secret store failed: {exception.Message}");
        }

        return new ProfileVerified(profile, answer.Succeeded, answer.Refused, answer.Message, verify.Stored)
        {
            Ticket = verify.Ticket,
        };
    }

    /// <summary>Asks Jira who the account is with a throwaway transport; the token never leaves this method.</summary>
    private async Task<JiraAnswer> AskJiraAsync(Profile profile, string token, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeout.CancelAfter(_testTimeout);

        try
        {
            var connection = new JiraConnection(new Uri(profile.SiteUrl), profile.Email);

            using var transport = _transports.Create(connection, new JiraApiToken(token));
            var result = await new JiraUserClient(transport).GetMyselfAsync(timeout.Token);

            if (result.IsSuccess)
            {
                var name = ConnectionText.Sanitize(result.Value.DisplayName);

                return new JiraAnswer(true, false, $"Connected as {name}.");
            }

            var failure = ConnectionText.Failure(result.Error, profile.SiteUrl);
            var refused = failure.Kind is ConnectionFailureKind.Unauthorized or ConnectionFailureKind.Forbidden;

            return new JiraAnswer(false, refused, failure.Hint);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new JiraAnswer(false, false, "the site did not answer in time.");
        }
        catch (Exception exception) when (exception is ArgumentException or UriFormatException)
        {
            return new JiraAnswer(false, false, "the site address cannot be used.");
        }
    }
}
