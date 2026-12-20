using System.Text.Json;
using Wizard.Engines;
using Wizard.Protocol;

namespace Wizard.Conformance;

/// <summary>
/// Starts an engine as Wizard does, and checks each rule of the protocol that a test can see.
/// </summary>
internal static class Program
{
    private const string UnknownMethod = "wizard/conformance/unknown";
    private static readonly TimeSpan _frameTimeout = TimeSpan.FromSeconds(5);
    private static int _failures;

    /// <summary>
    /// Runs the checks.
    /// </summary>
    /// <param name="args"><c>&lt;engine.json&gt;</c>, then <c>--project &lt;path&gt;</c> if the engine needs one.</param>
    /// <returns>0 when each check passes, 1 when a check fails, 2 when the command line is not correct.</returns>
    public static async Task<int> Main(string[] args)
    {
        if (args.Length is not (1 or 3) || (args.Length == 3 && args[1] != "--project"))
        {
            await Console.Error.WriteLineAsync("Usage: wizard-conformance <engine.json> [--project <path>]");
            return 2;
        }

        EngineManifest manifest;
        try
        {
            manifest = EngineManifest.Load(args[0]);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            Check(false, "The manifest loads", ex.Message);
            return 1;
        }

        Check(true, "The manifest loads", manifest.Name);
        await using EngineSession session = new(manifest);
        int protocolErrors = 0;
        TaskCompletionSource<string> frameSize = new(TaskCreationOptions.RunContinuationsAsynchronously);
        session.LogReceived += (_, line) =>
        {
            Console.WriteLine($"LOG   {line.Level}: {line.Message}");
            if (line.IsProtocolError)
                Interlocked.Increment(ref protocolErrors);
        };
        session.FrameSink = (frame, _) =>
        {
            frameSize.TrySetResult($"{frame.Width} x {frame.Height}");
            return ValueTask.CompletedTask;
        };

        try
        {
            await session.StartAsync(args.Length == 3 ? Path.GetFullPath(args[2]) : null);
            Check(true, "The engine completes the initialize handshake");
        }
        catch (EngineStartException ex)
        {
            Check(false, "The engine completes the initialize handshake", ex.Message);
            return 1;
        }

        await CheckUnknownMethodAsync(session);
        await CheckFramesAsync(session, frameSize.Task);

        EngineStopResult stop = await session.StopAsync();
        Check(stop.AnsweredShutdown, "The engine answers shutdown in 3 s");
        Check(!stop.Killed, "The engine exits after exit in 3 s", stop.Killed ? "Wizard killed it." : null);
        Check(stop.ExitCode == 0, "The engine exits with code 0", $"Exit code {stop.ExitCode}.");
        Check(Volatile.Read(ref protocolErrors) == 0, "The engine sends only correct messages and frames");

        Console.WriteLine(_failures == 0 ? "The engine follows protocol v1." : $"{_failures} checks failed.");
        return _failures == 0 ? 0 : 1;
    }

    private static async Task CheckUnknownMethodAsync(EngineSession session)
    {
        const string Name = "The engine answers an unknown request with error -32601";
        try
        {
            await session.RequestAsync(UnknownMethod, null).WaitAsync(TimeSpan.FromSeconds(3));
            Check(false, Name, "It answered with a result.");
        }
        catch (EngineRequestException ex)
        {
            Check(ex.Code == ErrorCodes.MethodNotFound, Name, $"Code {ex.Code}.");
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            Check(false, Name, ex.Message);
        }
    }

    private static async Task CheckFramesAsync(EngineSession session, Task<string> frameSize)
    {
        string? transport = session.Capabilities.Frames?.Transport;
        if (transport is null)
        {
            Console.WriteLine("SKIP  The engine sends no frames.");
            return;
        }

        if (!Check(transport == FrameTransports.Pixels, "The engine picks an offered frame transport", transport))
            return;
        try
        {
            Check(true, "The engine sends a frame in 5 s", await frameSize.WaitAsync(_frameTimeout));
        }
        catch (TimeoutException)
        {
            Check(false, "The engine sends a frame in 5 s");
        }
    }

    private static bool Check(bool passed, string rule, string? detail = null)
    {
        if (!passed)
            _failures++;
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")}  {rule}{(detail is null ? "" : $": {detail}")}");
        return passed;
    }
}
