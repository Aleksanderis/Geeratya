namespace Geeratya.Platform.Secrets;

/// <summary>How a call into libsecret ended.</summary>
public enum LibSecretStatus
{
    Ok,

    /// <summary>The secret service answered and holds nothing under the key.</summary>
    NotFound,

    /// <summary>libsecret (or GLib) is not installed.</summary>
    MissingLibrary,

    /// <summary>No session bus, or nothing on it provides the secret service.</summary>
    NoService,

    /// <summary>The wallet is locked, or the unlock request was refused.</summary>
    Locked,

    Cancelled,

    Failed,
}
