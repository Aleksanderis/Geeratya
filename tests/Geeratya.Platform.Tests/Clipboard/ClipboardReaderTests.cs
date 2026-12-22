using System.Text;
using Geeratya.Platform.Processes;
using Geeratya.Platform.Clipboard;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Tests.Secrets;

namespace Geeratya.Platform.Tests.Clipboard;

[Trait("Os", "Independent")]
public class ClipboardReaderTests
{
    [Theory]
    [InlineData(OperatingSystemKind.Linux, "wl-paste", "xclip", "xsel")]
    [InlineData(OperatingSystemKind.MacOs, "pbpaste")]
    [InlineData(OperatingSystemKind.Windows, "powershell")]
    public void GivenASystem_WhenListingTheReaders_ThenTheyAreItsClipboardPrograms(
        OperatingSystemKind operatingSystem,
        params string[] programs)
    {
        var environment = new EnvironmentReader(name => name is "WAYLAND_DISPLAY" or "DISPLAY" ? "1" : null);

        var candidates = ProcessClipboardReader.CandidatesFor(operatingSystem, environment);

        Assert.Equal(programs, candidates.Select(static command => command.Program));
    }

    [Fact]
    public void GivenWayland_WhenListingTheReaders_ThenOnlyTextIsAsked()
    {
        var environment = new EnvironmentReader(name => name is "WAYLAND_DISPLAY" ? "wayland-0" : null);

        var candidates = ProcessClipboardReader.CandidatesFor(OperatingSystemKind.Linux, environment);

        Assert.Equal(["--no-newline", "--type", "text"], Assert.Single(candidates).Arguments);
    }

    [Fact]
    public async Task GivenALinuxWithoutADisplay_WhenReading_ThenItSaysNoToolWasFound()
    {
        var reader = Reader(OperatingSystemKind.Linux, FakeProcessRunner.Missing(), display: false);

        var read = await reader.ReadAsync(CancellationToken.None);

        Assert.Null(read.Text);
        Assert.Contains("no clipboard tool found", read.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenNoToolInstalled_WhenReading_ThenItNamesTheTools()
    {
        var reader = Reader(OperatingSystemKind.Linux, FakeProcessRunner.Missing(), display: true);

        var read = await reader.ReadAsync(CancellationToken.None);

        Assert.Null(read.Text);
        Assert.Contains("wl-clipboard", read.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenWindows_WhenReading_ThenTheBase64AnswerIsDecoded()
    {
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes("héllo"));
        var reader = Reader(OperatingSystemKind.Windows, new FakeProcessRunner(new ProcessResult(0, $"{encoded}  ")), false);

        var read = await reader.ReadAsync(CancellationToken.None);

        Assert.Equal("héllo", read.Text);
    }

    [Fact]
    public async Task GivenAFailingTool_WhenReading_ThenTheFailureCarriesNoClipboardText()
    {
        var reader = Reader(OperatingSystemKind.MacOs, new FakeProcessRunner(new ProcessResult(1, "secret-text")), false);

        var read = await reader.ReadAsync(CancellationToken.None);

        Assert.Null(read.Text);
        Assert.DoesNotContain("secret-text", read.Message, StringComparison.Ordinal);
        Assert.Contains("exit code 1", read.Message, StringComparison.Ordinal);
    }

    private static ProcessClipboardReader Reader(
        OperatingSystemKind operatingSystem,
        FakeProcessRunner runner,
        bool display)
    {
        var environment = new EnvironmentReader(name => display && name is "DISPLAY" ? ":0" : null);

        return new ProcessClipboardReader(operatingSystem, environment, runner);
    }
}
