using System;

namespace Monopoly5D
{
    internal sealed record MultiplayerCommandMessage(
        Guid CommandId,
        long Sequence,
        byte PlayerId,
        string CommandType,
        string PayloadJson);
}
