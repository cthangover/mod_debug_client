using System.Collections.Concurrent;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Cthangover.Mods.DebugClient.Mcp;

/// <summary>Confirms a terminal command's JSON-RPC response after the SDK writes and flushes it.</summary>
internal sealed class McpReplyTransport(Stream stream) : StreamServerTransport(stream, stream, "cthangover-debug-client")
{
    private readonly ConcurrentDictionary<RequestId, TaskCompletionSource<bool>> pending = new();

    internal Task<bool> Track(RequestId id)
    {
        var written = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!pending.TryAdd(id, written))
            throw new ArgumentException("The terminal response ID is already in use.");
        return written.Task;
    }

    public override async Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default)
    {
        if (message is not JsonRpcMessageWithId response || message is JsonRpcRequest
            || !pending.TryRemove(response.Id, out var written))
        {
            await base.SendMessageAsync(message, cancellationToken).ConfigureAwait(false);
            return;
        }

        try
        {
            if (IsConnected)
            {
                await base.SendMessageAsync(message, cancellationToken).ConfigureAwait(false);
                written.TrySetResult(IsConnected && message is JsonRpcResponse);
            }
        }
        finally
        {
            written.TrySetResult(false);
        }
    }
}
