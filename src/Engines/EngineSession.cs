using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Wizard.Protocol;

namespace Wizard.Engines;

/// <summary>
/// One engine in Wizard, and its runs: it starts the engine, does the handshake, carries the messages and stops it.
/// </summary>
/// <remarks>
/// The events come on any thread, in order. A handler must not wait for another thread: post the work to it.
/// </remarks>
/// <param name="manifest">The engine.</param>
[SuppressMessage("Design", "CA1003", Justification = "EventHandler<T> needs no EventArgs, and a record is shorter.")]
public sealed class EngineSession(EngineManifest manifest) : IAsyncDisposable
{
    private static readonly TimeSpan _handshakeTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(3);

    private readonly Lock _lock = new();
    private EngineProcess? _process;
    private JsonRpcConnection? _rpc;
    private Task _ended = Task.CompletedTask;

    /// <summary>
    /// Occurs when <see cref="Status"/> changes.
    /// </summary>
    public event EventHandler<EngineStatus>? StatusChanged;

    /// <summary>
    /// Occurs for each line of the engine log, and for each protocol error of the engine.
    /// </summary>
    public event EventHandler<EngineLogLine>? LogReceived;

    /// <summary>
    /// Occurs for each notification that the session does not handle itself. An editor feature can handle it.
    /// </summary>
    public event EventHandler<EngineNotification>? NotificationReceived;

    /// <summary>
    /// Gets how Wizard names and starts the engine.
    /// </summary>
    public EngineManifest Manifest { get; } = manifest;

    /// <summary>
    /// Gets where the engine is in its life, with a short text for the user.
    /// </summary>
    public EngineStatus Status { get; private set; } = new(EngineState.Stopped, $"{manifest.Name} is stopped.");

    /// <summary>
    /// Gets what the running engine can do, from the handshake. Empty when no engine runs.
    /// </summary>
    public EngineCapabilities Capabilities { get; private set; } = new();

    /// <summary>
    /// Gets or sets what gets each frame. The engine waits until the returned task completes.
    /// </summary>
    public Func<Frame, CancellationToken, ValueTask>? FrameSink { get; set; }

    /// <summary>
    /// Starts the engine, and does the handshake.
    /// </summary>
    /// <param name="project">The full path of the project that the engine opens, or null.</param>
    /// <exception cref="InvalidOperationException">If the engine already runs.</exception>
    /// <exception cref="EngineStartException">If the engine did not start or did not complete the handshake.</exception>
    public async Task StartAsync(string? project)
    {
        EngineProcess process = null!;
        JsonRpcConnection rpc = new(line => process.WriteLineAsync(line), OnNotification, OnProtocolError);
        PixelPipe pipe;
        Task ended;
        lock (_lock)
        {
            if (Status.State != EngineState.Stopped)
                throw new InvalidOperationException($"{Manifest.Name} already runs.");

            try
            {
                process = EngineProcess.Start(Manifest, project, line => _ = rpc.ReceiveAsync(line), OnError);
            }
            catch (Win32Exception ex)
            {
                throw StartFailed(ex);
            }

            pipe = new PixelPipe(
                (frame, stopping) => FrameSink?.Invoke(frame, stopping) ?? ValueTask.CompletedTask,
                OnProtocolError
            );
            (_process, _rpc) = (process, rpc);
            SetStatus(EngineState.Starting, "starts...");
            _ended = ended = EndAsync(process, rpc, pipe);
        }

        try
        {
            await InitializeAsync(rpc, project, pipe.Name).WaitAsync(_handshakeTimeout).ConfigureAwait(false);
            lock (_lock)
            {
                if (_process != process || Status.State != EngineState.Starting)
                    throw new IOException("The engine stopped.");
                SetStatus(EngineState.Running, "runs.");
            }
        }
        catch (Exception ex)
            when (ex
                    is TimeoutException
                        or IOException
                        or JsonException
                        or InvalidDataException
                        or EngineRequestException
            )
        {
            process.Kill();
            await ended.ConfigureAwait(false);
            throw StartFailed(ex);
        }
    }

    /// <summary>
    /// Asks the engine to shut down and exit, and waits for it. An engine that does not exit in time is killed.
    /// </summary>
    /// <returns>What happened.</returns>
    public async Task<EngineStopResult> StopAsync()
    {
        EngineProcess? process;
        JsonRpcConnection? rpc;
        Task ended;
        lock (_lock)
        {
            (process, rpc, ended) = (_process, _rpc, _ended);
            if (process is null || rpc is null)
                return new EngineStopResult(AnsweredShutdown: false, Killed: false, ExitCode: null);
            if (Status.State != EngineState.Stopping)
                SetStatus(EngineState.Stopping, "stops...");
        }

        bool answered = false;
        try
        {
            await rpc.RequestAsync(Methods.Shutdown, null).WaitAsync(_stopTimeout).ConfigureAwait(false);
            answered = true;
            await rpc.NotifyAsync(Methods.Exit, null).WaitAsync(_stopTimeout).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException or IOException or EngineRequestException)
        {
            // The end of its input still asks the engine to exit.
        }

        bool killed = await process.StopAsync(_stopTimeout).ConfigureAwait(false);
        await ended.ConfigureAwait(false);
        return new EngineStopResult(answered, killed, await process.Exited.ConfigureAwait(false));
    }

    /// <summary>
    /// Sends a request to the engine, and waits for its result. An editor feature uses it for its own methods.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The params, or null.</param>
    /// <returns>The result.</returns>
    /// <exception cref="InvalidOperationException">If the engine does not run.</exception>
    /// <exception cref="EngineRequestException">If the engine answers with an error.</exception>
    /// <exception cref="IOException">If the engine exits before it answers.</exception>
    public Task<JsonElement> RequestAsync(string method, JsonElement? parameters) =>
        RunningRpc().RequestAsync(method, parameters);

    /// <summary>
    /// Sends a notification to the engine. An editor feature uses it for its own methods.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The params, or null.</param>
    /// <exception cref="InvalidOperationException">If the engine does not run.</exception>
    /// <exception cref="IOException">If the engine exited.</exception>
    public Task NotifyAsync(string method, JsonElement? parameters) => RunningRpc().NotifyAsync(method, parameters);

    /// <summary>
    /// Stops the engine, if it runs.
    /// </summary>
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private async Task InitializeAsync(JsonRpcConnection rpc, string? project, string pipe)
    {
        InitializeParams parameters = new(
            ProtocolVersion.Current,
            project,
            new FramesOffer([FrameTransports.Pixels], pipe)
        );
        JsonElement response = await rpc.RequestAsync(
                Methods.Initialize,
                JsonSerializer.SerializeToElement(parameters, ProtocolJsonContext.Default.InitializeParams)
            )
            .ConfigureAwait(false);
        InitializeResult result = response.Deserialize(ProtocolJsonContext.Default.InitializeResult)!;
        if (result.ProtocolVersion != ProtocolVersion.Current)
        {
            throw new InvalidDataException(
                $"The engine uses protocol {result.ProtocolVersion}, and Wizard uses {ProtocolVersion.Current}."
            );
        }

        Capabilities = result.Capabilities;
        await rpc.NotifyAsync(Methods.Initialized, null).ConfigureAwait(false);
    }

    /// <summary>
    /// Waits for the engine to exit, then frees its run.
    /// </summary>
    private async Task EndAsync(EngineProcess process, JsonRpcConnection rpc, PixelPipe pipe)
    {
        int exitCode = await process.Exited.ConfigureAwait(false);
        // First the process, so that no request can start after the connection closes.
        process.Dispose();
        rpc.Close(new IOException($"The engine exited with code {exitCode}."));
        try
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            lock (_lock)
            {
                (_process, _rpc, Capabilities) = (null, null, new());
                SetStatus(EngineState.Stopped, $"stopped with exit code {exitCode}.");
            }
        }
    }

    private JsonRpcConnection RunningRpc()
    {
        lock (_lock)
        {
            return Status.State == EngineState.Running
                ? _rpc!
                : throw new InvalidOperationException($"{Manifest.Name} does not run.");
        }
    }

    /// <summary>
    /// Shows in the status why the engine did not start.
    /// </summary>
    private EngineStartException StartFailed(Exception cause)
    {
        lock (_lock)
        {
            // Another start can already run.
            if (Status.State == EngineState.Stopped)
                SetStatus(EngineState.Stopped, $"did not start: {cause.Message}");
        }

        return new EngineStartException($"{Manifest.Name} did not start: {cause.Message}", cause);
    }

    /// <summary>
    /// Changes the status. Call it in the lock, so that the events come in the order of the changes.
    /// </summary>
    /// <param name="state">The new state.</param>
    /// <param name="message">What the engine does, after its name.</param>
    private void SetStatus(EngineState state, string message)
    {
        Status = new EngineStatus(state, $"{Manifest.Name} {message}");
        StatusChanged?.Invoke(this, Status);
    }

    private void OnNotification(EngineNotification notification)
    {
        if (notification.Method != Methods.Log)
        {
            NotificationReceived?.Invoke(this, notification);
            return;
        }

        LogParams? log = null;
        try
        {
            log = notification.Params?.Deserialize(ProtocolJsonContext.Default.LogParams);
        }
        catch (JsonException)
        {
            // Reported below.
        }

        if (log is null)
            OnProtocolError("The engine sent a log notification that is not correct.");
        else
            LogReceived?.Invoke(this, new EngineLogLine(log.Level, log.Message));
    }

    private void OnError(string line) => LogReceived?.Invoke(this, new EngineLogLine(LogLevel.Info, line));

    private void OnProtocolError(string message) =>
        LogReceived?.Invoke(this, new EngineLogLine(LogLevel.Error, message, IsProtocolError: true));
}
