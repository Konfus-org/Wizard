using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using Wizard.Protocol;

namespace Wizard.Samples.ReferenceEngine;

/// <summary>
/// An engine that follows protocol v1: it does the handshake, writes its log as notifications, and sends a moving test
/// picture on the pixel pipe.
/// </summary>
internal static class Program
{
    private const int Width = 640;
    private const int Height = 360;
    private const int SquareSize = 40;
    private static readonly TimeSpan _frameTime = TimeSpan.FromMilliseconds(16);
    private static readonly SemaphoreSlim _sending = new(1, 1);
    private static readonly TaskCompletionSource _stopFrames = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static Task _frames = Task.CompletedTask;

    /// <summary>
    /// Runs until Wizard sends <c>exit</c> or closes the input.
    /// </summary>
    /// <returns>The exit code: 0.</returns>
    public static async Task<int> Main()
    {
        // The protocol is UTF-8 without a byte order mark, on both sides.
        UTF8Encoding utf8 = new(encoderShouldEmitUTF8Identifier: false);
        Console.InputEncoding = utf8;
        Console.OutputEncoding = utf8;

        // Console.In reads in the caller's thread, so the loop runs on its own thread.
        await Task.Run(ReadMessagesAsync);
        _stopFrames.TrySetResult();
        await _frames;
        return 0;
    }

    /// <summary>
    /// Reads one message on each line of the input, until <c>exit</c> or the end of the input.
    /// </summary>
    private static async Task ReadMessagesAsync()
    {
        while (await Console.In.ReadLineAsync() is { } line)
        {
            JsonRpcMessage? message;
            try
            {
                message = JsonSerializer.Deserialize(line, ProtocolJsonContext.Default.JsonRpcMessage);
            }
            catch (JsonException)
            {
                await LogAsync(LogLevel.Warning, $"Not a JSON-RPC message: {line}");
                continue;
            }

            switch (message)
            {
                case { Method: Methods.Initialize, Id: { } id }:
                    await InitializeAsync(id, message.Params);
                    break;
                case { Method: Methods.Initialized }:
                    await LogAsync(LogLevel.Info, "Reference Engine runs.");
                    break;
                case { Method: Methods.Shutdown, Id: { } id }:
                    _stopFrames.TrySetResult();
                    await _frames;
                    await LogAsync(LogLevel.Info, "Reference Engine shut down.");
                    await SendAsync(new JsonRpcMessage { Id = id, Result = JsonElement.Parse("{}") });
                    break;
                case { Method: Methods.Exit }:
                    return;
                case { Method: { } method, Id: { } id }:
                    // Each request that the engine does not know gets an error.
                    JsonRpcError error = new(ErrorCodes.MethodNotFound, $"Reference Engine has no method {method}.");
                    await SendAsync(new JsonRpcMessage { Id = id, Error = error });
                    break;
                default:
                    // A notification that the engine does not know, or a response.
                    break;
            }
        }
    }

    private static async Task InitializeAsync(JsonElement id, JsonElement? parameters)
    {
        InitializeParams? offer = parameters?.Deserialize(ProtocolJsonContext.Default.InitializeParams);
        string? pipe =
            offer?.Frames is { } frames && frames.Transports.Contains(FrameTransports.Pixels) ? frames.Pipe : null;
        InitializeResult result = new(
            ProtocolVersion.Current,
            new EngineCapabilities(pipe is null ? null : new FramesCapability(FrameTransports.Pixels))
        );
        await SendAsync(
            new JsonRpcMessage
            {
                Id = id,
                Result = JsonSerializer.SerializeToElement(result, ProtocolJsonContext.Default.InitializeResult),
            }
        );
        await LogAsync(LogLevel.Info, $"Project: {offer?.ProjectPath ?? "none"}.");
        if (pipe is not null)
            _frames = Task.Run(() => SendFramesAsync(pipe));
    }

    /// <summary>
    /// Connects to the pixel pipe of Wizard, and sends a picture each frame until the engine shuts down.
    /// </summary>
    private static async Task SendFramesAsync(string pipe)
    {
        Task stop = _stopFrames.Task;
        byte[] frame = new byte[PixelFrames.HeaderSize + (Width * Height * PixelFrames.BytesPerPixel)];
        BinaryPrimitives.WriteInt32LittleEndian(frame, Width);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), Height);
        DrawRamp(frame.AsSpan(PixelFrames.HeaderSize));
        try
        {
            await using NamedPipeClientStream stream = new(".", pipe, PipeDirection.Out, PipeOptions.Asynchronous);
            await stream.ConnectAsync(1000);
            await LogAsync(LogLevel.Info, "Connected to the pixel pipe.");
            // A steady rate: the timer does not add the time of the draw and the write to each frame.
            using PeriodicTimer timer = new(_frameTime);
            for (int time = 0; !stop.IsCompleted; time++)
            {
                DrawSquares(frame.AsSpan(PixelFrames.HeaderSize), time);
                await stream.WriteAsync(frame);
                if (time % 300 == 0)
                    await LogAsync(LogLevel.Debug, $"Sent {time} frames.");
                await timer.WaitForNextTickAsync();
            }
        }
        catch (Exception ex) when (ex is IOException or TimeoutException)
        {
            await LogAsync(LogLevel.Warning, $"The pixel pipe closed: {ex.Message}");
        }
    }

    private static Task LogAsync(LogLevel level, string message) =>
        SendAsync(
            new JsonRpcMessage
            {
                Method = Methods.Log,
                Params = JsonSerializer.SerializeToElement(
                    new LogParams(level, message),
                    ProtocolJsonContext.Default.LogParams
                ),
            }
        );

    /// <summary>
    /// Writes one message on one line. The frame thread and the message thread both write, so one writes at a time.
    /// </summary>
    private static async Task SendAsync(JsonRpcMessage message)
    {
        string line = JsonSerializer.Serialize(message, ProtocolJsonContext.Default.JsonRpcMessage);
        await _sending.WaitAsync();
        try
        {
            await Console.Out.WriteLineAsync(line);
        }
        finally
        {
            _sending.Release();
        }
    }

    /// <summary>
    /// Draws the parts of the picture that do not move: the red and green ramp, and the alpha. Call it one time.
    /// </summary>
    private static void DrawRamp(Span<byte> pixels)
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                int i = ((y * Width) + x) * PixelFrames.BytesPerPixel;
                pixels[i] = (byte)(x * 255 / Width);
                pixels[i + 1] = (byte)(y * 255 / Height);
                pixels[i + 3] = 255;
            }
        }
    }

    /// <summary>
    /// Draws the squares that move, in the blue channel. The other channels do not change.
    /// </summary>
    private static void DrawSquares(Span<byte> pixels, int time)
    {
        for (int y = 0; y < Height; y++)
        {
            int row = y / SquareSize;
            for (int x = 0; x < Width; x++)
            {
                bool light = ((((x + (time * 2)) / SquareSize) + row) % 2) == 0;
                pixels[(((y * Width) + x) * PixelFrames.BytesPerPixel) + 2] = light ? (byte)200 : (byte)40;
            }
        }
    }
}
