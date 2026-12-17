namespace Geeratya.Jira.Fields;

/// <summary>
/// A custom field of the site a board can be grouped by (a single or multiple select, radio buttons or checkboxes):
/// its id (<c>customfield_10042</c>) and its name.
/// </summary>
/// <param name="Id">The field id.</param>
/// <param name="Name">The field name as the site shows it.</param>
public sealed record GroupField(string Id, string Name);
