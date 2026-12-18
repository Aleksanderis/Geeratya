using Geeratya.Core.State;

namespace Geeratya.Core.Views;

/// <summary>
/// Read the query swimlanes of the tab's board (#1134). Data only; the host answers with
/// <see cref="QueryLanesLoaded"/>. Asked for when the grouping picker opens or the tab is grouped by queries, so
/// opening a board costs no extra request.
/// </summary>
public sealed record LoadQueryLanesEffect(TabId Tab, ViewDefinition Definition) : Effect;
