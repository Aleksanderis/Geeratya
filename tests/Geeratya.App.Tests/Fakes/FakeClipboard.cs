using Geeratya.Platform.Clipboard;

namespace Geeratya.App.Tests.Fakes;

/// <summary>Records the copied texts and returns a canned result, or throws when asked to.</summary>
public sealed class FakeClipboard : IClipboard
{
    private readonly ClipboardResult _result;
    private readonly Exception? _failure;
    private readonly List<string> _copied = [];

    public FakeClipboard(ClipboardResult result, Exception? failure = null)
    {
        _result = result;
        _failure = failure;
    }

    public IReadOnlyList<string> Copied => _copied;

    public Task<ClipboardResult> CopyAsync(string text, CancellationToken cancellationToken)
    {
        _copied.Add(text);

        return _failure is null ? Task.FromResult(_result) : Task.FromException<ClipboardResult>(_failure);
    }
}
