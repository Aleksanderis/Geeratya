using System.Text.RegularExpressions;

namespace Geeratya.Jira.Tests.Guards;

/// <summary>
/// Keeps <c>[Trait("Os", "Independent")]</c> honest: such a class runs on Linux only, so it must not use an API whose
/// behaviour differs per OS, and nothing in the Platform test project may carry the mark. Reading committed fixtures and
/// documents through a helper is fine. That every class carries a mark is checked per project by
/// <c>OsTraitMarkTests</c>. The whole file is scanned, so keep a marked class in a file of its own.
/// </summary>
[Trait("Os", "Independent")]
public class OsIndependentGuardTests
{
    private const string PlatformTestProject = "Geeratya.Platform.Tests";

    private const string FileSystemPattern =
        @"\b(File|Directory|FileInfo|DirectoryInfo|FileStream|StreamReader|StreamWriter)\.|" +
        @"\bnew\s+(FileStream|StreamReader|StreamWriter|FileInfo|DirectoryInfo|FileSystemWatcher)\b|" +
        @"SymbolicLink|UnixFileMode";

    // A product type that reads or writes a folder of its own.
    private const string DiskStores =
        "(SiteCaches?|BoardKindStore|HistoryStore|ProfileStore|SavedViewStore|SettingsStore|RememberedTabsStore|" +
        "UserKeymapStore|TokenFile|FileStallLog)";

    // Both "new SettingsStore(folder)" and "SettingsStore store = new(folder)".
    private const string DiskStorePattern = $@"\bnew\s+{DiskStores}\(|\b{DiskStores}\??\s+\w+\s*=\s*new\(";

    private const string EnvironmentPattern =
        @"Environment\.(GetEnvironmentVariable|SetEnvironmentVariable|GetFolderPath|OSVersion|UserName|" +
        @"MachineName|NewLine|ProcessPath|CurrentDirectory)|ReplaceLineEndings\(\)";

    private static readonly Regex _markerPattern = Pattern(@"\[\s*Trait\(\s*""Os""\s*,\s*""Independent""\s*\)\s*\]");

    private static readonly Regex _partialClassPattern = Pattern(@"\bpartial class (\w+)");

    private static readonly Dictionary<string, Regex> _forbiddenApis = new()
    {
        ["file system"] = Pattern(FileSystemPattern),
        ["disk store"] = Pattern(DiskStorePattern),
        ["temp path"] = Pattern(@"GetTempPath|GetTempFileName|CreateTempSubdirectory"),
        ["path"] = Pattern(@"\bPath\.|AppContext\.BaseDirectory"),
        ["environment"] = Pattern(EnvironmentPattern),
        ["process"] = Pattern(@"\bProcess\.|ProcessStartInfo|\bnew\s+Process\b"),
        ["sockets"] = Pattern(@"\bSocket\b|TcpListener|TcpClient|UdpClient|NetworkStream|HttpListener|SocketsHttpHandler"),
        ["terminal"] = Pattern(@"\bConsole\."),
        ["encoding"] = Pattern(@"Encoding\.Default|OutputEncoding|InputEncoding|GetEncoding"),
        ["OS check"] = Pattern(@"OperatingSystem\.Is|RuntimeInformation\."),
    };

    [Fact]
    public void GivenTestSources_WhenScanningMarkedClasses_ThenNoneUsesAnOsDependentApi()
    {
        var violations = MarkedSources().SelectMany(source => FindViolations(source.File, source.Text)).ToList();

        Assert.True(violations.Count == 0, string.Join("\n", violations));
    }

    [Fact]
    public void GivenThePlatformTestProject_WhenScanningForTheIndependentMark_ThenNothingIsMarked()
    {
        var marked = MarkedSources()
            .Select(source => source.File)
            .Where(file => file.Split(Path.DirectorySeparatorChar).Contains(PlatformTestProject))
            .ToList();

        Assert.True(marked.Count == 0, $"Platform tests run everywhere: {string.Join("; ", marked)}");
    }

    [Theory]
    [InlineData("File.ReadAllText(x);")]
    [InlineData("Path.Combine(a, b);")]
    [InlineData("Directory.CreateTempSubdirectory();")]
    [InlineData("new SettingsStore(folder);")]
    [InlineData("SettingsStore store = new(folder);")]
    [InlineData("Environment.GetEnvironmentVariable(a);")]
    [InlineData("Process.Start(a);")]
    [InlineData("new TcpListener(a, b);")]
    [InlineData("Console.Write(a);")]
    [InlineData("var text = a.ReplaceLineEndings();")]
    [InlineData("var a = Encoding.Default;")]
    [InlineData("OperatingSystem.IsWindows();")]
    public void GivenMarkedClassUsingForbiddenApi_WhenScanning_ThenItIsReported(string line)
    {
        var source = $"[Trait(\"Os\", \"Independent\")]\npublic class Wrong {{ {line} }}";

        Assert.NotEmpty(FindViolations("Wrong.cs", source));
    }

    [Fact]
    public void GivenRepository_WhenScanning_ThenMarkedClassesAreFound() =>
        Assert.True(MarkedSources().Count > 0, "The guard found no Os=Independent class; the scan is broken.");

    private static Regex Pattern(string pattern) => new(pattern, RegexOptions.Compiled);

    private static IEnumerable<string> FindViolations(string file, string source)
    {
        var lines = source.Split('\n');

        for (var index = 0; index < lines.Length; index++)
        {
            foreach (var (kind, pattern) in _forbiddenApis)
            {
                if (pattern.IsMatch(lines[index]))
                {
                    yield return $"{file}:{index + 1}: Os=Independent class uses a {kind} API: {lines[index].Trim()}";
                }
            }
        }
    }

    private static List<(string File, string Text)> MarkedSources()
    {
        var guardFile = $"{nameof(OsIndependentGuardTests)}.cs";
        var sources = Directory.EnumerateFiles(FindTestsDirectory(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !IsBuildOutput(file) && Path.GetFileName(file) != guardFile)
            .Select(file => (File: file, Text: File.ReadAllText(file)))
            .ToList();
        var marked = sources.Where(source => _markerPattern.IsMatch(source.Text)).ToList();

        // The mark on one part of a partial class covers its other parts.
        var parts = marked.SelectMany(source => PartialClasses(source.File, source.Text)).ToHashSet();

        return
        [
            .. sources.Where(source => _markerPattern.IsMatch(source.Text)
                || PartialClasses(source.File, source.Text).Any(parts.Contains)),
        ];
    }

    private static IEnumerable<(string? Folder, string Name)> PartialClasses(string file, string text) =>
        _partialClassPattern.Matches(text).Select(match => (Path.GetDirectoryName(file), match.Groups[1].Value));

    private static bool IsBuildOutput(string file)
    {
        var segments = file.Split(Path.DirectorySeparatorChar);

        return segments.Contains("bin") || segments.Contains("obj");
    }

    private static string FindTestsDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "tests");

            if (File.Exists(Path.Combine(candidate, "Directory.Build.props")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("The tests directory was not found above the test output.");
    }
}
