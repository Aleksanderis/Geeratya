namespace Geeratya.Core.Tests;

/// <summary>Reads a committed file of the repository (a document a test keeps in step with the code).</summary>
internal static class RepositoryFiles
{
    private const string SolutionFile = "Geeratya.slnx";

    public static string Read(params string[] parts) => File.ReadAllText(PathOf(parts));

    public static string[] ReadLines(params string[] parts) => File.ReadAllLines(PathOf(parts));

    private static string PathOf(string[] parts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, SolutionFile)))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? throw new InvalidOperationException($"{SolutionFile} not found.");

        return Path.Combine([root, .. parts]);
    }
}
