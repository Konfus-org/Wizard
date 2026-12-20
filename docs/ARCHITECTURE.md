# Architecture

This document tells how Wizard is divided, how it stays engine agnostic, and where new code goes. The steps that are
not built yet are in [the roadmap](ROADMAP.md).

## The design

The engine is a separate process. Wizard and the engine talk with [a versioned protocol](protocol/v1.md): JSON-RPC
2.0 on stdin and stdout, and frames on their own channel. This is how editors talk to language servers (LSP) and
debuggers (DAP): one editor, many backends, in any language.

- **The protocol is the only contract.** Wizard knows the protocol, never an engine. An engine knows the protocol,
  never Wizard.
- **Capabilities.** In the handshake, the engine tells what it can do. An editor feature turns on only when the
  engine has its capability. An engine with fewer capabilities still works.
- **A crash stays in its process.** An engine crash does not stop the editor. When Wizard stops, the OS stops the
  engine.

## The projects

```mermaid
flowchart TD
    Editor["Wizard.Editor<br/>shell and features"]
    Engines["Wizard.Engines<br/>EngineSession"]
    Conformance["Wizard.Conformance<br/>wizard-conformance"]
    Protocol["Wizard.Protocol<br/>messages, version"]
    Engine["An engine process"]
    Editor --> Engines
    Conformance --> Engines
    Engines --> Protocol
    Engines -- "JSON-RPC on stdio" --> Engine
    Engine -- "frames on a pipe" --> Engines
```

| Project | What it does | What it must not do |
|---|---|---|
| `Wizard.Protocol` (`src/Protocol/`) | The contract: method names, message types, error codes, the frame format and the version. | Reference another package or project. A C# engine can reference it. |
| `Wizard.Engines` (`src/Engines/`) | Starts an engine from its `engine.json`, does the handshake, carries the messages and the frames, and stops it. | Reference Avalonia or any UI. Know a specific engine. |
| `Wizard.Editor` (`src/Editor/`) | The window, the features and the services. It moves the events of the engine to the UI thread. | Start processes or read pipes itself. Know a specific engine. |
| `Wizard.Conformance` (`src/Conformance/`) | Checks that an engine follows the protocol. | Contain rules that are not in the protocol document. |
| `ReferenceEngine` (`samples/`) | An engine that follows the protocol. The example for a new engine. | Use code of `Wizard.Engines`. |

## Words

Use one word for each idea, in the code and the docs.

| Word | What it means |
|---|---|
| engine | The external program that Wizard hosts. |
| session | One engine in Wizard, and its runs: `EngineSession`. |
| protocol | The contract between Wizard and an engine. |
| capability | Something that the engine says it can do in the handshake. |
| feature | A part of the editor, in `src/Editor/Features/`. |
| status | Where the engine is in its life, `EngineStatus.State`, and a text for the user, `EngineStatus.Message`. |
| view state | The UI state of a view: a `<View>State` class. |

## Names and patterns

| What | Rule | Example |
|---|---|---|
| UI state of a view | `<View>State` | `MainWindowState` |
| Service of the editor | `<Subject>Service` | `EngineService` |
| Record that an event gives | What it is, without `EventArgs` | `EngineLogLine`, `EngineNotification` |
| Event | `<Noun><Past verb>` | `LogReceived`, `StatusChanged` |
| Callback parameter | `on<Noun>` | `onOutput`, `onProtocolError` |
| Method that returns a task | `<Verb>Async` | `StartAsync` |
| Protocol method | `area/name`, or one word for the life of the engine | `scene/list`, `initialize` |

- **One type in each file.** Small types that make one idea share a file with a plural name: `Messages.cs`,
  `EngineEvents.cs`.
- **Data is a record.** A class holds behavior.
- **One place for each fact.** The name of the engine is only in `EngineManifest`, and the text about its status is only
  in `EngineStatus`. The editor shows them, and does not make its own.
- **No folder for one file.** A project stays flat until a group of files needs a folder. The features of the editor
  are the exception.
- **No interface for one class.** Add the interface with the second class.
- **`ConfigureAwait(false)` only in `Wizard.Engines`.** It is a library, and it must never need the UI thread.

## Wizard.Engines

```text
src/Engines/
  EngineSession.cs         The public entry point: start, stop, requests, notifications, events, FrameSink.
  EngineManifest.cs        Reads engine.json, finds the program, and fills the placeholders.
  EngineStatus.cs          The state (Stopped, Starting, Running, Stopping) and its message.
  EngineEvents.cs          What the events and the stop give: small records.
  EngineExceptions.cs      EngineStartException and EngineRequestException.
  Frame.cs                 One picture from the engine.
  EngineProcess.cs         The child process: its input, its outputs and its end.
  KillOnCloseJob.cs        The Windows Job Object that stops the engine when Wizard stops.
  JsonRpcConnection.cs     JSON-RPC 2.0, one message on each line.
  PixelPipe.cs             The named pipe of the pixels transport.
```

- The events of `EngineSession` come on any thread, in order. A handler must not wait for another thread.
- `FrameSink` gets one frame at a time. The engine can send the next frame only after the sink completes, so a slow
  sink slows the engine and does not fill the memory.
- `RequestAsync` and `NotifyAsync` let a feature send its own methods. A notification that the session does not
  handle comes in `NotificationReceived`.
- A line of the engine that breaks the protocol comes in `LogReceived` with `IsProtocolError`.

## The editor

```text
src/Editor/
  Program.cs                The entry point. After the window closes, it frees the services and lets the engine exit.
  App.axaml(.cs)            The theme, the R3 providers, and the service container: the composition root.
  CommandLineOptions.cs     The command line of Wizard.
  Features/                 One folder for each feature.
    Engine/                 EngineService: the engine for the UI, its status, its log and its commands.
  Shell/                    The main window, the menu, the status bar, and its state.
```

### Rules

- **A view and a state.** Each window or panel is a view (`*.axaml`, a `UserControl` or `Window`) and a state
  (`*State.cs`, an `ObservableObject`). The view binds to the state with compiled bindings (`x:DataType`). The state
  knows no view.
- **The service container makes the states.** Register each state and service in `App.CreateServices`. A state gets
  the services that it needs in its constructor.
- **One folder for each feature.** Put a new feature in `Features/<Name>/`: its view, its state, and its services.
- **A feature checks its capability.** A feature that needs the engine reads `EngineService.Session.Capabilities`,
  and shows nothing, or a short text, when the engine does not have the capability.
- **Messages between features.** A feature tells other features about a change with `WeakReferenceMessenger`. Put a
  message type that many features use in `Messages/`.
- **Streams with R3.** Use R3 for a stream of values: the engine log, a search that waits for the user, or a size that
  changes during a drag. `App` sets the R3 timers and frames to run on the UI thread.
- **One shutdown.** A service that must finish work when Wizard closes implements `IAsyncDisposable`. `Program`
  disposes the service container after the window loop ends. Do not stop services in a window.
- **No engine names.** The editor shows the name in `engine.json`. Do not write the name of a specific engine in
  the code. An engine-specific need goes in the engine, or in a new capability of the protocol.

### Add a feature

1. Make a folder for the feature, for example `src/Editor/Features/Viewport/`.
2. Write the state: `ViewportState`, an `ObservableObject`. It gets `EngineService` in its constructor.
3. Write the view: `ViewportView.axaml`, with `x:DataType` set to the state.
4. Register the state in `App.CreateServices`.
5. Give the state to the shell: add a property to `MainWindowState`, and show the view in `MainWindow.axaml`.

### Show the frames of the engine

`EngineService.Session` is the `EngineSession`. A viewport sets `Session.FrameSink`. The sink must:

1. Copy the pixels on the UI thread, for example into a `WriteableBitmap`. The pixels are valid only until the sink
   completes.
2. Complete after the copy. The engine waits for it.
3. Stop to wait when the cancellation token is cancelled. Otherwise Wizard cannot stop while the UI thread waits.
