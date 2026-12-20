using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wizard.Engines;

/// <summary>
/// Tells Wizard how to start an engine. An engine supplies it as an <c>engine.json</c> file.
/// </summary>
/// <param name="Name">The name of the engine, which the editor shows.</param>
/// <param name="Executable">
/// The engine program: a path relative to the manifest file, a full path, or a name on the PATH such as <c>dotnet</c>.
/// </param>
/// <param name="Arguments">
/// The command line. Wizard replaces <c>{project}</c> and <c>{owner}</c> in each item.
/// </param>
public sealed record EngineManifest(string Name, string Executable, IReadOnlyList<string> Arguments)
{
    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// Gets the folder of the manifest file. A relative <see cref="Executable"/> starts there, and the engine runs there.
    /// </summary>
    [JsonIgnore]
    public string Folder { get; init; } = Environment.CurrentDirectory;

    /// <summary>
    /// Reads a manifest from an <c>engine.json</c> file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="InvalidDataException">If the file is not a manifest.</exception>
    public static EngineManifest Load(string path)
    {
        string full = Path.GetFullPath(path);
        using FileStream file = File.OpenRead(full);
        EngineManifest manifest =
            JsonSerializer.Deserialize<EngineManifest>(file, _json)
            ?? throw new InvalidDataException($"{full} is empty.");
        if (string.IsNullOrWhiteSpace(manifest.Name) || string.IsNullOrWhiteSpace(manifest.Executable))
            throw new InvalidDataException($"{full} must give a name and an executable.");

        string folder = Path.GetDirectoryName(full) ?? Environment.CurrentDirectory;
        return manifest with
        {
            Arguments = manifest.Arguments ?? [],
            Folder = folder,
            Executable = Resolve(manifest.Executable, folder),
        };
    }

    /// <summary>
    /// Fills the placeholders in the command line.
    /// </summary>
    /// <param name="project">The full path of the project that the engine opens, or null.</param>
    /// <returns>The command line for the engine.</returns>
    internal IEnumerable<string> FillArguments(string? project)
    {
        string owner = Environment.ProcessId.ToString(CultureInfo.InvariantCulture);
        return Arguments.Select(argument =>
            argument
                .Replace("{project}", project, StringComparison.Ordinal)
                .Replace("{owner}", owner, StringComparison.Ordinal)
        );
    }

    /// <summary>
    /// Finds the engine program: a file in the manifest folder first, then a name on the PATH.
    /// </summary>
    private static string Resolve(string executable, string folder)
    {
        string local = Path.GetFullPath(executable, folder);
        if (File.Exists(local))
            return local;
        if (OperatingSystem.IsWindows() && File.Exists(local + ".exe"))
            return local + ".exe";

        // A name without a folder, such as dotnet, is for the OS to find. A path that does not exist fails at the start.
        return executable.AsSpan().IndexOfAny(['/', '\\']) < 0 ? executable : local;
    }
}
