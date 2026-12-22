using Geeratya.Platform.Secrets;

namespace Geeratya.Platform.Tests.Secrets;

/// <summary>The real libsecret calls, with a throwaway account and a dummy value that are removed afterwards.</summary>
[Trait("Os", "Platform")]
public class NativeLibSecretTests
{
    private const string Value = "dummy-value-žą";

    [KeyringFact]
    public async Task GivenAThrowawayKey_WhenStoringReadingAndDeleting_ThenTheKeyringAnswers()
    {
        var store = new LinuxSecretStore(new NativeLibSecret());
        var key = $"geeratya-test-{Guid.NewGuid():N}";

        try
        {
            Assert.Null(await store.GetAsync(key, CancellationToken.None));
            Assert.True(await store.SetAsync(key, "first", CancellationToken.None));
            Assert.True(await store.SetAsync(key, Value, CancellationToken.None));
            Assert.Equal(Value, await store.GetAsync(key, CancellationToken.None));
        }
        finally
        {
            await store.DeleteAsync(key, CancellationToken.None);
        }

        Assert.Null(await store.GetAsync(key, CancellationToken.None));
    }
}
