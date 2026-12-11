using System.Text.Json.Serialization;

namespace Geeratya.Jira.Edit;

/// <summary>Source-generated JSON metadata of the edit client. Unknown properties are ignored.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EditWire.Meta))]
[JsonSerializable(typeof(EditWire.MoveStarted))]
[JsonSerializable(typeof(EditWire.MoveTask))]
internal sealed partial class EditJsonContext : JsonSerializerContext;
