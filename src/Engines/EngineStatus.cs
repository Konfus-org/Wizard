namespace Wizard.Engines;

/// <summary>
/// Where an engine is in its life, with a short text for the user.
/// </summary>
/// <param name="State">Where the engine is in its life.</param>
/// <param name="Message">The text, for example why the engine stopped.</param>
public readonly record struct EngineStatus(EngineState State, string Message);

/// <summary>
/// Where an engine is in its life.
/// </summary>
public enum EngineState
{
    /// <summary>
    /// The engine does not run: it did not start, or it stopped.
    /// </summary>
    Stopped,

    /// <summary>
    /// The engine process runs, and Wizard waits for the handshake.
    /// </summary>
    Starting,

    /// <summary>
    /// The handshake is complete. Wizard and the engine can send messages.
    /// </summary>
    Running,

    /// <summary>
    /// Wizard asked the engine to shut down, and waits for it to exit.
    /// </summary>
    Stopping,
}
