namespace Wizard;

/// <summary>
/// The options that the command line of Wizard gives.
/// </summary>
/// <param name="EnginePath">The path of the <c>engine.json</c> of the engine to host, or null.</param>
/// <param name="ProjectPath">The path of the project that the engine opens, or null.</param>
internal sealed record CommandLineOptions(string? EnginePath, string? ProjectPath)
{
    /// <summary>
    /// Reads the options from the command line: <c>--engine &lt;path&gt;</c> and <c>--project &lt;path&gt;</c>.
    /// </summary>
    /// <param name="args">The command line, without the program name.</param>
    /// <returns>The options.</returns>
    public static CommandLineOptions Parse(IReadOnlyList<string> args) =>
        new(FullPath(ValueOf(args, "--engine")), FullPath(ValueOf(args, "--project")));

    private static string? ValueOf(IReadOnlyList<string> args, string option)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
                return args[i + 1];
        }

        return null;
    }

    private static string? FullPath(string? path) => path is null ? null : Path.GetFullPath(path);
}
