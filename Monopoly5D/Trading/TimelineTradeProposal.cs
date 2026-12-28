using System;
using System.Collections.Generic;

namespace Monopoly5D.Trading
{
    internal class TimelineTradeProposal : IDisposable
    {
        public GameState State { get; }
        public int Dimension { get; }
        public byte OfferingPlayer { get; }
        public byte ReceivingPlayer { get; }

        public bool TimelineValid { get; private set; } = false;
        public bool? SeenByOfferer { get; private set; } = null;
        public bool? SeenByOfferee { get; private set; } = null;
        public bool? CapitalSeenByOfferer { get; private set; } = null;
        public bool? CapitalSeenByOfferee { get; private set; } = null;
        public bool? PropertiesSeenByOfferer { get; private set; } = null;
        public bool? PropertiesSeenByOfferee { get; private set; } = null;
        public bool? CardsSeenByOfferer { get; private set; } = null;
        public bool? CardsSeenByOfferee { get; private set; } = null;
        public bool? CapitalRemovalSeenByOfferer { get; private set; } = null;
        public bool? CapitalRemovalSeenByOfferee { get; private set; } = null;
        public bool? PropertiesRemovalSeenByOfferer { get; private set; } = null;
        public bool? PropertiesRemovalSeenByOfferee { get; private set; } = null;
        public bool? CardsRemovalSeenByOfferer { get; private set; } = null;
        public bool? CardsRemovalSeenByOfferee { get; private set; } = null;
        public bool? OfferedCapitalRemovalSeenByOfferer { get; private set; } = null;
        public bool? OfferedCapitalRemovalSeenByOfferee { get; private set; } = null;
        public bool? RequestedCapitalRemovalSeenByOfferer { get; private set; } = null;
        public bool? RequestedCapitalRemovalSeenByOfferee { get; private set; } = null;
        public bool? OfferedPropertiesRemovalSeenByOfferer { get; private set; } = null;
        public bool? OfferedPropertiesRemovalSeenByOfferee { get; private set; } = null;
        public bool? RequestedPropertiesRemovalSeenByOfferer { get; private set; } = null;
        public bool? RequestedPropertiesRemovalSeenByOfferee { get; private set; } = null;
        public bool? OfferedCardsRemovalSeenByOfferer { get; private set; } = null;
        public bool? OfferedCardsRemovalSeenByOfferee { get; private set; } = null;
        public bool? RequestedCardsRemovalSeenByOfferer { get; private set; } = null;
        public bool? RequestedCardsRemovalSeenByOfferee { get; private set; } = null;
        private bool _timelineValidityKnown;
        public bool Valid => TimelineValid
            && OfferedMoney.IsValid == true
            && RequestedMoney.IsValid == true
            && AreAllValid(OfferedProperties)
            && AreAllValid(RequestedProperties)
            && AreAllValid(OfferedCards)
            && AreAllValid(RequestedCards);

        public TradeObject<int> OfferedMoney { get; private set; } = new(0);
        public TradeObject<int> RequestedMoney { get; private set; } = new(0);

        public List<TradeObject<byte>> OfferedProperties { get; } = [];
        public List<TradeObject<byte>> RequestedProperties { get; } = [];

        public List<TradeObject<Card>> OfferedCards { get; } = [];
        public List<TradeObject<Card>> RequestedCards { get; } = [];

        public event Action<TimelineTradeProposal>? ValidityChanged;

        public TimelineTradeProposal(GameState state, int dimension, byte offeringPlayer, byte receivingPlayer)
        {
            State = state;
            Dimension = dimension;
            OfferingPlayer = offeringPlayer;
            ReceivingPlayer = receivingPlayer;

            State.MoneyChanged += HandleMoneyChanged;
            State.CardsChanged += HandleCardsChanged;
            State.PropertyChanged += HandlePropertyChanged;
            State.TokenUpdated += HandleTokenUpdated;
            State.TimelineUpdated += HandleTimelineUpdated;

            CheckAllValid();
        }

        public void Dispose()
        {
            State.MoneyChanged -= HandleMoneyChanged;
            State.CardsChanged -= HandleCardsChanged;
            State.PropertyChanged -= HandlePropertyChanged;
            State.TokenUpdated -= HandleTokenUpdated;
            State.TimelineUpdated -= HandleTimelineUpdated;
        }

        public void EnactTrade()
        {
            if (State.IsGameEnded) return;
            CheckAllValid();
            if (!TimelineValid)
            {
                return;
            }

            Board? board = GetCurrentBoard();
            if (board == null)
            {
                return;
            }

            if (OfferedMoney.IsValid == true)
            {
                board.ChangeMoney(OfferingPlayer, -OfferedMoney.Value);
                board.ChangeMoney(ReceivingPlayer, OfferedMoney.Value);
            }

            if (RequestedMoney.IsValid == true)
            {
                board.ChangeMoney(OfferingPlayer, RequestedMoney.Value);
                board.ChangeMoney(ReceivingPlayer, -RequestedMoney.Value);
            }

            foreach (TradeObject<byte> property in OfferedProperties)
            {
                if (property.IsValid == true)
                {
                    board.SetOwner(property.Value, ReceivingPlayer);
                }
            }

            foreach (TradeObject<byte> property in RequestedProperties)
            {
                if (property.IsValid == true)
                {
                    board.SetOwner(property.Value, OfferingPlayer);
                }
            }

            foreach (TradeObject<Card> card in OfferedCards)
            {
                if (card.IsValid == true)
                {
                    board.RemoveCard(OfferingPlayer, card.Value);
                    board.AddCard(ReceivingPlayer, card.Value);
                }
            }

            foreach (TradeObject<Card> card in RequestedCards)
            {
                if (card.IsValid == true)
                {
                    board.RemoveCard(ReceivingPlayer, card.Value);
                    board.AddCard(OfferingPlayer, card.Value);
                }
            }
        }

        public void SetOfferedMoney(int amount)
        {
            bool changed = OfferedMoney.Value != amount;
            OfferedMoney.UpdateValue(amount);
            if (changed)
            {
                OfferedMoney.MarkUnseenByBoth();
                MarkCapitalUnseenByBoth();
                MarkUnseenByBoth();
            }

            CheckOfferedMoneyValid();
        }

        public void SetRequestedMoney(int amount)
        {
            bool changed = RequestedMoney.Value != amount;
            RequestedMoney.UpdateValue(amount);
            if (changed)
            {
                RequestedMoney.MarkUnseenByBoth();
                MarkCapitalUnseenByBoth();
                MarkUnseenByBoth();
            }

            CheckRequestedMoneyValid();
        }

        public void AddOfferedProperty(byte spaceIndex)
        {
            if (IsPropertyAlreadyInTrade(spaceIndex))
            {
                return;
            }

            TradeObject<byte> property = new(spaceIndex);
            property.MarkUnseenByBoth();
            OfferedProperties.Add(property);
            MarkPropertiesUnseenByBoth();
            MarkUnseenByBoth();
            CheckPropertyValidity(property, OfferingPlayer);
        }

        public void AddRequestedProperty(byte spaceIndex)
        {
            if (IsPropertyAlreadyInTrade(spaceIndex))
            {
                return;
            }

            TradeObject<byte> property = new(spaceIndex);
            property.MarkUnseenByBoth();
            RequestedProperties.Add(property);
            MarkPropertiesUnseenByBoth();
            MarkUnseenByBoth();
            CheckPropertyValidity(property, ReceivingPlayer);
        }

        public void AddOfferedCard(Card card)
        {
            TradeObject<Card> tradeCard = new(card);
            tradeCard.MarkUnseenByBoth();
            OfferedCards.Add(tradeCard);
            MarkCardsUnseenByBoth();
            MarkUnseenByBoth();
            CheckOfferedCardsValid();
        }

        public void AddRequestedCard(Card card)
        {
            TradeObject<Card> tradeCard = new(card);
            tradeCard.MarkUnseenByBoth();
            RequestedCards.Add(tradeCard);
            MarkCardsUnseenByBoth();
            MarkUnseenByBoth();
            CheckRequestedCardsValid();
        }

        public void RemoveOfferedProperty(byte spaceIndex)
        {
            if (OfferedProperties.RemoveAll(p => p.Value == spaceIndex) > 0)
            {
                MarkPropertiesUnseenByBoth();
                MarkUnseenByBoth();
                NotifyValidityChanged();
            }
        }

        public void RemoveRequestedProperty(byte spaceIndex)
        {
            if (RequestedProperties.RemoveAll(p => p.Value == spaceIndex) > 0)
            {
                MarkPropertiesUnseenByBoth();
                MarkUnseenByBoth();
                NotifyValidityChanged();
            }
        }

        public void RemoveOfferedCard(Card card)
        {
            if (OfferedCards.RemoveAll(c => c.Value == card) > 0)
            {
                MarkCardsUnseenByBoth();
                MarkUnseenByBoth();
                CheckOfferedCardsValid();
                NotifyValidityChanged();
            }
        }

        public void RemoveRequestedCard(Card card)
        {
            if (RequestedCards.RemoveAll(c => c.Value == card) > 0)
            {
                MarkCardsUnseenByBoth();
                MarkUnseenByBoth();
                CheckRequestedCardsValid();
                NotifyValidityChanged();
            }
        }

        public bool HasUnseenChangeFor(byte playerId)
        {
            return GetSeenBy(playerId) == false
                || HasUnseenCapitalRemovalFor(playerId)
                || HasUnseenPropertyRemovalFor(playerId)
                || HasUnseenCardRemovalFor(playerId)
                || OfferedMoney.HasUnseenChangeFor(playerId, OfferingPlayer, ReceivingPlayer)
                || RequestedMoney.HasUnseenChangeFor(playerId, OfferingPlayer, ReceivingPlayer)
                || HasUnseenChangeFor(playerId, OfferedProperties)
                || HasUnseenChangeFor(playerId, RequestedProperties)
                || HasUnseenChangeFor(playerId, OfferedCards)
                || HasUnseenChangeFor(playerId, RequestedCards);
        }

        public bool HasUnseenCapitalChangeFor(byte playerId)
        {
            return GetCapitalSeenBy(playerId) == false
                || HasUnseenCapitalRemovalFor(playerId)
                || OfferedMoney.HasUnseenChangeFor(playerId, OfferingPlayer, ReceivingPlayer)
                || RequestedMoney.HasUnseenChangeFor(playerId, OfferingPlayer, ReceivingPlayer);
        }

        public bool HasUnseenPropertyChangeFor(byte playerId)
        {
            return GetPropertiesSeenBy(playerId) == false
                || HasUnseenPropertyRemovalFor(playerId)
                || HasUnseenChangeFor(playerId, OfferedProperties)
                || HasUnseenChangeFor(playerId, RequestedProperties);
        }

        public bool HasUnseenCardChangeFor(byte playerId)
        {
            return GetCardsSeenBy(playerId) == false
                || HasUnseenCardRemovalFor(playerId)
                || HasUnseenChangeFor(playerId, OfferedCards)
                || HasUnseenChangeFor(playerId, RequestedCards);
        }

        public bool HasUnseenCapitalRemovalFor(byte playerId)
        {
            return GetCapitalRemovalSeenBy(playerId) == false
                || HasUnseenOfferedCapitalRemovalFor(playerId)
                || HasUnseenRequestedCapitalRemovalFor(playerId);
        }

        public bool HasUnseenPropertyRemovalFor(byte playerId)
        {
            return GetPropertiesRemovalSeenBy(playerId) == false
                || HasUnseenOfferedPropertyRemovalFor(playerId)
                || HasUnseenRequestedPropertyRemovalFor(playerId);
        }

        public bool HasUnseenCardRemovalFor(byte playerId)
        {
            return GetCardsRemovalSeenBy(playerId) == false
                || HasUnseenOfferedCardRemovalFor(playerId)
                || HasUnseenRequestedCardRemovalFor(playerId);
        }

        public bool HasUnseenOfferedRemovalFor(byte playerId)
        {
            return HasUnseenOfferedCapitalRemovalFor(playerId)
                || HasUnseenOfferedPropertyRemovalFor(playerId)
                || HasUnseenOfferedCardRemovalFor(playerId);
        }

        public bool HasUnseenRequestedRemovalFor(byte playerId)
        {
            return HasUnseenRequestedCapitalRemovalFor(playerId)
                || HasUnseenRequestedPropertyRemovalFor(playerId)
                || HasUnseenRequestedCardRemovalFor(playerId);
        }

        public bool HasUnseenOfferedCapitalRemovalFor(byte playerId)
        {
            return GetOfferedCapitalRemovalSeenBy(playerId) == false;
        }

        public bool HasUnseenRequestedCapitalRemovalFor(byte playerId)
        {
            return GetRequestedCapitalRemovalSeenBy(playerId) == false;
        }

        public bool HasUnseenOfferedPropertyRemovalFor(byte playerId)
        {
            return GetOfferedPropertiesRemovalSeenBy(playerId) == false;
        }

        public bool HasUnseenRequestedPropertyRemovalFor(byte playerId)
        {
            return GetRequestedPropertiesRemovalSeenBy(playerId) == false;
        }

        public bool HasUnseenOfferedCardRemovalFor(byte playerId)
        {
            return GetOfferedCardsRemovalSeenBy(playerId) == false;
        }

        public bool HasUnseenRequestedCardRemovalFor(byte playerId)
        {
            return GetRequestedCardsRemovalSeenBy(playerId) == false;
        }

        public bool HasInvalidCapitalWarning => OfferedMoney.IsValid == false || RequestedMoney.IsValid == false;
        public bool HasInvalidPropertyWarning => HasInvalidWarning(OfferedProperties) || HasInvalidWarning(RequestedProperties);
        public bool HasInvalidCardWarning => HasInvalidWarning(OfferedCards) || HasInvalidWarning(RequestedCards);

        public void MarkSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                SeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                SeenByOfferee = true;
            }
        }

        public void MarkUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                SeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                SeenByOfferee = false;
            }
        }

        public void MarkSeenByBoth()
        {
            SeenByOfferer = true;
            SeenByOfferee = true;
            CapitalSeenByOfferer = true;
            CapitalSeenByOfferee = true;
            PropertiesSeenByOfferer = true;
            PropertiesSeenByOfferee = true;
            CardsSeenByOfferer = true;
            CardsSeenByOfferee = true;
            CapitalRemovalSeenByOfferer = true;
            CapitalRemovalSeenByOfferee = true;
            PropertiesRemovalSeenByOfferer = true;
            PropertiesRemovalSeenByOfferee = true;
            CardsRemovalSeenByOfferer = true;
            CardsRemovalSeenByOfferee = true;
            OfferedCapitalRemovalSeenByOfferer = true;
            OfferedCapitalRemovalSeenByOfferee = true;
            RequestedCapitalRemovalSeenByOfferer = true;
            RequestedCapitalRemovalSeenByOfferee = true;
            OfferedPropertiesRemovalSeenByOfferer = true;
            OfferedPropertiesRemovalSeenByOfferee = true;
            RequestedPropertiesRemovalSeenByOfferer = true;
            RequestedPropertiesRemovalSeenByOfferee = true;
            OfferedCardsRemovalSeenByOfferer = true;
            OfferedCardsRemovalSeenByOfferee = true;
            RequestedCardsRemovalSeenByOfferer = true;
            RequestedCardsRemovalSeenByOfferee = true;
            MarkSeenByBoth(OfferedProperties);
            MarkSeenByBoth(RequestedProperties);
            MarkSeenByBoth(OfferedCards);
            MarkSeenByBoth(RequestedCards);
            OfferedMoney.MarkSeenByBoth();
            RequestedMoney.MarkSeenByBoth();
        }

        public void SetSeenState(
            bool? seenByOfferer,
            bool? seenByOfferee,
            bool? capitalSeenByOfferer,
            bool? capitalSeenByOfferee,
            bool? propertiesSeenByOfferer,
            bool? propertiesSeenByOfferee,
            bool? cardsSeenByOfferer,
            bool? cardsSeenByOfferee,
            bool? capitalRemovalSeenByOfferer = null,
            bool? capitalRemovalSeenByOfferee = null,
            bool? propertiesRemovalSeenByOfferer = null,
            bool? propertiesRemovalSeenByOfferee = null,
            bool? cardsRemovalSeenByOfferer = null,
            bool? cardsRemovalSeenByOfferee = null,
            bool? offeredCapitalRemovalSeenByOfferer = null,
            bool? offeredCapitalRemovalSeenByOfferee = null,
            bool? requestedCapitalRemovalSeenByOfferer = null,
            bool? requestedCapitalRemovalSeenByOfferee = null,
            bool? offeredPropertiesRemovalSeenByOfferer = null,
            bool? offeredPropertiesRemovalSeenByOfferee = null,
            bool? requestedPropertiesRemovalSeenByOfferer = null,
            bool? requestedPropertiesRemovalSeenByOfferee = null,
            bool? offeredCardsRemovalSeenByOfferer = null,
            bool? offeredCardsRemovalSeenByOfferee = null,
            bool? requestedCardsRemovalSeenByOfferer = null,
            bool? requestedCardsRemovalSeenByOfferee = null)
        {
            SeenByOfferer = seenByOfferer;
            SeenByOfferee = seenByOfferee;
            CapitalSeenByOfferer = capitalSeenByOfferer;
            CapitalSeenByOfferee = capitalSeenByOfferee;
            PropertiesSeenByOfferer = propertiesSeenByOfferer;
            PropertiesSeenByOfferee = propertiesSeenByOfferee;
            CardsSeenByOfferer = cardsSeenByOfferer;
            CardsSeenByOfferee = cardsSeenByOfferee;
            CapitalRemovalSeenByOfferer = capitalRemovalSeenByOfferer;
            CapitalRemovalSeenByOfferee = capitalRemovalSeenByOfferee;
            PropertiesRemovalSeenByOfferer = propertiesRemovalSeenByOfferer;
            PropertiesRemovalSeenByOfferee = propertiesRemovalSeenByOfferee;
            CardsRemovalSeenByOfferer = cardsRemovalSeenByOfferer;
            CardsRemovalSeenByOfferee = cardsRemovalSeenByOfferee;
            OfferedCapitalRemovalSeenByOfferer = offeredCapitalRemovalSeenByOfferer;
            OfferedCapitalRemovalSeenByOfferee = offeredCapitalRemovalSeenByOfferee;
            RequestedCapitalRemovalSeenByOfferer = requestedCapitalRemovalSeenByOfferer;
            RequestedCapitalRemovalSeenByOfferee = requestedCapitalRemovalSeenByOfferee;
            OfferedPropertiesRemovalSeenByOfferer = offeredPropertiesRemovalSeenByOfferer;
            OfferedPropertiesRemovalSeenByOfferee = offeredPropertiesRemovalSeenByOfferee;
            RequestedPropertiesRemovalSeenByOfferer = requestedPropertiesRemovalSeenByOfferer;
            RequestedPropertiesRemovalSeenByOfferee = requestedPropertiesRemovalSeenByOfferee;
            OfferedCardsRemovalSeenByOfferer = offeredCardsRemovalSeenByOfferer;
            OfferedCardsRemovalSeenByOfferee = offeredCardsRemovalSeenByOfferee;
            RequestedCardsRemovalSeenByOfferer = requestedCardsRemovalSeenByOfferer;
            RequestedCardsRemovalSeenByOfferee = requestedCardsRemovalSeenByOfferee;
        }

        public void MarkUnseenByBoth()
        {
            SeenByOfferer = false;
            SeenByOfferee = false;
        }

        public void MarkCapitalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CapitalSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CapitalSeenByOfferee = true;
            }

            MarkCapitalRemovalSeenBy(playerId);
            OfferedMoney.MarkSeenBy(playerId, OfferingPlayer, ReceivingPlayer);
            RequestedMoney.MarkSeenBy(playerId, OfferingPlayer, ReceivingPlayer);
        }

        public void MarkCapitalCategorySeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CapitalSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CapitalSeenByOfferee = true;
            }

            MarkCapitalRemovalSeenBy(playerId);
            MarkSeenBy(playerId);
        }

        public void MarkPropertiesSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                PropertiesSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                PropertiesSeenByOfferee = true;
            }

            MarkPropertiesRemovalSeenBy(playerId);
            MarkSeenBy(playerId, OfferedProperties);
            MarkSeenBy(playerId, RequestedProperties);
        }

        public void MarkPropertiesCategorySeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                PropertiesSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                PropertiesSeenByOfferee = true;
            }

            MarkPropertiesRemovalSeenBy(playerId);
            MarkSeenBy(playerId);
        }

        public void MarkCardsSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CardsSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CardsSeenByOfferee = true;
            }

            MarkCardsRemovalSeenBy(playerId);
            MarkSeenBy(playerId, OfferedCards);
            MarkSeenBy(playerId, RequestedCards);
        }

        public void MarkCardsCategorySeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CardsSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CardsSeenByOfferee = true;
            }

            MarkCardsRemovalSeenBy(playerId);
            MarkSeenBy(playerId);
        }

        public void MarkCapitalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CapitalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                CapitalSeenByOfferee = false;
            }

            MarkUnseenBy(playerId);
        }

        public void MarkCapitalRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CapitalRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                CapitalRemovalSeenByOfferee = false;
            }

            MarkCapitalUnseenBy(playerId);
        }

        public void MarkOfferedCapitalRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                OfferedCapitalRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                OfferedCapitalRemovalSeenByOfferee = false;
            }

            MarkCapitalRemovalUnseenBy(playerId);
        }

        public void MarkRequestedCapitalRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                RequestedCapitalRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                RequestedCapitalRemovalSeenByOfferee = false;
            }

            MarkCapitalRemovalUnseenBy(playerId);
        }

        public void MarkPropertiesUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                PropertiesSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                PropertiesSeenByOfferee = false;
            }

            MarkUnseenBy(playerId);
        }

        public void MarkPropertiesRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                PropertiesRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                PropertiesRemovalSeenByOfferee = false;
            }

            MarkPropertiesUnseenBy(playerId);
        }

        public void MarkOfferedPropertiesRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                OfferedPropertiesRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                OfferedPropertiesRemovalSeenByOfferee = false;
            }

            MarkPropertiesRemovalUnseenBy(playerId);
        }

        public void MarkRequestedPropertiesRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                RequestedPropertiesRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                RequestedPropertiesRemovalSeenByOfferee = false;
            }

            MarkPropertiesRemovalUnseenBy(playerId);
        }

        public void MarkCardsUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CardsSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                CardsSeenByOfferee = false;
            }

            MarkUnseenBy(playerId);
        }

        public void MarkCardsRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CardsRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                CardsRemovalSeenByOfferee = false;
            }

            MarkCardsUnseenBy(playerId);
        }

        public void MarkOfferedCardsRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                OfferedCardsRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                OfferedCardsRemovalSeenByOfferee = false;
            }

            MarkCardsRemovalUnseenBy(playerId);
        }

        public void MarkRequestedCardsRemovalUnseenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                RequestedCardsRemovalSeenByOfferer = false;
            }
            else if (playerId == ReceivingPlayer)
            {
                RequestedCardsRemovalSeenByOfferee = false;
            }

            MarkCardsRemovalUnseenBy(playerId);
        }

        public bool CheckMoneyValid()
        {
            bool offeredValid = CheckOfferedMoneyValid();
            bool requestedValid = CheckRequestedMoneyValid();
            return offeredValid && requestedValid;
        }

        public bool CheckPropertyValid()
        {
            bool offeredValid = CheckPropertyListValid(OfferedProperties, OfferingPlayer);
            bool requestedValid = CheckPropertyListValid(RequestedProperties, ReceivingPlayer);
            return offeredValid && requestedValid;
        }

        public bool CheckCardValid()
        {
            bool offeredValid = CheckOfferedCardsValid();
            bool requestedValid = CheckRequestedCardsValid();
            return offeredValid && requestedValid;
        }

        public bool CheckAllValid()
        {
            bool valid = true;
            valid &= UpdateTimelineValidity();
            valid &= CheckMoneyValid();
            valid &= CheckPropertyValid();
            valid &= CheckCardValid();
            return valid;
        }

        public bool CanTradeProperty(byte spaceIndex, byte playerId)
        {
            Board? board = GetCurrentBoard();
            if (board == null)
            {
                return false;
            }

            if (spaceIndex >= State.BoardSize || board.Owners[spaceIndex] != playerId)
            {
                return false;
            }

            return true;
        }

        private bool UpdateTimelineValidity()
        {
            bool isValid = ArePlayersPresent();
            if (_timelineValidityKnown && TimelineValid == isValid)
            {
                return isValid;
            }

            bool shouldMarkUnseen = _timelineValidityKnown;
            TimelineValid = isValid;
            _timelineValidityKnown = true;
            if (shouldMarkUnseen)
            {
                MarkUnseenByBoth();
                NotifyValidityChanged();
            }

            return isValid;
        }

        private bool CheckOfferedMoneyValid()
        {
            return CheckMoneyValidity(OfferedMoney, OfferingPlayer);
        }

        private bool CheckRequestedMoneyValid()
        {
            return CheckMoneyValidity(RequestedMoney, ReceivingPlayer);
        }

        private bool CheckMoneyValidity(TradeObject<int> money, byte playerId)
        {
            Board? board = GetCurrentBoard();
            return UpdateTradeObjectValidity(money,
                board != null && money.Value >= 0 && money.Value <= board.Money[playerId]);
        }

        private bool CheckPropertyListValid(IReadOnlyList<TradeObject<byte>> properties, byte playerId)
        {
            bool allValid = true;
            foreach (TradeObject<byte> property in properties)
            {
                bool isValid = CheckPropertyValidity(property, playerId);
                allValid &= isValid;
            }

            return allValid;
        }

        private bool CheckPropertyValidity(TradeObject<byte> property, byte playerId)
        {
            return UpdateTradeObjectValidity(property, CanTradeProperty(property.Value, playerId));
        }

        private bool CheckOfferedCardsValid()
        {
            return CheckCardListValid(OfferingPlayer, OfferedCards);
        }

        private bool CheckRequestedCardsValid()
        {
            return CheckCardListValid(ReceivingPlayer, RequestedCards);
        }

        private bool CheckCardListValid(byte playerId, IReadOnlyList<TradeObject<Card>> cards)
        {
            bool allValid = true;
            Board? board = GetCurrentBoard();
            if (board == null)
            {
                foreach (TradeObject<Card> card in cards)
                {
                    UpdateTradeObjectValidity(card, false);
                }

                return false;
            }

            List<Card> availableCards = [.. board.Cards[playerId]];
            foreach (TradeObject<Card> card in cards)
            {
                bool isValid = availableCards.Remove(card.Value);
                UpdateTradeObjectValidity(card, isValid);
                allValid &= isValid;
            }

            return allValid;
        }

        private Board? GetCurrentBoard()
        {
            if (Dimension < 0 || Dimension >= State.Timelines.Count || State.Timelines[Dimension].Boards.Count == 0)
            {
                return null;
            }

            return State.Timelines[Dimension].Boards[^1];
        }

        private bool ArePlayersPresent()
        {
            Board? board = GetCurrentBoard();
            if (board == null)
            {
                return false;
            }

            if (OfferingPlayer >= State.NPlayers
                || ReceivingPlayer >= State.NPlayers
                || OfferingPlayer >= board.Bankruptcies.Length
                || ReceivingPlayer >= board.Bankruptcies.Length
                || board.Bankruptcies[OfferingPlayer]
                || board.Bankruptcies[ReceivingPlayer]
                || State.BankruptPlayers.Contains(OfferingPlayer)
                || State.BankruptPlayers.Contains(ReceivingPlayer))
            {
                return false;
            }

            if (!State.StrictPresence)
            {
                return true;
            }

            List<byte> presentPlayers = board.GetPresentPlayers();
            return presentPlayers.Contains(OfferingPlayer)
                && presentPlayers.Contains(ReceivingPlayer);
        }

        private bool UpdateTradeObjectValidity<T>(TradeObject<T> tradeObject, bool isValid)
        {
            bool shouldMarkUnseen = tradeObject.IsValid.HasValue;
            bool changed = tradeObject.IsValid != isValid;
            tradeObject.UpdateIsValid(isValid);
            if (changed && shouldMarkUnseen)
            {
                tradeObject.MarkUnseenByBoth();
                MarkUnseenByBoth();
                NotifyValidityChanged();
            }

            return isValid;
        }

        private void HandleMoneyChanged(Board board, byte playerId)
        {
            if (!IsCurrentBoard(board))
            {
                return;
            }

            if (playerId == OfferingPlayer)
            {
                CheckOfferedMoneyValid();
            }

            if (playerId == ReceivingPlayer)
            {
                CheckRequestedMoneyValid();
            }
        }

        private void HandleCardsChanged(Board board, byte playerId)
        {
            if (!IsCurrentBoard(board))
            {
                return;
            }

            if (playerId == OfferingPlayer)
            {
                CheckOfferedCardsValid();
            }

            if (playerId == ReceivingPlayer)
            {
                CheckRequestedCardsValid();
            }
        }

        private void HandlePropertyChanged(Board board, byte spaceIndex)
        {
            if (!IsCurrentBoard(board))
            {
                return;
            }

            ReevaluatePropertyListForChange(OfferedProperties, OfferingPlayer, spaceIndex);
            ReevaluatePropertyListForChange(RequestedProperties, ReceivingPlayer, spaceIndex);
        }

        private void HandleTokenUpdated(Token token)
        {
            if (token.PlayerId != OfferingPlayer && token.PlayerId != ReceivingPlayer)
            {
                return;
            }

            UpdateTimelineValidity();
        }

        private void HandleTimelineUpdated(Timeline timeline)
        {
            if (timeline.Dimension != Dimension)
            {
                return;
            }

            CheckAllValid();
        }

        private void ReevaluatePropertyListForChange(IReadOnlyList<TradeObject<byte>> properties, byte playerId, byte changedSpaceIndex)
        {
            foreach (TradeObject<byte> property in properties)
            {
                if (IsPropertyAffectedByChange(property.Value, changedSpaceIndex))
                {
                    CheckPropertyValidity(property, playerId);
                }
            }
        }

        private bool IsPropertyAffectedByChange(byte tradeSpaceIndex, byte changedSpaceIndex)
        {
            if (tradeSpaceIndex == changedSpaceIndex)
            {
                return true;
            }

            if (tradeSpaceIndex >= State.BoardSize || changedSpaceIndex >= State.BoardSize)
            {
                return false;
            }

            if (!State.Spaces[tradeSpaceIndex].Buildable || !State.Spaces[changedSpaceIndex].Buildable)
            {
                return false;
            }

            int tradeBlockIndex = GetBlockIndex(tradeSpaceIndex);
            return tradeBlockIndex >= 0 && tradeBlockIndex == GetBlockIndex(changedSpaceIndex);
        }

        private bool IsCurrentBoard(Board board)
        {
            return GetCurrentBoard() == board;
        }

        private int GetBlockIndex(byte spaceIndex)
        {
            for (int i = 0; i < State.Definition.Blocks.Count; ++i)
            {
                foreach (byte blockSpaceIndex in State.Definition.Blocks[i])
                {
                    if (blockSpaceIndex == spaceIndex)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private bool IsPropertyAlreadyInTrade(byte spaceIndex)
        {
            foreach (TradeObject<byte> property in OfferedProperties)
            {
                if (property.Value == spaceIndex)
                {
                    return true;
                }
            }

            foreach (TradeObject<byte> property in RequestedProperties)
            {
                if (property.Value == spaceIndex)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AreAllValid<T>(IReadOnlyList<TradeObject<T>> tradeObjects)
        {
            foreach (TradeObject<T> tradeObject in tradeObjects)
            {
                if (tradeObject.IsValid != true)
                {
                    return false;
                }
            }

            return true;
        }

        private bool? GetSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return SeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return SeenByOfferee;
            }

            return true;
        }

        private bool? GetCapitalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return CapitalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return CapitalSeenByOfferee;
            }

            return true;
        }

        private bool? GetPropertiesSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return PropertiesSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return PropertiesSeenByOfferee;
            }

            return true;
        }

        private bool? GetCardsSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return CardsSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return CardsSeenByOfferee;
            }

            return true;
        }

        private bool? GetCapitalRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return CapitalRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return CapitalRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetPropertiesRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return PropertiesRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return PropertiesRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetCardsRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return CardsRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return CardsRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetOfferedCapitalRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return OfferedCapitalRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return OfferedCapitalRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetRequestedCapitalRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return RequestedCapitalRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return RequestedCapitalRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetOfferedPropertiesRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return OfferedPropertiesRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return OfferedPropertiesRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetRequestedPropertiesRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return RequestedPropertiesRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return RequestedPropertiesRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetOfferedCardsRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return OfferedCardsRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return OfferedCardsRemovalSeenByOfferee;
            }

            return true;
        }

        private bool? GetRequestedCardsRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return RequestedCardsRemovalSeenByOfferer;
            }

            if (playerId == ReceivingPlayer)
            {
                return RequestedCardsRemovalSeenByOfferee;
            }

            return true;
        }

        private void MarkCapitalRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CapitalRemovalSeenByOfferer = true;
                OfferedCapitalRemovalSeenByOfferer = true;
                RequestedCapitalRemovalSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CapitalRemovalSeenByOfferee = true;
                OfferedCapitalRemovalSeenByOfferee = true;
                RequestedCapitalRemovalSeenByOfferee = true;
            }
        }

        private void MarkPropertiesRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                PropertiesRemovalSeenByOfferer = true;
                OfferedPropertiesRemovalSeenByOfferer = true;
                RequestedPropertiesRemovalSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                PropertiesRemovalSeenByOfferee = true;
                OfferedPropertiesRemovalSeenByOfferee = true;
                RequestedPropertiesRemovalSeenByOfferee = true;
            }
        }

        private void MarkCardsRemovalSeenBy(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                CardsRemovalSeenByOfferer = true;
                OfferedCardsRemovalSeenByOfferer = true;
                RequestedCardsRemovalSeenByOfferer = true;
            }
            else if (playerId == ReceivingPlayer)
            {
                CardsRemovalSeenByOfferee = true;
                OfferedCardsRemovalSeenByOfferee = true;
                RequestedCardsRemovalSeenByOfferee = true;
            }
        }

        private void MarkCapitalUnseenByBoth()
        {
            CapitalSeenByOfferer = false;
            CapitalSeenByOfferee = false;
        }

        private void MarkPropertiesUnseenByBoth()
        {
            PropertiesSeenByOfferer = false;
            PropertiesSeenByOfferee = false;
        }

        private void MarkCardsUnseenByBoth()
        {
            CardsSeenByOfferer = false;
            CardsSeenByOfferee = false;
        }

        private bool HasUnseenChangeFor<T>(byte playerId, IReadOnlyList<TradeObject<T>> tradeObjects)
        {
            foreach (TradeObject<T> tradeObject in tradeObjects)
            {
                if (tradeObject.HasUnseenChangeFor(playerId, OfferingPlayer, ReceivingPlayer))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasInvalidWarning<T>(IReadOnlyList<TradeObject<T>> tradeObjects)
        {
            foreach (TradeObject<T> tradeObject in tradeObjects)
            {
                if (tradeObject.IsValid == false)
                {
                    return true;
                }
            }

            return false;
        }

        private void MarkSeenBy<T>(byte playerId, IReadOnlyList<TradeObject<T>> tradeObjects)
        {
            foreach (TradeObject<T> tradeObject in tradeObjects)
            {
                tradeObject.MarkSeenBy(playerId, OfferingPlayer, ReceivingPlayer);
            }
        }

        private static void MarkSeenByBoth<T>(IReadOnlyList<TradeObject<T>> tradeObjects)
        {
            foreach (TradeObject<T> tradeObject in tradeObjects)
            {
                tradeObject.MarkSeenByBoth();
            }
        }

        private void NotifyValidityChanged()
        {
            ValidityChanged?.Invoke(this);
        }
    }
}
