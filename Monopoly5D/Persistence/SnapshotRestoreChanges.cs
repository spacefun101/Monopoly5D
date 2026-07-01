using System.Collections.Generic;

namespace Monopoly5D
{
    internal sealed class SnapshotRestoreChanges
    {
        public bool RequiresFullRender { get; set; }
        public bool RefreshHud { get; set; }
        public bool RefreshMultiplayerContext { get; set; }

        public HashSet<Timeline> TimelineVisuals { get; } = [];
        public Dictionary<Board, HashSet<byte>> SpaceVisuals { get; } = [];
        public Dictionary<Board, HashSet<byte>> BankVisuals { get; } = [];
        public HashSet<Token> RemovedTokenVisuals { get; } = [];
        public HashSet<Token> UpdatedTokenVisuals { get; } = [];

        public void MarkTimeline(Timeline timeline)
        {
            TimelineVisuals.Add(timeline);
        }

        public void MarkSpace(Board board, byte spaceIndex)
        {
            if (!SpaceVisuals.TryGetValue(board, out HashSet<byte>? spaces))
            {
                spaces = [];
                SpaceVisuals[board] = spaces;
            }

            spaces.Add(spaceIndex);
        }

        public void MarkBank(Board board, byte playerId)
        {
            if (!BankVisuals.TryGetValue(board, out HashSet<byte>? players))
            {
                players = [];
                BankVisuals[board] = players;
            }

            players.Add(playerId);
        }

        public void MarkAllBanks(Board board, byte playerCount)
        {
            for (byte playerId = 0; playerId < playerCount; ++playerId)
            {
                MarkBank(board, playerId);
            }
        }
    }
}
