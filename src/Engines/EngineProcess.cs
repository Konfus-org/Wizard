using System.Diagnostics;
using System.Text;

namespace Wizard.Engines;

/// <summary>
/// The process of an engine: its input, its two outputs, and its end.
/// </summary>
internal sealed class EngineProcess : IDisposable
{
    private static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(1);
    private static readonly UTF8Encoding _utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private readonly Process _process;
    private readonly KillOnCloseJob? _job = OperatingSystem.IsWindows() ? new() : null;
    private readonly SemaphoreSlim _input = new(1, 1);

    private EngineProcess(Process process)
    {
        _process = process;
        Exited = WaitForExitAsync();
    }

    /// <summary>
    /// Gets a task that completes with the exit code, after the process ends and its last output lines are read.
    /// </summary>
    public Task<int> Exited { get; }

    /// <summary>
    /// Starts the engine with its input and outputs connected to Wizard.
    /// </summary>
    /// <param name="manifest">The engine.</param>
    /// <param name="project">The full path of the project that the engine opens, or null.</param>
    /// <param name="onOutput">Gets each line of the standard output, on any thread, one line at a time.</param>
    /// <param name="onError">Gets each line of the standard error, on any thread, one line at a time.</param>
    /// <returns>The running process.</returns>
    /// <exception cref="System.ComponentModel.Win32Exception">If the OS cannot start the program.</exception>
    public static EngineProcess Start(
        EngineManifest manifest,
        string? project,
        Action<string> onOutput,
        Action<string> onError
    )
    {
        Process process = new()
        {
            StartInfo = new ProcessStartInfo(manifest.Executable, manifest.FillArguments(project))
            {
                WorkingDirectory = manifest.Folder,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = _utf8,
                StandardOutputEncoding = _utf8,
                StandardErrorEncoding = _utf8,
            },
            EnableRaisingEvents = true,
        };
        // Before the start, so an engine that exits at once does not end before Wizard listens.
        process.OutputDataReceived += (_, line) => Receive(line.Data, onOutput);
        process.ErrorDataReceived += (_, line) => Receive(line.Data, onError);
        EngineProcess engine = new(process);

        process.Start();
        // The engine runs before it is in the job, so a process that it starts at once can escape the job.
        if (OperatingSystem.IsWindows())
            engine._job?.Add(process);
        process.StandardInput.AutoFlush = true;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return engine;
    }

    /// <summary>
    /// Writes one line to the input of the engine. Any thread can call it.
    /// </summary>
    /// <param name="line">The line, without a line break.</param>
    /// <exception cref="IOException">If the engine exited or its input is closed.</exception>
    public async Task WriteLineAsync(string line)
    {
        try
        {
            await _input.WaitAsync().ConfigureAwait(false);
            try
            {
                await _process.StandardInput.WriteLineAsync(line).ConfigureAwait(false);
            }
            finally
            {
                _input.Release();
            }
        }
        catch (InvalidOperationException ex)
        {
            // The input is closed, or the process is disposed.
            throw new IOException("The input of the engine is closed.", ex);
        }
    }

    /// <summary>
    /// Closes the input, and waits for the engine to exit. If the engine does not exit in time, this kills it.
    /// </summary>
    /// <param name="grace">How long the engine has.</param>
    /// <returns>True when this killed the engine.</returns>
    public async Task<bool> StopAsync(TimeSpan grace)
    {
        // Not awaited: a write that the engine does not read can hold the input.
        _ = CloseInputAsync();
        try
        {
            await Exited.WaitAsync(grace).ConfigureAwait(false);
            return false;
        }
        catch (TimeoutException)
        {
            Kill();
            return true;
        }
    }

    /// <summary>
    /// Kills the engine and each process that it started, if it still runs.
    /// </summary>
    public void Kill()
    {
        try
        {
            _process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The engine exited, and the process is disposed.
        }
    }

    /// <summary>
    /// Frees the process. If the engine still runs, this kills it.
    /// </summary>
    public void Dispose()
    {
        Kill();
        if (OperatingSystem.IsWindows())
            _job?.Dispose();
        _process.Dispose();
        _input.Dispose();
    }

    private static void Receive(string? line, Action<string> onLine)
    {
        // An output sends null when it closes.
        if (line is not null)
            onLine(line);
    }

    private async Task<int> WaitForExitAsync()
    {
        TaskCompletionSource exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _process.Exited += (_, _) => exited.TrySetResult();
        await exited.Task.ConfigureAwait(false);
        try
        {
            // This also waits for the end of the outputs, so the last lines of a crash are not lost.
            await _process.WaitForExitAsync().WaitAsync(_drainTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            // A process that the engine started still holds the outputs.
        }

        return _process.ExitCode;
    }

    private async Task CloseInputAsync()
    {
        try
        {
            await _input.WaitAsync().ConfigureAwait(false);
            _process.StandardInput.Close();
            _input.Release();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            // The engine closed its input first, or the process is disposed.
        }
    }
}
