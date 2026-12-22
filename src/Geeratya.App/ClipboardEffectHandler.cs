using Geeratya.Core.Clipboard;
using Geeratya.Core.Profiles;
using Geeratya.Core.State;
using Geeratya.Platform.Clipboard;

namespace Geeratya.App;

/// <summary>
/// Runs <see cref="CopyToClipboardEffect"/> and <see cref="PasteClipboardEffect"/> through the platform clipboard and
/// reports the outcome. What a paste reads goes back to the reducer only, never into a message.
/// </summary>
public sealed class ClipboardEffectHandler : ILocalEffectHandler
{
    private readonly IClipboard _clipboard;

    private readonly IClipboardReader _reader;

    public ClipboardEffectHandler(IClipboard clipboard, IClipboardReader reader)
    {
        _clipboard = clipboard;
        _reader = reader;
    }

    public bool CanRun(Effect effect)
    {
        return effect is CopyToClipboardEffect or PasteClipboardEffect;
    }

    /// <summary>The command that reports the outcome, or null when the effect is not a copy effect.</summary>
    public async Task<Command?> RunAsync(Effect effect, CancellationToken cancellationToken)
    {
        if (effect is PasteClipboardEffect paste)
        {
            return await PasteAsync(paste, cancellationToken);
        }

        if (effect is not CopyToClipboardEffect copy)
        {
            return null;
        }

        try
        {
            var result = await _clipboard.CopyAsync(copy.Text, cancellationToken);

            return new ClipboardCopied(copy.Description, result.Copied, result.Message);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exception)
        {
            var reason = $"the clipboard could not be used ({exception.GetType().Name})";

            return new ClipboardCopied(copy.Description, false, reason);
        }
    }

    private async Task<Command?> PasteAsync(PasteClipboardEffect paste, CancellationToken cancellationToken)
    {
        try
        {
            var read = await _reader.ReadAsync(cancellationToken);

            if (read.Text is not { } text)
            {
                return new ClipboardPasted(paste.Ticket, SecretText.Empty, read.Message);
            }

            return new ClipboardPasted(paste.Ticket, new SecretText(text), null);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exception)
        {
            var reason = $"the clipboard could not be used ({exception.GetType().Name})";

            return new ClipboardPasted(paste.Ticket, SecretText.Empty, reason);
        }
    }
}
