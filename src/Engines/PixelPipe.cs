using System.Buffers.Binary;
using System.IO.Pipes;
using Wizard.Protocol;

namespace Wizard.Engines;

/// <summary>
/// Receives frames from an engine on a named pipe: the <see cref="FrameTransports.Pixels"/> transport.
/// </summary>
internal sealed class PixelPipe : IAsyncDisposable
{
    /// <summary>
    /// The buffer of the pipe. A frame of 1280 x 720 is about 3.7 MB, so a small buffer makes many reads a frame.
    /// </summary>
    private const int BufferSize = 4 * 1024 * 1024;

    private readonly NamedPipeServerStream _pipe;
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _reading;

    /// <summary>
    /// Makes the pipe, and starts to wait for the engine.
    /// </summary>
    /// <param name="onFrameAsync">Gets each frame. The next frame is read after the returned task completes.</param>
    /// <param name="onProtocolError">Gets a text when the engine sends a frame that is not correct.</param>
    public PixelPipe(Func<Frame, CancellationToken, ValueTask> onFrameAsync, Action<string> onProtocolError)
    {
        _pipe = new NamedPipeServerStream(
            Name,
            PipeDirection.In,
            maxNumberOfServerInstances: 1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            inBufferSize: BufferSize,
            outBufferSize: 0
        );
        _reading = ReadAsync(onFrameAsync, onProtocolError, _stopping.Token);
    }

    /// <summary>
    /// Gets the name of the pipe. It is short: on Linux and macOS it becomes a socket path, which has a small limit.
    /// </summary>
    public string Name { get; } = $"wizard-{Guid.NewGuid():N}"[..24];

    /// <summary>
    /// Stops to read, and closes the pipe.
    /// </summary>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        try
        {
            await _reading.ConfigureAwait(false);
        }
        finally
        {
            await _pipe.DisposeAsync().ConfigureAwait(false);
            _stopping.Dispose();
        }
    }

    private async Task ReadAsync(
        Func<Frame, CancellationToken, ValueTask> onFrameAsync,
        Action<string> onProtocolError,
        CancellationToken stopping
    )
    {
        byte[] header = new byte[PixelFrames.HeaderSize];
        byte[] pixels = [];
        try
        {
            await _pipe.WaitForConnectionAsync(stopping).ConfigureAwait(false);
            while (true)
            {
                await _pipe.ReadExactlyAsync(header, stopping).ConfigureAwait(false);
                int width = BinaryPrimitives.ReadInt32LittleEndian(header);
                int height = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(sizeof(int)));
                if (width <= 0 || height <= 0 || (long)width * height > PixelFrames.MaxPixels)
                {
                    // Without a correct size, the start of the next frame is not known.
                    onProtocolError($"The engine sent a frame of {width} x {height}. Wizard stops to read frames.");
                    return;
                }

                int size = width * height * PixelFrames.BytesPerPixel;
                if (pixels.Length < size)
                    pixels = new byte[size];
                await _pipe.ReadExactlyAsync(pixels.AsMemory(0, size), stopping).ConfigureAwait(false);
                await onFrameAsync(new Frame(pixels.AsMemory(0, size), width, height), stopping).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException)
        {
            // Wizard stops the engine, or the engine closed the pipe.
        }
    }
}
