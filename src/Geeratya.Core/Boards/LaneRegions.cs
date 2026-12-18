using Geeratya.Core.Lists;
using Geeratya.Core.Views;

namespace Geeratya.Core.Boards;

/// <summary>
/// Where each lane's columns sit (#891, #1138). Stacked, every lane is one long document: a header row and a board as
/// tall as its longest drawn column (a folded lane its header alone), <see cref="GapRows"/> blank rows between, and the
/// whole document scrolls as one under the lane strip, following the card under the cursor. The strip is drawn only
/// while the document does not fit. Without stacking the one current lane takes the whole body. The reducer's scroll
/// maths, the hit tests, the flash labels and the renderer all read these regions. Pure; O(lanes) once the card
/// heights are memoised (<see cref="ColumnsMemo"/>).
/// </summary>
public static class LaneRegions
{
    /// <summary>The rows of a lane header above its columns.</summary>
    public const int HeaderRows = 1;

    /// <summary>The cells at the start of a lane header that hold its chevron: a click there folds or opens the lane.</summary>
    public const int ChevronCells = 2;

    /// <summary>The fewest rows under the strip that stack lanes: a header and a board of seven rows.</summary>
    public const int MinStackedRows = 8;

    /// <summary>The blank rows between two stacked lanes (#1136).</summary>
    public const int GapRows = 1;

    /// <summary>
    /// Whether the tab draws several lanes' columns: stacking on, a grouping with at least two lanes and a body with
    /// room for a framed lane.
    /// </summary>
    public static bool IsStacked(TabState tab)
    {
        return tab.StackLanes
            && LaneStrip.IsShown(tab)
            && ColumnsNavigation.LanesOf(tab).Count >= 2
            && Body(tab) - LaneStrip.Rows >= MinStackedRows
            && (tab.ViewWidth <= 0 || tab.ViewWidth >= ListViewColumns.MinFramedWidth);
    }

    /// <summary>
    /// The list rows the cursor maths count for a board: the screen under the strip, and with stacked lanes under a
    /// lane header too (the lane itself is as tall as its cards).
    /// </summary>
    public static int ViewRows(TabState tab)
    {
        var strip = LaneStrip.IsShown(tab) ? LaneStrip.Rows : 0;
        var header = IsStacked(tab) ? HeaderRows : 0;

        return new LaneRegion(string.Empty, 0, Math.Max(0, Body(tab) - strip - header), false).BoardRows;
    }

    /// <summary>The lanes' places for a body of <paramref name="width"/> cells (the tab's when null).</summary>
    public static LaneLayout Layout(TabState tab, int? width = null)
    {
        if (!IsStacked(tab))
        {
            return Single(tab);
        }

        return LaneDocument.Layout(tab, width ?? tab.ViewWidth, Body(tab));
    }

    /// <summary>The region of the current lane (the whole body under the strip when not stacked).</summary>
    public static LaneRegion FocusRegion(TabState tab)
    {
        var layout = Layout(tab);

        if (layout.Regions.Count == 1)
        {
            return layout.Regions[0];
        }

        var current = ColumnsNavigation.CurrentLaneKey(tab);

        return layout.Regions.First(region => region.Key == current);
    }

    /// <summary>Every lane's region, top to bottom, on screen or not; one for the current lane when not stacked.</summary>
    public static IReadOnlyList<LaneRegion> Regions(TabState tab)
    {
        return Layout(tab).Regions;
    }

    /// <summary>
    /// The region holding a body row, null outside them (the strip row, the gaps between lanes, rows past the body).
    /// </summary>
    public static LaneRegion? RegionAtRow(TabState tab, int row)
    {
        var layout = Layout(tab);

        if (!layout.Shows(row))
        {
            return null;
        }

        foreach (var region in layout.Regions)
        {
            if (region.Contains(row))
            {
                return region;
            }
        }

        return null;
    }

    /// <summary>
    /// The tab with the stacked lanes' scroll set to the one drawn now, so the next move starts from what is on screen.
    /// </summary>
    public static TabState Scrolled(TabState tab)
    {
        return IsStacked(tab) ? tab with { LaneScroll = Layout(tab).Scroll } : tab;
    }

    /// <summary>
    /// Whether lane <paramref name="key"/> is folded to its header row: stacked lanes only, and never the current lane
    /// (entering a lane opens it, and a lane that became current by other means is drawn open).
    /// </summary>
    public static bool IsFolded(TabState tab, string key)
    {
        return tab.FoldedLanes.Count > 0
            && tab.FoldedLanes.Contains(key)
            && key != ColumnsNavigation.CurrentLaneKey(tab)
            && IsStacked(tab);
    }

    /// <summary>
    /// Whether the lane strip is left out: stacked lanes that all fit on the screen, each with its own header, so the
    /// strip would only repeat them. It stays while they scroll, as the list of all of them.
    /// </summary>
    public static bool StripHidden(TabState tab)
    {
        return IsStacked(tab) && Layout(tab).Strip == 0;
    }

    private static LaneLayout Single(TabState tab)
    {
        var strip = LaneStrip.IsShown(tab) ? LaneStrip.Rows : 0;
        var body = Body(tab);
        var region = new LaneRegion(ColumnsNavigation.CurrentLaneKey(tab), strip, body - strip, false);

        region = region with { Compact = BoardCards.IsCompact(region.BoardRows, ListLayout.HeaderRows) };

        return new LaneLayout([region], strip, body, 0);
    }

    private static int Body(TabState tab)
    {
        return Math.Max(0, tab.VisibleRows + ListLayout.HeaderRows + ListLayout.FooterRows);
    }
}
