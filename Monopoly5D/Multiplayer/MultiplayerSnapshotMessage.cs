namespace Monopoly5D
{
    internal sealed record MultiplayerSnapshotMessage(
        long Version,
        string SnapshotJson);
}
