using Geeratya.Core.Keymap;
using Geeratya.Core.Lists;
using Geeratya.Core.Mouse;
using Geeratya.Core.State;
using Geeratya.Core.Views;
using Geeratya.Platform.Terminal;
using Geeratya.Tui.Rendering;
using Geeratya.App.Tests.Fakes;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>
/// The columns layout of the recorded company-managed and team-managed boards at the three snapshot sizes. To
/// refresh after an intended change, copy the actual frame from the failure into the matching file and review the
/// diff.
/// </summary>
[Trait("Os", "Independent")]
public class ColumnsSnapshotTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Theory]
    [InlineData("gcm", 120, 36)]
    [InlineData("gcm", 80, 24)]
    [InlineData("gcm", 40, 10)]
    [InlineData("gtm", 120, 36)]
    [InlineData("gtm", 80, 24)]
    [InlineData("gtm", 40, 10)]
    public async Task GivenALoadedBoard_WhenBuildingTheFrame_ThenItMatchesTheSnapshot(
        string kind,
        int width,
        int height)
    {
        var state = await OpenAsync(kind, height);

        var lines = FrameBuilder.Build(state, width, height, _keymap);
        var actual = string.Join('\n', lines) + "\n";
        var name = $"columns-{kind}-{width}x{height}.txt";
        var expected = SnapshotFile.Expect(name, actual);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("gcm", 120, 36)]
    [InlineData("gtm", 40, 10)]
    public async Task GivenABoard_WhenBuildingTheFrame_ThenOnlyTheSelectedCardHasTheMarkerAndAClickOpensItsMenu(
        string kind,
        int width,
        int height)
    {
        var state = await OpenAsync(kind, height);
        var tab = state.Session.Tabs[0];

        // The recorded board's first card is the one the cursor draws; the key the state holds is not on the board.
        var first = ColumnsNavigation.ColumnsOf(tab)[0].Rows[0].Key;

        state = state with { Session = state.Session with { Tabs = [tab with { SelectedKey = first }] } };

        var frame = FrameBuilder.BuildStyled(state, width, height, _keymap)!;
        var marker = Assert.IsType<OverlayRegion>(frame.RowMenuMarker);
        var context = MouseContext.From(state, width, height, FrameBuilder.HeaderRows, default) with
        {
            RowMenuMarker = marker,
        };

        var commands = MouseResolver.Resolve(context, marker.Left, marker.Top, MouseGesture.Click, default);

        Assert.Single(frame.Body, line => line.PlainText.Contains(RowMenuMarker.Text));

        if (width >= 100)
        {
            var row = frame.Body.ToList().FindIndex(line => line.PlainText.Contains(RowMenuMarker.Text));

            Assert.DoesNotContain(first, frame.Body[row].PlainText);
            Assert.Contains(frame.Body.Skip(row + 1).Take(3), line => line.PlainText.Contains($"{first}  "));
        }

        Assert.Equal(ActionIds.ContextMenuOpen, Assert.IsType<ActionRequested>(Assert.Single(commands)).Action);
    }

    [Theory]
    [InlineData("gcm", 120, 36)]
    [InlineData("gcm", 80, 24)]
    [InlineData("gtm", 80, 24)]
    public async Task GivenTheAsciiGlyphSet_WhenBuildingTheBoardFrame_ThenItMatchesTheSnapshotAndDrawsOnlyAscii(
        string kind,
        int width,
        int height)
    {
        var state = await OpenAsync(kind, height);

        var lines = FrameBuilder.Build(state, width, height, _keymap, null, GlyphSet.Ascii);
        var actual = string.Join('\n', lines) + "\n";
        var expected = SnapshotFile.Expect($"columns-ascii-{kind}-{width}x{height}.txt", actual);

        Assert.Equal(expected, actual);
        Assert.All(lines, line => Assert.DoesNotContain(line, character => Glyphs.AsciiSwapped.Contains(character)));
        Assert.All(lines, line => Assert.Equal(width, TextWidth.Of(line)));
    }

    [Theory]
    [InlineData("gcm", "To Do", "In Progress", "Done", null)]
    [InlineData("gtm", "To Do", "In Progress", "Backlog", "Done")]
    public async Task GivenEachBoardKind_WhenBuilding_ThenColumnsAreInBoardOrderAndOneCardIsMarked(
        string kind,
        string first,
        string second,
        string third,
        string? fourth)
    {
        var state = await OpenAsync(kind, 36);

        var lines = FrameBuilder.Build(state, 120, 36, _keymap);

        if (kind == "gcm")
        {
            Assert.DoesNotContain("Backlog", lines[2], StringComparison.Ordinal);
        }

        var positions = new[] { first, second, third, fourth }.OfType<string>()
            .Select(name => lines[2].IndexOf(name, StringComparison.Ordinal))
            .ToArray();
        Assert.All(positions, position => Assert.True(position >= 0));
        Assert.Equal(positions.Order(), positions);
        Assert.Contains(lines.Skip(3), line => line.Contains('┃', StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("gcm")]
    [InlineData("gtm")]
    public async Task GivenEachBoardKind_WhenBuildingAtEverySize_ThenEveryLineKeepsTheWidth(string kind)
    {
        var state = await OpenAsync(kind, 20);

        for (var width = 1; width <= 130; width += 3)
        {
            for (var height = 1; height <= 40; height += 3)
            {
                var lines = FrameBuilder.Build(state, width, height, _keymap);

                Assert.Equal(height, lines.Count);
                Assert.All(lines, line => Assert.Equal(width, TextWidth.Of(line)));
            }
        }
    }

    private static Task<AppState> OpenAsync(string kind, int height)
    {
        var rows = height - 1 - FrameBuilder.HeaderRows - ListLayout.HeaderRows - ListLayout.FooterRows;

        return kind == "gcm" ? BoardStateFixtures.CompanyManagedAsync(rows) : BoardStateFixtures.TeamManagedAsync(rows);
    }
}
