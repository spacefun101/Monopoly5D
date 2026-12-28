using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public class Timeline
    {
        private readonly GameState _state;

        // Dimension of this timeline
        public int Dimension { get; }
        // Starting player for this timeline
        public byte StartingPlayer { get; }
        // Number of turns this timeline has been frozen for (0 if active)
        public ushort FrozenTimer { get; private set; } = 0;
        public bool JustThawed { get; private set; } = false;
        // If the timeline has ended
        public bool Ended = false;

        // Boards in this timeline
        public List<Board> Boards { get; } = [];

        // Constructor for initial timeline
        public Timeline(GameState state)
        {
            _state = state;
            Dimension = 0;
            StartingPlayer = 0;

            Boards.Add(new Board(_state));
            _state.NotifyTimelineUpdated(this);
        }

        // Constructor for new timeline branching from existing board
        public Timeline(Board board, int dimension, byte startingPlayer)
        {
            _state = board.State;
            Dimension = dimension;
            StartingPlayer = startingPlayer;
            Boards.Add(new Board(board, dimension));
            _state.NotifyTimelineUpdated(this);
        }

        // Constructor for loading from save data
        internal Timeline(GameState state, int dimension, byte startingPlayer)
        {
            _state = state;
            Dimension = dimension;
            StartingPlayer = startingPlayer;
        }

        // Advance the timeline by one month
        public void Advance(byte playerTurn, bool rebuildActiveTokens = true)
        {
            // If the timeline has ended, do nothing
            if (_state.IsGameEnded || Ended) 
            {
                return;
            }

            // If the timeline is frozen, decrement the timer and skip the turn
            if (FrozenTimer > 0)
            {
                FrozenTimer--;
                if (FrozenTimer == 0)
                {
                    _state.NotifyTimelineUpdated(this);
                    JustThawed = true;
                }
                return;
            }

            if (JustThawed)
            {
                JustThawed = false;
            }

            // Create a new board if the starting player is taking their turn
            if (playerTurn == StartingPlayer)
            {
                Boards.Add(new Board(Boards[^1]));
                _state.NotifyTimelineUpdated(this);
            }

            // Update tokens for the new turn
            foreach (Token token in Boards[^1].Tokens)
            {
                token.DoublesRolled = 0;
                token.SetCanRoll(token.PlayerId == playerTurn);
            }
            Board presentBoard = Boards[^1];
            for (int i = presentBoard.FutureTokens.Count - 1; i >= 0; --i)
            {
                Token token = presentBoard.FutureTokens[i];
                if (token.Month <= presentBoard.Month && token.PlayerId == playerTurn)
                {
                    presentBoard.FutureTokens.RemoveAt(i);
                    token.SetCanRoll(false);
                    token.MoveTo(presentBoard);
                }
            }

            if (rebuildActiveTokens)
            {
                _state.RebuildActiveTokens();
            }
        }

        // Freeze the timeline for a given number of months
        public void Freeze(byte months)
        {
            if (_state.IsGameEnded) return;
            int addedTurns = _state.NPlayers * months;
            FrozenTimer = (ushort)Math.Min(ushort.MaxValue, FrozenTimer + addedTurns);
            _state.NotifyTimelineUpdated(this);
        }

        internal void RestoreFrozenTimer(ushort frozenTimer)
        {
            FrozenTimer = frozenTimer;
        }
    }
}
