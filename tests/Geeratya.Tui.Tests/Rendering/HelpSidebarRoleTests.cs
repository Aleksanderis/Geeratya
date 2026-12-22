using Geeratya.Core.Keymap;
using Geeratya.Core.State;
using Geeratya.Core.Text;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

[Trait("Os", "Independent")]
public class HelpSidebarRoleTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Fact]
    public void GivenTheOpenHelp_WhenComposing_ThenTheActiveSidebarEntryIsTheSelectionRoleWithoutAMarkAndTheOthersMuted()
    {
        var body = Enumerable.Range(0, 24).Select(_ => StyledLine.Empty).ToList();
        var state = AppState.Initial with { Mode = InputMode.Help };
        var lines = HelpOverlay.Compose(body, state, _keymap, 100, 24);
        var spans = lines.SelectMany(line => line.Spans).ToList();

        Assert.Single(spans, span => span.Role == TextRole.Selected && span.Text.StartsWith("  ", StringComparison.Ordinal));
        Assert.Contains(spans, span => span.Role == TextRole.Muted && span.Text.StartsWith("  ", StringComparison.Ordinal));
        Assert.DoesNotContain(spans, span => span.Text.StartsWith("> ", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheBasicsPage_WhenComposing_ThenTheColonRowColoursItsKeyAndNotItsDescription()
    {
        var body = Enumerable.Range(0, 40).Select(_ => StyledLine.Empty).ToList();
        var state = AppState.Initial with { Mode = InputMode.Help };
        var lines = HelpOverlay.Compose(body, state, _keymap, 120, 40);

        var row = Assert.Single(lines, line => line.PlainText.Contains("Command palette", StringComparison.Ordinal));

        Assert.Contains(row.Spans, span => span.Role == TextRole.Key && span.Text.TrimEnd() == ":");
        Assert.DoesNotContain(
            row.Spans,
            span => span.Role == TextRole.Key && span.Text.Contains("Command", StringComparison.Ordinal));
    }
}
