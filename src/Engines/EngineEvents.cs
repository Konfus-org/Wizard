using System.Text.Json;
using Wizard.Protocol;

namespace Wizard.Engines;

/// <summary>
/// One line of the engine log, or a protocol error that Wizard found.
/// </summary>
/// <param name="Level">How important the line is.</param>
/// <param name="Message">The text of the line.</param>
/// <param name="IsProtocolError">True when Wizard wrote the line because the engine broke the protocol.</param>
public sealed record EngineLogLine(LogLevel Level, string Message, bool IsProtocolError = false);

/// <summary>
/// A notification from an engine.
/// </summary>
/// <param name="Method">The method.</param>
/// <param name="Params">The params, or null.</param>
public sealed record EngineNotification(string Method, JsonElement? Params);

/// <summary>
/// What happened when Wizard stopped an engine.
/// </summary>
/// <param name="AnsweredShutdown">True when the engine answered the shutdown request in time.</param>
/// <param name="Killed">True when the engine did not exit in time, and Wizard killed it.</param>
/// <param name="ExitCode">The exit code, or null when the engine did not run.</param>
public sealed record EngineStopResult(bool AnsweredShutdown, bool Killed, int? ExitCode);
