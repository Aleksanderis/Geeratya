namespace Geeratya.Core.Text;

/// <summary>
/// A run of text that carries one role and where it sits: on the page (the default), on the raised surface of an
/// overlay box, or dimmed because an overlay floats over it (<c>docs/internal/ux-look.md</c>, sections 6 and 7).
/// </summary>
public readonly record struct StyledSpan(string Text, TextRole Role, SpanGround Ground = SpanGround.Page)
{
    private readonly bool _caret;

    /// <summary>
    /// The text being typed has its caret before the first cell of this span: the terminal's bar cursor is put there.
    /// Always true in <see cref="TextRole.EditCaret"/> (painted as body text), set on a span of another role where the
    /// caret sits in a selection, a title chip or the status line.
    /// </summary>
    public bool Caret
    {
        get => _caret || Role == TextRole.EditCaret;
        init => _caret = value;
    }
}
