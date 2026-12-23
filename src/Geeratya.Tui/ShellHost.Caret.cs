using Terminal.Gui.Drivers;

namespace Geeratya.Tui;

// The terminal's own cursor as the typing caret: a thin bar while text is typed, hidden otherwise.
public sealed partial class ShellHost
{
    private const string DefaultCursorShape = "\e[0 q";

    private bool _caretShown;

    // A timer of no length runs in every iteration after the toolkit drew and placed its cursor, so this has the last
    // word on it.
    private void ScheduleCaret()
    {
        var application = _application!;

        application.AddTimeout(
            TimeSpan.Zero,
            () =>
            {
                ShowCaret();
                ScheduleCaret();

                return false;
            });
    }

    private void ShowCaret()
    {
        if (_application?.Driver is not { } driver)
        {
            return;
        }

        if (_screen?.Caret is not { } cell)
        {
            HideCaret();

            return;
        }

        var caret = new Cursor { Position = new(cell.Column, cell.Row), Style = CursorStyle.BlinkingBar };

        if (driver.GetCursor() != caret)
        {
            driver.SetCursor(caret);
        }

        _caretShown = true;
    }

    // Also gives the terminal back its own cursor shape, before the application goes.
    private void HideCaret()
    {
        if (!_caretShown || _application?.Driver is not { } driver)
        {
            return;
        }

        driver.SetCursor(new Cursor());
        driver.WriteRaw(DefaultCursorShape);
        _caretShown = false;
    }
}
