namespace Geeratya.Platform.Clipboard;

/// <summary>A clipboard read: the text, or why there is none. Printing it never shows the text.</summary>
public sealed class ClipboardRead
{
    private ClipboardRead(string? text, string message)
    {
        Text = text;
        Message = message;
    }

    /// <summary>The clipboard text; null when it could not be read.</summary>
    public string? Text { get; }

    public string Message { get; }

    public static ClipboardRead Success(string text)
    {
        return new ClipboardRead(text, string.Empty);
    }

    public static ClipboardRead Failure(string message)
    {
        return new ClipboardRead(null, message);
    }
}
