using Geeratya.App.Tests.Fakes;
using Geeratya.Core.Clipboard;
using Geeratya.Core.State;
using Geeratya.Platform.Clipboard;

namespace Geeratya.App.Tests;

[Trait("Os", "Independent")]
public class ClipboardEffectHandlerTests
{
    [Fact]
    public async Task GivenCopyEffect_WhenRunning_ThenTheClipboardGetsTheExactTextAndSuccessIsReported()
    {
        var clipboard = new FakeClipboard(ClipboardResult.Success("wl-copy"));
        var handler = new ClipboardEffectHandler(clipboard, new FakeClipboardReader(ClipboardRead.Success(string.Empty)));

        var outcome = await handler.RunAsync(new CopyToClipboardEffect("a\nb", "2 lines"), CancellationToken.None);

        Assert.Equal("a\nb", Assert.Single(clipboard.Copied));
        Assert.Equal(new ClipboardCopied("2 lines", true, "wl-copy"), outcome);
    }

    [Fact]
    public async Task GivenClipboardFailure_WhenRunning_ThenTheReasonIsReportedWithoutTheText()
    {
        var clipboard = new FakeClipboard(ClipboardResult.Failure("no clipboard tool found"));
        var handler = new ClipboardEffectHandler(clipboard, new FakeClipboardReader(ClipboardRead.Success(string.Empty)));

        var effect = new CopyToClipboardEffect("secret text", "1 line");

        var outcome = await handler.RunAsync(effect, CancellationToken.None);

        var finished = Assert.IsType<ClipboardCopied>(outcome);
        Assert.False(finished.Copied);
        Assert.DoesNotContain("secret", finished.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenAClipboardThatThrows_WhenRunning_ThenAFailureIsReportedNotAnException()
    {
        var failure = new InvalidOperationException("boom with secret text");
        var clipboard = new FakeClipboard(ClipboardResult.Success("x"), failure);
        var handler = new ClipboardEffectHandler(clipboard, new FakeClipboardReader(ClipboardRead.Success(string.Empty)));

        var effect = new CopyToClipboardEffect("secret text", "1 line");

        var outcome = await handler.RunAsync(effect, CancellationToken.None);

        var finished = Assert.IsType<ClipboardCopied>(outcome);
        Assert.False(finished.Copied);
        Assert.DoesNotContain("secret", finished.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenOtherEffect_WhenRunning_ThenNothingHappens()
    {
        var clipboard = new FakeClipboard(ClipboardResult.Success("x"));
        var handler = new ClipboardEffectHandler(clipboard, new FakeClipboardReader(ClipboardRead.Success(string.Empty)));

        var outcome = await handler.RunAsync(new QuitEffect(), CancellationToken.None);

        Assert.Null(outcome);
        Assert.Empty(clipboard.Copied);
        Assert.False(handler.CanRun(new QuitEffect()));
        Assert.True(handler.CanRun(new CopyToClipboardEffect("t", "d")));
    }

    [Fact]
    public async Task GivenPasteEffect_WhenRunning_ThenTheClipboardTextComesBackAndIsNotPrinted()
    {
        var reader = new FakeClipboardReader(ClipboardRead.Success("pasted-secret"));
        var handler = new ClipboardEffectHandler(new FakeClipboard(ClipboardResult.Success("x")), reader);

        var outcome = await handler.RunAsync(new PasteClipboardEffect(3), CancellationToken.None);

        var pasted = Assert.IsType<ClipboardPasted>(outcome);
        Assert.Equal(3, pasted.Ticket);
        Assert.Equal("pasted-secret", pasted.Text.Reveal());
        Assert.Null(pasted.Problem);
        Assert.DoesNotContain("pasted-secret", pasted.ToString(), StringComparison.Ordinal);
        Assert.True(handler.CanRun(new PasteClipboardEffect(3)));
    }

    [Fact]
    public async Task GivenAClipboardThatCannotBeRead_WhenPasting_ThenTheReasonComesBack()
    {
        var reader = new FakeClipboardReader(ClipboardRead.Failure("no clipboard tool found"));
        var handler = new ClipboardEffectHandler(new FakeClipboard(ClipboardResult.Success("x")), reader);

        var outcome = await handler.RunAsync(new PasteClipboardEffect(1), CancellationToken.None);

        var pasted = Assert.IsType<ClipboardPasted>(outcome);
        Assert.True(pasted.Text.IsEmpty);
        Assert.Equal("no clipboard tool found", pasted.Problem);
    }

    [Fact]
    public async Task GivenAReaderThatThrows_WhenPasting_ThenAProblemIsReportedWithoutItsText()
    {
        var failure = new InvalidOperationException("boom with secret text");
        var reader = new FakeClipboardReader(ClipboardRead.Success("x"), failure);
        var handler = new ClipboardEffectHandler(new FakeClipboard(ClipboardResult.Success("x")), reader);

        var outcome = await handler.RunAsync(new PasteClipboardEffect(1), CancellationToken.None);

        var pasted = Assert.IsType<ClipboardPasted>(outcome);
        Assert.Equal("the clipboard could not be used (InvalidOperationException)", pasted.Problem);
    }
}
