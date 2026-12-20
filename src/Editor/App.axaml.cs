using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Wizard.Features.Engine;
using Wizard.Shell;

namespace Wizard;

/// <summary>
/// The editor app: its theme, its services and its main window.
/// </summary>
internal sealed partial class App : Application
{
    private static readonly TimeSpan _frameTime = TimeSpan.FromMilliseconds(16);

    private ServiceProvider? _services;

    /// <inheritdoc/>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc/>
    public override void OnFrameworkInitializationCompleted()
    {
        // The UI thread has the Avalonia SynchronizationContext now. The R3 timers and frames run their callbacks
        // there, so a stream can set a bound property without a dispatcher call.
        ObservableSystem.DefaultTimeProvider = new SynchronizationContextTimeProvider();
        ObservableSystem.DefaultFrameProvider = new TimerFrameProvider(
            _frameTime,
            _frameTime,
            ObservableSystem.DefaultTimeProvider
        );

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _services = CreateServices(CommandLineOptions.Parse(desktop.Args ?? []));
            desktop.MainWindow = new MainWindow { DataContext = _services.GetRequiredService<MainWindowState>() };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Frees each service, and lets the engine exit. <see cref="Program"/> calls it after the window loop ends.
    /// </summary>
    public ValueTask DisposeServicesAsync() => _services?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>
    /// Registers each service of the editor. Add a panel state or a service here.
    /// </summary>
    private static ServiceProvider CreateServices(CommandLineOptions options) =>
        new ServiceCollection()
            .AddSingleton(options)
            .AddSingleton<EngineService>()
            .AddSingleton<MainWindowState>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
}
