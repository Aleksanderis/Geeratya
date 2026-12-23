using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Geeratya.FakeJira;

/// <summary>
/// Real Jira lists a parent's <c>subtasks</c> on board issues; the recorded board pages were taken without the field.
/// This adds the stubs from the sub-task rows of the same board.
/// </summary>
public static class FakeSubtaskStubs
{
    private const string IssuesName = "issues";
    private const string FieldsName = "fields";
    private const string SubtasksName = "subtasks";
    private const string KeyName = "key";

    private static readonly JsonSerializerOptions _indented = new() { WriteIndented = true };

    /// <summary><paramref name="reply"/> with the stubs; <paramref name="pages"/> are all pages of the board.</summary>
    public static FakeReply AddTo(FakeReply reply, IEnumerable<byte[]> pages)
    {
        var page = JsonNode.Parse(reply.Body)!.AsObject();
        var subtasks = pages
            .SelectMany(bytes => JsonNode.Parse(bytes)![IssuesName]!.AsArray())
            .Where(static issue => issue![FieldsName]!["issuetype"]?["subtask"]?.GetValue<bool>() == true)
            .ToLookup(static issue => issue![FieldsName]!["parent"]?[KeyName]?.GetValue<string>() ?? string.Empty);

        var added = false;

        foreach (var issue in page[IssuesName]!.AsArray())
        {
            var children = subtasks[issue![KeyName]!.GetValue<string>()].Select(Stub).ToArray();

            if (children.Length > 0)
            {
                issue[FieldsName]![SubtasksName] = new JsonArray(children);
                added = true;
            }
        }

        // A page without parents keeps its recorded bytes.
        return added ? reply with { Body = Encoding.UTF8.GetBytes(page.ToJsonString(_indented)) } : reply;
    }

    private static JsonNode Stub(JsonNode? issue)
    {
        var fields = issue![FieldsName]!;

        return new JsonObject
        {
            [KeyName] = issue[KeyName]!.DeepClone(),
            [FieldsName] = new JsonObject
            {
                ["summary"] = fields["summary"]?.DeepClone(),
                ["status"] = fields["status"]?.DeepClone(),
                ["issuetype"] = fields["issuetype"]?.DeepClone(),
            },
        };
    }
}
