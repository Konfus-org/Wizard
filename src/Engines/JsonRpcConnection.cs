using System.Collections.Concurrent;
using System.Text.Json;
using Wizard.Protocol;

namespace Wizard.Engines;

/// <summary>
/// JSON-RPC 2.0 with an engine, one message on each line.
/// </summary>
/// <param name="writeLineAsync">Writes one line to the engine.</param>
/// <param name="onNotification">Gets each notification from the engine.</param>
/// <param name="onProtocolError">Gets a text for each line from the engine that is not a JSON-RPC message.</param>
internal sealed class JsonRpcConnection(
    Func<string, Task> writeLineAsync,
    Action<EngineNotification> onNotification,
    Action<string> onProtocolError
)
{
    private static readonly JsonElement _emptyObject = JsonElement.Parse("{}");

    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private long _lastId;

    /// <summary>
    /// Sends a request, and waits for its result.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The params, or null.</param>
    /// <returns>The result.</returns>
    /// <exception cref="EngineRequestException">If the engine answers with an error.</exception>
    /// <exception cref="IOException">If the engine exits before it answers.</exception>
    public async Task<JsonElement> RequestAsync(string method, JsonElement? parameters)
    {
        long id = Interlocked.Increment(ref _lastId);
        TaskCompletionSource<JsonElement> response = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = response;
        try
        {
            JsonElement idElement = JsonSerializer.SerializeToElement(id, ProtocolJsonContext.Default.Int64);
            await SendAsync(
                    new()
                    {
                        Id = idElement,
                        Method = method,
                        Params = parameters,
                    }
                )
                .ConfigureAwait(false);
            return await response.Task.ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    /// <summary>
    /// Sends a notification. The engine does not answer it.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="parameters">The params, or null.</param>
    /// <exception cref="IOException">If the engine exited.</exception>
    public Task NotifyAsync(string method, JsonElement? parameters) =>
        SendAsync(new() { Method = method, Params = parameters });

    /// <summary>
    /// Handles one line from the engine. Call it for each line of the standard output, in order.
    /// </summary>
    /// <param name="line">The line.</param>
    public async Task ReceiveAsync(string line)
    {
        switch (Parse(line))
        {
            case { Method: { } method, Id: { } id }:
                // Wizard has no methods that an engine can call yet. The engine must still get an answer.
                JsonRpcError error = new(ErrorCodes.MethodNotFound, $"Wizard has no method {method}.");
                try
                {
                    await SendAsync(new() { Id = id, Error = error }).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // The engine exited.
                }

                break;
            case { Method: { } method } notification:
                onNotification(new EngineNotification(method, notification.Params));
                break;
            case { Id: { ValueKind: JsonValueKind.Number } id } response
                when id.TryGetInt64(out long key) && _pending.TryGetValue(key, out var pending):
                if (response.Error is { } failure)
                    pending.TrySetException(new EngineRequestException(failure.Code, failure.Message));
                else
                    pending.TrySetResult(response.Result ?? _emptyObject);
                break;
            default:
                onProtocolError($"The engine wrote a line that is not a protocol message: {line}");
                break;
        }
    }

    /// <summary>
    /// Ends each request that waits for a response. Call it after the engine exits and can get no more lines.
    /// </summary>
    /// <param name="reason">The exception that each request throws.</param>
    public void Close(IOException reason)
    {
        foreach (TaskCompletionSource<JsonElement> response in _pending.Values)
            response.TrySetException(reason);
    }

    private static JsonRpcMessage? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize(line, ProtocolJsonContext.Default.JsonRpcMessage);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private Task SendAsync(JsonRpcMessage message) =>
        writeLineAsync(JsonSerializer.Serialize(message, ProtocolJsonContext.Default.JsonRpcMessage));
}
