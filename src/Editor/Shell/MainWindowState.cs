using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using Wizard.Features.Engine;

namespace Wizard.Shell;

/// <summary>
/// The state of the main window: the hosted engine. Add the state of each panel here.
/// </summary>
/// <param name="engine">The engine that the editor hosts.</param>
[SuppressMessage("Performance", "CA1812", Justification = "The service provider makes it, in App.")]
internal sealed class MainWindowState(EngineService engine) : ObservableObject
{
    /// <summary>
    /// Gets the engine that the editor hosts.
    /// </summary>
    public EngineService Engine => engine;
}
