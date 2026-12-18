namespace Geeratya.Core.Boards;

/// <summary>Where the lanes of a tab sit in the body (<see cref="LaneRegions.Layout"/>).</summary>
/// <param name="Regions">One region per lane, in lane order (the current lane's alone when not stacked).</param>
/// <param name="Strip">The rows of the lane strip above the lanes, which do not scroll.</param>
/// <param name="Body">The rows of the body; the lanes show in the rows from <paramref name="Strip"/> up to it.</param>
/// <param name="Scroll">The rows of the stacked lanes scrolled off the top; 0 when not stacked.</param>
public sealed record LaneLayout(IReadOnlyList<LaneRegion> Regions, int Strip, int Body, int Scroll)
{
    /// <summary>Whether a body row is one the lanes are drawn in.</summary>
    public bool Shows(int row)
    {
        return row >= Strip && row < Body;
    }

    /// <summary>Whether any row of the region is on screen.</summary>
    public bool Shows(LaneRegion region)
    {
        return region.Top < Body && region.Top + region.Rows > Strip;
    }
}
