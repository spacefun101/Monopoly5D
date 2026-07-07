using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly5D.Trading;

namespace Monopoly5D
{
    public sealed class GameState
    {
        public const int UnlimitedPossessionCarryLimit = -1;

        private readonly List<Token> _activeTokens = [];
        private readonly List<byte> _winners = [];
        private int _activeTokenCursor = -1;

        public GameDefinition Definition { get; }
        public int BoardSize => Definition.BoardSize;

        public byte NPlayers { get; set; }
        public bool HardBankruptcy { get; set; }
        public bool JailPresent { get; set; } = true;
        public bool ForceAuctions { get; set; }
        public bool StrictPresence { get; set; } = true;
        public byte WinCondition { get; set; }
        public int TravelCarryMoneyLimit { get; set; } = 1000;
        public int TravelCarryCardLimit { get; set; } = 3;

        public List<byte> BankruptPlayers { get; } = [];
        public List<Timeline> Timelines { get; } = [];
        public bool IsGameEnded { get; private set; }
        public IReadOnlyList<byte> Winners => _winners;
        private byte _playerTurn;
        public byte PlayerTurn
        {
            get => _playerTurn;
            set
            {
                if (_playerTurn == value)
                {
                    return;
                }

                _playerTurn = value;
                PlayerTurnChanged?.Invoke(value);
            }
        }
        public IReadOnlyList<Token> ActiveTokens => _activeTokens;

        public Space[] Spaces { get; }
        public List<List<Space>> Blocks { get; } = [];

        public List<Card> ChanceDeck { get; } = [];
        public List<Card> CommunityChestDeck { get; } = [];
        internal EventLog EventLog { get; } = new();
        internal Marketplace Marketplace { get; }
        private string[] _playerNames = [];

        public Random Rng { get; }

        internal Action<byte>? GlobalBankruptcyHandler { get; set; }

        public event Action<Token>? TokenUpdated;
        public event Action<Timeline>? TimelineUpdated;
        public event Action<Board, byte>? MoneyChanged;
        public event Action<Board, byte>? CardsChanged;
        public event Action<Board, byte>? PropertyChanged;
        public event Action<byte>? PlayerTurnChanged;
        public event Action? ActiveTokensChanged;
        public event Action? GameEndedChanged;

        public GameState(int? randomSeed = null)
            : this(ClassicGameDefinition.CreateClassic(), randomSeed)
        {
        }

        public GameState(GameDefinition definition, int? randomSeed = null)
        {
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            Definition.Validate();
            Spaces = new Space[BoardSize];
            Marketplace = new Marketplace(this);
            Rng = randomSeed.HasValue ? new Random(randomSeed.Value) : new Random();
            _playerTurn = 0;
        }

        public bool IsPlayerGloballyBankrupt(byte playerId)
        {
            return playerId >= NPlayers || BankruptPlayers.Contains(playerId);
        }

        public bool IsPlayerBankruptOnBoard(Board? board, byte playerId)
        {
            return board == null
                || IsPlayerGloballyBankrupt(playerId)
                || playerId >= board.Bankruptcies.Length
                || board.Bankruptcies[playerId];
        }

        public bool IsTimelineAvailableToPlayer(int dimension, byte playerId)
        {
            if (dimension < 0
                || dimension >= Timelines.Count
                || IsPlayerGloballyBankrupt(playerId))
            {
                return false;
            }

            Timeline timeline = Timelines[dimension];
            return !timeline.Ended
                && timeline.Boards.Count > 0
                && !IsPlayerBankruptOnBoard(timeline.Boards[^1], playerId);
        }

        internal void NotifyTokenUpdated(Token token)
        {
            TokenUpdated?.Invoke(token);
        }

        internal void NotifyTimelineUpdated(Timeline timeline)
        {
            TimelineUpdated?.Invoke(timeline);
        }

        internal void NotifyMoneyChanged(Board board, byte playerId)
        {
            MoneyChanged?.Invoke(board, playerId);
        }

        internal void NotifyCardsChanged(Board board, byte playerId)
        {
            CardsChanged?.Invoke(board, playerId);
        }

        internal void NotifyPropertyChanged(Board board, byte spaceIndex)
        {
            PropertyChanged?.Invoke(board, spaceIndex);
        }

        internal void RebuildActiveTokens()
        {
            _activeTokens.Clear();

            if (IsGameEnded)
            {
                _activeTokenCursor = -1;
                ActiveTokensChanged?.Invoke();
                return;
            }

            foreach (Timeline timeline in Timelines)
            {
                if (timeline.Boards.Count == 0)
                {
                    continue;
                }

                foreach (Token token in timeline.Boards[^1].Tokens)
                {
                    if (token.CanRoll)
                    {
                        _activeTokens.Add(token);
                    }
                }
            }

            _activeTokenCursor = -1;
            ActiveTokensChanged?.Invoke();
        }

        internal void SyncRoundActiveToken(Token token)
        {
            int index = _activeTokens.IndexOf(token);
            if (IsGameEnded)
            {
                RemoveActiveToken(token, index);
                return;
            }

            if (IsRoundActiveToken(token))
            {
                if (index < 0)
                {
                    _activeTokens.Add(token);
                    ActiveTokensChanged?.Invoke();
                }

                return;
            }

            RemoveActiveToken(token, index);
        }

        internal bool TryCycleActiveToken(int direction, out Token? token)
        {
            token = null;

            if (_activeTokens.Count == 0)
            {
                return false;
            }

            int offset = direction < 0 ? -1 : 1;
            int nextIndex = _activeTokenCursor < 0 || _activeTokenCursor >= _activeTokens.Count
                ? (offset > 0 ? 0 : _activeTokens.Count - 1)
                : (_activeTokenCursor + offset + _activeTokens.Count) % _activeTokens.Count;

            _activeTokenCursor = nextIndex;
            token = _activeTokens[nextIndex];
            return true;
        }

        internal void RequestGlobalBankruptcy(byte playerId)
        {
            GlobalBankruptcyHandler?.Invoke(playerId);
        }

        internal void ClearGameEnd()
        {
            bool changed = IsGameEnded || _winners.Count > 0;
            IsGameEnded = false;
            _winners.Clear();
            if (changed)
            {
                GameEndedChanged?.Invoke();
            }
        }

        internal void EndGame(IEnumerable<byte> winners)
        {
            if (IsGameEnded)
            {
                return;
            }

            IsGameEnded = true;
            _winners.Clear();
            foreach (byte winner in winners)
            {
                if (winner < NPlayers && !_winners.Contains(winner))
                {
                    _winners.Add(winner);
                }
            }

            DisableAllTokenRolling();
            _activeTokens.Clear();
            _activeTokenCursor = -1;
            ActiveTokensChanged?.Invoke();
            GameEndedChanged?.Invoke();
        }

        internal void RestoreGameEnd(bool isGameEnded, IEnumerable<byte>? winners)
        {
            List<byte> restoredWinners = [];
            if (winners != null)
            {
                foreach (byte winner in winners)
                {
                    if (winner < NPlayers && !restoredWinners.Contains(winner))
                    {
                        restoredWinners.Add(winner);
                    }
                }
            }

            bool changed = IsGameEnded != isGameEnded || !_winners.SequenceEqual(restoredWinners);
            IsGameEnded = isGameEnded;
            _winners.Clear();
            _winners.AddRange(restoredWinners);

            if (IsGameEnded)
            {
                DisableAllTokenRolling();
            }

            RebuildActiveTokens();
            if (changed)
            {
                GameEndedChanged?.Invoke();
            }
        }

        internal void SetPlayerNames(IEnumerable<string> names)
        {
            _playerNames = [.. names];
        }

        internal string GetPlayerName(byte playerId)
        {
            return playerId < _playerNames.Length && !string.IsNullOrWhiteSpace(_playerNames[playerId])
                ? _playerNames[playerId]
                : $"Player{playerId + 1}";
        }

        private bool IsRoundActiveToken(Token token)
        {
            if (IsGameEnded || !token.CanRoll || token.Dimension < 0 || token.Dimension >= Timelines.Count)
            {
                return false;
            }

            Timeline timeline = Timelines[token.Dimension];
            if (timeline.Boards.Count == 0)
            {
                return false;
            }

            return token.GetBoard() == timeline.Boards[^1];
        }

        private void RemoveActiveToken(Token token, int index = -1)
        {
            index = index >= 0 ? index : _activeTokens.IndexOf(token);
            if (index < 0)
            {
                return;
            }

            _activeTokens.RemoveAt(index);
            ActiveTokensChanged?.Invoke();

            if (_activeTokens.Count == 0)
            {
                _activeTokenCursor = -1;
                return;
            }

            if (index < _activeTokenCursor)
            {
                --_activeTokenCursor;
                return;
            }

            if (index == _activeTokenCursor)
            {
                _activeTokenCursor = (_activeTokenCursor - 1 + _activeTokens.Count) % _activeTokens.Count;
            }
        }

        private void DisableAllTokenRolling()
        {
            foreach (Timeline timeline in Timelines)
            {
                foreach (Board board in timeline.Boards)
                {
                    foreach (Token token in board.Tokens)
                    {
                        token.SetCanRoll(false);
                    }

                    foreach (Token token in board.FutureTokens)
                    {
                        token.SetCanRoll(false);
                    }
                }
            }
        }
    }
}
