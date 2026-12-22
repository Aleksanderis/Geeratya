using System.Text.Json;
using Geeratya.Core.Storage;
using Geeratya.Platform.Directories;
using Geeratya.Platform.Files;
using Geeratya.Platform.Secrets;

namespace Geeratya.App.Tokens;

/// <summary>
/// The fallback for a system whose secret store cannot be used: <c>tokens.json</c> in the state folder (kept out of the
/// configuration folder, which people sync), not encrypted, readable only by the user (0600) and written atomically.
/// Offered on Linux and macOS; Windows has Credential Manager and no branch here. It is only written when the user asked
/// for it.
/// </summary>
public sealed class TokenFile : ISecretStore
{
    public const string FileName = "tokens.json";

    private readonly string _directory;
    private readonly string _path;
    private readonly PrivateFiles _files;
    private readonly AtomicFile _file = new();
    private readonly Lock _lock = new();

    public TokenFile(string stateDirectory, OperatingSystemKind operatingSystem)
    {
        _directory = stateDirectory;
        _path = Path.Combine(stateDirectory, FileName);
        _files = new PrivateFiles(operatingSystem);
        IsAvailable = operatingSystem != OperatingSystemKind.Windows;
    }

    public bool IsAvailable { get; }

    public string UnavailableReason => "a token file is not offered on Windows";

    public Task<string?> GetAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            return Task.FromResult(IsAvailable ? Load().GetValueOrDefault(key) : null);
        }
    }

    public Task<bool> SetAsync(string key, string secret, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!IsAvailable)
        {
            return Task.FromResult(false);
        }

        lock (_lock)
        {
            var tokens = LoadOrEmpty();

            tokens[key] = secret;
            Save(tokens);
        }

        return Task.FromResult(true);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        lock (_lock)
        {
            if (!IsAvailable)
            {
                return Task.CompletedTask;
            }

            // A killed write leaves tokens in its temporary file.
            AtomicFile.DeleteStrayTemporaries(_path);

            if (!File.Exists(_path))
            {
                return Task.CompletedTask;
            }

            var tokens = Load();

            if (tokens.Remove(key))
            {
                Save(tokens);
            }
        }

        return Task.CompletedTask;
    }

    private Dictionary<string, string> Load()
    {
        try
        {
            return Parse();
        }
        catch (JsonException)
        {
            // The parser's message may quote the content, so it is not passed on.
            var message = $"{_path} is damaged; paste the token again to rewrite it.";

            throw new TokenFileException(message, isDamaged: true);
        }
    }

    // A damaged file holds no usable token any more, so saving one replaces it. A file that only cannot be read still
    // holds the others, so that fails.
    private Dictionary<string, string> LoadOrEmpty()
    {
        try
        {
            return Parse();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private Dictionary<string, string> Parse()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return [];
            }

            var text = AtomicFile.ReadAllText(_path);

            return JsonSerializer.Deserialize(text, TokenFileJsonContext.Default.DictionaryStringString) ?? [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new TokenFileException($"{_path} cannot be read: {exception.Message}");
        }
    }

    private void Save(Dictionary<string, string> tokens)
    {
        try
        {
            AtomicFile.DeleteStrayTemporaries(_path);

            if (tokens.Count == 0)
            {
                File.Delete(_path);

                return;
            }

            _files.CreateDirectory(_directory);

            var text = JsonSerializer.Serialize(tokens, TokenFileJsonContext.Default.DictionaryStringString);

            // Restricted while still empty, before the tokens are written.
            _file.WriteAllText(_path, text, _files.RestrictFile);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new TokenFileException($"{_path} cannot be written: {exception.Message}");
        }
    }
}
