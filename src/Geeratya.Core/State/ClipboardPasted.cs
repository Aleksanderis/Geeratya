using Geeratya.Core.Profiles;

namespace Geeratya.Core.State;

/// <summary>
/// The clipboard of a <see cref="PasteClipboardEffect"/>. The text is a <see cref="SecretText"/> because it may be a
/// token: printing the command never shows it. <paramref name="Problem"/> says why there is no text.
/// </summary>
public sealed record ClipboardPasted(long Ticket, SecretText Text, string? Problem) : Command;
