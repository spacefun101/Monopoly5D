using System;
using System.Collections.Generic;

namespace Monopoly5D.Trading
{
    internal class TradeProposal : IDisposable
    {
        public GameState State { get; }
        public string Name { get; }
        public byte OfferingPlayer { get; }
        public byte ReceivingPlayer { get; }
        public Guid TradeGroupId { get; private set; } = Guid.NewGuid();

        public bool Valid { get; private set; } = true;
        public bool IsDraft { get; private set; }
        public bool? SeenByOfferer { get; private set; } = null;
        public bool? SeenByOfferee { get; private set; } = null;

        public List<TimelineTradeProposal> TimelineTrades { get; } = [];
        public HashSet<byte> AcceptedPlayers { get; } = [];

        public event Action<TradeProposal>? ValidityChanged;

        public TradeProposal(GameState state, string name, byte offeringPlayer, byte receivingPlayer)
        {
            State = state;
            Name = name;
            OfferingPlayer = offeringPlayer;
            ReceivingPlayer = receivingPlayer;
        }

        public void Dispose()
        {
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                timelineTrade.ValidityChanged -= HandleTimelineTradeValidityChanged;
                timelineTrade.Dispose();
            }
        }

        public void EnactTrade()
        {
            if (State.IsGameEnded) return;
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                timelineTrade.EnactTrade();
            }
        }

        public bool HasPlayerAccepted(byte playerId)
        {
            return AcceptedPlayers.Contains(playerId);
        }

        public bool HasOtherPlayerAccepted(byte playerId)
        {
            byte? otherPlayer = GetOtherPlayer(playerId);
            return otherPlayer.HasValue && AcceptedPlayers.Contains(otherPlayer.Value);
        }

        public void SetPlayerAccepted(byte playerId, bool accepted)
        {
            if (playerId != OfferingPlayer && playerId != ReceivingPlayer)
            {
                return;
            }

            bool changed = accepted
                ? AcceptedPlayers.Add(playerId)
                : AcceptedPlayers.Remove(playerId);
            if (changed)
            {
                ValidityChanged?.Invoke(this);
            }
        }

        public void ClearAcceptedPlayers()
        {
            if (AcceptedPlayers.Count == 0)
            {
                return;
            }

            AcceptedPlayers.Clear();
            ValidityChanged?.Invoke(this);
        }

        public void SetTradeGroupId(Guid tradeGroupId)
        {
            if (TradeGroupId == tradeGroupId)
            {
                return;
            }

            TradeGroupId = tradeGroupId;
            ValidityChanged?.Invoke(this);
        }

        public void SetDraft(bool isDraft)
        {
            if (IsDraft == isDraft)
            {
                return;
            }

            IsDraft = isDraft;
            ValidityChanged?.Invoke(this);
        }

        public byte? GetOtherPlayer(byte playerId)
        {
            if (playerId == OfferingPlayer)
            {
                return ReceivingPlayer;
            }

            if (playerId == ReceivingPlayer)
            {
                return OfferingPlayer;
            }

            return null;
        }

        public void AddTimelineTrade(int dimension)
        {
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                if (timelineTrade.Dimension == dimension)
                {
                    return;
                }
            }

            TimelineTradeProposal newTrade = new(State, dimension, OfferingPlayer, ReceivingPlayer);
            newTrade.ValidityChanged += HandleTimelineTradeValidityChanged;
            TimelineTrades.Add(newTrade);
            UpdateValid();
        }

        public void RemoveTimelineTrade(int dimension)
        {
            for (int i = 0; i < TimelineTrades.Count; ++i)
            {
                if (TimelineTrades[i].Dimension != dimension)
                {
                    continue;
                }

                TimelineTrades[i].ValidityChanged -= HandleTimelineTradeValidityChanged;
                TimelineTrades[i].Dispose();
                TimelineTrades.RemoveAt(i);
                --i;
            }

            UpdateValid();
        }

        public bool CheckValid()
        {
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                timelineTrade.CheckAllValid();
            }

            UpdateValid();
            return Valid;
        }

        public bool HasUnseenChangeFor(byte playerId)
        {
            return GetSeenBy(playerId) == false
                || TimelineTrades.Exists(timelineTrade => timelineTrade.HasUnseenChangeFor(playerId));
        }

        public bool HasUnseenProposalFor(byte playerId)
        {
            return GetSeenBy(playerId) == false;
        }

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
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                timelineTrade.MarkSeenByBoth();
            }
        }

        public void SetSeenState(bool? seenByOfferer, bool? seenByOfferee)
        {
            SeenByOfferer = seenByOfferer;
            SeenByOfferee = seenByOfferee;
        }

        public void MarkInitialProposalSeenState(byte proposingPlayer)
        {
            MarkSeenByBoth();
            MarkSeenBy(proposingPlayer);
            byte? otherPlayer = GetOtherPlayer(proposingPlayer);
            if (otherPlayer.HasValue)
            {
                MarkUnseenBy(otherPlayer.Value);
                foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
                {
                    timelineTrade.MarkUnseenBy(otherPlayer.Value);
                }
            }
        }

        private void HandleTimelineTradeValidityChanged(TimelineTradeProposal timelineTrade)
        {
            bool hadAcceptedPlayers = AcceptedPlayers.Count > 0;
            AcceptedPlayers.Clear();
            bool wasValid = Valid;
            UpdateValid();
            if (hadAcceptedPlayers && Valid == wasValid)
            {
                ValidityChanged?.Invoke(this);
            }
        }

        private void UpdateValid()
        {
            bool isValid = true;
            foreach (TimelineTradeProposal timelineTrade in TimelineTrades)
            {
                if (!timelineTrade.Valid)
                {
                    isValid = false;
                    break;
                }
            }

            if (Valid == isValid)
            {
                return;
            }

            Valid = isValid;
            ValidityChanged?.Invoke(this);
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
    }
}
