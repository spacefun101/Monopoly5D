using System.Collections.Generic;
using System.Linq;

namespace Monopoly5D.Trading
{
    internal static class TradeProposalChangeMarker
    {
        public static void MarkCounterofferChanges(
            TradeProposal previous,
            TradeProposal replacement,
            byte proposingPlayer)
        {
            byte? notifiedPlayer = replacement.GetOtherPlayer(proposingPlayer);
            if (!notifiedPlayer.HasValue)
            {
                return;
            }

            byte viewer = notifiedPlayer.Value;
            replacement.MarkSeenByBoth();
            replacement.MarkUnseenBy(viewer);

            foreach (TimelineTradeProposal replacementTimeline in replacement.TimelineTrades)
            {
                replacementTimeline.MarkSeenByBoth();
                TimelineTradeProposal? previousTimeline = previous.TimelineTrades
                    .FirstOrDefault(timeline => timeline.Dimension == replacementTimeline.Dimension);
                if (previousTimeline == null)
                {
                    MarkEntireTimelineChanged(replacementTimeline, viewer);
                    continue;
                }

                MarkMoneyChanges(previousTimeline, replacementTimeline, viewer);
                MarkPropertyChanges(previousTimeline, replacementTimeline, viewer);
                MarkCardChanges(previousTimeline, replacementTimeline, viewer);
            }
        }

        private static void MarkEntireTimelineChanged(TimelineTradeProposal timelineTrade, byte viewer)
        {
            timelineTrade.MarkUnseenBy(viewer);
            timelineTrade.MarkCapitalUnseenBy(viewer);
            timelineTrade.MarkPropertiesUnseenBy(viewer);
            timelineTrade.MarkCardsUnseenBy(viewer);
            timelineTrade.OfferedMoney.MarkUnseenBy(viewer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
            timelineTrade.RequestedMoney.MarkUnseenBy(viewer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
            foreach (TradeObject<byte> property in timelineTrade.OfferedProperties.Concat(timelineTrade.RequestedProperties))
            {
                property.MarkUnseenBy(viewer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
            }

            foreach (TradeObject<Card> card in timelineTrade.OfferedCards.Concat(timelineTrade.RequestedCards))
            {
                card.MarkUnseenBy(viewer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
            }
        }

        private static void MarkMoneyChanges(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte viewer)
        {
            MarkMoneyChangeForPlayer(previous, replacement, replacement.OfferingPlayer, replacement.OfferedMoney, viewer);
            MarkMoneyChangeForPlayer(previous, replacement, replacement.ReceivingPlayer, replacement.RequestedMoney, viewer);
        }

        private static void MarkMoneyChangeForPlayer(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte playerId,
            TradeObject<int> replacementMoney,
            byte viewer)
        {
            int previousAmount = GetMoneyGivenBy(previous, playerId);
            if (previousAmount == replacementMoney.Value)
            {
                return;
            }

            replacement.MarkCapitalUnseenBy(viewer);
            replacementMoney.MarkUnseenBy(viewer, replacement.OfferingPlayer, replacement.ReceivingPlayer);
            if (previousAmount > 0 && replacementMoney.Value <= 0)
            {
                if (playerId == replacement.OfferingPlayer)
                {
                    replacement.MarkOfferedCapitalRemovalUnseenBy(viewer);
                }
                else if (playerId == replacement.ReceivingPlayer)
                {
                    replacement.MarkRequestedCapitalRemovalUnseenBy(viewer);
                }
            }
        }

        private static void MarkPropertyChanges(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte viewer)
        {
            MarkPropertyChangesForPlayer(previous, replacement, replacement.OfferingPlayer, replacement.OfferedProperties, viewer);
            MarkPropertyChangesForPlayer(previous, replacement, replacement.ReceivingPlayer, replacement.RequestedProperties, viewer);
        }

        private static void MarkPropertyChangesForPlayer(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte playerId,
            IReadOnlyList<TradeObject<byte>> replacementProperties,
            byte viewer)
        {
            HashSet<byte> previousProperties = [.. GetPropertiesGivenBy(previous, playerId)];
            HashSet<byte> replacementPropertyValues = [.. replacementProperties.Select(property => property.Value)];
            bool hasRemovedProperty = previousProperties.Except(replacementPropertyValues).Any();
            if (hasRemovedProperty)
            {
                if (playerId == replacement.OfferingPlayer)
                {
                    replacement.MarkOfferedPropertiesRemovalUnseenBy(viewer);
                }
                else if (playerId == replacement.ReceivingPlayer)
                {
                    replacement.MarkRequestedPropertiesRemovalUnseenBy(viewer);
                }
            }

            foreach (TradeObject<byte> property in replacementProperties)
            {
                if (!previousProperties.Contains(property.Value))
                {
                    replacement.MarkPropertiesUnseenBy(viewer);
                    property.MarkUnseenBy(viewer, replacement.OfferingPlayer, replacement.ReceivingPlayer);
                }
            }
        }

        private static void MarkCardChanges(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte viewer)
        {
            MarkCardChangesForPlayer(previous, replacement, replacement.OfferingPlayer, replacement.OfferedCards, viewer);
            MarkCardChangesForPlayer(previous, replacement, replacement.ReceivingPlayer, replacement.RequestedCards, viewer);
        }

        private static void MarkCardChangesForPlayer(
            TimelineTradeProposal previous,
            TimelineTradeProposal replacement,
            byte playerId,
            IReadOnlyList<TradeObject<Card>> replacementCards,
            byte viewer)
        {
            Dictionary<string, int> previousCounts = GetCardCountsGivenBy(previous, playerId);
            Dictionary<string, int> replacementCounts = GetCardCounts(replacementCards.Select(card => card.Value));
            if (previousCounts.Any(pair => !replacementCounts.TryGetValue(pair.Key, out int count) || count < pair.Value))
            {
                if (playerId == replacement.OfferingPlayer)
                {
                    replacement.MarkOfferedCardsRemovalUnseenBy(viewer);
                }
                else if (playerId == replacement.ReceivingPlayer)
                {
                    replacement.MarkRequestedCardsRemovalUnseenBy(viewer);
                }
            }

            Dictionary<string, int> seenCounts = [];
            foreach (TradeObject<Card> card in replacementCards)
            {
                string key = GetCardKey(card.Value);
                seenCounts.TryGetValue(key, out int currentSeenCount);
                seenCounts[key] = currentSeenCount + 1;
                previousCounts.TryGetValue(key, out int previousCount);
                if (currentSeenCount >= previousCount)
                {
                    replacement.MarkCardsUnseenBy(viewer);
                    card.MarkUnseenBy(viewer, replacement.OfferingPlayer, replacement.ReceivingPlayer);
                }
            }
        }

        private static int GetMoneyGivenBy(TimelineTradeProposal timelineTrade, byte playerId)
        {
            if (playerId == timelineTrade.OfferingPlayer)
            {
                return timelineTrade.OfferedMoney.Value;
            }

            if (playerId == timelineTrade.ReceivingPlayer)
            {
                return timelineTrade.RequestedMoney.Value;
            }

            return 0;
        }

        private static IEnumerable<byte> GetPropertiesGivenBy(TimelineTradeProposal timelineTrade, byte playerId)
        {
            if (playerId == timelineTrade.OfferingPlayer)
            {
                return timelineTrade.OfferedProperties.Select(property => property.Value);
            }

            if (playerId == timelineTrade.ReceivingPlayer)
            {
                return timelineTrade.RequestedProperties.Select(property => property.Value);
            }

            return [];
        }

        private static Dictionary<string, int> GetCardCountsGivenBy(TimelineTradeProposal timelineTrade, byte playerId)
        {
            if (playerId == timelineTrade.OfferingPlayer)
            {
                return GetCardCounts(timelineTrade.OfferedCards.Select(card => card.Value));
            }

            if (playerId == timelineTrade.ReceivingPlayer)
            {
                return GetCardCounts(timelineTrade.RequestedCards.Select(card => card.Value));
            }

            return [];
        }

        private static Dictionary<string, int> GetCardCounts(IEnumerable<Card> cards)
        {
            Dictionary<string, int> counts = [];
            foreach (Card card in cards)
            {
                string key = GetCardKey(card);
                counts.TryGetValue(key, out int count);
                counts[key] = count + 1;
            }

            return counts;
        }

        private static string GetCardKey(Card card)
        {
            return $"{card.VisualKind}|{card.Title}|{card.Description}|{string.Join(",", card.Values)}";
        }
    }
}
