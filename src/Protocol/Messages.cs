using System.Text.Json.Serialization;

namespace Wizard.Protocol;

/// <summary>
/// The params of <see cref="Methods.Initialize"/>: the project, and what Wizard can do.
/// </summary>
/// <param name="ProtocolVersion">The protocol version of Wizard.</param>
/// <param name="ProjectPath">The full path of the project that the engine opens, or null.</param>
/// <param name="Frames">The ways that Wizard can receive frames, or null.</param>
public sealed record InitializeParams(int ProtocolVersion, string? ProjectPath = null, FramesOffer? Frames = null);

/// <summary>
/// The ways that Wizard can receive frames. The engine picks one in <see cref="EngineCapabilities.Frames"/>.
/// </summary>
/// <param name="Transports">The transports, for example <see cref="FrameTransports.Pixels"/>.</param>
/// <param name="Pipe">The name of the pipe for <see cref="FrameTransports.Pixels"/>.</param>
public sealed record FramesOffer(IReadOnlyList<string> Transports, string? Pipe = null);

/// <summary>
/// The result of <see cref="Methods.Initialize"/>: what the engine can do.
/// </summary>
/// <param name="ProtocolVersion">The protocol version of the engine. It must be the version of Wizard.</param>
/// <param name="Capabilities">What the engine can do.</param>
public sealed record InitializeResult(int ProtocolVersion, EngineCapabilities Capabilities);

/// <summary>
/// What an engine can do. The editor turns on a feature only when the engine has its capability.
/// </summary>
/// <param name="Frames">The frame transport that the engine uses, or null when it sends no frames.</param>
public sealed record EngineCapabilities(FramesCapability? Frames = null);

/// <summary>
/// The frame transport that the engine picked from <see cref="FramesOffer.Transports"/>.
/// </summary>
/// <param name="Transport">The transport, for example <see cref="FrameTransports.Pixels"/>.</param>
public sealed record FramesCapability(string Transport);

/// <summary>
/// The params of <see cref="Methods.Log"/>: one line of the engine log.
/// </summary>
/// <param name="Level">How important the line is.</param>
/// <param name="Message">The text of the line.</param>
public sealed record LogParams(LogLevel Level, string Message);

/// <summary>
/// How important a log line is.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<LogLevel>))]
public enum LogLevel
{
    /// <summary>
    /// Details for a person who finds a problem.
    /// </summary>
    [JsonStringEnumMemberName("debug")]
    Debug,

    /// <summary>
    /// Normal information.
    /// </summary>
    [JsonStringEnumMemberName("info")]
    Info,

    /// <summary>
    /// A problem that does not stop the engine.
    /// </summary>
    [JsonStringEnumMemberName("warning")]
    Warning,

    /// <summary>
    /// A problem that stops an operation.
    /// </summary>
    [JsonStringEnumMemberName("error")]
    Error,
}
