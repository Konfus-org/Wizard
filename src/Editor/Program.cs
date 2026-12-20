using System.Diagnostics.CodeAnalysis;
using Avalonia;

namespace Wizard;

/// <summary>
/// Starts the Wizard editor.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Opens the editor window and returns when the user closes it.
    /// </summary>
    /// <param name="args">The command line, which the desktop lifetime keeps.</param>
    /// <returns>The exit code.</returns>
    [STAThread]
    [SuppressMessage(
        "Usage",
        "VSTHRD002",
        Justification = "The window loop ended, so no UI thread waits for this task. Main must stay synchronous for STA."
    )]
    public static int Main(string[] args)
    {
        AppBuilder builder = BuildAvaloniaApp();
        int exitCode = builder.StartWithClassicDesktopLifetime(args);

        // The window is closed. The engine can now exit and save, without a window that waits for it.
        if (builder.Instance is App app)
            app.DisposeServicesAsync().AsTask().GetAwaiter().GetResult();

        return exitCode;
    }

    /// <summary>
    /// Configures the app. The XAML previewer of the IDE also calls it, so do not remove it.
    /// </summary>
    /// <returns>The configured app builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().LogToTrace();
}
