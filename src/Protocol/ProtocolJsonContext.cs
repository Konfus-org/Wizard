using System.Text.Json.Serialization;

namespace Wizard.Protocol;

/// <summary>
/// Reads and writes the protocol messages as JSON: camelCase names, no null values, and an error for a missing field.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true
)]
[JsonSerializable(typeof(JsonRpcMessage))]
[JsonSerializable(typeof(InitializeParams))]
[JsonSerializable(typeof(InitializeResult))]
[JsonSerializable(typeof(LogParams))]
[JsonSerializable(typeof(long))]
public sealed partial class ProtocolJsonContext : JsonSerializerContext;
