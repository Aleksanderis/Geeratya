using System.Text.Json.Serialization;

namespace Geeratya.App.Tokens;

/// <summary>The token file: tokens by credential key.</summary>
[JsonSerializable(typeof(Dictionary<string, string>))]
public sealed partial class TokenFileJsonContext : JsonSerializerContext;
