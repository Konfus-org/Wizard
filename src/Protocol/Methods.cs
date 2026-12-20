namespace Wizard.Protocol;

/// <summary>
/// The names of the JSON-RPC methods and notifications of the protocol.
/// </summary>
public static class Methods
{
    /// <summary>
    /// Request from Wizard, which is always first. The params are <see cref="InitializeParams"/>, and the result is
    /// <see cref="InitializeResult"/>.
    /// </summary>
    public const string Initialize = "initialize";

    /// <summary>
    /// Notification from Wizard after the initialize result. The engine can send other messages after it.
    /// </summary>
    public const string Initialized = "initialized";

    /// <summary>
    /// Request from Wizard: the engine saves what it must save. The result is an empty object.
    /// </summary>
    public const string Shutdown = "shutdown";

    /// <summary>
    /// Notification from Wizard after the shutdown result: the engine exits.
    /// </summary>
    public const string Exit = "exit";

    /// <summary>
    /// Notification from the engine: one line of its log. The params are <see cref="LogParams"/>.
    /// </summary>
    public const string Log = "log";
}
