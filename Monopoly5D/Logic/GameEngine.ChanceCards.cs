using System;
using System.Collections.Generic;
using System.Linq;

namespace Monopoly5D
{
    public sealed partial class GameEngine
    {
        private const byte UnownedProperty = 255;

        public void DrawAdvanceRailroadDoubleRentCard(Token token, IReadOnlyList<int> values)
        {
            if (values.Count == 0 || values[0] < 0 || values[0] >= State.BoardSize)
            {
                return;
            }

            AdvanceToPropertyWithoutLanding(token, (byte)values[0], board =>
                ResolveChanceRailroadRent(token, board, token.Position, 2));
        }

        public void DrawAdvanceUtilityDiceRentCard(Token token, IReadOnlyList<int> values)
        {
            if (values.Count == 0 || values[0] < 0 || values[0] >= State.BoardSize)
            {
                return;
            }

            int diceCount = values.Count > 1 ? Math.Max(1, values[1]) : 2;
            int multiplier = values.Count > 2 ? values[2] : 20;
            AdvanceToPropertyWithoutLanding(token, (byte)values[0], board =>
                ResolveChanceUtilityRent(token, board, token.Position, diceCount, multiplier));
        }

        public void DrawStartOverCard(Token token, IReadOnlyList<int> values)
        {
            TimeTravelPast(token, int.MaxValue, allowCarryPossessions: false, afterTravel: (_, _) =>
            {
                ForceMoveTokenToPosition(token, State.Definition.StartSpaceIndex);
                token.DoublesRolled = 0;
                token.SetCanRoll(token.PlayerId == State.PlayerTurn);
                State.RebuildActiveTokens();
            });
        }

        public void DrawBoardMoneyAllCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int amount = GetValue(values, 0);
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (IsPlayerSolventOnBoard(board, playerId))
                {
                    board.ChangeMoney(playerId, amount);
                }
            }
        }

        public void DrawAbsentTimelinePenaltyCard(Token token, IReadOnlyList<int> values)
        {
            int amount = Math.Abs(GetValue(values, 0, 100));
            foreach (Board board in GetPresentBoards(includeEnded: false))
            {
                if (IsPlayerSolventOnBoard(board, token.PlayerId) && !board.HasPresentPlayer(token.PlayerId))
                {
                    board.ChangeMoney(token.PlayerId, -amount);
                }
            }
        }

        public void DrawStarageWarsCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            List<byte> choices = GetOwnedPropertySpaces(board)
                .Where(spaceIndex => !board.HasPresentPlayer(board.Owners[spaceIndex]))
                .ToList();
            RequestPropertyChoice(token, board, choices, "Choose a property to auction", spaceIndex =>
            {
                byte hostPlayerId = board.Owners[spaceIndex];
                if (hostPlayerId == UnownedProperty)
                {
                    return;
                }

                board.SetOwner(spaceIndex, UnownedProperty);
                if (AuctionUiRequestHandler?.Invoke(board, spaceIndex, hostPlayerId) != true)
                {
                    board.SetOwner(spaceIndex, hostPlayerId);
                }
            });
        }

        public void DrawArmageddonCard(Token token, IReadOnlyList<int> values)
        {
            int targetAmount = Math.Max(1, GetValue(values, 0, 2000));
            int durationSeconds = Math.Max(1, GetValue(values, 1, 60));
            int inputMax = Math.Max(1, GetValue(values, 2, targetAmount));
            List<Board> choices = GetPresentBoards(includeEnded: false)
                .Where(board => board.HasPresentPlayer(token.PlayerId) && IsPlayerSolventOnBoard(board, token.PlayerId))
                .ToList();

            RequestBoardChoice(token, choices, "Choose timeline for Armageddon", board =>
            {
                LogArmageddonStarted(token, board);
                ArmageddonUiRequestHandler?.Invoke(token, board, targetAmount, durationSeconds, inputMax);
            });
        }

        public void DrawCommunityChestCardsCard(Token token, IReadOnlyList<int> values)
        {
            DrawWeightedDeckCards(token, State.Definition.CommunityChestDeck, GetValue(values, 0, 1), addDeferredCardsToHand: true);
        }

        public void DrawGoToJailCard(Token token, IReadOnlyList<int> values)
        {
            GoToJail(token);
        }

        public void DrawFreeHouseCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            List<byte> choices = GetStreetSpaces()
                .Where(spaceIndex => board.PropertyValues[spaceIndex] != 0
                    && board.PropertyValues[spaceIndex] < 7)
                .ToList();
            RequestPropertyChoice(token, board, choices, "Choose a street to improve", spaceIndex =>
            {
                byte currentValue = board.PropertyValues[spaceIndex];
                byte nextValue = currentValue <= 2 ? (byte)3 : (byte)Math.Min(7, currentValue + 1);
                board.SetHouses(spaceIndex, nextValue);
            });
        }

        public void DrawCollectFromPresentPlayersCard(Token token, IReadOnlyList<int> values)
        {
            TransferMoneyWithPresentPlayers(token, Math.Abs(GetValue(values, 0)), collecting: true);
        }

        public void DrawPayPresentPlayersCard(Token token, IReadOnlyList<int> values)
        {
            TransferMoneyWithPresentPlayers(token, Math.Abs(GetValue(values, 0)), collecting: false);
        }

        public void DrawSendMoneyToTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            int amount = Math.Abs(GetValue(values, 0));
            RequestBoardChoice(token, GetOtherPresentBoardsForPlayer(token, source), "Choose destination timeline", destination =>
            {
                if (!IsPlayerSolventOnBoard(destination, token.PlayerId))
                {
                    return;
                }

                source.ChangeMoney(token.PlayerId, -amount);
                destination.ChangeMoney(token.PlayerId, amount);
                LogCardOrMoneyTimelineTransfer(token, source, destination, amount, 0);
            });
        }

        public void DrawPullMoneyFromTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? destination = token.GetBoard();
            if (destination == null)
            {
                return;
            }

            int amount = Math.Abs(GetValue(values, 0));
            RequestBoardChoice(token, GetOtherPresentBoardsForPlayer(token, destination), "Choose source timeline", source =>
            {
                if (!IsPlayerSolventOnBoard(source, token.PlayerId))
                {
                    return;
                }

                source.ChangeMoney(token.PlayerId, -amount);
                destination.ChangeMoney(token.PlayerId, amount);
                LogCardOrMoneyTimelineTransfer(token, source, destination, amount, 0);
            });
        }

        public void DrawDiceMoneyCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            int amountPerPip = GetValue(values, 1, 1);
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                token.GetBoard()?.ChangeMoney(token.PlayerId, rolledTotal * amountPerPip),
                applyEffectAfterFailedTripleDoubles: true);
        }

        public void DrawDiceTimeTravelPastCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                TimeTravelPast(token, rolledTotal, allowCarryPossessions: false));
        }

        public void DrawDiceTimeTravelFutureCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                TimeTravelFuture(token, rolledTotal, allowCarryPossessions: false));
        }

        public void DrawDiceTimelineShiftCard(Token token, IReadOnlyList<int> values)
        {
            int direction = Math.Sign(GetValue(values, 0, 1));
            int diceCount = Math.Max(1, GetValue(values, 1, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                ShiftTokenTimeline(token, direction * rolledTotal, allowCarryPossessions: false));
        }

        public void DrawSacrificeCardCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null || token.PlayerId >= board.Cards.Length)
            {
                return;
            }

            List<Card> cards = [.. board.Cards[token.PlayerId]];
            if (cards.Count == 0)
            {
                board.ChangeMoney(token.PlayerId, -Math.Abs(GetValue(values, 0, 100)));
                return;
            }

            RequestCardChoice(token, board, cards, "Choose a card to sacrifice", card =>
                board.RemoveCard(token.PlayerId, card));
        }

        public void DrawMortgageAnyPropertyCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            RequestPropertyChoice(token, board, GetOwnedPropertySpaces(board), "Choose a property to mortgage", spaceIndex =>
                board.SetHouses(spaceIndex, 0));
        }

        public void DrawDiceFreezeThisTimelineCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                Timeline? timeline = GetTimeline(token.Dimension);
                if (timeline?.Boards.Count > 0)
                {
                    timeline.Freeze((byte)Math.Clamp(rolledTotal, 1, byte.MaxValue));
                    LogTimelineFrozen(timeline.Boards[^1], rolledTotal);
                }
            });
        }

        public void DrawDiceFreezeOtherTimelinesCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                FreezeOtherTimelines(token.Dimension, rolledTotal);
                LogOtherTimelinesFrozen(token.Dimension, rolledTotal);
            });
        }

        public void DrawFreezeThisTimelineCard(Token token, IReadOnlyList<int> values)
        {
            int months = GetValue(values, 0, 1);
            Timeline? timeline = GetTimeline(token.Dimension);
            if (timeline?.Boards.Count > 0)
            {
                timeline.Freeze((byte)Math.Clamp(months, 1, byte.MaxValue));
                LogTimelineFrozen(timeline.Boards[^1], months);
            }
        }

        public void DrawFreezeOtherTimelinesCard(Token token, IReadOnlyList<int> values)
        {
            int months = GetValue(values, 0, 1);
            FreezeOtherTimelines(token.Dimension, months);
            LogOtherTimelinesFrozen(token.Dimension, months);
        }

        public void DrawTimelineShiftCard(Token token, IReadOnlyList<int> values)
        {
            ShiftTokenTimeline(token, GetValue(values, 0), allowCarryPossessions: false);
        }

        public void DrawChanceCardsCard(Token token, IReadOnlyList<int> values)
        {
            DrawWeightedDeckCards(token, State.Definition.ChanceDeck, GetValue(values, 0, 1), addDeferredCardsToHand: false);
        }

        public void DrawSwapWithTokenCard(Token token, IReadOnlyList<int> values)
        {
            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            List<Token> targets = [];
            foreach (Board board in GetPresentBoards(includeEnded: false))
            {
                targets.AddRange(board.Tokens.Where(target => IsValidSwapTarget(token, source, target)));
            }

            RequestTokenChoice(token, source, targets, "Choose a token to swap with", target =>
            {
                Board? targetBoard = target.GetBoard();
                Board? currentSource = token.GetBoard();
                if (targetBoard == null || currentSource == null || ReferenceEquals(target, token))
                {
                    return;
                }

                byte sourcePosition = token.Position;
                byte targetPosition = target.Position;
                byte sourceJailTurns = token.JailTurns;
                byte targetJailTurns = target.JailTurns;
                Board originalSource = currentSource;
                Board originalTargetBoard = targetBoard;

                if (ReferenceEquals(currentSource, targetBoard))
                {
                    ForceMoveTokenToPosition(token, targetPosition, targetJailTurns);
                    ForceMoveTokenToPosition(target, sourcePosition, sourceJailTurns);
                    LogEvent(
                        EventLogCategory.Token,
                        $"{PlayerName(token.PlayerId)} on Timeline {originalSource.Dimension + 1} swapped places with {PlayerName(target.PlayerId)} on Timeline {originalTargetBoard.Dimension + 1}",
                        2,
                        EventLogTarget.ForBoard(originalSource, token.PlayerId));
                    return;
                }

                if (!IsValidSwapTarget(token, currentSource, target))
                {
                    return;
                }

                CompleteBoardTravel(
                    token,
                    currentSource,
                    targetBoard,
                    allowCarryPossessions: true,
                    afterMove: () =>
                    {
                        ForceMoveTokenToPosition(token, targetPosition, targetJailTurns);
                        target.MoveTo(currentSource);
                        ForceMoveTokenToPosition(target, sourcePosition, sourceJailTurns);
                        LogEvent(
                            EventLogCategory.Token,
                            $"{PlayerName(token.PlayerId)} on Timeline {originalSource.Dimension + 1} swapped places with {PlayerName(target.PlayerId)} on Timeline {originalTargetBoard.Dimension + 1}",
                            2,
                            EventLogTarget.ForBoard(originalTargetBoard, token.PlayerId));
                    });
            });
        }

        private bool IsValidSwapTarget(Token actor, Board source, Token target)
        {
            if (ReferenceEquals(actor, target))
            {
                return false;
            }

            Board? targetBoard = target.GetBoard();
            if (targetBoard == null)
            {
                return false;
            }

            return ReferenceEquals(source, targetBoard)
                || (!State.IsPlayerBankruptOnBoard(targetBoard, actor.PlayerId)
                    && !State.IsPlayerBankruptOnBoard(source, target.PlayerId));
        }

        public void DrawAddJailPassCard(Token token, IReadOnlyList<int> values)
        {
            token.JailPasses = (byte)Math.Clamp(token.JailPasses + Math.Max(1, GetValue(values, 0, 1)), 0, byte.MaxValue);
            State.NotifyTokenUpdated(token);
        }

        public void DrawDestroyTokenGiftMoneyCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int gift = Math.Abs(GetValue(values, 0, 100));
            int minTokens = Math.Max(1, GetValue(values, 1, 5));
            List<Token> targets = [.. board.Tokens.Where(target =>
                target.PlayerId != token.PlayerId && CountPresentTokens(target.PlayerId) >= minTokens)];
            RequestTokenChoice(token, board, targets, "Choose a token to destroy", target =>
            {
                byte targetPlayerId = target.PlayerId;
                LogTokenKilled(token.PlayerId, target, board);
                target.Destroy();
                if (targetPlayerId < board.Money.Length)
                {
                    board.ChangeMoney(targetPlayerId, gift);
                    board.ChangeMoney(token.PlayerId, -gift);
                }
            });
        }

        public void DrawStealAbsentCardCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            List<byte> players = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (playerId != token.PlayerId
                    && IsPlayerSolventOnBoard(board, playerId)
                    && !board.HasPresentPlayer(playerId)
                    && playerId < board.Cards.Length
                    && board.Cards[playerId].Count > 0)
                {
                    players.Add(playerId);
                }
            }

            RequestPlayerChoice(token, board, players, "Choose a player to steal from", playerId =>
            {
                RequestCardChoice(token, board, [.. board.Cards[playerId]], "Choose a card to steal", card =>
                {
                    board.RemoveCard(playerId, card);
                    board.AddCard(token.PlayerId, card);
                });
            });
        }

        public void DrawGiveCardToPlayerCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null || token.PlayerId >= board.Cards.Length || board.Cards[token.PlayerId].Count == 0)
            {
                return;
            }

            List<byte> players = GetSolventPlayers(board).Where(playerId => playerId != token.PlayerId).ToList();
            if (players.Count == 0)
            {
                return;
            }

            RequestCardChoice(token, board, [.. board.Cards[token.PlayerId]], "Choose a card to give", card =>
            {
                RequestPlayerChoice(token, board, players, "Choose a player to receive it", playerId =>
                {
                    board.RemoveCard(token.PlayerId, card);
                    board.AddCard(playerId, card);
                });
            });
        }

        public void DrawDiceAdvanceCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            int direction = Math.Sign(GetValue(values, 1, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                AdvanceToken(token, direction * rolledTotal));
        }

        public void DrawForfeitPropertyCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            RequestPropertyChoice(token, board, GetOwnedPropertySpaces(board), "Choose a property to forfeit", spaceIndex =>
                board.SetOwner(spaceIndex, UnownedProperty));
        }

        public void DrawCapitalPercentCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null || token.PlayerId >= board.Money.Length)
            {
                return;
            }

            int percent = GetValue(values, 0);
            int amount = Math.Abs(board.Money[token.PlayerId] * percent / 100);
            board.ChangeMoney(token.PlayerId, percent >= 0 ? amount : -amount);
        }

        public void DrawSendCardToTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? source = token.GetBoard();
            if (source == null || token.PlayerId >= source.Cards.Length || source.Cards[token.PlayerId].Count == 0)
            {
                return;
            }

            List<Board> destinations = GetOtherPresentBoardsForPlayer(token, source)
                .Where(board => State.IsTimelineAvailableToPlayer(board.Dimension, token.PlayerId))
                .ToList();
            if (destinations.Count == 0)
            {
                return;
            }

            RequestCardChoice(token, source, [.. source.Cards[token.PlayerId]], "Choose a card to send", card =>
            {
                RequestBoardChoice(token, destinations, "Choose destination timeline", destination =>
                {
                    source.RemoveCard(token.PlayerId, card);
                    destination.AddCard(token.PlayerId, card);
                    LogCardOrMoneyTimelineTransfer(token, source, destination, 0, 1);
                });
            });
        }

        public void DrawPullCardFromTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? destination = token.GetBoard();
            if (destination == null)
            {
                return;
            }

            List<Board> sourceBoards = GetOtherPresentBoardsForPlayer(token, destination)
                .Where(board => State.IsTimelineAvailableToPlayer(board.Dimension, token.PlayerId)
                    && token.PlayerId < board.Cards.Length
                    && board.Cards[token.PlayerId].Count > 0)
                .ToList();
            RequestBoardChoice(token, sourceBoards, "Choose source timeline", source =>
            {
                RequestCardChoice(token, source, [.. source.Cards[token.PlayerId]], "Choose a card to bring", card =>
                {
                    source.RemoveCard(token.PlayerId, card);
                    destination.AddCard(token.PlayerId, card);
                    LogCardOrMoneyTimelineTransfer(token, source, destination, 0, 1);
                });
            });
        }

        public void DrawCreateOtherPlayerTokenCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            List<byte> players = GetSolventPlayers(board).Where(playerId => playerId != token.PlayerId).ToList();
            RequestPlayerChoice(token, board, players, "Choose a player to clone", playerId =>
            {
                board.Tokens.Add(new Token(playerId, token.Position, board));
                State.RebuildActiveTokens();
                LogTokenCloned(token.PlayerId, playerId, board);
            });
        }

        public void DrawBranchPreviousBoardCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board?.Parent == null)
            {
                return;
            }

            State.Timelines.Add(new Timeline(board.Parent, State.Timelines.Count, State.PlayerTurn));
            LogTimelineBranched(token, board.Parent);
            State.RebuildActiveTokens();
        }

        public void DrawMoneyOnPresentTimelinesCard(Token token, IReadOnlyList<int> values)
        {
            int amount = GetValue(values, 0);
            foreach (Board board in GetPresentBoards(includeEnded: false))
            {
                if (IsPlayerSolventOnBoard(board, token.PlayerId) && board.HasPresentPlayer(token.PlayerId))
                {
                    board.ChangeMoney(token.PlayerId, amount);
                }
            }
        }

        public void DrawSendOtherTokenFutureCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int months = Math.Max(1, GetValue(values, 0, 1));
            RequestOtherTokenOnBoard(token, board, "Choose a token to send forward", target =>
            {
                LogForcedTimeTravel(token.PlayerId, target, months, future: true);
                TimeTravelFuture(target, months, allowCarryPossessions: false, logEvent: false);
            });
        }

        public void DrawDiceSendOtherTokenPastCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            RequestOtherTokenOnBoard(token, board, "Choose a token to send back", target =>
                BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                {
                    LogForcedTimeTravel(token.PlayerId, target, rolledTotal, future: false);
                    TimeTravelPast(target, rolledTotal, allowCarryPossessions: false, actingPlayerId: token.PlayerId);
                }));
        }

        public void DrawDiceSendOtherTokenFutureCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            RequestOtherTokenOnBoard(token, board, "Choose a token to send forward", target =>
                BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
                {
                    LogForcedTimeTravel(token.PlayerId, target, rolledTotal, future: true);
                    TimeTravelFuture(target, rolledTotal, allowCarryPossessions: false, logEvent: false);
                }));
        }

        public void DrawEvacuateTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            List<Board> destinations = GetOtherPresentBoards(source)
                .Where(destination => State.IsTimelineAvailableToPlayer(destination.Dimension, token.PlayerId)
                    && source.Tokens.Any(movingToken => IsPlayerSolventOnBoard(destination, movingToken.PlayerId)))
                .ToList();
            RequestBoardChoice(token, destinations, "Choose evacuation timeline", destination =>
            {
                List<Token> tokens = [.. source.Tokens];
                foreach (Token movingToken in tokens)
                {
                    if (IsPlayerSolventOnBoard(destination, movingToken.PlayerId))
                    {
                        movingToken.MoveTo(destination);
                    }
                }

                State.RebuildActiveTokens();
            });
        }

        public void DrawSendOtherTokenToJailCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            RequestOtherTokenOnBoard(token, board, "Choose a token to jail", target =>
            {
                if (GoToJail(target))
                {
                    LogTokenImprisoned(token.PlayerId, target, board);
                }
            });
        }

        public void DrawMoveSelfFutureCard(Token token, IReadOnlyList<int> values)
        {
            TimeTravelFuture(token, Math.Max(1, GetValue(values, 0, 1)), allowCarryPossessions: false);
        }

        public void DrawDiceMoveAllTokensFutureCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                Board? board = token.GetBoard();
                if (board == null)
                {
                    return;
                }

                foreach (Token movingToken in board.Tokens.ToArray())
                {
                    TimeTravelFuture(movingToken, rolledTotal, allowCarryPossessions: false);
                }
            });
        }

        public void DrawDiceMoveAllTokensPastCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                Board? board = token.GetBoard();
                if (board == null)
                {
                    return;
                }

                foreach (Token movingToken in board.Tokens.ToArray())
                {
                    TimeTravelPast(movingToken, rolledTotal, allowCarryPossessions: false, actingPlayerId: token.PlayerId);
                }
            });
        }

        public void DrawDiceTeleportAllTokensCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 1));
            int direction = Math.Sign(GetValue(values, 1, 1));
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                Board? board = token.GetBoard();
                if (board == null)
                {
                    return;
                }

                int distance = direction * rolledTotal;
                foreach (Token movingToken in board.Tokens.ToArray())
                {
                    ForceMoveTokenToPosition(movingToken, WrapPosition(movingToken.Position + distance));
                }
            });
        }

        public void DrawDuplicateCardCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null || token.PlayerId >= board.Cards.Length || board.Cards[token.PlayerId].Count == 0)
            {
                return;
            }

            int totalCopies = Math.Max(2, GetValue(values, 0, 3));
            RequestCardChoice(token, board, [.. board.Cards[token.PlayerId]], "Choose a card to duplicate", card =>
            {
                for (int i = 1; i < totalCopies; ++i)
                {
                    board.AddCard(token.PlayerId, new Card(card));
                }
            });
        }

        public void DrawGiftMoneyToPlayerCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int amount = Math.Abs(GetValue(values, 0));
            List<byte> players = GetSolventPlayers(board).Where(playerId => playerId != token.PlayerId).ToList();
            RequestPlayerChoice(token, board, players, "Choose a player to gift", playerId =>
            {
                board.ChangeMoney(token.PlayerId, -amount);
                board.ChangeMoney(playerId, amount);
            });
        }

        public void DrawAdvanceNearestRailroadDoubleRentCard(Token token, IReadOnlyList<int> values)
        {
            byte? destination = FindNextSpace(token.Position, static category => category == SpaceCategory.Railroad);
            if (destination.HasValue)
            {
                AdvanceToPropertyWithoutLanding(token, destination.Value, board =>
                    ResolveChanceRailroadRent(token, board, token.Position, 2));
            }
        }

        public void DrawAdvanceNearestUtilityDiceRentCard(Token token, IReadOnlyList<int> values)
        {
            int diceCount = Math.Max(1, GetValue(values, 0, 3));
            int multiplier = GetValue(values, 1, 10);
            byte? destination = FindNextSpace(token.Position, static category =>
                category is SpaceCategory.ElectricCompany or SpaceCategory.WaterWorks);
            if (destination.HasValue)
            {
                AdvanceToPropertyWithoutLanding(token, destination.Value, board =>
                    ResolveChanceUtilityRent(token, board, token.Position, diceCount, multiplier));
            }
        }

        public void DrawPropertyRepairFeesCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int houseFee = Math.Abs(GetValue(values, 0, 30));
            int hotelFee = Math.Abs(GetValue(values, 1, 100));
            int owed = 0;
            foreach (byte spaceIndex in GetStreetSpaces())
            {
                if (board.Owners[spaceIndex] != token.PlayerId)
                {
                    continue;
                }

                byte propertyValue = board.PropertyValues[spaceIndex];
                if (propertyValue == 7)
                {
                    owed += hotelFee;
                }
                else if (propertyValue > 2)
                {
                    owed += (propertyValue - 2) * houseFee;
                }
            }

            if (owed > 0)
            {
                board.ChangeMoney(token.PlayerId, -owed);
            }
        }

        public void DrawPaidTokenFutureCard(Token token, IReadOnlyList<int> values)
        {
            ResolvePaidTokenMovement(token, values, future: true);
        }

        public void DrawPaidTokenPastCard(Token token, IReadOnlyList<int> values)
        {
            ResolvePaidTokenMovement(token, values, future: false);
        }

        public void DrawPaidFreezeTimelineCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int costPerMonth = Math.Max(1, Math.Abs(GetValue(values, 0, 40)));
            int maxMonths = GetMaxPaidMonths(board, token.PlayerId, costPerMonth);
            List<Board> targetBoards = GetPresentBoards(includeEnded: false)
                .Where(targetBoard => State.IsTimelineAvailableToPlayer(targetBoard.Dimension, token.PlayerId))
                .ToList();

            RequestBoardChoice(token, targetBoards, "Choose timeline to freeze", targetBoard =>
            {
                RequestIntegerChoice(
                    token,
                    board,
                    1,
                    maxMonths,
                    "Months to freeze",
                    months =>
                    {
                        board.ChangeMoney(token.PlayerId, -months * costPerMonth);
                        GetTimeline(targetBoard.Dimension)?.Freeze((byte)months);
                        LogTimelineFrozen(targetBoard, months);
                    },
                    GetPaidMonthsDetailText(board, token.PlayerId, costPerMonth),
                    months => CanConfirmPaidMonths(board, token.PlayerId, months, costPerMonth),
                    showEvenWhenSingleChoice: true);
            });
        }

        public void DrawDeedSuperpositionCard(Token token, IReadOnlyList<int> values)
        {
            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            List<Board> targetBoards = GetOtherPresentBoards(source)
                .Where(board => State.IsTimelineAvailableToPlayer(board.Dimension, token.PlayerId))
                .ToList();
            if (targetBoards.Count == 0)
            {
                return;
            }

            RequestPropertyChoice(token, source, GetPropertySpaces(), "Choose property to superpose", spaceIndex =>
            {
                RequestBoardChoice(token, targetBoards, "Choose timeline to swap with", targetBoard =>
                {
                    byte sourceOwner = source.Owners[spaceIndex];
                    byte targetOwner = targetBoard.Owners[spaceIndex];
                    source.SetOwner(spaceIndex, targetOwner);
                    targetBoard.SetOwner(spaceIndex, sourceOwner);
                    LogDeedSuperposition(token, source, targetBoard, spaceIndex, sourceOwner, targetOwner);
                });
            });
        }

        public void DrawDestroyOneHouseOnBlockCard(Token token, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            List<byte> blockChoices = [.. GetStreetSpaces().Where(spaceIndex =>
            {
                IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
                return block != null && block.Any(blockSpaceIndex => board.PropertyValues[blockSpaceIndex] > 2);
            })];

            RequestPropertyChoice(token, board, blockChoices, "Choose a street block", spaceIndex =>
            {
                IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
                if (block == null)
                {
                    return;
                }

                foreach (byte blockSpaceIndex in block)
                {
                    if (board.PropertyValues[blockSpaceIndex] > 2)
                    {
                        board.SetHouses(blockSpaceIndex, (byte)(board.PropertyValues[blockSpaceIndex] - 1));
                    }
                }
            });
        }

        private void AdvanceToPropertyWithoutLanding(Token token, byte destination, Action<Board> afterArrive)
        {
            int distance = destination - token.Position;
            if (distance < 0)
            {
                distance += State.BoardSize;
            }

            AdvanceToken(
                token,
                distance,
                resolveLanding: false,
                afterAdvance: () =>
                {
                    Board? board = token.GetBoard();
                    if (board != null)
                    {
                        afterArrive(board);
                    }
                });
        }

        private void ResolveChanceRailroadRent(Token token, Board board, byte spaceIndex, int multiplier)
        {
            ResolveChancePropertyRent(token, board, spaceIndex, () => board.GetRent(spaceIndex) * Math.Max(1, multiplier));
        }

        private void ResolveChanceUtilityRent(Token token, Board board, byte spaceIndex, int diceCount, int multiplier)
        {
            if (!TryResolveUnownedChanceProperty(token, board, spaceIndex) || !CanPayChanceRent(token, board, spaceIndex))
            {
                return;
            }

            byte owner = board.Owners[spaceIndex];
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal =>
            {
                int rent = rolledTotal * multiplier;
                board.ChangeMoney(token.PlayerId, -rent);
                board.ChangeMoney(owner, rent);
                LogRentPayment(board, token.PlayerId, owner, spaceIndex, rent);
            });
        }

        private void ResolveChancePropertyRent(Token token, Board board, byte spaceIndex, Func<int> rentProvider)
        {
            if (!TryResolveUnownedChanceProperty(token, board, spaceIndex) || !CanPayChanceRent(token, board, spaceIndex))
            {
                return;
            }

            int rent = rentProvider();
            byte owner = board.Owners[spaceIndex];
            board.ChangeMoney(token.PlayerId, -rent);
            board.ChangeMoney(owner, rent);
            LogRentPayment(board, token.PlayerId, owner, spaceIndex, rent);
        }

        private bool TryResolveUnownedChanceProperty(Token token, Board board, byte spaceIndex)
        {
            if (board.Owners[spaceIndex] != UnownedProperty)
            {
                return true;
            }

            if (PropertyLandingUiRequestHandler?.Invoke(token, board, spaceIndex) == true)
            {
                return false;
            }

            if (IsStreetSpace(spaceIndex))
            {
                TryBuyStreet(board, token.PlayerId, spaceIndex);
            }
            else
            {
                TryBuySharedProperty(board, token.PlayerId, spaceIndex);
            }

            return false;
        }

        private bool CanPayChanceRent(Token token, Board board, byte spaceIndex)
        {
            byte owner = board.Owners[spaceIndex];
            return owner != UnownedProperty
                && owner != token.PlayerId
                && board.PropertyValues[spaceIndex] != 0
                && IsPlayerSolventOnBoard(board, owner);
        }

        private void TransferMoneyWithPresentPlayers(Token token, int amount, bool collecting)
        {
            Board? board = token.GetBoard();
            if (board == null || amount <= 0)
            {
                return;
            }

            foreach (byte playerId in board.GetPresentPlayers())
            {
                if (playerId == token.PlayerId || !IsPlayerSolventOnBoard(board, playerId))
                {
                    continue;
                }

                int signedAmount = collecting ? amount : -amount;
                board.ChangeMoney(token.PlayerId, signedAmount);
                board.ChangeMoney(playerId, -signedAmount);
            }
        }

        private void DrawWeightedDeckCards(Token token, IReadOnlyList<CardDefinition> definitions, int count, bool addDeferredCardsToHand)
        {
            Action completeSequence = RegisterPendingEffectCallback(static () => { });

            void DrawNext(int remaining)
            {
                if (remaining <= 0)
                {
                    completeSequence();
                    return;
                }

                DrawAndResolveWeightedDeckCard(
                    token,
                    definitions,
                    addDeferredCardsToHand,
                    afterResolved: () => DrawNext(remaining - 1));
            }

            DrawNext(Math.Max(0, count));
        }

        private void FreezeOtherTimelines(int sourceDimension, int months)
        {
            byte clampedMonths = (byte)Math.Clamp(months, 1, byte.MaxValue);
            foreach (Timeline timeline in State.Timelines)
            {
                if (!timeline.Ended && timeline.Dimension != sourceDimension)
                {
                    timeline.Freeze(clampedMonths);
                }
            }
        }

        private void ShiftTokenTimeline(Token token, int offset, bool allowCarryPossessions)
        {
            Board? source = token.GetBoard();
            if (source == null || offset == 0)
            {
                return;
            }

            List<Board> boards = GetPresentBoardsForPlayer(token.PlayerId);
            if (boards.Count <= 1)
            {
                return;
            }

            int sourceIndex = boards.FindIndex(board => board.Dimension == source.Dimension);
            if (sourceIndex < 0)
            {
                return;
            }

            int destinationIndex = (sourceIndex + offset) % boards.Count;
            if (destinationIndex < 0)
            {
                destinationIndex += boards.Count;
            }

            Board destination = boards[destinationIndex];
            if (!ReferenceEquals(destination, source))
            {
                MultiverseTravelSameSpace(token, destination.Dimension, allowCarryPossessions);
            }
        }

        private void RequestOtherTokenOnBoard(Token token, Board board, string title, Action<Token> onSelected)
        {
            List<Token> choices = [.. board.Tokens.Where(target => !ReferenceEquals(target, token))];
            RequestTokenChoice(token, board, choices, title, onSelected);
        }

        private void ResolvePaidTokenMovement(Token token, IReadOnlyList<int> values, bool future)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int costPerMonth = Math.Max(1, Math.Abs(GetValue(values, 0, 40)));
            int maxMonths = GetMaxPaidMonths(board, token.PlayerId, costPerMonth);

            RequestTokenChoice(token, board, [.. board.Tokens], future ? "Choose a token to send forward" : "Choose a token to send back", target =>
            {
                RequestIntegerChoice(
                    token,
                    board,
                    1,
                    maxMonths,
                    "Choose number of months",
                    months =>
                    {
                        board.ChangeMoney(token.PlayerId, -months * costPerMonth);
                        LogForcedTimeTravel(token.PlayerId, target, months, future);
                        if (future)
                        {
                            TimeTravelFuture(target, months, allowCarryPossessions: false, logEvent: false);
                        }
                        else
                        {
                            TimeTravelPast(target, months, allowCarryPossessions: false, actingPlayerId: token.PlayerId);
                        }
                    },
                    GetPaidMonthsDetailText(board, token.PlayerId, costPerMonth),
                    months => CanConfirmPaidMonths(board, token.PlayerId, months, costPerMonth),
                    showEvenWhenSingleChoice: true);
            });
        }

        private static int GetMaxPaidMonths(Board board, byte playerId, int costPerMonth)
        {
            int funds = playerId < board.Money.Length ? board.Money[playerId] : 0;
            return Math.Min(byte.MaxValue, Math.Max(1, funds / Math.Max(1, costPerMonth)));
        }

        private static bool CanConfirmPaidMonths(Board board, byte playerId, int months, int costPerMonth)
        {
            if (months <= 0)
            {
                return false;
            }

            int funds = playerId < board.Money.Length ? board.Money[playerId] : 0;
            return months == 1 || funds >= months * costPerMonth;
        }

        private static string GetPaidMonthsDetailText(Board board, byte playerId, int costPerMonth)
        {
            int funds = playerId < board.Money.Length ? board.Money[playerId] : 0;
            return $"Cost: ${costPerMonth} per month\nFunds: ${funds}";
        }

        private byte? FindNextSpace(byte currentPosition, Func<SpaceCategory, bool> predicate)
        {
            for (int distance = 1; distance <= State.BoardSize; ++distance)
            {
                byte position = WrapPosition(currentPosition + distance);
                if (predicate(State.Spaces[position].Category))
                {
                    return position;
                }
            }

            return null;
        }

        private byte WrapPosition(int position)
        {
            int wrapped = position % State.BoardSize;
            if (wrapped < 0)
            {
                wrapped += State.BoardSize;
            }

            return (byte)wrapped;
        }

        private Timeline? GetTimeline(int dimension)
        {
            return dimension >= 0 && dimension < State.Timelines.Count ? State.Timelines[dimension] : null;
        }

        private List<Board> GetPresentBoards(bool includeEnded)
        {
            List<Board> boards = [];
            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Boards.Count == 0 || (!includeEnded && timeline.Ended))
                {
                    continue;
                }

                boards.Add(timeline.Boards[^1]);
            }

            return boards;
        }

        private List<Board> GetOtherPresentBoards(Board source)
        {
            return GetPresentBoards(includeEnded: false)
                .Where(board => !ReferenceEquals(board, source))
                .ToList();
        }

        private List<Board> GetOtherPresentBoardsForPlayer(Token token, Board source)
        {
            return GetPresentBoardsForPlayer(token.PlayerId)
                .Where(board => !ReferenceEquals(board, source))
                .ToList();
        }

        private List<Board> GetPresentBoardsForPlayer(byte playerId)
        {
            List<Board> boards = [];
            foreach (Board board in GetPresentBoards(includeEnded: false))
            {
                if (IsPlayerSolventOnBoard(board, playerId))
                {
                    boards.Add(board);
                }
            }

            boards.Sort(static (left, right) => left.Dimension.CompareTo(right.Dimension));
            return boards;
        }

        private List<byte> GetSolventPlayers(Board board)
        {
            List<byte> players = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (IsPlayerSolventOnBoard(board, playerId))
                {
                    players.Add(playerId);
                }
            }

            return players;
        }

        private bool IsPlayerSolventOnBoard(Board board, byte playerId)
        {
            return !State.IsPlayerBankruptOnBoard(board, playerId);
        }

        private List<byte> GetStreetSpaces()
        {
            List<byte> spaceIndices = [];
            for (int i = 0; i < State.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if (IsStreetSpace(spaceIndex))
                {
                    spaceIndices.Add(spaceIndex);
                }
            }

            return spaceIndices;
        }

        private List<byte> GetPropertySpaces()
        {
            List<byte> spaceIndices = [];
            for (int i = 0; i < State.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if (IsStreetSpace(spaceIndex) || IsSharedPropertySpace(spaceIndex))
                {
                    spaceIndices.Add(spaceIndex);
                }
            }

            return spaceIndices;
        }

        private List<byte> GetOwnedPropertySpaces(Board board)
        {
            List<byte> choices = [];
            for (int i = 0; i < State.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if ((IsStreetSpace(spaceIndex) || IsSharedPropertySpace(spaceIndex)) && board.Owners[spaceIndex] != UnownedProperty)
                {
                    choices.Add(spaceIndex);
                }
            }

            return choices;
        }

        private int CountPresentTokens(byte playerId)
        {
            int count = 0;
            foreach (Board board in GetPresentBoards(includeEnded: false))
            {
                foreach (Token token in board.Tokens)
                {
                    if (token.PlayerId == playerId)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        private static int GetValue(IReadOnlyList<int> values, int index, int fallback = 0)
        {
            return index >= 0 && index < values.Count ? values[index] : fallback;
        }

        private void RequestBoardChoice(Token token, IReadOnlyList<Board> boards, string title, Action<Board> onSelected)
        {
            List<Board> selectableBoards = [.. boards.Where(board => State.IsTimelineAvailableToPlayer(board.Dimension, token.PlayerId))];
            if (selectableBoards.Count == 0)
            {
                return;
            }

            Action<Board> selected = RegisterPendingEffectCallback(onSelected);
            if (selectableBoards.Count == 1 || BoardChoiceUiRequestHandler?.Invoke(token, selectableBoards, title, selected) != true)
            {
                selected(selectableBoards[0]);
            }
        }

        private void RequestPropertyChoice(Token token, Board board, IReadOnlyList<byte> spaces, string title, Action<byte> onSelected)
        {
            if (spaces.Count == 0)
            {
                return;
            }

            Action<byte> selected = RegisterPendingEffectCallback(onSelected);
            if (spaces.Count == 1 || PropertyChoiceUiRequestHandler?.Invoke(token, board, spaces, title, selected) != true)
            {
                selected(spaces[0]);
            }
        }

        private void RequestTokenChoice(Token token, Board board, IReadOnlyList<Token> tokens, string title, Action<Token> onSelected)
        {
            List<Token> selectableTokens = [.. tokens.Where(choice =>
            {
                Board? choiceBoard = choice.GetBoard();
                return choiceBoard != null && State.IsTimelineAvailableToPlayer(choiceBoard.Dimension, token.PlayerId);
            })];

            if (selectableTokens.Count == 0)
            {
                return;
            }

            Action<Token> selected = RegisterPendingEffectCallback(onSelected);
            if (selectableTokens.Count == 1 || TokenChoiceUiRequestHandler?.Invoke(token, board, selectableTokens, title, selected) != true)
            {
                selected(selectableTokens[0]);
            }
        }

        private void RequestPlayerChoice(Token token, Board board, IReadOnlyList<byte> players, string title, Action<byte> onSelected)
        {
            if (players.Count == 0)
            {
                return;
            }

            Action<byte> selected = RegisterPendingEffectCallback(onSelected);
            if (players.Count == 1 || PlayerChoiceUiRequestHandler?.Invoke(token, board, players, title, selected) != true)
            {
                selected(players[0]);
            }
        }

        private void RequestCardChoice(Token token, Board board, IReadOnlyList<Card> cards, string title, Action<Card> onSelected)
        {
            if (cards.Count == 0)
            {
                return;
            }

            Action<Card> selected = RegisterPendingEffectCallback(onSelected);
            if (cards.Count == 1 || CardChoiceUiRequestHandler?.Invoke(token, board, cards, title, selected) != true)
            {
                selected(cards[0]);
            }
        }

        private void RequestIntegerChoice(
            Token token,
            Board board,
            int min,
            int max,
            string title,
            Action<int> onSelected,
            string? detailText = null,
            Func<int, bool>? canConfirm = null,
            bool showEvenWhenSingleChoice = false)
        {
            if (max < min)
            {
                return;
            }

            Action<int> selected = RegisterPendingEffectCallback(onSelected);
            if ((!showEvenWhenSingleChoice && min == max)
                || IntegerChoiceUiRequestHandler?.Invoke(token, board, min, max, title, detailText, canConfirm, selected) != true)
            {
                selected(min);
            }
        }
    }
}
