namespace Wizard.Engines;

/// <summary>
/// One picture from the engine: RGBA, 8 bits a channel, top row first, without padding between the rows.
/// </summary>
/// <param name="Pixels">The pixels. They are valid only until the frame sink returns: copy them to keep them.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
public readonly record struct Frame(ReadOnlyMemory<byte> Pixels, int Width, int Height);
