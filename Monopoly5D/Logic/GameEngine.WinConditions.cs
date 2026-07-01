using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed partial class GameEngine
    {
        private enum WinConditionKind : byte
        {
            FirstMonopoly = 0,
            ThirdMonopoly = 1,
            FifthMonopoly = 2,
            TenthMonopoly = 3,
            LastBankruptcy = 4,
            RichestByYear2 = 5,
            RichestByYear3 = 6,
            RichestByYear4 = 7,
            RichestByYear6 = 8,
            RichestByYear8 = 9,
            RichestByYear10 = 10,
            Endless = 11
        }

        private bool TryEndGameAfterTurnAdvance()
        {
            if (State.IsGameEnded)
            {
                return true;
            }

            List<byte> winners = EvaluateWinners();
            if (winners.Count > 0)
            {
                EndGame(winners);
                return true;
            }

            if (IsGameStalemated())
            {
                EndGame([]);
                return true;
            }

            return false;
        }

        private void EndGame(IReadOnlyList<byte> winners)
        {
            State.EndGame(winners);
            LogGameEnded(winners);
        }

        private List<byte> EvaluateWinners()
        {
            return GetWinConditionKind() switch
            {
                WinConditionKind.FirstMonopoly => GetLastStandingTimelineWinners(1),
                WinConditionKind.ThirdMonopoly => GetLastStandingTimelineWinners(3),
                WinConditionKind.FifthMonopoly => GetLastStandingTimelineWinners(5),
                WinConditionKind.TenthMonopoly => GetLastStandingTimelineWinners(10),
                WinConditionKind.LastBankruptcy => GetLastBankruptcyWinners(),
                WinConditionKind.RichestByYear2 => GetRichestByYearWinners(24),
                WinConditionKind.RichestByYear3 => GetRichestByYearWinners(36),
                WinConditionKind.RichestByYear4 => GetRichestByYearWinners(48),
                WinConditionKind.RichestByYear6 => GetRichestByYearWinners(72),
                WinConditionKind.RichestByYear8 => GetRichestByYearWinners(96),
                WinConditionKind.RichestByYear10 => GetRichestByYearWinners(120),
                _ => []
            };
        }

        private WinConditionKind GetWinConditionKind()
        {
            return Enum.IsDefined(typeof(WinConditionKind), State.WinCondition)
                ? (WinConditionKind)State.WinCondition
                : WinConditionKind.FirstMonopoly;
        }

        private List<byte> GetLastStandingTimelineWinners(int requiredTimelineCount)
        {
            int[] lastStandingCounts = new int[State.NPlayers];

            foreach (Board board in GetLivePresentBoards())
            {
                byte? lastStanding = GetOnlySolventPlayerOnBoard(board);
                if (lastStanding.HasValue)
                {
                    lastStandingCounts[lastStanding.Value]++;
                }
            }

            List<byte> winners = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (lastStandingCounts[playerId] >= requiredTimelineCount)
                {
                    winners.Add(playerId);
                }
            }

            return winners;
        }

        private List<byte> GetLastBankruptcyWinners()
        {
            List<byte> neverBankruptPlayers = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (!HasPlayerDeclaredBankruptcyAnywhere(playerId))
                {
                    neverBankruptPlayers.Add(playerId);
                }
            }

            return neverBankruptPlayers.Count == 1 ? neverBankruptPlayers : [];
        }

        private List<byte> GetRichestByYearWinners(int targetMonth)
        {
            if (!HasAnyTimelineReachedMonth(targetMonth))
            {
                return [];
            }

            List<Board> liveBoards = GetLivePresentBoards();
            if (liveBoards.Count == 0)
            {
                return [];
            }

            long[] totals = new long[State.NPlayers];
            bool[] eligible = new bool[State.NPlayers];

            foreach (Board board in liveBoards)
            {
                int[] netWorths = board.GetNetWorths();
                for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
                {
                    if (IsPlayerSolventOnBoard(board, playerId))
                    {
                        eligible[playerId] = true;
                        totals[playerId] += netWorths[playerId];
                    }
                }
            }

            long best = long.MinValue;
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (eligible[playerId])
                {
                    best = Math.Max(best, totals[playerId]);
                }
            }

            if (best == long.MinValue)
            {
                return [];
            }

            List<byte> winners = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (eligible[playerId] && totals[playerId] == best)
                {
                    winners.Add(playerId);
                }
            }

            return winners;
        }

        private bool IsGameStalemated()
        {
            List<Board> liveBoards = GetLivePresentBoards();
            return liveBoards.Count == 0
                || !HasAnySolventPlayerOnLiveBoard(liveBoards)
                || !HasAnyPresentOrFutureTokenOnLiveBoard(liveBoards);
        }

        private List<Board> GetLivePresentBoards()
        {
            List<Board> boards = [];
            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Ended || timeline.Boards.Count == 0)
                {
                    continue;
                }

                boards.Add(timeline.Boards[^1]);
            }

            return boards;
        }

        private bool HasAnyTimelineReachedMonth(int targetMonth)
        {
            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Boards.Count > 0 && timeline.Boards[^1].Month >= targetMonth)
                {
                    return true;
                }
            }

            return false;
        }

        private byte? GetOnlySolventPlayerOnBoard(Board board)
        {
            byte? solventPlayer = null;
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (!IsPlayerSolventOnBoard(board, playerId))
                {
                    continue;
                }

                if (solventPlayer.HasValue)
                {
                    return null;
                }

                solventPlayer = playerId;
            }

            return solventPlayer;
        }

        private bool HasPlayerDeclaredBankruptcyAnywhere(byte playerId)
        {
            if (State.BankruptPlayers.Contains(playerId))
            {
                return true;
            }

            foreach (Timeline timeline in State.Timelines)
            {
                foreach (Board board in timeline.Boards)
                {
                    if (playerId < board.Bankruptcies.Length && board.Bankruptcies[playerId])
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasAnySolventPlayerOnLiveBoard(IReadOnlyList<Board> liveBoards)
        {
            foreach (Board board in liveBoards)
            {
                for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
                {
                    if (IsPlayerSolventOnBoard(board, playerId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool HasAnyPresentOrFutureTokenOnLiveBoard(IReadOnlyList<Board> liveBoards)
        {
            foreach (Board board in liveBoards)
            {
                foreach (Token token in board.Tokens)
                {
                    if (IsTokenRelevantForProgress(token, board))
                    {
                        return true;
                    }
                }

                foreach (Token token in board.FutureTokens)
                {
                    if (IsTokenRelevantForProgress(token, board))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsTokenRelevantForProgress(Token token, Board board)
        {
            return token.Dimension >= 0
                && token.PlayerId < State.NPlayers
                && IsPlayerSolventOnBoard(board, token.PlayerId);
        }

    }
}
