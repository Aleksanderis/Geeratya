using Geeratya.Core.Mouse;
using Geeratya.Core.Text;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

/// <summary>Where the row menu marker must sit: the last thing of the focused row, pane or card (#1171).</summary>
internal static class RowMenuPosition
{
    // What may follow the marker: the wall of a pane, popup or card, the column divider, or the scrollbar.
    private const string Walls = "│┃|▲▼█░^v#.";

    public static void AssertRightmost(StyledFrame frame)
    {
        var marker = Assert.IsType<OverlayRegion>(frame.RowMenuMarker);
        var cells = Cells(frame.Body[marker.Top - FrameBuilder.HeaderRows]);
        var after = marker.Left + marker.Width;

        Assert.Equal(RowMenuRoom.Marker, string.Concat(cells.Skip(marker.Left).Take(marker.Width)));
        Assert.Equal(" ", cells[marker.Left - 1]);

        // The padding cell of a pane may come between the marker and its wall, nothing else.
        var rest = string.Concat(cells.Skip(after)).TrimStart(' ');

        Assert.True(
            rest.Length == 0 || Walls.Contains(rest[0]),
            $"the marker is not rightmost: {string.Concat(cells)}");
        Assert.True(string.Concat(cells.Skip(after)).Length - rest.Length <= 1, string.Concat(cells));
    }

    private static List<string> Cells(StyledLine line)
    {
        var cells = new List<string>();

        foreach (var rune in line.PlainText.EnumerateRunes())
        {
            cells.Add(rune.ToString());

            for (var extra = 1; extra < TextWidth.Of(rune); extra++)
            {
                cells.Add(string.Empty);
            }
        }

        return cells;
    }
}
