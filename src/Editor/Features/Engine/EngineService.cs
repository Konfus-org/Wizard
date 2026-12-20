using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using R3;
using Wizard.Engines;

namespace Wizard.Features.Engine;

/// <summary>
/// The engine that the editor hosts, for the UI: its status, its last log line, and the commands to start and stop it.
/// </summary>
/// <remarks>
/// Make it on the UI thread. It moves the events of the engine to the UI thread.
/// </remarks>
[SuppressMessage("Performance", "CA1812", Justification = "The service provider makes it, in App.")]
internal sealed partial class EngineService : ObservableObject, IAsyncDisposable
{
    private static readonly TimeSpan _logInterval = TimeSpan.FromMilliseconds(100);

    private readonly string? _project;
    private readonly IDisposable _subscriptions = Disposable.Empty;

    /// <summary>
    /// Loads the engine that the options give. Without an engine, the service only shows why.
    /// </summary>
    /// <param name="options">The command line of Wizard.</param>
    public EngineService(CommandLineOptions options)
    {
        _project = options.ProjectPath;
        (Session, Status) = Load(options.EnginePath);
        if (Session is null)
            return;

        IDisposable statuses = Observable
            .FromEventHandler<EngineStatus>(
                handler => Session.StatusChanged += handler,
                handler => Session.StatusChanged -= handler
            )
            .ObserveOnCurrentSynchronizationContext()
            .Subscribe(status => Status = status.e);
        // Many lines can come each frame, and the status bar shows only the last one. ThrottleLast runs on the R3 timer,
        // which App puts on the UI thread.
        IDisposable log = Observable
            .FromEventHandler<EngineLogLine>(
                handler => Session.LogReceived += handler,
                handler => Session.LogReceived -= handler
            )
            .ThrottleLast(_logInterval)
            .Subscribe(line => LastLogLine = line.e.Message);
        _subscriptions = Disposable.Combine(statuses, log);
    }

    /// <summary>
    /// Gets the session of the engine, or null when no engine is loaded. A feature sends its messages through it.
    /// </summary>
    public EngineSession? Session { get; }

    /// <summary>
    /// Gets where the engine is in its life, with a short text for the status bar.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand), nameof(StopCommand))]
    public partial EngineStatus Status { get; private set; }

    /// <summary>
    /// Gets the last log line of the engine.
    /// </summary>
    [ObservableProperty]
    public partial string LastLogLine { get; private set; } = "";

    /// <summary>
    /// Stops to watch the engine, then stops the engine if it runs.
    /// </summary>
    public ValueTask DisposeAsync()
    {
        _subscriptions.Dispose();
        return Session?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    private static (EngineSession? Session, EngineStatus Status) Load(string? path)
    {
        if (path is null)
            return (null, new(EngineState.Stopped, "No engine. Start Wizard with --engine <path of engine.json>."));

        try
        {
            EngineSession session = new(EngineManifest.Load(path));
            return (session, session.Status);
        }
        catch (Exception ex)
            when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return (null, new(EngineState.Stopped, $"Wizard cannot read {path}: {ex.Message}"));
        }
    }

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        try
        {
            await Session!.StartAsync(_project);
        }
        catch (EngineStartException)
        {
            // The status tells why.
        }
    }

    private bool CanStart() => Session is not null && Status.State == EngineState.Stopped;

    [RelayCommand(CanExecute = nameof(CanStop))]
    private async Task StopAsync() => await Session!.StopAsync();

    private bool CanStop() => Status.State == EngineState.Running;
}
