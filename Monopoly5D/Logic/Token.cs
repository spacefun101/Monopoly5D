using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public class Token
    {
        private readonly GameState _state;

        // Player who owns this token
        public byte PlayerId { get; set; }

        // Location of the token
        public BoardPosition Position { get; private set; }
        public byte SpaceIndex => _state.Definition.GetSpaceIndex(Position);
        public int Month { get; private set; }
        public int Dimension { get; private set; }

        // Whether this token can roll dice
        public bool CanRoll { get; private set; }

        // How long this token has left in jail
        public byte JailTurns { get; set; } = 0;

        // How many doubles this token has rolled
        public byte DoublesRolled { get; set; } = 0;

        // How many triples this token has rolled
        public byte JailPasses { get; set; } = 0;

        public bool DNASpliced { get; internal set; }

        public GameState State => _state;

        // Constructor
        public Token(byte player, byte position, Board board)
            : this(player, board.State.Definition.GetPosition(position), board)
        {
        }

        public Token(byte player, BoardPosition position, Board board)
        {
            _state = board.State;
            PlayerId = player;
            _state.Definition.GetSpaceIndex(position);
            Position = position;
            Month = board.Month;
            Dimension = board.Dimension;
            CanRoll = !_state.IsGameEnded && _state.PlayerTurn == player;
            _state.NotifyTokenUpdated(this);
        }

        // Copy constructor
        public Token(Token token)
        {
            _state = token._state;
            PlayerId = token.PlayerId;
            Position = token.Position;
            Month = token.Month;
            Dimension = token.Dimension;
            CanRoll = !_state.IsGameEnded && _state.PlayerTurn == token.PlayerId;
            JailTurns = token.JailTurns;
            DoublesRolled = token.DoublesRolled;
            JailPasses = token.JailPasses;
            DNASpliced = token.DNASpliced;
            _state.NotifyTokenUpdated(this);
        }

        // Constructor for loading from save data
        internal Token(GameState state, byte playerId, BoardPosition position, int month, int dimension,
            bool canRoll, byte jailTurns, byte doublesRolled, byte jailPasses, bool dnaSpliced = false)
        {
            _state = state;
            PlayerId = playerId;
            Position = position;
            Month = month;
            Dimension = dimension;
            CanRoll = canRoll;
            JailTurns = jailTurns;
            DoublesRolled = doublesRolled;
            JailPasses = jailPasses;
            DNASpliced = dnaSpliced;
        }

        // Gets the current board the token is on
        public Board? GetBoard()
        {
            if (Dimension < 0 || Dimension >= _state.Timelines.Count)
            {
                return null;
            }

            List<Board> boards = _state.Timelines[Dimension].Boards;
            if (boards.Count == 0)
            {
                return null;
            }

            int boardIndex = Month - boards[0].Month;
            if (boardIndex < 0 || boardIndex >= boards.Count)
            {
                return null;
            }

            return boards[boardIndex];
        }

        // Moves the token to the specified board position
        public void MoveTo(byte position)
        {
            MoveTo(_state.Definition.GetPosition(position));
        }

        public void MoveTo(BoardPosition position)
        {
            if (_state.IsGameEnded) return;
            _state.Definition.GetSpaceIndex(position);
            Position = position;
            _state.NotifyTokenUpdated(this);
        }

        // Moves the token to the specified board's month and dimension
        public void MoveTo(Board board)
        {
            if (_state.IsGameEnded) return;
            GetBoard()?.Tokens.Remove(this);
            board.Tokens.Add(this);
            Month = board.Month;
            Dimension = board.Dimension;
            _state.SyncRoundActiveToken(this);
            _state.NotifyTokenUpdated(this);
        }

        // Moves the token forward in time by the specified distance
        public void MoveToFuture(int distance)
        {
            if (_state.IsGameEnded || distance < 1)
            {
                return;
            }

            SetCanRoll(false);
            Board? board = GetBoard();
            board?.Tokens.Remove(this);
            board?.FutureTokens.Add(this);
            Month += distance;
            _state.SyncRoundActiveToken(this);
            _state.NotifyTokenUpdated(this);
        }

        // Sets whether the token can roll dice
        public void SetCanRoll(bool canRoll)
        {
            if (canRoll && _state.IsGameEnded)
            {
                canRoll = false;
            }

            if (canRoll == CanRoll)
            {
                return;
            }

            CanRoll = canRoll;
            _state.SyncRoundActiveToken(this);
            _state.NotifyTokenUpdated(this);
        }

        // Sets jail duration while notifying visuals that imprisonment-dependent HUD can update.
        public void SetJailTurns(byte jailTurns)
        {
            if (_state.IsGameEnded || jailTurns == JailTurns)
            {
                return;
            }

            JailTurns = jailTurns;
            _state.NotifyTokenUpdated(this);
        }

        // Destroys the token by removing it from game state visibility
        public void Destroy()
        {
            if (_state.IsGameEnded) return;
            foreach (Timeline timeline in _state.Timelines)
            {
                foreach (Board board in timeline.Boards)
                {
                    board.Tokens.Remove(this);
                    board.FutureTokens.Remove(this);
                }
            }

            Dimension = -1;
            _state.SyncRoundActiveToken(this);
            _state.NotifyTokenUpdated(this);
        }
    }
}
