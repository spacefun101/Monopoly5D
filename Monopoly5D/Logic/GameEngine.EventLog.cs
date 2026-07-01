using Monopoly5D.Trading;

namespace Monopoly5D
{
    public sealed partial class GameEngine
    {
        internal void LogCardPlayed(Board board, byte playerId, Card card)
        {
            LogEvent(
                EventLogCategory.Card,
                $"{PlayerName(playerId)} played {card.Title} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForCard(board, card, playerId));
        }

        internal void LogTradeRatified(TradeProposal proposal)
        {
            LogEvent(
                EventLogCategory.Trade,
                $"{PlayerName(proposal.OfferingPlayer)} and {PlayerName(proposal.ReceivingPlayer)} have ratified {proposal.Name}",
                1,
                tradeSnapshot: EventLogTradeSnapshot.Capture(State, proposal));
        }

        internal void LogPlayerJoined(byte playerId)
        {
            LogEvent(
                EventLogCategory.Game,
                $"{PlayerName(playerId)} joined the game",
                2);
        }

        internal void LogPlayerLeft(byte playerId)
        {
            LogEvent(
                EventLogCategory.Game,
                $"{PlayerName(playerId)} left the game",
                2);
        }

        private void LogEvent(
            EventLogCategory category,
            string message,
            int importance,
            EventLogTarget? target = null,
            string? details = null,
            EventLogTradeSnapshot? tradeSnapshot = null)
        {
            State.EventLog.Add(category, message, importance, target, details, tradeSnapshot);
        }

        private string PlayerName(byte playerId)
        {
            return State.GetPlayerName(playerId);
        }

        private string SpaceName(byte spaceIndex)
        {
            return spaceIndex < State.Spaces.Length ? State.Spaces[spaceIndex].Name : $"Space {spaceIndex + 1}";
        }

        private void LogPropertyBought(Board board, byte playerId, byte spaceIndex)
        {
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(playerId)} bought {SpaceName(spaceIndex)} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForSpace(board, spaceIndex, playerId));
        }

        internal void LogAuctionStarted(Board board, byte spaceIndex, byte hostPlayerId)
        {
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(hostPlayerId)} started an auction for {SpaceName(spaceIndex)} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForSpace(board, spaceIndex, hostPlayerId),
                EventLogDetails.AuctionStarted);
        }

        private void LogAuctionPropertyBought(Board board, byte spaceIndex, byte hostPlayerId, byte winnerPlayerId)
        {
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(winnerPlayerId)} bought {SpaceName(spaceIndex)} on Timeline {board.Dimension + 1} at {PlayerName(hostPlayerId)}'s auction",
                2,
                EventLogTarget.ForSpace(board, spaceIndex, winnerPlayerId));
        }

        private void LogPropertyMortgage(Board board, byte playerId, byte spaceIndex, bool paid)
        {
            string action = paid ? "paid the mortgage on" : "mortgaged";
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(playerId)} {action} {SpaceName(spaceIndex)} in Timeline {board.Dimension + 1}",
                3,
                EventLogTarget.ForSpace(board, spaceIndex, playerId));
        }

        private void LogDeedSuperposition(Token token, Board source, Board target, byte spaceIndex, byte sourceOwner, byte targetOwner)
        {
            string sourceOwnerName = sourceOwner < State.NPlayers ? PlayerName(sourceOwner) : "unowned";
            string targetOwnerName = targetOwner < State.NPlayers ? PlayerName(targetOwner) : "unowned";
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(token.PlayerId)} swapped {SpaceName(spaceIndex)} ownership between Timeline {source.Dimension + 1} and Timeline {target.Dimension + 1}",
                2,
                EventLogTarget.ForSpace(source, spaceIndex, token.PlayerId),
                $"Timeline {source.Dimension + 1}: {sourceOwnerName} -> {targetOwnerName}\nTimeline {target.Dimension + 1}: {targetOwnerName} -> {sourceOwnerName}");
        }

        private void LogDevelopmentChanged(Board board, byte playerId, byte spaceIndex, byte beforeValue, byte afterValue, bool sold)
        {
            int beforeDevelopment = GetStreetDevelopment(beforeValue);
            int afterDevelopment = GetStreetDevelopment(afterValue);
            if (beforeDevelopment == afterDevelopment)
            {
                return;
            }

            bool hotel = sold
                ? beforeDevelopment >= 5
                : afterDevelopment >= 5;
            string verb = sold ? "sold" : "built";
            string building = hotel ? "hotel" : "house";
            LogEvent(
                EventLogCategory.Property,
                $"{PlayerName(playerId)} {verb} a {building} on {SpaceName(spaceIndex)} in Timeline {board.Dimension + 1}",
                3,
                EventLogTarget.ForSpace(board, spaceIndex, playerId));
        }

        private void LogRentPayment(Board board, byte payerId, byte receiverId, byte spaceIndex, int amount)
        {
            SpaceCategory category = State.Spaces[spaceIndex].Category;
            string noun = category switch
            {
                SpaceCategory.Railroad => "fares",
                SpaceCategory.ElectricCompany or SpaceCategory.WaterWorks => "fees",
                _ => "rent"
            };
            string propertyType = category switch
            {
                SpaceCategory.Railroad => "at",
                SpaceCategory.ElectricCompany or SpaceCategory.WaterWorks => "at",
                _ => "at"
            };
            LogEvent(
                EventLogCategory.Money,
                $"{PlayerName(payerId)} paid {PlayerName(receiverId)} ${amount} in {noun} {propertyType} {SpaceName(spaceIndex)} in Timeline {board.Dimension + 1}",
                3,
                EventLogTarget.ForSpace(board, spaceIndex, payerId));
        }

        private void LogSoftBankruptcy(Board board, byte playerId)
        {
            LogEvent(
                EventLogCategory.Bankrupt,
                $"{PlayerName(playerId)} declared bankruptcy on Timeline {board.Dimension + 1}",
                1,
                EventLogTarget.ForBoard(board, playerId));
        }

        private void LogHardBankruptcy(byte playerId)
        {
            LogEvent(
                EventLogCategory.Bankrupt,
                $"{PlayerName(playerId)} declared bankruptcy",
                1);
        }

        private void LogCardDrawn(Token token, Card card)
        {
            Board? board = token.GetBoard();
            EventLogTarget? target = board == null
                ? new EventLogTarget(playerId: token.PlayerId, card: card)
                : EventLogTarget.ForCard(board, card, token.PlayerId);
            int timelineNumber = board?.Dimension + 1 ?? token.Dimension + 1;
            LogEvent(
                EventLogCategory.Card,
                $"{PlayerName(token.PlayerId)} drew {card.Title} on Timeline {timelineNumber}",
                2,
                target);
        }

        private void LogTurnAdvanced()
        {
            LogEvent(
                EventLogCategory.Game,
                $"It is now {PlayerName(State.PlayerTurn)}'s turn",
                1);
        }

        private void LogGameEnded(IReadOnlyList<byte> winners)
        {
            LogEvent(
                EventLogCategory.Game,
                CreateGameEndedMessage(winners),
                0);
        }

        private string CreateGameEndedMessage(IReadOnlyList<byte> winners)
        {
            if (winners.Count == 0)
            {
                return "The game has ended with no winner.";
            }

            if (winners.Count == 1)
            {
                return $"{PlayerName(winners[0])} won.";
            }

            if (winners.Count == 2)
            {
                return $"{PlayerName(winners[0])} and {PlayerName(winners[1])} won.";
            }

            string[] names = new string[winners.Count];
            for (int i = 0; i < winners.Count; ++i)
            {
                names[i] = PlayerName(winners[i]);
            }

            return $"{string.Join(", ", names[..^1])}, and {names[^1]} won.";
        }

        private void LogTimelineEnded(Timeline timeline)
        {
            LogEvent(
                EventLogCategory.Time,
                $"Timeline {timeline.Dimension + 1} has ended",
                2,
                timeline.Boards.Count == 0 ? null : EventLogTarget.ForBoard(timeline.Boards[^1]));
        }

        private void LogTimelineBranched(Token token, Board branchParent)
        {
            LogEvent(
                EventLogCategory.Time,
                $"{PlayerName(token.PlayerId)} branched Timeline {State.Timelines.Count} off of Timeline {branchParent.Dimension + 1} Month {branchParent.Month}",
                1,
                EventLogTarget.ForBoard(branchParent, token.PlayerId));
        }

        private void LogTravelCarry(Token token, Board source, Board destination, int moneyCarried, int cardsCarried)
        {
            if (moneyCarried <= 0 && cardsCarried <= 0)
            {
                return;
            }

            string transfer = (moneyCarried, cardsCarried) switch
            {
                (> 0, 0) => $"${moneyCarried}",
                (0, 1) => "a card",
                (0, > 1) => $"{cardsCarried} cards",
                (> 0, 1) => $"${moneyCarried} and a card",
                _ => $"${moneyCarried} and {cardsCarried} cards"
            };
            LogEvent(
                EventLogCategory.Multiverse,
                $"{PlayerName(token.PlayerId)} transferred {transfer} from Timeline {source.Dimension + 1} to Timeline {destination.Dimension + 1}",
                3,
                EventLogTarget.ForBoard(destination, token.PlayerId));
        }

        private void LogArmageddonStarted(Token token, Board board)
        {
            LogEvent(
                EventLogCategory.Time,
                $"{PlayerName(token.PlayerId)} has unleashed armageddon upon Timeline {board.Dimension + 1}",
                1,
                EventLogTarget.ForBoard(board, token.PlayerId));
        }

        private void LogTimelineFrozen(Board board, int months)
        {
            LogEvent(
                EventLogCategory.Time,
                $"Timeline {board.Dimension + 1} was frozen for {months} months",
                2,
                EventLogTarget.ForBoard(board));
        }

        private void LogOtherTimelinesFrozen(int exceptDimension, int months)
        {
            LogEvent(
                EventLogCategory.Time,
                $"All timelines except Timeline {exceptDimension + 1} were frozen for {months} months",
                2);
        }

        private void LogForcedTimeTravel(byte actorPlayerId, Token target, int months, bool future)
        {
            LogEvent(
                EventLogCategory.Time,
                $"{PlayerName(actorPlayerId)} forced {PlayerName(target.PlayerId)} to travel {months} months into the {(future ? "future" : "past")}",
                2,
                target.GetBoard() == null ? null : EventLogTarget.ForBoard(target.GetBoard()!, target.PlayerId));
        }

        private void LogFutureTravel(Token token, Board board, int months)
        {
            LogEvent(
                EventLogCategory.Time,
                $"{PlayerName(token.PlayerId)} traveled {months} months into the future on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForBoard(board, token.PlayerId));
        }

        private void LogTokenKilled(byte actorPlayerId, Token target, Board board)
        {
            LogEvent(
                EventLogCategory.Token,
                $"{PlayerName(actorPlayerId)} killed {PlayerName(target.PlayerId)} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForBoard(board, target.PlayerId));
        }

        private void LogTokenCloned(byte actorPlayerId, byte clonePlayerId, Board board)
        {
            LogEvent(
                EventLogCategory.Token,
                $"{PlayerName(actorPlayerId)} cloned {PlayerName(clonePlayerId)} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForBoard(board, clonePlayerId));
        }

        private void LogTokenImprisoned(byte actorPlayerId, Token target, Board board)
        {
            LogEvent(
                EventLogCategory.Token,
                $"{PlayerName(actorPlayerId)} imprisoned {PlayerName(target.PlayerId)} on Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForBoard(board, target.PlayerId));
        }

        private void LogCardOrMoneyTimelineTransfer(Token token, Board source, Board destination, int money, int cards)
        {
            LogTravelCarry(token, source, destination, Math.Max(0, money), Math.Max(0, cards));
        }
    }
}
