# Wizard

A desktop editor that hosts a game engine. Wizard starts the engine as a child process, talks to it with JSON-RPC,
shows its log, and receives its pictures. Wizard references no engine code. Any engine that follows
[the engine protocol](docs/protocol/v1.md) works with it.

## Build and run

1. Install the .NET 11 SDK. `global.json` gives the version.
2. Build the solution:

   ```powershell
   dotnet build Wizard.slnx
   ```

3. Start Wizard with the reference engine:

   ```powershell
   dotnet run --project src/Editor/Wizard.Editor.csproj -- --engine samples/ReferenceEngine/engine.json
   ```

4. Click **Engine > Start**.

The status bar shows `Reference Engine runs.` and the last line of the engine log.

To check that an engine follows the protocol:

```powershell
dotnet run --project src/Conformance -- samples/ReferenceEngine/engine.json
```

## Command line

| Option | What it does |
|---|---|
| `--engine <path>` | The `engine.json` of the engine to host. Without it, Wizard runs with no engine. |
| `--project <path>` | The project that the engine opens. Wizard gives it to the engine in `initialize`, and as `{project}`. |

## The repository

| Folder | What it holds |
|---|---|
| `src/Protocol/` | `Wizard.Protocol`: the contract between Wizard and an engine. No dependencies. |
| `src/Engines/` | `Wizard.Engines`: starts an engine and talks to it. No UI. |
| `src/Editor/` | `Wizard.Editor`: the Avalonia app, which is `Wizard.exe`. |
| `src/Conformance/` | `wizard-conformance`: checks that an engine follows the protocol. |
| `samples/ReferenceEngine/` | An engine that follows the protocol and draws a test picture. |
| `docs/` | [The architecture](docs/ARCHITECTURE.md), [the protocol](docs/protocol/v1.md) and [the roadmap](docs/ROADMAP.md). |

Everything Wizard builds goes to `Build/`.
