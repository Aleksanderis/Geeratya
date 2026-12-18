namespace Geeratya.Core.Boards;

/// <summary>How the columns layout groups the cards of a board into lanes (<c>view.swimlane</c>, #192).</summary>
public enum SwimlaneKind
{
    /// <summary>No lanes: every card of the board is shown.</summary>
    None,

    /// <summary>One lane per assignee, then Unassigned.</summary>
    Assignee,

    /// <summary>One lane per epic, then No epic.</summary>
    Epic,

    /// <summary>One lane per label (a card with several labels is in each), then No label (#892).</summary>
    Labels,

    /// <summary>
    /// One lane per parent of a sub-task (the parent's own card is in its lane), then No parent (#1115).
    /// </summary>
    Parent,

    /// <summary>One lane per component (a card with several is in each), then No components (#1115).</summary>
    Components,

    /// <summary>One lane per fix version (a card with several is in each), then No fix versions (#1115).</summary>
    FixVersions,

    /// <summary>
    /// The board's own query lanes in position order, then the default lane (#1134); offered when the board has them.
    /// </summary>
    Queries,
}
