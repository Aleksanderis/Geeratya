using System.Text.Json;
using Geeratya.Jira.Issues;
using Geeratya.Jira.Transport;
using Geeratya.Jira.Writes;
using Geeratya.Jira.Writes.Models;

namespace Geeratya.Jira.Edit;

public sealed partial class EditClient
{
    private const string BulkMovePath = "/rest/api/3/bulk/issues/move";
    private const string BulkQueuePath = "/rest/api/3/bulk/queue";
    private const string CompleteStatus = "COMPLETE";
    private const int MovePolls = 30;

    private static readonly TimeSpan _movePollInterval = TimeSpan.FromSeconds(1);
    private static readonly string[] _finalStatuses = [CompleteStatus, "FAILED", "CANCELLED", "DEAD"];

    /// <summary>The wait between two looks at a running move; tests replace it.</summary>
    public Func<TimeSpan, CancellationToken, Task> Delay { get; init; } = Task.Delay;

    /// <summary>
    /// Turns a sub-task into a standard issue type of its project, which removes it from its parent. The edit call
    /// refuses this, so it goes through Jira's bulk move: one write that starts a task, which is then read until it
    /// ends (about two seconds). A task still running after <c>30</c> looks, or one that cannot be read, is an unknown
    /// outcome. Jira has no undo: call it only from a confirmed command.
    /// </summary>
    public async Task<WriteResult<WriteAccepted>> ConvertSubtaskAsync(
        string key,
        string issueTypeId,
        CancellationToken cancellationToken)
    {
        if (!IssueUrls.IsValidKey(key))
        {
            return await Refused(WriteErrorKind.NotFound, NotFoundMessage);
        }

        if (issueTypeId.Length == 0 || !issueTypeId.All(char.IsAsciiDigit))
        {
            return await Refused(WriteErrorKind.Validation, "An issue type is required.");
        }

        var project = key[..key.LastIndexOf('-')];
        var body = EditRequestBody.BuildMove(key, project, issueTypeId);
        var started = await transport.SendWriteAsync(
            JiraRequest.Write(HttpMethod.Post, BulkMovePath, body),
            EditJsonContext.Default.MoveStarted,
            cancellationToken);

        if (!started.IsSuccess)
        {
            return WriteResults.Failure<WriteAccepted>(started.Error);
        }

        // The move was accepted: from here a failure to follow it means the outcome is unknown, not that it failed.
        if (started.Value is not { TaskId: { Length: > 0 } taskId } || !taskId.All(char.IsAsciiLetterOrDigit))
        {
            return Unknown(key);
        }

        return await FollowMoveAsync(key, taskId, cancellationToken);
    }

    private async Task<WriteResult<WriteAccepted>> FollowMoveAsync(
        string key,
        string taskId,
        CancellationToken cancellationToken)
    {
        for (var poll = 0; poll < MovePolls; poll++)
        {
            var read = await transport.SendAsync(
                JiraRequest.Get($"{BulkQueuePath}/{taskId}"),
                EditJsonContext.Default.MoveTask,
                cancellationToken);

            if (!read.IsSuccess)
            {
                return Unknown(key);
            }

            // Anything else (queued, running, a cancel on its way, a status this app does not know) is not over.
            if (_finalStatuses.Contains(read.Value.Status))
            {
                return Ended(key, read.Value);
            }

            await Delay(_movePollInterval, cancellationToken);
        }

        return Unknown(key);
    }

    private static WriteResult<WriteAccepted> Ended(string key, EditWire.MoveTask task)
    {
        var refused = task.FailedAccessibleIssues is { Count: > 0 } || task.InvalidOrInaccessibleIssueCount > 0;

        if (task.Status == CompleteStatus && !refused)
        {
            return WriteResults.Success(new WriteAccepted());
        }

        var reason = FirstReason(task) ?? "Try it in the browser to see why.";
        var message = $"Jira could not convert {key}. {reason}";

        return WriteResults.Failure<WriteAccepted>(
            new WriteError(WriteErrorKind.Validation, null, message, [], [message]));
    }

    // Jira reports the failed issues as {"<issue id>": ["<reason>", ...]}.
    private static string? FirstReason(EditWire.MoveTask task)
    {
        foreach (var reasons in task.FailedAccessibleIssues?.Values.AsEnumerable() ?? [])
        {
            if (reasons.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var reason in reasons.EnumerateArray())
            {
                if (reason.ValueKind == JsonValueKind.String)
                {
                    return reason.GetString();
                }
            }
        }

        return null;
    }

    private static WriteResult<WriteAccepted> Unknown(string key)
    {
        var message = $"Jira did not report whether {key} was converted.";

        return WriteResults.Failure<WriteAccepted>(
            new WriteError(WriteErrorKind.UnknownOutcome, null, message, [], [message]));
    }
}
