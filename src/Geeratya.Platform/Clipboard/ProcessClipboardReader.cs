using System.Text;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Processes;

namespace Geeratya.Platform.Clipboard;

/// <summary>
/// Reads through the clipboard program of the operating system (<c>wl-paste</c>, <c>xclip</c> or <c>xsel</c> on
/// Linux, <c>pbpaste</c> on macOS, PowerShell on Windows), trying each candidate in order until one works. Windows
/// sends the text back as base64, so the console code page cannot change it.
/// </summary>
public sealed class ProcessClipboardReader : IClipboardReader
{
    private const string WaylandVariable = "WAYLAND_DISPLAY";
    private const string DisplayVariable = "DISPLAY";
    private const string NoLinuxToolMessage = "no clipboard tool found (install wl-clipboard, xclip or xsel)";
    private const string NoToolMessage = "the system clipboard program could not be started";

    private const string WindowsScript =
        "$text = Get-Clipboard -Raw; if ($text) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($text)) }";

    private readonly OperatingSystemKind _operatingSystem;
    private readonly EnvironmentReader _environment;
    private readonly IProcessRunner _processRunner;

    public ProcessClipboardReader(
        OperatingSystemKind operatingSystem,
        EnvironmentReader environment,
        IProcessRunner processRunner)
    {
        _operatingSystem = operatingSystem;
        _environment = environment;
        _processRunner = processRunner;
    }

    /// <summary>The programs to try, in order, for the system; empty when the system has none.</summary>
    public static IReadOnlyList<ClipboardCommand> CandidatesFor(
        OperatingSystemKind operatingSystem,
        EnvironmentReader environment)
    {
        return operatingSystem switch
        {
            OperatingSystemKind.MacOs => [new ClipboardCommand("pbpaste", [])],
            OperatingSystemKind.Windows =>
                [new ClipboardCommand("powershell", ["-NoProfile", "-NonInteractive", "-Command", WindowsScript])],
            OperatingSystemKind.Linux => LinuxCommands(environment),
            _ => [],
        };
    }

    public async Task<ClipboardRead> ReadAsync(CancellationToken cancellationToken)
    {
        var candidates = CandidatesFor(_operatingSystem, _environment);
        var failure = _operatingSystem == OperatingSystemKind.Linux ? NoLinuxToolMessage : NoToolMessage;

        foreach (var command in candidates)
        {
            try
            {
                var result = await _processRunner.RunAsync(command.Program, command.Arguments, null, cancellationToken);

                if (result.ExitCode != 0)
                {
                    failure = $"{command.Program} failed with exit code {result.ExitCode} (is the clipboard empty?)";

                    continue;
                }

                return Decoded(result.StandardOutput);
            }
            catch (ProgramNotFoundException)
            {
                // Not installed: the next candidate is tried.
            }
            catch (TimeoutException)
            {
                failure = $"{command.Program} did not finish in time";
            }
        }

        return ClipboardRead.Failure(failure);
    }

    private static List<ClipboardCommand> LinuxCommands(EnvironmentReader environment)
    {
        var commands = new List<ClipboardCommand>();

        if (environment.Get(WaylandVariable) is not null)
        {
            commands.Add(new ClipboardCommand("wl-paste", ["--no-newline", "--type", "text"]));
        }

        if (environment.Get(DisplayVariable) is not null)
        {
            commands.Add(new ClipboardCommand("xclip", ["-selection", "clipboard", "-o"]));
            commands.Add(new ClipboardCommand("xsel", ["--clipboard", "--output"]));
        }

        return commands;
    }

    private ClipboardRead Decoded(string output)
    {
        if (_operatingSystem != OperatingSystemKind.Windows)
        {
            return ClipboardRead.Success(output);
        }

        try
        {
            return ClipboardRead.Success(Encoding.UTF8.GetString(Convert.FromBase64String(output.Trim())));
        }
        catch (FormatException)
        {
            return ClipboardRead.Failure("PowerShell did not return the clipboard text");
        }
    }
}
