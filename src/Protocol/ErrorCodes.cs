namespace Wizard.Protocol;

/// <summary>
/// The JSON-RPC 2.0 error codes that the protocol uses.
/// </summary>
public static class ErrorCodes
{
    /// <summary>
    /// The receiver does not know the method. Each request that the receiver does not know gets this error.
    /// </summary>
    public const int MethodNotFound = -32601;
}
