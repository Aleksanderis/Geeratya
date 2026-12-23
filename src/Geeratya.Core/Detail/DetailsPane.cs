using Geeratya.Core.Text;
using Geeratya.Jira.Issues.Models;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Detail;

/// <summary>
/// The Details pane of the issue detail (<c>docs/internal/ux-screens.md</c>, "Pane layout for the issue detail"): for each
/// field its label above a filled value block (<see cref="FieldBlock"/>), then muted rows for the dates and the
/// attachments. One cursor stop per field. A field shows the dropdown mark only when the edit metadata of the issue
/// allows it (<see cref="DetailState.EditableFields"/>); status is always marked, it moves by transition. Pure.
/// </summary>
internal static class DetailsPane
{
    private const string Title = "Details";
    private const string TransitionNote = "moves via transition";
    private const int InitialsCells = 2;

    public static void Add(DocumentSink sink, DetailState detail, int width)
    {
        var inner = DetailLayout.ContentWidth(width);
        var full = Panel.InnerWidth(width);
        var header = HeaderFields.Of(detail);
        var content = new PanelContent();
        var first = true;

        foreach (var field in Fields(header, detail))
        {
            if (!first)
            {
                content.AddGap(StyledLine.Empty);
            }

            var rows = FieldBlock.Rows(field.Spec, full, RowMenuRoom.InRow(full));

            content.AddBlock(rows, new DetailTarget(DetailTargetKind.Field, field.Id));
            first = false;
        }

        if (content.Lines.Count == 0)
        {
            return;
        }

        var muted = MutedRows(header, detail, full);

        AddMuted(content, muted);
        AddAttachmentsRow(content, detail, inner, muted.Count == 0);
        sink.AddPanel(PaneIds.Details, [new StyledSpan(Title, TextRole.Heading)], content, width);
    }

    /// <summary>Whether the Details pane lists the field as editable now (the mark is drawn, Enter opens it).</summary>
    public static bool IsEditable(DetailState detail, string fieldId)
    {
        return fieldId switch
        {
            DetailFieldIds.Status or DetailFieldIds.Sprint or DetailFieldIds.Estimate => true,
            DetailFieldIds.Type => (detail.Issue?.IssueType ?? detail.Row?.IssueType) is not null
                && detail.EditableFields?.Contains(fieldId) == true,
            DetailFieldIds.Priority or DetailFieldIds.Assignee or DetailFieldIds.Reporter or DetailFieldIds.Labels
                or DetailFieldIds.Parent or DetailFieldIds.Epic or DetailFieldIds.DueDate
                => detail.EditableFields?.Contains(EditId(fieldId)) == true,
            _ => false,
        };
    }

    /// <summary>The edit metadata id of a Details row: the Epic row edits the <c>parent</c> field.</summary>
    public static string EditId(string fieldId)
    {
        return fieldId == DetailFieldIds.Epic ? DetailFieldIds.Parent : fieldId;
    }

    private static void AddMuted(PanelContent content, List<StyledLine> rows)
    {
        if (rows.Count == 0)
        {
            return;
        }

        content.AddGap(StyledLine.Empty);

        foreach (var row in rows)
        {
            content.AddGap(row);
        }
    }

    private static List<StyledLine> MutedRows(HeaderFields header, DetailState detail, int inner)
    {
        var rows = new List<StyledLine>();

        var parts = new List<string>();

        if (detail.Issue is { } issue && !IsEditable(detail, DetailFieldIds.DueDate))
        {
            parts.Add($"Due {DueText(issue.DueDate)}");
        }

        if (header.Updated is { } updated && detail.LoadedAt is { } now)
        {
            parts.Add($"Updated {RelativeTime.Format(updated, now)}");
        }

        var text = parts.Count == 0 ? null : string.Join(" · ", parts);

        if (text is not null)
        {
            rows.Add(Muted(text, inner));
        }

        return rows;
    }

    private static string DueText(DateOnly? due)
    {
        return ValueText.Due(due);
    }

    // The way into the zoomed Attachments list: a cursor stop of its own, Enter zooms.
    private static void AddAttachmentsRow(PanelContent content, DetailState detail, int inner, bool gap)
    {
        if (detail.Issue is not { Attachments.Count: > 0 } issue)
        {
            return;
        }

        var count = issue.Attachments.Count;
        var name = TextClean.Of(issue.Attachments[0].FileName);
        var row = Muted(count == 1 ? $"Attachments 1 · {name}" : $"Attachments {count} · {name}…", inner);

        if (gap)
        {
            content.AddGap(StyledLine.Empty);
        }

        content.AddBlock([row], new DetailTarget(DetailTargetKind.Field, DetailFieldIds.Attachments));
    }

    private static StyledLine Muted(string text, int inner)
    {
        return StyledLine.Of(DisplayText.Cut(text, inner), TextRole.Muted);
    }

    private static List<Field> Fields(HeaderFields header, DetailState detail)
    {
        var fields = new List<Field>();

        if (header.Status is { } status)
        {
            var spec = FieldBlockSpec.OfValue("Status", StatusValue(status), true, TransitionNote);

            fields.Add(new Field(DetailFieldIds.Status, spec));
        }

        if (header.Known)
        {
            fields.Add(Of(detail, DetailFieldIds.Priority, "Priority", PriorityValue(header.Priority)));
            fields.Add(Of(detail, DetailFieldIds.Assignee, "Assignee", PersonValue(header.Assignee)));
        }

        // An empty reporter still gets the row when the edit metadata offers it, so one can be set (as Assignee does).
        if (header.Reporter is not null || (header.Known && IsEditable(detail, DetailFieldIds.Reporter)))
        {
            fields.Add(Of(detail, DetailFieldIds.Reporter, "Reporter", PersonValue(header.Reporter)));
        }

        if (header.Known)
        {
            fields.Add(Of(detail, DetailFieldIds.Labels, "Labels", LabelItems(header.Labels)));
        }

        AddType(fields, detail, header);
        AddDueDate(fields, detail);
        AddText(fields, detail, DetailFieldIds.Parent, "Parent", header.Parent);
        AddText(fields, detail, DetailFieldIds.Epic, "Epic", header.Epic);
        AddEmptyParent(fields, detail, header);
        AddText(fields, detail, DetailFieldIds.Sprint, "Sprint", header.Sprint);

        var estimate = string.IsNullOrWhiteSpace(detail.EstimateLabel)
            ? "Estimate"
            : TextClean.Of(detail.EstimateLabel);

        AddText(fields, detail, DetailFieldIds.Estimate, estimate, header.Estimate);

        return fields;
    }

    private static Field Of(
        DetailState detail,
        string id,
        string label,
        IReadOnlyList<IReadOnlyList<StyledSpan>> items)
    {
        return new Field(id, new FieldBlockSpec(label, items, IsEditable(detail, id)));
    }

    // The type is in the title; its row exists only when it can be changed.
    private static void AddType(List<Field> fields, DetailState detail, HeaderFields header)
    {
        if (IsEditable(detail, DetailFieldIds.Type))
        {
            AddText(fields, detail, DetailFieldIds.Type, "Type", header.TypeName);
        }
    }

    // An issue without a parent still gets the row when its type may take one, so a parent can be set: Epic for an
    // ordinary issue, Parent for a sub-task or an epic.
    private static void AddEmptyParent(List<Field> fields, DetailState detail, HeaderFields header)
    {
        if (header.Parent is not null || header.Epic is not null || detail.Issue is not { } issue
            || detail.EditableFields?.Contains(DetailFieldIds.Parent) != true)
        {
            return;
        }

        var plain = issue.IssueType is { HierarchyLevel: 0, IsSubtask: false };
        var id = plain ? DetailFieldIds.Epic : DetailFieldIds.Parent;
        var none = ValueText.Empty();

        fields.Add(new Field(id, FieldBlockSpec.OfValue(plain ? "Epic" : "Parent", [none], true)));
    }

    // The due date is a field block only when the edit metadata lists it (then Enter edits it); otherwise it stays in
    // the muted row of the dates.
    private static void AddDueDate(List<Field> fields, DetailState detail)
    {
        if (detail.Issue is not { } issue || !IsEditable(detail, DetailFieldIds.DueDate))
        {
            return;
        }

        fields.Add(new Field(DetailFieldIds.DueDate, FieldBlockSpec.OfValue("Due date", [DueValue(issue)], true)));
    }

    private static StyledSpan DueValue(IssueDetail issue)
    {
        if (issue.DueDate is null)
        {
            return ValueText.Empty();
        }

        return new StyledSpan(ValueText.Due(issue.DueDate), TextRole.ValueBlock);
    }

    private static void AddText(List<Field> fields, DetailState detail, string id, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var text = new StyledSpan(TextClean.Of(value), TextRole.ValueBlock);

        fields.Add(new Field(id, FieldBlockSpec.OfValue(label, [text], IsEditable(detail, id))));
    }

    private static List<StyledSpan> StatusValue(IssueStatus status)
    {
        return [.. ValueText.Status(status)];
    }

    private static IReadOnlyList<IReadOnlyList<StyledSpan>> PriorityValue(string? priority)
    {
        return [ValueText.Priority(priority, TextRole.ValueBlock)];
    }

    private static IReadOnlyList<IReadOnlyList<StyledSpan>> PersonValue(string? name)
    {
        return [ValueText.Person(name, InitialsCells, TextRole.ValueBlock)];
    }

    private static List<IReadOnlyList<StyledSpan>> LabelItems(IReadOnlyList<string> labels)
    {
        if (labels.Count == 0)
        {
            return [[ValueText.Empty()]];
        }

        var items = new List<IReadOnlyList<StyledSpan>>();

        foreach (var label in labels)
        {
            items.Add([new StyledSpan($" {TextClean.Of(label)} ", LabelChips.For(label))]);
        }

        return items;
    }

    private sealed record Field(string Id, FieldBlockSpec Spec);
}
