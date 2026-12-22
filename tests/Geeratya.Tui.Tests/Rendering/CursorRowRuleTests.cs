using System.Text.RegularExpressions;

namespace Geeratya.Tui.Tests.Rendering;

[Trait("Os", "Independent")]
public class CursorRowRuleTests
{
    private static readonly Regex _mark = new(@"^[│|]?\s?>\S?\s?\S", RegexOptions.Compiled);

    [Fact]
    public void GivenEverySnapshot_WhenReadingItsLines_ThenNoRowStartsWithACursorMarkExceptTheInputPrompts()
    {
        var files = SnapshotFile.ReadAll()
            .Where(file => !file.Name.Contains("jump", StringComparison.Ordinal)
                && !file.Name.Contains("picker", StringComparison.Ordinal)
                && !file.Name.Contains("prompt", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(files);

        var offenders = files
            .SelectMany(file => file.Text.ReplaceLineEndings("\n").Split('\n').Select(line => (file.Name, line)))
            .Where(entry => _mark.IsMatch(entry.line))
            .Select(entry => $"{entry.Name}: {entry.line}")
            .ToList();

        Assert.Empty(offenders);
    }
}
