namespace Wizard.Protocol;

/// <summary>
/// The ways that an engine can send frames to Wizard.
/// </summary>
public static class FrameTransports
{
    /// <summary>
    /// Frames as pixels on a named pipe. See <see cref="PixelFrames"/> for the format.
    /// </summary>
    public const string Pixels = "pixels";
}

/// <summary>
/// The format of the <see cref="FrameTransports.Pixels"/> transport: a header, then RGBA pixels, for each frame.
/// </summary>
public static class PixelFrames
{
    /// <summary>
    /// The size of the header: the width and the height, little-endian 32-bit integers.
    /// </summary>
    public const int HeaderSize = 8;

    /// <summary>
    /// The size of one pixel: RGBA, 8 bits a channel.
    /// </summary>
    public const int BytesPerPixel = 4;

    /// <summary>
    /// The largest frame: 7680 x 4320 pixels.
    /// </summary>
    public const int MaxPixels = 7680 * 4320;
}
