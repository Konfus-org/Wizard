using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Wizard.Shell;

/// <summary>
/// The editor window: the menu, the work area and the status bar.
/// </summary>
internal sealed partial class MainWindow : Window
{
    /// <summary>
    /// Loads the window from its AXAML.
    /// </summary>
    public MainWindow() => InitializeComponent();

    /// <summary>
    /// Closes the window, which ends the app. <see cref="Program"/> then stops the engine.
    /// </summary>
    private void OnExit(object? sender, RoutedEventArgs e) => Close();
}
