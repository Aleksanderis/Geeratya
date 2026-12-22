using Geeratya.Platform.Clipboard;

namespace Geeratya.App.Tests.Fakes;

/// <summary>A clipboard that returns what the test put on it.</summary>
public sealed class FakeClipboardReader : IClipboardReader
{
    private readonly ClipboardRead _read;
    private readonly Exception? _failure;

    public FakeClipboardReader(ClipboardRead read, Exception? failure = null)
    {
        _read = read;
        _failure = failure;
    }

    public Task<ClipboardRead> ReadAsync(CancellationToken cancellationToken)
    {
        return _failure is null ? Task.FromResult(_read) : Task.FromException<ClipboardRead>(_failure);
    }
}
