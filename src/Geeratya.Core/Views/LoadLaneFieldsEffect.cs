using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// Read the site's custom select-type fields a board can be grouped by (#1115). Data only; the host answers with
/// <see cref="LaneFieldsLoaded"/>. Asked for the first time the field picker or <c>:lanes</c> needs them on the tab;
/// the site's field list is one request kept for the connection, so there is none per card.
/// </summary>
/// <param name="Tab">The tab the fields are for.</param>
/// <param name="Apply">The picker started the lookup, so it opens once the fields are here.</param>
public sealed record LoadLaneFieldsEffect(TabId Tab, bool Apply) : Effect;
