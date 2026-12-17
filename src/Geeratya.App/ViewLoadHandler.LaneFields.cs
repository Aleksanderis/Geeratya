using Geeratya.Core.State;
using Geeratya.Core.Views;

namespace Geeratya.App;

public sealed partial class ViewLoadHandler
{
    /// <summary>
    /// Reads the custom fields a board can be grouped by (<c>view.swimlane-field</c>, #1115) from the site's field
    /// list, which the connection keeps after the first read, and posts them; a failure posts the message for the
    /// status line. Only asked for when the picker opens, so opening a board costs no extra request.
    /// </summary>
    public Task StartLaneFieldsAsync(LoadLaneFieldsEffect effect)
    {
        return _runner.Start(
            effect.Tab.Value,
            (services, token) => LaneFieldsAsync(services, effect, token),
            () => new LaneFieldsLoaded(effect.Tab, [], effect.Apply, NoConnectionMessage));
    }

    private static async Task<Command?> LaneFieldsAsync(
        JiraServices services,
        LoadLaneFieldsEffect effect,
        CancellationToken token)
    {
        try
        {
            var result = await services.Fields.GetAsync(token);

            return result.IsSuccess
                ? new LaneFieldsLoaded(effect.Tab, result.Value.GroupFields, effect.Apply)
                : new LaneFieldsLoaded(effect.Tab, [], effect.Apply, LoadErrorText.For(result.Error));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var text = $"Reading the site's fields failed unexpectedly ({exception.GetType().Name}).";

            return new LaneFieldsLoaded(effect.Tab, [], effect.Apply, text);
        }
    }
}
