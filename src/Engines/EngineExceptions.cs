using System.Diagnostics.CodeAnalysis;

namespace Wizard.Engines;

/// <summary>
/// The engine answered a request with an error.
/// </summary>
/// <param name="code">The JSON-RPC error code.</param>
/// <param name="message">The text of the error.</param>
[SuppressMessage("Design", "CA1032", Justification = "Only an error response makes it, so it always has a code.")]
public sealed class EngineRequestException(int code, string message) : Exception(message)
{
    /// <summary>
    /// Gets the JSON-RPC error code, for example <see cref="Protocol.ErrorCodes.MethodNotFound"/>.
    /// </summary>
    public int Code { get; } = code;
}

/// <summary>
/// The engine did not start, or did not complete the handshake.
/// </summary>
/// <param name="message">Why the engine did not start.</param>
/// <param name="innerException">The cause.</param>
[SuppressMessage("Design", "CA1032", Justification = "It always has a cause.")]
public sealed class EngineStartException(string message, Exception innerException) : Exception(message, innerException);
