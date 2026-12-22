namespace Geeratya.Platform.Clipboard;

/// <summary>Reads text from the system clipboard; a seam so tests never touch the real one.</summary>
public interface IClipboardReader
{
    /// <summary>
    /// The text on the clipboard. Never throws for a missing tool or an unsupported system: the result carries the
    /// message for the status line. The text may be a secret and is never logged.
    /// </summary>
    Task<ClipboardRead> ReadAsync(CancellationToken cancellationToken);
}
