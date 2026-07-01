using System;
using System.Windows;

namespace Monopoly5D
{
    internal sealed class MultiplayerCursorState
    {
        public MultiplayerCursorState(byte playerId, Point worldPosition, DateTime updatedUtc)
        {
            PlayerId = playerId;
            WorldPosition = worldPosition;
            UpdatedUtc = updatedUtc;
        }

        public byte PlayerId { get; }
        public Point WorldPosition { get; private set; }
        public DateTime UpdatedUtc { get; private set; }

        public void Update(Point worldPosition, DateTime updatedUtc)
        {
            WorldPosition = worldPosition;
            UpdatedUtc = updatedUtc;
        }
    }
}
