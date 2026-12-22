using Geeratya.Core.Keymap;
using Geeratya.Core.State;

namespace Geeratya.Core.Tests.Keymap;

[Trait("Os", "Platform")]
public sealed class UserKeymapStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"geeratya-keymap-{Guid.NewGuid():N}");

    public UserKeymapStoreTests()
    {
        Directory.CreateDirectory(_directory);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void GivenStoreWithoutFile_WhenLoading_ThenDefaults()
    {
        var defaults = DefaultKeymap.Load().Bindings;

        var result = new UserKeymapStore(_directory).Load(defaults);

        Assert.Equal(defaults, result.Bindings);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public void GivenFileOnDisk_WhenLoadingAndReloadingAfterEdit_ThenReducerFollowsTheFile()
    {
        var defaults = DefaultKeymap.Load();
        var table = DefaultKeymap.Load();
        var reducer = new AppReducer(table);
        var store = new UserKeymapStore(_directory);
        var path = Path.Combine(_directory, UserKeymapStore.FileName);

        File.WriteAllText(path, """{ "bindings": [ { "mode": "normal", "keys": "Ctrl-j", "action": "help.toggle" } ] }""");
        table.Replace(store.Load(defaults.Bindings).Bindings);

        var first = reducer.Reduce(AppState.Initial, new KeyPressed("Ctrl-j"));

        Assert.Equal(InputMode.Help, first.State.Mode);

        File.WriteAllText(path, "{}");
        table.Replace(store.Load(defaults.Bindings).Bindings);

        var second = reducer.Reduce(AppState.Initial, new KeyPressed("Ctrl-j"));

        Assert.Equal(InputMode.Normal, second.State.Mode);
    }
}
