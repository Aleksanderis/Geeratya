using Geeratya.Core.Keymap;
using Geeratya.Tui.Rendering;

namespace Geeratya.Tui.Tests.Rendering;

[Trait("Os", "Independent")]
public class WhichKeyOverlaySnapshotTests
{
    private static readonly KeymapTable _keymap = DefaultKeymap.Load();

    [Theory]
    [InlineData("Space", "popup-space-120x36.txt")]
    [InlineData("Space i", "popup-space-i-120x36.txt")]
    public void GivenKeysPending_WhenBuilding_ThenTheFrameMatchesTheSnapshot(string keys, string name)
    {
        var state = WhichKeyOverlayTests.Opened(keys);
        var actual = string.Join('\n', FrameBuilder.Build(state, 120, 36, _keymap));
        var expected = SnapshotFile.Expect(name, actual + "\n");

        Assert.Equal(expected.TrimEnd(), actual.TrimEnd());
    }
}
