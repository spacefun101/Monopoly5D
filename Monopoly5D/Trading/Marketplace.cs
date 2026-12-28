using System;
using System.Collections.Generic;

namespace Monopoly5D.Trading
{
    internal sealed class Marketplace
    {
        public GameState State { get; }

        public List<TradeProposal> Proposals { get; } = [];

        public event Action<TradeProposal>? ProposalAdded;
        public event Action<TradeProposal>? ProposalRemoved;
        public event Action<TradeProposal>? ProposalChanged;

        public Marketplace(GameState state)
        {
            State = state;
        }

        public void ProposeTrade(string name, byte offeringPlayer, byte receivingPlayer)
        {
            if (State.IsGameEnded) return;
            TradeProposal proposal = new(State, name, offeringPlayer, receivingPlayer);
            proposal.SetDraft(false);
            AddProposal(proposal);
        }

        public void RejectTrade(TradeProposal proposal)
        {
            if (State.IsGameEnded) return;
            RemoveTradeGroup(proposal.TradeGroupId);
        }

        public void RemoveDraft(TradeProposal proposal)
        {
            if (!State.IsGameEnded && proposal.IsDraft)
            {
                RemoveProposal(proposal);
            }
        }

        public void SaveDraft(TradeProposal proposal)
        {
            if (State.IsGameEnded) return;
            proposal.SetDraft(true);
            proposal.CheckValid();
            if (Proposals.Contains(proposal))
            {
                ProposalChanged?.Invoke(proposal);
                return;
            }

            RemoveMatchingDraftsInGroup(proposal);
            AddProposal(proposal);
        }

        public void ProposeDraft(TradeProposal proposal, byte proposingPlayer)
        {
            if (State.IsGameEnded) return;
            TradeProposal? replacedProposal = FindCurrentProposalInGroup(proposal.TradeGroupId, proposal);
            RemoveMatchingDraftsInGroup(proposal);
            proposal.SetDraft(false);
            proposal.ClearAcceptedPlayers();
            proposal.CheckValid();
            proposal.MarkInitialProposalSeenState(proposingPlayer);
            if (replacedProposal != null)
            {
                TradeProposalChangeMarker.MarkCounterofferChanges(replacedProposal, proposal, proposingPlayer);
                RemoveProposal(replacedProposal);
            }

            if (Proposals.Contains(proposal))
            {
                ProposalChanged?.Invoke(proposal);
                return;
            }

            AddProposal(proposal);
        }

        public void RefreshTrade(TradeProposal proposal)
        {
            if (State.IsGameEnded) return;
            proposal.CheckValid();
            if (Proposals.Contains(proposal))
            {
                ProposalChanged?.Invoke(proposal);
            }
        }

        public void AcceptTrade(TradeProposal proposal, byte playerId)
        {
            if (State.IsGameEnded || proposal.IsDraft || (playerId != proposal.OfferingPlayer && playerId != proposal.ReceivingPlayer))
            {
                return;
            }

            if (!proposal.HasOtherPlayerAccepted(playerId))
            {
                proposal.SetPlayerAccepted(playerId, true);
                return;
            }

            proposal.SetPlayerAccepted(playerId, true);
            EventLogTradeSnapshot tradeSnapshot = EventLogTradeSnapshot.Capture(State, proposal);
            State.EventLog.Add(
                EventLogCategory.Trade,
                $"{State.GetPlayerName(proposal.OfferingPlayer)} and {State.GetPlayerName(proposal.ReceivingPlayer)} have ratified {proposal.Name}",
                1,
                tradeSnapshot: tradeSnapshot);
            proposal.EnactTrade();
            RemoveTradeGroup(proposal.TradeGroupId);
        }

        public void RevokeTradeAcceptance(TradeProposal proposal, byte playerId)
        {
            if (State.IsGameEnded || proposal.IsDraft)
            {
                return;
            }

            proposal.SetPlayerAccepted(playerId, false);
        }

        public void Clear()
        {
            foreach (TradeProposal proposal in Proposals.ToArray())
            {
                RemoveProposal(proposal);
            }
        }

        private TradeProposal? FindCurrentProposalInGroup(Guid tradeGroupId, TradeProposal excluding)
        {
            foreach (TradeProposal proposal in Proposals)
            {
                if (!proposal.IsDraft
                    && !ReferenceEquals(proposal, excluding)
                    && proposal.TradeGroupId == tradeGroupId)
                {
                    return proposal;
                }
            }

            return null;
        }

        private void RemoveMatchingDraftsInGroup(TradeProposal proposal)
        {
            foreach (TradeProposal existingProposal in Proposals.ToArray())
            {
                if (existingProposal.IsDraft
                    && !ReferenceEquals(existingProposal, proposal)
                    && existingProposal.TradeGroupId == proposal.TradeGroupId
                    && existingProposal.OfferingPlayer == proposal.OfferingPlayer
                    && existingProposal.ReceivingPlayer == proposal.ReceivingPlayer)
                {
                    RemoveProposal(existingProposal);
                }
            }
        }

        internal TradeProposal? FindProposal(Guid tradeGroupId)
        {
            foreach (TradeProposal proposal in Proposals)
            {
                if (proposal.TradeGroupId == tradeGroupId)
                {
                    return proposal;
                }
            }

            return null;
        }

        internal void RemoveTradeGroup(Guid tradeGroupId)
        {
            foreach (TradeProposal proposal in Proposals.ToArray())
            {
                if (proposal.TradeGroupId == tradeGroupId)
                {
                    RemoveProposal(proposal);
                }
            }
        }

        internal void AddProposal(TradeProposal proposal)
        {
            if (Proposals.Contains(proposal))
            {
                ProposalChanged?.Invoke(proposal);
                return;
            }

            Proposals.Add(proposal);
            proposal.ValidityChanged += HandleProposalValidityChanged;
            ProposalAdded?.Invoke(proposal);
        }

        private bool RemoveProposal(TradeProposal proposal)
        {
            if (!Proposals.Remove(proposal))
            {
                return false;
            }

            proposal.ValidityChanged -= HandleProposalValidityChanged;
            ProposalRemoved?.Invoke(proposal);
            proposal.Dispose();
            return true;
        }

        private void HandleProposalValidityChanged(TradeProposal proposal)
        {
            if (Proposals.Contains(proposal))
            {
                ProposalChanged?.Invoke(proposal);
            }
        }
    }
}
