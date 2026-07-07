using System;
using System.Threading;
using System.Threading.Tasks;

namespace Monopoly5D
{
    internal enum MultiplayerPayloadKind
    {
        Command,
        SnapshotRequest,
        Snapshot,
        Cursor,
        HostDisconnected,
        Heartbeat,
        PlayerJoined,
        PlayerLeft
    }

    internal sealed record MultiplayerEnvelope(
        MultiplayerPayloadKind Kind,
        byte SenderPlayerId,
        string PayloadJson);

    internal interface IMultiplayerTransport : IAsyncDisposable
    {
        event Action<MultiplayerEnvelope>? MessageReceived;
        event Action<byte>? PlayerJoined;
        event Action<byte>? PlayerLeft;
        event Action<string>? ConnectionLost;

        Task StartAsync(CancellationToken cancellationToken = default);
        Task StopAsync(CancellationToken cancellationToken = default);
        Task SendAsync(MultiplayerEnvelope envelope, CancellationToken cancellationToken = default);
        Task RequestSnapshotAsync(CancellationToken cancellationToken = default);
        Task RegisterRunningGameAsync(OnlineRunningGameSnapshot snapshot, CancellationToken cancellationToken = default);
        Task RegisterRunningGameAliasAsync(string joinCode, OnlineRunningGameSnapshot snapshot, CancellationToken cancellationToken = default);
    }
}
