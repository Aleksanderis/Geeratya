using Geeratya.Core.Writes;
using Geeratya.Jira.Create.Models;

namespace Geeratya.Core.Forms;

/// <summary>
/// Create an issue. The form starts with the type picker (<see cref="IssueType"/> is null) and reloads with the
/// fields of the chosen type. Project and parent come from the selection the user opened it from; whether a type
/// takes a parent is read from its create metadata (a <c>parent</c> field), never from the type's name.
/// </summary>
/// <param name="ProjectKey">The project the issue is created in.</param>
/// <param name="ParentKey">The issue the new one hangs under (a sub-task's parent, an epic's child), or null.</param>
/// <param name="SubtasksOnly">The picker offers only sub-task types (a parent is required); else none.</param>
/// <param name="IssueType">The chosen type, or null while the picker is open.</param>
/// <param name="OpenAfter">Show the new issue in the detail when Jira has created it.</param>
public sealed record CreateFormTarget(
    string ProjectKey,
    string? ParentKey,
    bool SubtasksOnly,
    CreateIssueType? IssueType,
    bool OpenAfter = false) : FormTarget
{
    /// <summary>
    /// The hierarchy level of <see cref="ParentKey"/> when the form was opened on a parent that limits the types:
    /// a child issue (only types one level below it) or a sub-task of an epic. Null narrows nothing.
    /// </summary>
    public int? ParentLevel { get; init; }

    public override string Title
    {
        get
        {
            if (IssueType is null)
            {
                if (SubtasksOnly)
                {
                    return $"Create sub-task of {ParentKey}";
                }

                // The picker says up front that the issue hangs under the selected epic (types without a parent drop it).
                return ParentKey is null
                    ? $"Create issue in {ProjectKey}"
                    : $"Create issue in {ProjectKey} under {ParentKey}";
            }

            if (ParentKey is null)
            {
                return $"Create {IssueType.Name} in {ProjectKey}";
            }

            var link = SubtasksOnly ? "of" : "under";

            return $"Create {IssueType.Name} {link} {ParentKey}";
        }
    }

    public override string? IssueKey => null;

    public override string DiscardSubject => "the new issue";

    public override string SearchProjectKey => ProjectKey;

    public override string ParentProjectKey => ProjectKey;

    public override int? ParentHierarchyLevel
        => ParentLevel
            ?? (IssueType is { } type ? ParentLevels.Accepted(type.HierarchyLevel, type.IsSubtask) : null);

    /// <summary>True for a type the picker offers: sub-task types or none, as the form was opened.</summary>
    public bool Offers(CreateIssueType type)
    {
        if (type.IsSubtask != SubtasksOnly)
        {
            return false;
        }

        return SubtasksOnly || ParentLevel is not { } level || type.HierarchyLevel == level - 1;
    }

    public override WriteRequest Request(IReadOnlyList<FieldChange> changes)
    {
        var type = IssueType ?? throw new InvalidOperationException("The issue type is not chosen yet.");

        // The parent starts as the selected issue and the user may change or clear it: a changed field wins.
        var chosen = changes.FirstOrDefault(change => change.FieldId == FormFieldIds.Parent);
        var parent = chosen is null ? ParentKey : chosen.Value.Chosen is [var first, ..] ? first : null;

        return new CreateRequest(ProjectKey, type.Id, type.Name, parent, changes, OpenAfter);
    }

    public override FormTarget Loaded(IReadOnlyList<FormField> fields)
    {
        var takesParent = fields.Any(field => field.Id == FormFieldIds.Parent);

        return takesParent || ParentKey is null ? this : this with { ParentKey = null };
    }
}
