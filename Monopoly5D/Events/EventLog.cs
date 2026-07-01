using System;
using System.Collections.Generic;
using System.Linq;
using Monopoly5D.Trading;

namespace Monopoly5D
{
    internal enum EventLogCategory
    {
        Game,
        Trade,
        Card,
        Bankrupt,
        Property,
        Money,
        Time,
        Multiverse,
        Token
    }

    internal static class EventLogDetails
    {
        internal const string AuctionStarted = "AuctionStarted";
    }

    internal sealed class EventLogTarget
    {
        public EventLogTarget(int? dimension = null, int? month = null, byte? spaceIndex = null, byte? playerId = null, Card? card = null)
        {
            Dimension = dimension;
            Month = month;
            SpaceIndex = spaceIndex;
            PlayerId = playerId;
            Card = card;
        }

        public int? Dimension { get; }
        public int? Month { get; }
        public byte? SpaceIndex { get; }
        public byte? PlayerId { get; }
        public Card? Card { get; }

        public static EventLogTarget ForBoard(Board board, byte? playerId = null)
        {
            return new EventLogTarget(board.Dimension, board.Month, playerId: playerId);
        }

        public static EventLogTarget ForSpace(Board board, byte spaceIndex, byte? playerId = null)
        {
            return new EventLogTarget(board.Dimension, board.Month, spaceIndex, playerId);
        }

        public static EventLogTarget ForCard(Board board, Card card, byte? playerId = null)
        {
            return new EventLogTarget(board.Dimension, board.Month, playerId: playerId, card: card);
        }
    }

    internal sealed class EventLogEntry
    {
        public EventLogEntry(
            long id,
            DateTime createdUtc,
            EventLogCategory category,
            string message,
            int importance,
            EventLogTarget? target,
            string? details,
            EventLogTradeSnapshot? tradeSnapshot = null)
        {
            Id = id;
            CreatedUtc = createdUtc;
            Category = category;
            Message = message ?? string.Empty;
            Importance = Math.Clamp(importance, 0, 3);
            Target = target;
            Details = details ?? string.Empty;
            TradeSnapshot = tradeSnapshot;
        }

        public long Id { get; }
        public DateTime CreatedUtc { get; }
        public EventLogCategory Category { get; }
        public string Message { get; }
        public int Importance { get; }
        public EventLogTarget? Target { get; }
        public string Details { get; }
        public EventLogTradeSnapshot? TradeSnapshot { get; }
    }

    internal sealed class EventLogTradeSnapshot
    {
        public EventLogTradeSnapshot(
            string name,
            byte offeringPlayer,
            byte receivingPlayer,
            IEnumerable<EventLogTimelineTradeSnapshot> timelineTrades)
        {
            Name = name ?? string.Empty;
            OfferingPlayer = offeringPlayer;
            ReceivingPlayer = receivingPlayer;
            TimelineTrades.AddRange(timelineTrades ?? []);
        }

        public string Name { get; }
        public byte OfferingPlayer { get; }
        public byte ReceivingPlayer { get; }
        public List<EventLogTimelineTradeSnapshot> TimelineTrades { get; } = [];
        public bool Valid => TimelineTrades.TrueForAll(timelineTrade => timelineTrade.Valid);

        public static EventLogTradeSnapshot Capture(GameState state, TradeProposal proposal)
        {
            List<EventLogTimelineTradeSnapshot> timelineTrades = [];
            foreach (TimelineTradeProposal timelineTrade in proposal.TimelineTrades.OrderBy(trade => trade.Dimension))
            {
                Board? board = GetCurrentBoard(state, timelineTrade.Dimension);
                timelineTrades.Add(EventLogTimelineTradeSnapshot.Capture(board, timelineTrade));
            }

            return new EventLogTradeSnapshot(
                proposal.Name,
                proposal.OfferingPlayer,
                proposal.ReceivingPlayer,
                timelineTrades);
        }

        private static Board? GetCurrentBoard(GameState state, int dimension)
        {
            if (dimension < 0 || dimension >= state.Timelines.Count)
            {
                return null;
            }

            Timeline timeline = state.Timelines[dimension];
            return timeline.Boards.Count == 0 ? null : timeline.Boards[^1];
        }
    }

    internal sealed class EventLogTimelineTradeSnapshot
    {
        public EventLogTimelineTradeSnapshot(
            int dimension,
            int month,
            bool timelineValid,
            byte[] owners,
            byte[] propertyValues,
            EventLogTradeMoneySnapshot offeredMoney,
            EventLogTradeMoneySnapshot requestedMoney,
            IEnumerable<EventLogTradePropertySnapshot> offeredProperties,
            IEnumerable<EventLogTradePropertySnapshot> requestedProperties,
            IEnumerable<EventLogTradeCardSnapshot> offeredCards,
            IEnumerable<EventLogTradeCardSnapshot> requestedCards)
        {
            Dimension = dimension;
            Month = month;
            TimelineValid = timelineValid;
            Owners = owners ?? [];
            PropertyValues = propertyValues ?? [];
            OfferedMoney = offeredMoney;
            RequestedMoney = requestedMoney;
            OfferedProperties.AddRange(offeredProperties ?? []);
            RequestedProperties.AddRange(requestedProperties ?? []);
            OfferedCards.AddRange(offeredCards ?? []);
            RequestedCards.AddRange(requestedCards ?? []);
        }

        public int Dimension { get; }
        public int Month { get; }
        public bool TimelineValid { get; }
        public byte[] Owners { get; }
        public byte[] PropertyValues { get; }
        public EventLogTradeMoneySnapshot OfferedMoney { get; }
        public EventLogTradeMoneySnapshot RequestedMoney { get; }
        public List<EventLogTradePropertySnapshot> OfferedProperties { get; } = [];
        public List<EventLogTradePropertySnapshot> RequestedProperties { get; } = [];
        public List<EventLogTradeCardSnapshot> OfferedCards { get; } = [];
        public List<EventLogTradeCardSnapshot> RequestedCards { get; } = [];
        public bool Valid => TimelineValid
            && OfferedMoney.IsValid
            && RequestedMoney.IsValid
            && OfferedProperties.TrueForAll(property => property.IsValid)
            && RequestedProperties.TrueForAll(property => property.IsValid)
            && OfferedCards.TrueForAll(card => card.IsValid)
            && RequestedCards.TrueForAll(card => card.IsValid);

        public static EventLogTimelineTradeSnapshot Capture(Board? board, TimelineTradeProposal timelineTrade)
        {
            return new EventLogTimelineTradeSnapshot(
                timelineTrade.Dimension,
                board?.Month ?? 0,
                timelineTrade.TimelineValid,
                board == null ? [] : [.. board.Owners],
                board == null ? [] : [.. board.PropertyValues],
                EventLogTradeMoneySnapshot.Capture(timelineTrade.OfferedMoney),
                EventLogTradeMoneySnapshot.Capture(timelineTrade.RequestedMoney),
                timelineTrade.OfferedProperties.Select(property => EventLogTradePropertySnapshot.Capture(board, property)),
                timelineTrade.RequestedProperties.Select(property => EventLogTradePropertySnapshot.Capture(board, property)),
                timelineTrade.OfferedCards.Select(EventLogTradeCardSnapshot.Capture),
                timelineTrade.RequestedCards.Select(EventLogTradeCardSnapshot.Capture));
        }
    }

    internal sealed class EventLogTradeMoneySnapshot
    {
        public EventLogTradeMoneySnapshot(int amount, bool isValid)
        {
            Amount = amount;
            IsValid = isValid;
        }

        public int Amount { get; }
        public bool IsValid { get; }

        public static EventLogTradeMoneySnapshot Capture(TradeObject<int> money)
        {
            return new EventLogTradeMoneySnapshot(money.Value, money.IsValid != false);
        }
    }

    internal sealed class EventLogTradePropertySnapshot
    {
        public EventLogTradePropertySnapshot(byte spaceIndex, bool isValid, byte owner, byte propertyValue)
        {
            SpaceIndex = spaceIndex;
            IsValid = isValid;
            Owner = owner;
            PropertyValue = propertyValue;
        }

        public byte SpaceIndex { get; }
        public bool IsValid { get; }
        public byte Owner { get; }
        public byte PropertyValue { get; }

        public static EventLogTradePropertySnapshot Capture(Board? board, TradeObject<byte> property)
        {
            byte owner = 255;
            byte propertyValue = 1;
            if (board != null && property.Value < board.Owners.Length && property.Value < board.PropertyValues.Length)
            {
                owner = board.Owners[property.Value];
                propertyValue = board.PropertyValues[property.Value];
            }

            return new EventLogTradePropertySnapshot(
                property.Value,
                property.IsValid != false,
                owner,
                propertyValue);
        }
    }

    internal sealed class EventLogTradeCardSnapshot
    {
        public EventLogTradeCardSnapshot(Card card, bool isValid)
        {
            Card = new Card(card);
            IsValid = isValid;
        }

        public Card Card { get; }
        public bool IsValid { get; }

        public static EventLogTradeCardSnapshot Capture(TradeObject<Card> card)
        {
            return new EventLogTradeCardSnapshot(card.Value, card.IsValid != false);
        }
    }

    internal sealed class EventLog
    {
        public const int HistoryLimit = 128;

        private readonly List<EventLogEntry> _entries = [];
        private long _nextId;

        public event Action<EventLogEntry>? EntryAdded;

        public IReadOnlyList<EventLogEntry> Entries => _entries;

        public EventLogEntry Add(
            EventLogCategory category,
            string message,
            int importance,
            EventLogTarget? target = null,
            string? details = null,
            EventLogTradeSnapshot? tradeSnapshot = null)
        {
            EventLogEntry entry = new(_nextId++, DateTime.UtcNow, category, message, importance, target, details, tradeSnapshot);
            _entries.Add(entry);
            while (_entries.Count > HistoryLimit)
            {
                _entries.RemoveAt(0);
            }

            EntryAdded?.Invoke(entry);
            return entry;
        }

        public void Clear()
        {
            _entries.Clear();
            _nextId = 0;
        }

        public void Restore(IEnumerable<EventLogEntry>? entries)
        {
            _entries.Clear();
            _nextId = 0;
            if (entries == null)
            {
                return;
            }

            foreach (EventLogEntry entry in entries)
            {
                _entries.Add(entry);
                _nextId = Math.Max(_nextId, entry.Id + 1);
            }

            while (_entries.Count > HistoryLimit)
            {
                _entries.RemoveAt(0);
            }
        }
    }
}
