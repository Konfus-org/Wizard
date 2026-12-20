using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wizard.Protocol;

/// <summary>
/// One JSON-RPC 2.0 message: a request, a notification or a response. Each message is one line of JSON.
/// </summary>
/// <remarks>
/// A request has <see cref="Id"/> and <see cref="Method"/>. A notification has only <see cref="Method"/>. A response
/// has <see cref="Id"/> and <see cref="Result"/> or <see cref="Error"/>.
/// </remarks>
public sealed record JsonRpcMessage
{
    /// <summary>
    /// Gets the JSON-RPC version, which is always <c>2.0</c>.
    /// </summary>
    [JsonPropertyName("jsonrpc")]
    public string JsonRpc { get; init; } = "2.0";

    /// <summary>
    /// Gets the ID that connects a response to its request: a number or a text. Null for a notification.
    /// </summary>
    public JsonElement? Id { get; init; }

    /// <summary>
    /// Gets the name of the method, for a request or a notification.
    /// </summary>
    public string? Method { get; init; }

    /// <summary>
    /// Gets the params of a request or a notification.
    /// </summary>
    public JsonElement? Params { get; init; }

    /// <summary>
    /// Gets the result of a response that did not fail. A method without a result returns an empty object.
    /// </summary>
    public JsonElement? Result { get; init; }

    /// <summary>
    /// Gets the error of a response that failed.
    /// </summary>
    public JsonRpcError? Error { get; init; }
}

/// <summary>
/// The error of a JSON-RPC response.
/// </summary>
/// <param name="Code">The error code, for example <see cref="ErrorCodes.MethodNotFound"/>.</param>
/// <param name="Message">A short text about the error.</param>
public sealed record JsonRpcError(int Code, string Message);
