# Roadmap

This document tells what Wizard does next, in order. Each step is one branch. [The architecture](ARCHITECTURE.md)
tells what is built now.

## Done

- **Names and projects.** `Wizard.Protocol`, `Wizard.Engines` and `Wizard.Editor`, with `EngineSession`,
  `EngineService` and `EngineStatus`.
- **Protocol v1.** JSON-RPC 2.0 on stdio, the `initialize` handshake with capabilities, `log`, `shutdown` and `exit`.
  See [protocol v1](protocol/v1.md).
- **Frames.** `PixelPipe`, for the `pixels` transport.
- **Conformance.** `wizard-conformance` checks an engine. The reference engine passes each check.

## 1. Run the conformance tool in each build

- Add a CI workflow: build, then run `wizard-conformance samples/ReferenceEngine/engine.json`.
- Ban engine names in `src/Editor/` and `src/Engines/`: a `BannedSymbols.txt` for types, and a check for the texts.

## 2. The viewport feature

- `Features/Viewport/`: a view that shows the frames in a `WriteableBitmap`.
- Keep only the newest frame. Then the engine never waits for the UI, and the UI never shows an old frame.
- Send the input of the viewport to the engine: new notifications `input/pointer`, `input/key` and `viewport/resize`,
  behind a capability `input`.

## 3. Faster frame transports

The engine picks the transport in the handshake, so each transport is a new class beside
`PixelPipe`. Add an interface for them with the second one.
Wizard offers each transport that it has, and the engine picks one.

| Transport | How it works | When to use it |
|---|---|---|
| `pixels` (done) | RGBA on a named pipe. | Each engine. The simplest. |
| `shared-memory` | A ring buffer in shared memory, and a notification `frames/ready` for each frame. | Large frames: no copy through a pipe. |
| `shared-texture` | A GPU handle: DXGI on Windows, IOSurface on macOS, dma-buf on Linux. | Full speed. A different code for each OS. |
| `embedded-window` | The engine makes a child window, and Avalonia shows it in a `NativeControlHost`. | Native input and full speed, without a copy. |

## 4. The console feature

- `Features/Console/`: each log line, with a filter for the level and a search.
- Show the protocol errors in their own color.

## 5. The scene and inspector features

The engine describes its data, and the editor shows it. The editor needs no engine types. Godot's remote inspector and
Unity's `SerializedProperty` work this way.

- **Scene:** a capability `scene`. The request `scene/list` gives a tree of generic nodes: an ID, a name, a type and
  the children. The notification `scene/changed` tells the editor to read it again.
- **Inspector:** a capability `inspector`. The request `inspector/get` gives the properties of a node, each with a
  type descriptor: `number`, `vector`, `color`, `enum`, `text`, `bool` or `asset`. The request `inspector/set` sets
  one property.
- **Play:** a capability `play`, with the requests `play/start`, `play/pause` and `play/stop`.

Add each method to the protocol document, to `Wizard.Protocol`, to the reference engine and to `wizard-conformance`
in the same branch.

## 6. A docking layout

Let the user move, close and open the panels, and save the layout.

## 7. The first real engine

Magic follows the protocol from its own side, in the Magic repository. A Magic module, for example `WizardLink`:

1. Starts when Magic gets `--editor`, and reads the JSON-RPC messages on stdin.
2. Answers `initialize` with the capabilities that it has, and sends its log as `log` notifications.
3. Sends its pictures on the transport that it picks.
4. Supplies an `engine.json`, for example:

   ```json
   {
     "name": "Magic",
     "executable": "Build/bin/Debug/Magic.exe",
     "arguments": ["open", "{project}", "--headless", "--editor"]
   }
   ```

Wizard does not change for Magic. If Magic needs something that the protocol does not have, add a capability.

## Designs that we did not choose

| Design | Why not |
|---|---|
| gRPC on a local socket | A strict schema, but heavy for a C++ engine: HTTP/2 and the proto tools. Choose it if many engine languages become a near goal. |
| The engine as a plugin DLL in the editor process | The fastest, but an engine crash stops the editor, and it ties engines to .NET or a fixed ABI. |
| The editor in the engine | Simple for one engine, but the opposite of engine agnostic. |
