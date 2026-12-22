namespace Geeratya.Platform.Secrets;

/// <summary>
/// The outcome of a libsecret call. <see cref="Detail"/> is the library's error text; <see cref="ToString"/> never shows
/// the secret.
/// </summary>
public sealed record LibSecretReply(LibSecretStatus Status, string? Secret = null, string? Detail = null)
{
    public override string ToString()
    {
        return $"LibSecretReply {{ Status = {Status}, HasSecret = {Secret is not null} }}";
    }
}
