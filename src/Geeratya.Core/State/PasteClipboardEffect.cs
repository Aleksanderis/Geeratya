namespace Geeratya.Core.State;

/// <summary>
/// Read the system clipboard for the paste asked for by <c>editor.paste</c>. Answered by
/// <see cref="ClipboardPasted"/> with the same <paramref name="Ticket"/>.
/// </summary>
public sealed record PasteClipboardEffect(long Ticket) : Effect;
