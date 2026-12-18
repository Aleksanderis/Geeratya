namespace Geeratya.Core.Views;

/// <summary>Where the read of a board's query lanes stands (#1134).</summary>
public enum QueryLanePhase
{
    /// <summary>The definitions are on the way.</summary>
    Loading,

    /// <summary>The definitions are read; none means the board's lanes are not by query.</summary>
    Loaded,

    /// <summary>The read failed or the reply had an unknown shape; asked again on the next request.</summary>
    Failed,

    /// <summary>The board was reloaded by hand: the definitions are read again when they are next needed.</summary>
    Stale,
}
