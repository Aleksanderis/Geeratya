using Geeratya.App.Tokens;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Secrets;

namespace Geeratya.App.Tests.Tokens;

[Trait("Os", "Platform")]
public sealed class TokenFileTests : IDisposable
{
    private const string Token = "hunter2-secret";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"geeratya-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_directory, TokenFile.FileName);

    [Fact]
    public async Task GivenTwoProfiles_WhenSavingAndReopening_ThenEachTokenIsFound()
    {
        var file = Create();
        await file.SetAsync("site|one", Token, CancellationToken.None);
        await file.SetAsync("site|two", "second", CancellationToken.None);

        var reopened = Create();

        Assert.Equal(Token, await reopened.GetAsync("site|one", CancellationToken.None));
        Assert.Equal("second", await reopened.GetAsync("site|two", CancellationToken.None));
        Assert.Null(await reopened.GetAsync("site|three", CancellationToken.None));
        Assert.Equal([FilePath], Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task GivenNothingSaved_WhenReadingAndDeleting_ThenNothingIsCreated()
    {
        var file = Create();

        Assert.Null(await file.GetAsync("key", CancellationToken.None));
        await file.DeleteAsync("key", CancellationToken.None);

        Assert.False(Directory.Exists(_directory));
    }

    [Fact]
    public async Task GivenTheLastToken_WhenDeleted_ThenTheFileIsGone()
    {
        var file = Create();
        await file.SetAsync("one", Token, CancellationToken.None);
        await file.SetAsync("two", "second", CancellationToken.None);

        await file.DeleteAsync("one", CancellationToken.None);
        var kept = File.ReadAllText(FilePath);
        await file.DeleteAsync("two", CancellationToken.None);

        Assert.DoesNotContain(Token, kept, StringComparison.Ordinal);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task GivenAUnixSystem_WhenSaving_ThenOnlyTheUserCanReadTheFile()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var file = Create();

        await file.SetAsync("one", Token, CancellationToken.None);
        await file.SetAsync("two", "second", CancellationToken.None);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
    }

    [Fact]
    public async Task GivenWindows_WhenUsing_ThenNotOfferedAndNothingIsWritten()
    {
        var file = new TokenFile(_directory, OperatingSystemKind.Windows);

        var saved = await file.SetAsync("key", Token, CancellationToken.None);

        Assert.False(file.IsAvailable);
        Assert.False(saved);
        Assert.Null(await file.GetAsync("key", CancellationToken.None));
        Assert.False(Directory.Exists(_directory));
    }

    [Fact]
    public async Task GivenADamagedFile_WhenReading_ThenFailsWithoutItsContentAndSavingRewritesIt()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(FilePath, $$"""{"key": "{{Token}}" """);
        var file = Create();

        var exception = await Assert.ThrowsAsync<TokenFileException>(
            () => file.GetAsync("key", CancellationToken.None));
        await file.SetAsync("key", "new-token", CancellationToken.None);

        Assert.DoesNotContain(Token, exception.Message, StringComparison.Ordinal);
        Assert.Equal("new-token", await file.GetAsync("key", CancellationToken.None));
    }

    [Fact]
    public async Task GivenAFolderThatCannotBeMade_WhenSaving_ThenFailsAsATokenFileError()
    {
        Directory.CreateDirectory(_directory);
        var blocked = Path.Combine(_directory, "taken");
        File.WriteAllText(blocked, string.Empty);
        var file = new TokenFile(blocked, OperatingSystemKind.Linux);

        var exception = await Assert.ThrowsAsync<TokenFileException>(
            () => file.SetAsync("key", Token, CancellationToken.None));

        Assert.DoesNotContain(Token, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GivenAFileThatCannotBeRead_WhenSaving_ThenFailsAndTheOtherTokensStay()
    {
        // Permissions cannot be taken away on Windows, nor from root.
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            return;
        }

        var file = Create();
        await file.SetAsync("one", Token, CancellationToken.None);
        File.SetUnixFileMode(FilePath, UnixFileMode.None);

        await Assert.ThrowsAsync<TokenFileException>(() => file.SetAsync("two", "second", CancellationToken.None));
        File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        Assert.Equal(Token, await file.GetAsync("one", CancellationToken.None));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenALeftOverTemporaryFile_WhenSavingOrDeleting_ThenItIsRemoved(bool delete)
    {
        var file = Create();
        await file.SetAsync("one", Token, CancellationToken.None);
        var stray = $"{FilePath}.1.abc.tmp";
        File.WriteAllText(stray, Token);

        if (delete)
        {
            await file.DeleteAsync("one", CancellationToken.None);
        }
        else
        {
            await file.SetAsync("two", "second", CancellationToken.None);
        }

        Assert.False(File.Exists(stray));
    }

    private TokenFile Create()
    {
        return new TokenFile(_directory, OperatingSystemKind.Linux);
    }
}
