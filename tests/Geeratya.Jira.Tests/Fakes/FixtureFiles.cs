namespace Geeratya.Jira.Tests.Fakes;

/// <summary>Reads recorded fixtures copied next to the test assembly.</summary>
public static class FixtureFiles
{
    public static string Read(string relativePath) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", relativePath));

    /// <summary>Name and text of every fixture in one folder.</summary>
    public static IReadOnlyList<(string Name, string Text)> ReadAll(string folder) =>
    [
        .. Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Fixtures", folder))
            .Select(file => (Path.GetFileName(file), File.ReadAllText(file))),
    ];
}
