using Geeratya.Core.Detail;
using Geeratya.Core.Suggestions;
using Geeratya.Jira.Create.Models;
using Geeratya.Jira.Edit.Models;
using Geeratya.Jira.Transitions.Models;

namespace Geeratya.Core.Forms;

/// <summary>
/// Turns the three kinds of Jira field metadata (editmeta, createmeta, transition fields) into one list of form
/// fields. Pure and tolerant: nothing is listed in code, a schema type it does not know is
/// <see cref="FormFieldKind.Unsupported"/> (shown read-only, never dropped), and an unseen field renders by name.
/// Editable fields come first (required ones before optional ones), read-only fields last.
/// </summary>
public static class FormFieldMapper
{
    private const string StringType = "string";
    private const string NumberType = "number";
    private const string DateType = "date";
    private const string DateTimeType = "datetime";
    private const string ArrayType = "array";
    private const string UserType = "user";
    private const string OptionType = "option";
    private const string PriorityType = "priority";
    private const string ResolutionType = "resolution";
    private const string SecurityType = "securitylevel";
    private const string ComponentType = "component";
    private const string VersionType = "version";
    private const string IssueLinkType = "issuelink";
    private const string LabelsSystem = "labels";
    private const string ParentSystem = "parent";
    private const string DescriptionSystem = "description";
    private const string EnvironmentSystem = "environment";
    private const string TextAreaSuffix = ":textarea";

    /// <summary>The fields of an edit form for <paramref name="target"/>, with the values the opener knows.</summary>
    public static IReadOnlyList<FormField> FromEdit(IReadOnlyList<EditField> fields, EditFormTarget target)
    {
        var result = new List<FormField>();

        foreach (var field in fields)
        {
            var lossy = target.ReadOnlyIds?.Contains(field.FieldId) == true;
            var kind = field.IsEditable && !lossy ? EditKind(field.Kind) : FormFieldKind.Unsupported;
            var known = target.Known.TryGetValue(field.FieldId, out var value);

            if ((target.Only is { } only && kind != only) || (target.OnlyId is { } id && field.FieldId != id))
            {
                continue;
            }

            if (target.OnlyKnown && !known && FormFieldKinds.IsEditable(kind))
            {
                continue;
            }

            var mapped = FormField.Create(field.FieldId, field.Name, kind, field.Required, ChoicesOf(field, target));

            // The person shown in the issue is an option, so the form can show the name of its id.
            if (target.People?.TryGetValue(field.FieldId, out var person) == true)
            {
                mapped = mapped with { Options = [person] };
            }

            result.Add(known ? mapped.WithInitial(Resolved(mapped, value!)) : mapped);
        }

        return Ordered(result);
    }

    // A choice known by its name only (a row shows "High", not the id) is matched to the option of that label.
    private static FormValue Resolved(FormField field, FormValue value)
    {
        if (field.Kind != FormFieldKind.Select || value.Chosen.Count > 0 || value.Text.Length == 0)
        {
            return value;
        }

        var match = field.Options.FirstOrDefault(
            option => string.Equals(option.Label, value.Text, StringComparison.OrdinalIgnoreCase));

        return match is null ? FormValue.Empty : FormValue.OfChosen([match.Id]);
    }

    /// <summary>
    /// The fields of a create form. Project and issue type are set by the app and not listed. The parent field, when
    /// the type takes one, shows <paramref name="parentKey"/> (it is chosen by where the form was opened from, not
    /// typed).
    /// </summary>
    public static IReadOnlyList<FormField> FromCreate(IReadOnlyList<CreateField> fields, string? parentKey = null)
    {
        var result = new List<FormField>();

        foreach (var field in fields.Where(candidate => candidate.Kind != CreateFieldKind.Fixed))
        {
            var options = field.AllowedValues.Select(value => new FieldOption(value.Id, value.Label)).ToArray();

            var created = FormField.Create(field.FieldId, field.Name, CreateKind(field.Kind), field.Required, options);
            var mapped = created with { Lookup = LookupKind(field.Lookup) };
            var isParent = field.Kind == CreateFieldKind.Parent && parentKey is not null;

            result.Add(isParent ? mapped.WithInitial(FormValue.OfChosen([parentKey!])) : mapped);
        }

        return CreateOrdered(result);
    }

    // The reading order of the create panes: Summary, Description, then Parent, the other required fields and the
    // optional ones in the order Jira lists them, the fields the form cannot edit last.
    private static List<FormField> CreateOrdered(List<FormField> fields)
    {
        var rest = Ordered(fields).Where(field => !IsLead(field)).ToList();
        var leading = new[] { FormFieldIds.Summary, FormFieldIds.Description }
            .Select(id => fields.FirstOrDefault(field => field.Id == id && IsLead(field)))
            .OfType<FormField>();
        var parent = rest.FirstOrDefault(field => field.Id == FormFieldIds.Parent && field.IsEditable);

        if (parent is not null)
        {
            rest.Remove(parent);
            rest.Insert(0, parent);
        }

        return [.. leading, .. rest];
    }

    private static bool IsLead(FormField field)
    {
        return CreatePanes.PaneOf(field) is PaneIds.Title or PaneIds.Description;
    }

    /// <summary>The fields a transition screen asks for.</summary>
    public static IReadOnlyList<FormField> FromTransition(IReadOnlyList<FieldMeta> fields)
    {
        var result = new List<FormField>();

        foreach (var field in fields)
        {
            var kind = SchemaKind(field);

            result.Add(FormField.Create(field.FieldId, field.Name, kind, field.Required, field.AllowedValues));
        }

        return Ordered(result);
    }

    private static List<FormField> Ordered(List<FormField> fields)
    {
        var editable = fields.Where(field => field.IsEditable).OrderBy(field => field.Required ? 0 : 1);

        return [.. editable, .. fields.Where(field => !field.IsEditable)];
    }

    /// <summary>How the form edits a field of the edit metadata.</summary>
    public static FormFieldKind EditKind(EditFieldKind kind)
    {
        return kind switch
        {
            EditFieldKind.Text => FormFieldKind.Text,
            EditFieldKind.RichText => FormFieldKind.Paragraph,
            EditFieldKind.Number => FormFieldKind.Number,
            EditFieldKind.Date => FormFieldKind.Date,
            EditFieldKind.DateTime => FormFieldKind.DateTime,
            EditFieldKind.Option => FormFieldKind.Select,
            EditFieldKind.MultiOption => FormFieldKind.MultiSelect,
            EditFieldKind.User => FormFieldKind.User,
            EditFieldKind.Labels => FormFieldKind.Labels,
            EditFieldKind.Parent => FormFieldKind.Parent,
            _ => FormFieldKind.Unsupported,
        };
    }

    private static SuggestionKind? LookupKind(CreateLookup lookup)
    {
        return lookup switch
        {
            CreateLookup.Components => SuggestionKind.Components,
            CreateLookup.Versions => SuggestionKind.Versions,
            _ => null,
        };
    }

    private static FormFieldKind CreateKind(CreateFieldKind kind)
    {
        return kind switch
        {
            CreateFieldKind.Text => FormFieldKind.Text,
            CreateFieldKind.RichText => FormFieldKind.Paragraph,
            CreateFieldKind.SingleChoice => FormFieldKind.Select,
            CreateFieldKind.MultiChoice => FormFieldKind.MultiSelect,
            CreateFieldKind.Labels => FormFieldKind.Labels,
            CreateFieldKind.User => FormFieldKind.User,
            CreateFieldKind.Date => FormFieldKind.Date,
            CreateFieldKind.DateTime => FormFieldKind.DateTime,
            CreateFieldKind.Number => FormFieldKind.Number,
            CreateFieldKind.Parent => FormFieldKind.Parent,
            _ => FormFieldKind.Unsupported,
        };
    }

    private static FormFieldKind SchemaKind(FieldMeta field)
    {
        return field.SchemaType switch
        {
            StringType => IsRichText(field) ? FormFieldKind.Paragraph : FormFieldKind.Text,
            NumberType => FormFieldKind.Number,
            DateType => FormFieldKind.Date,
            DateTimeType => FormFieldKind.DateTime,
            PriorityType or ResolutionType or SecurityType or OptionType => FormFieldKind.Select,
            VersionType or ComponentType => FormFieldKind.Select,
            UserType => FormFieldKind.User,
            IssueLinkType when field.SchemaSystem == ParentSystem => FormFieldKind.Parent,
            ArrayType => ArrayKind(field),
            _ => FormFieldKind.Unsupported,
        };
    }

    private static FormFieldKind ArrayKind(FieldMeta field)
    {
        if (field.SchemaSystem == LabelsSystem && field.SchemaItems == StringType)
        {
            return FormFieldKind.Labels;
        }

        return field.SchemaItems is OptionType or ComponentType or VersionType
            ? FormFieldKind.MultiSelect
            : FormFieldKind.Unsupported;
    }

    private static bool IsRichText(FieldMeta field)
    {
        return field.SchemaSystem is DescriptionSystem or EnvironmentSystem
            || field.SchemaCustom.EndsWith(TextAreaSuffix, StringComparison.Ordinal);
    }

    // A sub-task can only become a standard type.
    private static IReadOnlyList<FieldOption> ChoicesOf(EditField field, EditFormTarget target)
    {
        if (!target.IsSubtask || field.FieldId != FormFieldIds.IssueType)
        {
            return field.AllowedValues;
        }

        return [.. field.AllowedValues.Where(option => field.StandardTypeIds.Contains(option.Id))];
    }
}
