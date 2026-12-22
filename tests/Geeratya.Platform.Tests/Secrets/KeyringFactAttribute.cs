namespace Geeratya.Platform.Tests.Secrets;

/// <summary>
/// A test against the keyring of the running session, skipped unless <c>GEERATYA_KEYRING_TESTS=1</c> (Linux only).
/// </summary>
public sealed class KeyringFactAttribute : FactAttribute
{
    public KeyringFactAttribute()
    {
        if (!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("GEERATYA_KEYRING_TESTS") != "1")
        {
            Skip = "Opt-in: set GEERATYA_KEYRING_TESTS=1 on a Linux session with a keyring.";
        }
    }
}
