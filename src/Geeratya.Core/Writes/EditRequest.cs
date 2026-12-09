using Geeratya.Core.Forms;
using Geeratya.Jira.Search.Models;

namespace Geeratya.Core.Writes;

/// <summary>
/// Change fields of <paramref name="Key"/> (the form's edit target). Jira applies all of it or none, so one shown
/// field proves the whole write. The row patch covers the fields a list row shows (summary, labels, priority;
/// labels are a set, so their order is ignored); the other fields are verified only through those, so a write without any of them
/// cannot be verified by a read: after a lost reply its check ends as "could not check", never as "not applied".
/// </summary>
public sealed record EditRequest(string Key, IReadOnlyList<FieldChange> Changes, bool EstimateOnly = false)
    : WriteRequest
{
    private const double EstimateTolerance = 1e-9;

    public override OperationKind Kind => OperationKind.EditFields;

    public override IReadOnlyList<string> Keys => [Key];

    public override IReadOnlyList<string> ReadBackFieldIds
    {
        get
        {
            var change = Changes.FirstOrDefault(candidate => candidate.Kind == FormFieldKind.Number);

            return EstimateOnly && change is not null ? [change.FieldId] : [];
        }
    }

    public override string BusyText => "editing";

    public override string StartedText => $"Saving {Key}";

    public override string DoneText => $"Saved {Key}";

    public override string CheckingText => $"{Key}: not sure the edit worked, checking";

    public override string NotAppliedText => $"{Key}: the edit was not applied";

    public override string ActionText => $"edit {Key}";

    // A type change can silently drop parent links (an epic turned into a task loses its children), so it asks.
    public override string? AskText
    {
        get
        {
            if (TypeOf() is not { } type)
            {
                return null;
            }

            return $"Change the type of {Key} to {type.Name}? Jira may remove parent links.";
        }
    }

    public override string AskLabel => "Change type";

    public override string AskHeading => $"Change type of {Key}";

    public override RowChange? Plan(IssueSummary row)
    {
        var summary = TextOf(FormFieldIds.Summary);
        var labels = LabelsOf();
        var priority = PriorityOf();
        var estimate = EstimateOf();
        var due = DueOf();

        if (summary is null && labels is null && priority is null && estimate is null && due is null)
        {
            return null;
        }

        var estimateEdit = estimate is { } after ? new EstimateEdit(row.Estimate, after.Number) : null;

        return new EditRowChange(
            Key,
            row.Summary,
            summary,
            row.Labels,
            labels,
            row.Priority,
            priority,
            estimateEdit,
            due);
    }

    // A due-only edit has a plan (the opened issue shows the date) but no row shows it, so no search read-back can
    // confirm it; the issue reload after the write is the read.
    public override bool IsShownBy(IssueSummary row)
    {
        var summary = TextOf(FormFieldIds.Summary);
        var labels = LabelsOf();
        var priority = PriorityOf();

        var estimate = EstimateOf();
        var type = TypeOf();

        // The read-back asks for the estimate field (ReadBackFieldIds), so the row shows it.
        if (estimate is null && summary is null && labels is null && priority is null && type is null)
        {
            return false;
        }

        var summaryShown = summary is null || row.Summary == summary;
        var labelsShown = labels is null || row.Labels.ToHashSet().SetEquals(labels);
        var priorityShown = priority is null || row.Priority == priority;

        var estimateShown = estimate is not { } wanted || SameNumber(row.Estimate, wanted.Number);

        var typeShown = type is not { } chosen || row.IssueType.Id == chosen.Id;

        return summaryShown && labelsShown && priorityShown && estimateShown && typeShown;
    }

    private static bool SameNumber(double? shown, double? wanted)
    {
        if (shown is null || wanted is null)
        {
            return shown is null && wanted is null;
        }

        return Math.Abs(shown.Value - wanted.Value) < EstimateTolerance;
    }

    private string? TextOf(string fieldId)
    {
        var change = Changes.FirstOrDefault(candidate => candidate.FieldId == fieldId);

        return change is { Kind: FormFieldKind.Text, Value.Text: { Length: > 0 } text } ? text : null;
    }

    private ChosenType? TypeOf()
    {
        var change = Changes.FirstOrDefault(candidate => candidate.FieldId == FormFieldIds.IssueType);

        return change is { Value.Chosen: [var id], Display: [var name] } ? new ChosenType(id, name) : null;
    }

    // The name of the chosen priority; a cleared priority is not patched (the row keeps what it shows).
    private string? PriorityOf()
    {
        var change = Changes.FirstOrDefault(candidate => candidate.FieldId == FormFieldIds.Priority);

        return change is { Kind: FormFieldKind.Select, Display: [var name] } ? name : null;
    }

    // The estimate form holds one number field; an empty text clears the estimate. Null when this is no estimate edit
    // or the text does not read (the form checks that before it saves).
    private EstimateValue? EstimateOf()
    {
        var change = Changes.FirstOrDefault(candidate => candidate.Kind == FormFieldKind.Number);

        if (!EstimateOnly || change is null)
        {
            return null;
        }

        var text = change.Value.Text.Trim();

        if (text.Length == 0)
        {
            return new EstimateValue(null);
        }

        return FormValueParser.TryNumber(text, out var number) ? new EstimateValue(number) : null;
    }

    // The due date of the issue view's Date field: an empty text clears it. Null when this edit has none or the text
    // does not read (the form checks that before it saves).
    private DueEdit? DueOf()
    {
        var change = Changes.FirstOrDefault(candidate => candidate.FieldId == FormFieldIds.DueDate);

        if (change is not { Kind: FormFieldKind.Date })
        {
            return null;
        }

        var text = change.Value.Text.Trim();

        if (text.Length == 0)
        {
            return new DueEdit(null);
        }

        return FormValueParser.TryDate(text, out var date) ? new DueEdit(date) : null;
    }

    private IReadOnlyList<string>? LabelsOf()
    {
        var change = Changes.FirstOrDefault(candidate => candidate.FieldId == FormFieldIds.Labels);

        return change is { Kind: FormFieldKind.Labels } ? change.Value.Chosen : null;
    }

    private readonly record struct EstimateValue(double? Number);

    private readonly record struct ChosenType(string Id, string Name);
}
