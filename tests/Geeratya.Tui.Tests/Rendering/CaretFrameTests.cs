using Geeratya.Core.Keymap;
using Geeratya.Core.State;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>
/// Where a frame puts the terminal's bar cursor (#1168): on the caret while text is typed, the one-string surfaces
/// (Help title, status bar) included, and nowhere outside editing.
/// </summary>
[Trait("Os", "Independent")]
public class CaretFrameTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    private readonly TextEditorContractTests _editors = new();

    [Fact]
    public void GivenTheHelpFilterBeingTyped_WhenDrawn_ThenTheCursorIsInTheTitleBeforeTheCharacterAtTheCaret()
    {
        var state = _editors.Keys(TextEditorContractTests.Open("help"), "a", "b", "c", "Left");

        var frame = Frame(state, 120, 36);

        Assert.Equal("c", After(frame, 1));
    }

    [Fact]
    public void GivenTheRowJumpPrompt_WhenDrawn_ThenTheCursorIsInTheStatusLineAfterTheText()
    {
        var state = _editors.Keys(TextEditorContractTests.Open("flash"), "a", "b");

        var frame = Frame(state, 120, 36);

        Assert.Equal(35, frame.Caret!.Value.Row);
        Assert.Equal("ab", Before(frame, 2));
    }

    [Fact]
    public void GivenATooSmallScreenForTheProfileBox_WhenDrawn_ThenTheCursorIsInTheStatusLine()
    {
        var form = ProfileForm.Start with { Name = "work", Back = 1 };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = form };

        var frame = Frame(state, 80, 6);

        Assert.Equal(5, frame.Caret!.Value.Row);
        Assert.Equal("k", After(frame, 1));
    }

    [Fact]
    public void GivenAnEmptyToken_WhenTheFieldIsEdited_ThenTheCursorIsBeforeThePlaceholder()
    {
        var form = ProfileForm.Start with { Field = ProfileFormField.Token };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = form };

        var frame = Frame(state, 120, 36);

        Assert.Equal(" type", After(frame, 5));
    }

    [Fact]
    public void GivenNothingBeingTyped_WhenDrawn_ThenThereIsNoCursor()
    {
        var editing = ProfileForm.Start with { Name = "work" };
        var state = AppState.Initial with { Mode = InputMode.Insert, Form = editing };
        var navigating = state with { Form = editing with { Navigating = true } };
        var asking = _editors.Keys(state, "Esc", "Esc");

        Assert.NotNull(Frame(state, 120, 36).Caret);
        Assert.Null(Frame(navigating, 120, 36).Caret);
        Assert.Equal(InputMode.Confirm, asking.Mode);
        Assert.Null(Frame(asking, 120, 36).Caret);
        Assert.Null(Frame(AppState.Initial, 120, 36).Caret);
    }

    [Fact]
    public void GivenAQuestionOverAFieldForm_WhenDrawn_ThenThereIsNoCursor()
    {
        var typed = _editors.Keys(TextEditorContractTests.Open("form-text"), "a");
        var asking = _editors.Keys(typed, "Esc", "Esc");

        Assert.NotNull(Frame(typed, 120, 36).Caret);
        Assert.Equal(InputMode.Confirm, asking.Mode);
        Assert.Null(Frame(asking, 120, 36).Caret);
    }

    private static StyledFrame Frame(AppState state, int width, int height)
    {
        return FrameBuilder.BuildStyled(state, width, height, _keymap)!;
    }

    // The characters from the cursor on, and the ones before it (all narrow here, so a column is an index).
    private static string After(StyledFrame frame, int count)
    {
        var caret = frame.Caret!.Value;

        return frame.PlainLines()[caret.Row].Substring(caret.Column, count);
    }

    private static string Before(StyledFrame frame, int count)
    {
        var caret = frame.Caret!.Value;

        return frame.PlainLines()[caret.Row].Substring(caret.Column - count, count);
    }
}
