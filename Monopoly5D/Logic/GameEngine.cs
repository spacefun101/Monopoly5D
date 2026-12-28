using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed partial class GameEngine
    {
        private const double ConfiguredTokenAdvanceSpeedPixelsPerSecond = -1.0;
        private const bool AnimateTokenAdvanceByDefault = true;
        internal const int TripleRollMoneyReward = 100;
        internal const byte TripleRollJailPassReward = 3;
        private const int AuctionHostPaymentPercent = 10;
        private sealed class EffectResolutionFrame
        {
            public int PendingOperations { get; set; }
            public bool EffectReturned { get; set; }
            public Action? AfterResolved { get; set; }
        }

        public GameState State { get; }
        private readonly Stack<EffectResolutionFrame> _effectResolutionFrames = new();
        internal bool HasPendingEffectResolution => _effectResolutionFrames.Count > 0;
        internal event Action? EffectResolutionCompleted;
        internal Func<Token, int, bool, Action<int, int[]>, bool>? DiceRollUiRequestHandler { get; set; }
        internal Func<Token, Board, byte, bool>? PropertyLandingUiRequestHandler { get; set; }
        internal Func<Token, Board, Board, Action<TravelCarrySelection>, bool>? TravelCarryUiRequestHandler { get; set; }
        internal Func<Token, IReadOnlyList<Board>, bool>? MultiversePortalChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, IReadOnlyList<byte>, int, bool>? CrimeChoiceUiRequestHandler { get; set; }
        internal Func<Token, int, double, bool, Action, bool>? TokenAdvanceAnimationHandler { get; set; }
        internal Func<Token, Card, Action, bool>? CardDrawUiRequestHandler { get; set; }
        internal Func<Token, IReadOnlyList<Board>, string, Action<Board>, bool>? BoardChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, IReadOnlyList<byte>, string, Action<byte>, bool>? PropertyChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, IReadOnlyList<Token>, string, Action<Token>, bool>? TokenChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, IReadOnlyList<byte>, string, Action<byte>, bool>? PlayerChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, IReadOnlyList<Card>, string, Action<Card>, bool>? CardChoiceUiRequestHandler { get; set; }
        internal Func<Token, Board, int, int, string, string?, Func<int, bool>?, Action<int>, bool>? IntegerChoiceUiRequestHandler { get; set; }
        internal Func<Board, byte, byte, bool>? AuctionUiRequestHandler { get; set; }
        internal Func<Token, Board, int, int, int, bool>? ArmageddonUiRequestHandler { get; set; }

        public GameEngine(GameState state)
        {
            State = state;
            State.GlobalBankruptcyHandler = Bankrupt;
        }

        /// <summary>
        /// Initializes and starts a new game session with the specified number of players, bankruptcy rule, and win condition.
        /// </summary>
        public void StartGame(byte nPlayers, bool hardBankruptcy, byte winCondition)
        {
            State.NPlayers = nPlayers;
            State.HardBankruptcy = hardBankruptcy;
            State.WinCondition = winCondition;
            State.PlayerTurn = 0;

            ResetStateForNewGame();
            SetupSpaces();
            SetupDecks();

            State.Timelines.Add(new Timeline(State));
            State.Timelines[0].Boards[0].Tokens[0].SetCanRoll(false);
            State.Timelines[0].Advance(State.PlayerTurn);
            State.RebuildActiveTokens();
        }

        private void ResetStateForNewGame()
        {
            State.ClearGameEnd();
            State.BankruptPlayers.Clear();
            State.Timelines.Clear();
            State.Blocks.Clear();
            State.ChanceDeck.Clear();
            State.CommunityChestDeck.Clear();
            State.EventLog.Clear();
            State.Marketplace.Clear();
            State.RebuildActiveTokens();

            Array.Clear(State.Spaces, 0, State.Spaces.Length);
        }

                // Sets up the board with all the spaces
        public void SetupSpaces()
        {
            Space[] spaces = State.Spaces;
            IReadOnlyList<SpaceDefinition> definitions = State.Definition.Spaces;

            for (int i = 0; i < definitions.Count; ++i)
            {
                SpaceDefinition definition = definitions[i];
                spaces[i] = new Space(
                    definition.Name,
                    definition.Category,
                    definition.Buildable,
                    [.. definition.Values],
                    ResolveSpaceEffect(definition.EffectKind));
            }

            State.Blocks.Clear();
            foreach (IReadOnlyList<byte> block in State.Definition.Blocks)
            {
                List<Space> spacesInBlock = [];
                foreach (byte index in block)
                {
                    spacesInBlock.Add(spaces[index]);
                }
                State.Blocks.Add(spacesInBlock);
            }
        }

        // Sets up the decks of cards
        public void SetupDecks()
        {
            // Draws are weighted from definitions each time, so the runtime decks stay empty.
            // This keeps card odds independent of cards held or carried between timelines.
            State.ChanceDeck.Clear();
            State.CommunityChestDeck.Clear();
        }

        internal Card CreateCard(CardDefinition definition)
        {
            return new Card(
                definition.Title,
                definition.Description,
                [.. definition.Values],
                ResolveCardEffect(definition.EffectKind),
                definition.VisualKind,
                definition.EffectKind);
        }

        private Action<Token, int, IReadOnlyList<int>> ResolveSpaceEffect(SpaceEffectKind effectKind)
        {
            return effectKind switch
            {
                SpaceEffectKind.Property => LandOnProperty,
                SpaceEffectKind.Utility => LandOnUtility,
                SpaceEffectKind.Chance => LandOnChance,
                SpaceEffectKind.CommunityChest => LandOnCommunityChest,
                SpaceEffectKind.Go => LandOnGo,
                SpaceEffectKind.Jail => LandOnJail,
                SpaceEffectKind.TimeMachine => LandOnTimeMachine,
                SpaceEffectKind.MultiversePortal => LandOnMultiversePortal,
                SpaceEffectKind.Crime => LandOnCrime,
                SpaceEffectKind.TravelToFuture => LandOnTravelToFuture,
                _ => throw new ArgumentOutOfRangeException(nameof(effectKind), effectKind, "Unsupported space effect kind.")
            };
        }

        private Action<Token, IReadOnlyList<int>> ResolveCardEffect(CardEffectKind effectKind)
        {
            return effectKind switch
            {
                CardEffectKind.None => static (_, _) => { },
                CardEffectKind.Advance => DrawAdvanceCard,
                CardEffectKind.Money => DrawMoneyCard,
                CardEffectKind.AdvanceRailroadDoubleRent => DrawAdvanceRailroadDoubleRentCard,
                CardEffectKind.AdvanceUtilityDiceRent => DrawAdvanceUtilityDiceRentCard,
                CardEffectKind.StartOver => DrawStartOverCard,
                CardEffectKind.BoardMoneyAll => DrawBoardMoneyAllCard,
                CardEffectKind.AbsentTimelinePenalty => DrawAbsentTimelinePenaltyCard,
                CardEffectKind.StarageWars => DrawStarageWarsCard,
                CardEffectKind.Armageddon => DrawArmageddonCard,
                CardEffectKind.DrawCommunityChestCards => DrawCommunityChestCardsCard,
                CardEffectKind.GoToJail => DrawGoToJailCard,
                CardEffectKind.FreeHouse => DrawFreeHouseCard,
                CardEffectKind.CollectFromPresentPlayers => DrawCollectFromPresentPlayersCard,
                CardEffectKind.PayPresentPlayers => DrawPayPresentPlayersCard,
                CardEffectKind.SendMoneyToTimeline => DrawSendMoneyToTimelineCard,
                CardEffectKind.PullMoneyFromTimeline => DrawPullMoneyFromTimelineCard,
                CardEffectKind.DiceMoney => DrawDiceMoneyCard,
                CardEffectKind.DiceTimeTravelPast => DrawDiceTimeTravelPastCard,
                CardEffectKind.DiceTimeTravelFuture => DrawDiceTimeTravelFutureCard,
                CardEffectKind.DiceTimelineShift => DrawDiceTimelineShiftCard,
                CardEffectKind.SacrificeCard => DrawSacrificeCardCard,
                CardEffectKind.MortgageAnyProperty => DrawMortgageAnyPropertyCard,
                CardEffectKind.DiceFreezeThisTimeline => DrawDiceFreezeThisTimelineCard,
                CardEffectKind.DiceFreezeOtherTimelines => DrawDiceFreezeOtherTimelinesCard,
                CardEffectKind.FreezeThisTimeline => DrawFreezeThisTimelineCard,
                CardEffectKind.FreezeOtherTimelines => DrawFreezeOtherTimelinesCard,
                CardEffectKind.TimelineShift => DrawTimelineShiftCard,
                CardEffectKind.DrawChanceCards => DrawChanceCardsCard,
                CardEffectKind.SwapWithToken => DrawSwapWithTokenCard,
                CardEffectKind.AddJailPass => DrawAddJailPassCard,
                CardEffectKind.DestroyTokenGiftMoney => DrawDestroyTokenGiftMoneyCard,
                CardEffectKind.StealAbsentCard => DrawStealAbsentCardCard,
                CardEffectKind.GiveCardToPlayer => DrawGiveCardToPlayerCard,
                CardEffectKind.DiceAdvance => DrawDiceAdvanceCard,
                CardEffectKind.ForfeitProperty => DrawForfeitPropertyCard,
                CardEffectKind.CapitalPercent => DrawCapitalPercentCard,
                CardEffectKind.SendCardToTimeline => DrawSendCardToTimelineCard,
                CardEffectKind.PullCardFromTimeline => DrawPullCardFromTimelineCard,
                CardEffectKind.CreateOtherPlayerToken => DrawCreateOtherPlayerTokenCard,
                CardEffectKind.BranchPreviousBoard => DrawBranchPreviousBoardCard,
                CardEffectKind.MoneyOnPresentTimelines => DrawMoneyOnPresentTimelinesCard,
                CardEffectKind.SendOtherTokenFuture => DrawSendOtherTokenFutureCard,
                CardEffectKind.DiceSendOtherTokenPast => DrawDiceSendOtherTokenPastCard,
                CardEffectKind.DiceSendOtherTokenFuture => DrawDiceSendOtherTokenFutureCard,
                CardEffectKind.EvacuateTimeline => DrawEvacuateTimelineCard,
                CardEffectKind.SendOtherTokenToJail => DrawSendOtherTokenToJailCard,
                CardEffectKind.MoveSelfFuture => DrawMoveSelfFutureCard,
                CardEffectKind.DiceMoveAllTokensFuture => DrawDiceMoveAllTokensFutureCard,
                CardEffectKind.DiceMoveAllTokensPast => DrawDiceMoveAllTokensPastCard,
                CardEffectKind.DiceTeleportAllTokens => DrawDiceTeleportAllTokensCard,
                CardEffectKind.DuplicateCard => DrawDuplicateCardCard,
                CardEffectKind.GiftMoneyToPlayer => DrawGiftMoneyToPlayerCard,
                CardEffectKind.AdvanceNearestRailroadDoubleRent => DrawAdvanceNearestRailroadDoubleRentCard,
                CardEffectKind.AdvanceNearestUtilityDiceRent => DrawAdvanceNearestUtilityDiceRentCard,
                CardEffectKind.PropertyRepairFees => DrawPropertyRepairFeesCard,
                CardEffectKind.PaidTokenFuture => DrawPaidTokenFutureCard,
                CardEffectKind.PaidTokenPast => DrawPaidTokenPastCard,
                CardEffectKind.PaidFreezeTimeline => DrawPaidFreezeTimelineCard,
                CardEffectKind.DeedSuperposition => DrawDeedSuperpositionCard,
                CardEffectKind.DestroyOneHouseOnBlock => DrawDestroyOneHouseOnBlockCard,
                _ => throw new ArgumentOutOfRangeException(nameof(effectKind), effectKind, "Unsupported card effect kind.")
            };
        }

        private int CountStartSpacePasses(byte currentPosition, int distance)
        {
            int shiftedPosition = currentPosition - State.Definition.StartSpaceIndex;
            if (shiftedPosition < 0)
            {
                shiftedPosition += State.BoardSize;
            }

            int shiftedDestination = shiftedPosition + distance;
            int loops = Math.Abs(shiftedDestination / State.BoardSize);
            if (shiftedDestination < 0 && shiftedDestination % State.BoardSize != 0)
            {
                loops++;
            }

            return loops;
        }

        private int GetPassStartMoneyAmount()
        {
            IReadOnlyList<int> startSpaceValues = State.Spaces[State.Definition.StartSpaceIndex].Values;
            return startSpaceValues.Count > 0 ? startSpaceValues[0] : 0;
        }

        // Advance to the next player's turn, skipping bankrupt players
        public void AdvanceTurn()
        {
            if (State.NPlayers == 0)
            {
                EndGame([]);
                return;
            }

            if (State.IsGameEnded || TryEndGameAfterTurnAdvance())
            {
                return;
            }

            int attempts = 0;
            do
            {
                State.PlayerTurn = (byte)((State.PlayerTurn + 1) % State.NPlayers);

                foreach (Timeline timeline in State.Timelines)
                {
                    timeline.Advance(State.PlayerTurn, rebuildActiveTokens: false);
                }
                for (byte i = 0; i < State.NPlayers; ++i)
                {
                    HandleBankruptcy(i);
                }
                attempts++;
            } while (attempts < State.NPlayers && State.BankruptPlayers.Contains(State.PlayerTurn));

            State.RebuildActiveTokens();
            if (TryEndGameAfterTurnAdvance())
            {
                return;
            }

            LogTurnAdvanced();
        }

        internal bool TryDonateToArmageddon(Board board, byte playerId, int amount)
        {
            if (State.IsGameEnded
                || amount <= 0
                || playerId >= State.NPlayers
                || playerId >= board.Money.Length
                || playerId >= board.Bankruptcies.Length
                || board.Bankruptcies[playerId]
                || (State.StrictPresence && !board.HasPresentPlayer(playerId))
                || board.Money[playerId] < amount)
            {
                return false;
            }

            board.ChangeMoney(playerId, -amount);
            return true;
        }

        internal void EndTimeline(Board board)
        {
            if (State.IsGameEnded || board.Dimension < 0 || board.Dimension >= State.Timelines.Count)
            {
                return;
            }

            Timeline timeline = State.Timelines[board.Dimension];
            if (timeline.Ended)
            {
                return;
            }

            timeline.Ended = true;
            if (timeline.Boards.Count > 0)
            {
                foreach (Token token in timeline.Boards[^1].Tokens)
                {
                    token.SetCanRoll(false);
                }
            }

            State.NotifyTimelineUpdated(timeline);
            State.RebuildActiveTokens();
            LogTimelineEnded(timeline);
        }

        // Roll nDice 6-sided dice
        public (int total, int[] dice) RollDice(int nDice, List<Func<int, int>> transforms)
        {
            int[] dice = new int[nDice];
            int total = 0;
            for (int i = 0; i < nDice; ++i)
            {
                dice[i] = State.Rng.Next(1, 7);
                total += dice[i];
            }
            foreach (Func<int, int> transform in transforms)
            {
                total = transform(total);
            }

            return (total, dice);
        }

        // Check if any doubles were rolled
        public bool DoublesRolled(int[] dice)
        {
            for (int i = 0; i < dice.Length - 1; ++i)
            {
                for (int j = i + 1; j < dice.Length; ++j)
                {
                    if (dice[i] == dice[j])
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        // Check if any triples were rolled
        public bool TriplesRolled(int[] dice)
        {
            for (int i = 0; i < dice.Length - 1; ++i)
            {
                for (int j = i + 1; j < dice.Length; ++j)
                {
                    for (int k = j + 1; k < dice.Length; ++k)
                    {
                        if (dice[i] == dice[j] && dice[j] == dice[k])
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        // Roll dice and move the token accordingly
        public void RollToMove(
            Token token,
            int roll,
            int[] dice,
            double tokenAdvanceSpeedPixelsPerSecond = ConfiguredTokenAdvanceSpeedPixelsPerSecond,
            bool animateTokenAdvance = AnimateTokenAdvanceByDefault)
        {
            if (State.IsGameEnded || !token.CanRoll)
            {
                return;
            }

            if (TriplesRolled(dice))
            {
                ApplyTripleRollReward(token);
            }

            // Check for doubles
            if (DoublesRolled(dice))
            {
                ++token.DoublesRolled;
                if (token.DoublesRolled >= 3)
                {
                    // Go to jail on three doubles
                    if (GoToJail(token))
                    {
                        return;
                    }
                }
                token.SetCanRoll(true);
                token.SetJailTurns(0);
            }
            else
            {
                token.SetCanRoll(false);
                token.DoublesRolled = 0;
            }

            // Check for jail
            if (token.JailTurns > 0)
            {
                byte jailTurns = (byte)(token.JailTurns - 1);
                token.SetJailTurns(jailTurns);
                if (jailTurns == 0)
                {
                    token.GetBoard()?.ChangeMoney(token.PlayerId, -State.Spaces[token.SpaceIndex].Values[2]);
                }
                return;
            }

            AdvanceToken(token, roll, ResolveTokenAdvanceSpeed(tokenAdvanceSpeedPixelsPerSecond), animateTokenAdvance);
        }

        internal bool CanBuyStreet(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, 255)
                && board.HasPresentPlayer(playerId)
                && board.Money[playerId] >= GetStreetPrice(spaceIndex);
        }

        private bool HasPropertyManagementAccess(Board board, byte playerId)
        {
            return !State.StrictPresence || board.HasPresentPlayer(playerId);
        }

        internal bool TryBuyStreet(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanBuyStreet(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -GetStreetPrice(spaceIndex));
            board.SetOwner(spaceIndex, playerId);
            LogPropertyBought(board, playerId, spaceIndex);
            return true;
        }

        internal bool CanBuyStreetHouse(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.CanBuildHouse(spaceIndex)
                && board.Money[playerId] >= GetStreetHouseCost(spaceIndex);
        }

        internal bool TryBuyStreetHouse(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanBuyStreetHouse(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -GetStreetHouseCost(spaceIndex));
            byte beforeValue = board.PropertyValues[spaceIndex];
            board.AddHouse(spaceIndex);
            LogDevelopmentChanged(board, playerId, spaceIndex, beforeValue, board.PropertyValues[spaceIndex], sold: false);
            return true;
        }

        internal bool CanUpgradeStreetBlock(Board board, byte playerId, byte spaceIndex)
        {
            int upgradeCost = GetStreetBlockUpgradeCost(board, spaceIndex);
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.CanUpgradeBlock(spaceIndex)
                && upgradeCost > 0
                && board.Money[playerId] >= upgradeCost;
        }

        internal bool TryUpgradeStreetBlock(Board board, byte playerId, byte spaceIndex)
        {
            int upgradeCost = GetStreetBlockUpgradeCost(board, spaceIndex);
            if (!CanUpgradeStreetBlock(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -upgradeCost);
            IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
            byte[] beforeValues = block == null ? [] : new byte[block.Count];
            if (block != null)
            {
                for (int i = 0; i < block.Count; ++i)
                {
                    beforeValues[i] = board.PropertyValues[block[i]];
                }
            }

            board.UpgradeBlock(spaceIndex);
            if (block != null)
            {
                for (int i = 0; i < block.Count; ++i)
                {
                    byte blockSpaceIndex = block[i];
                    LogDevelopmentChanged(board, playerId, blockSpaceIndex, beforeValues[i], board.PropertyValues[blockSpaceIndex], sold: false);
                }
            }
            return true;
        }

        internal bool CanPayStreetMortgage(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.PropertyValues[spaceIndex] == 0
                && board.Money[playerId] >= GetStreetMortgageValue(spaceIndex);
        }

        internal bool TryPayStreetMortgage(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanPayStreetMortgage(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -GetStreetMortgageValue(spaceIndex));
            board.SetHouses(spaceIndex, 1);
            LogPropertyMortgage(board, playerId, spaceIndex, paid: true);
            return true;
        }

        internal bool CanMortgageStreet(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.PropertyValues[spaceIndex] is 1 or 2
                && !HasHouseOnAnotherStreetInBlock(board, spaceIndex);
        }

        internal bool TryMortgageStreet(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanMortgageStreet(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, GetStreetMortgageValue(spaceIndex));
            board.SetHouses(spaceIndex, 0);
            LogPropertyMortgage(board, playerId, spaceIndex, paid: false);
            return true;
        }

        internal bool CanSellStreetHouse(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsStreetOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.PropertyValues[spaceIndex] > 2
                && (board.CanRemoveHouse(spaceIndex) || board.CanDowngradeBlock(spaceIndex));
        }

        internal bool TrySellStreetHouse(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanSellStreetHouse(board, playerId, spaceIndex))
            {
                return false;
            }

            int houseSellPrice = GetStreetHouseSellPrice(spaceIndex);
            if (houseSellPrice <= 0)
            {
                return false;
            }

            if (board.CanRemoveHouse(spaceIndex))
            {
                byte beforeValue = board.PropertyValues[spaceIndex];
                board.RemoveHouse(spaceIndex);
                board.ChangeMoney(playerId, houseSellPrice);
                LogDevelopmentChanged(board, playerId, spaceIndex, beforeValue, board.PropertyValues[spaceIndex], sold: true);
                return true;
            }

            IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
            if (block == null || !board.CanDowngradeBlock(spaceIndex))
            {
                return false;
            }

            byte[] beforeValues = new byte[block.Count];
            for (int i = 0; i < block.Count; ++i)
            {
                beforeValues[i] = board.PropertyValues[block[i]];
            }

            board.DowngradeBlock(spaceIndex);

            int credit = 0;
            for (int i = 0; i < block.Count; ++i)
            {
                byte blockSpaceIndex = block[i];
                int soldCount = Math.Max(0, GetStreetDevelopment(beforeValues[i]) - GetStreetDevelopment(board.PropertyValues[blockSpaceIndex]));
                credit += soldCount * GetStreetHouseSellPrice(blockSpaceIndex);
                LogDevelopmentChanged(board, playerId, blockSpaceIndex, beforeValues[i], board.PropertyValues[blockSpaceIndex], sold: true);
            }

            if (credit <= 0)
            {
                return false;
            }

            board.ChangeMoney(playerId, credit);
            return true;
        }

        internal bool CanBuySharedProperty(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsSharedPropertyOwnedBy(board, spaceIndex, 255)
                && board.HasPresentPlayer(playerId)
                && board.Money[playerId] >= GetSpaceValue(spaceIndex, 0);
        }

        internal bool TryBuySharedProperty(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanBuySharedProperty(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -GetSpaceValue(spaceIndex, 0));
            board.SetOwner(spaceIndex, playerId);
            LogPropertyBought(board, playerId, spaceIndex);
            return true;
        }

        internal bool CanAuctionProperty(Board board, byte spaceIndex)
        {
            return !State.IsGameEnded
                && spaceIndex < board.Owners.Length
                && board.Owners[spaceIndex] == 255
                && (IsStreetSpace(spaceIndex) || IsSharedPropertySpace(spaceIndex));
        }

        internal IReadOnlyList<byte> GetAuctionParticipantOrder(Board board, byte hostPlayerId)
        {
            HashSet<byte> presentPlayers = [.. board.GetPresentPlayers()];
            List<byte> participants = [];

            if (State.NPlayers == 0)
            {
                return participants;
            }

            int start = hostPlayerId < State.NPlayers ? hostPlayerId : State.PlayerTurn;
            for (int offset = 0; offset < State.NPlayers; ++offset)
            {
                byte playerId = (byte)((start + offset) % State.NPlayers);
                if ((State.StrictPresence && !presentPlayers.Contains(playerId))
                    || playerId >= board.Bankruptcies.Length
                    || board.Bankruptcies[playerId]
                    || State.BankruptPlayers.Contains(playerId))
                {
                    continue;
                }

                participants.Add(playerId);
            }

            return participants;
        }

        internal int GetAuctionHostPayment(int winningBid)
        {
            return Math.Max(0, winningBid) * AuctionHostPaymentPercent / 100;
        }

        internal bool ResolveAuction(Board board, byte spaceIndex, byte hostPlayerId, byte winnerPlayerId, int winningBid)
        {
            if (State.IsGameEnded
                || !CanAuctionProperty(board, spaceIndex)
                || winningBid < 0
                || winnerPlayerId >= State.NPlayers
                || winnerPlayerId >= board.Money.Length
                || winnerPlayerId >= board.Bankruptcies.Length
                || board.Bankruptcies[winnerPlayerId]
                || State.BankruptPlayers.Contains(winnerPlayerId)
                || board.Money[winnerPlayerId] < winningBid)
            {
                return false;
            }

            board.ChangeMoney(winnerPlayerId, -winningBid);
            board.SetOwner(spaceIndex, winnerPlayerId);
            LogAuctionPropertyBought(board, spaceIndex, hostPlayerId, winnerPlayerId);

            int hostPayment = GetAuctionHostPayment(winningBid);
            if (hostPayment > 0
                && hostPlayerId < board.Money.Length
                && hostPlayerId < board.Bankruptcies.Length
                && !board.Bankruptcies[hostPlayerId]
                && !State.BankruptPlayers.Contains(hostPlayerId))
            {
                board.ChangeMoney(hostPlayerId, hostPayment);
            }

            return true;
        }

        internal bool CanPaySharedPropertyMortgage(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsSharedPropertyOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.PropertyValues[spaceIndex] == 0
                && board.Money[playerId] >= GetSpaceValue(spaceIndex, 1);
        }

        internal bool TryPaySharedPropertyMortgage(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanPaySharedPropertyMortgage(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, -GetSpaceValue(spaceIndex, 1));
            board.SetHouses(spaceIndex, 1);
            LogPropertyMortgage(board, playerId, spaceIndex, paid: true);
            return true;
        }

        internal bool CanMortgageSharedProperty(Board board, byte playerId, byte spaceIndex)
        {
            return !State.IsGameEnded
                && IsSharedPropertyOwnedBy(board, spaceIndex, playerId)
                && HasPropertyManagementAccess(board, playerId)
                && board.PropertyValues[spaceIndex] != 0;
        }

        internal bool TryMortgageSharedProperty(Board board, byte playerId, byte spaceIndex)
        {
            if (!CanMortgageSharedProperty(board, playerId, spaceIndex))
            {
                return false;
            }

            board.ChangeMoney(playerId, GetSpaceValue(spaceIndex, 1));
            board.SetHouses(spaceIndex, 0);
            LogPropertyMortgage(board, playerId, spaceIndex, paid: false);
            return true;
        }

        // Move a token a certain number of steps
        public void AdvanceToken(
            Token token,
            int distance,
            double tokenAdvanceSpeedPixelsPerSecond = ConfiguredTokenAdvanceSpeedPixelsPerSecond,
            bool animateTokenAdvance = AnimateTokenAdvanceByDefault,
            bool resolveLanding = true,
            Action? afterAdvance = null)
        {
            if (State.IsGameEnded)
            {
                return;
            }

            // Check for passing Start.
            int currentSpaceIndex = token.SpaceIndex;
            int loops = CountStartSpacePasses((byte)currentSpaceIndex, distance);
            token.GetBoard()?.ChangeMoney(token.PlayerId, GetPassStartMoneyAmount() * loops);

            // Move the token
            int destination = (currentSpaceIndex + distance) % State.BoardSize;
            if (destination < 0)
            {
                destination += State.BoardSize;
            }

            void CompleteAdvanceCore()
            {
                token.MoveTo((byte)destination);
                if (resolveLanding)
                {
                    State.Spaces[token.SpaceIndex].LandedOn(token, distance);
                }

                afterAdvance?.Invoke();
            }

            Action completeAdvance = RegisterPendingEffectCallback(CompleteAdvanceCore);
            if (distance != 0
                && TokenAdvanceAnimationHandler?.Invoke(
                    token,
                    distance,
                    ResolveTokenAdvanceSpeed(tokenAdvanceSpeedPixelsPerSecond),
                    animateTokenAdvance,
                    completeAdvance) == true)
            {
                return;
            }

            completeAdvance();
        }

        private static double ResolveTokenAdvanceSpeed(double speedPixelsPerSecond)
        {
            return speedPixelsPerSecond > 0.0
                ? speedPixelsPerSecond
                : AppSettingsStore.Current.DefaultTokenAdvanceSpeedPixelsPerSecond;
        }

        // Move a token back in time by distance boards
        public void TimeTravelPast(
            Token token,
            int distance,
            bool allowCarryPossessions = false,
            Action<Board, Board>? afterTravel = null,
            byte? actingPlayerId = null)
        {
            if (State.IsGameEnded || distance == 0)
            {
                return;
            }

            if (distance < 0)
            {
                TimeTravelFuture(token, -distance, allowCarryPossessions, afterTravel);
                return;
            }

            Board? start = token.GetBoard();
            if (start == null)
            {
                return;
            }
            Board end = start;

            for (int i = 0; i < distance; ++i)
            {
                if (end.Parent == null)
                {
                    break;
                }
                end = end.Parent;
            }

            if (start.Dimension == end.Dimension && start.Month == end.Month)
            {
                return;
            }

            for (int i = 1; i <= State.Timelines.Count; ++i)
            {
                Timeline timeline = State.Timelines[^i];
                if (timeline.Boards.Count > 1)
                {
                    continue;
                }
                if (timeline.Boards[^1].Parent?.Dimension == end.Dimension && timeline.Boards[^1].Parent?.Month == end.Month)
                {
                    Board destination = timeline.Boards[^1];
                    if (!State.IsTimelineAvailableToPlayer(timeline.Dimension, token.PlayerId)
                        || (actingPlayerId.HasValue && !State.IsTimelineAvailableToPlayer(timeline.Dimension, actingPlayerId.Value)))
                    {
                        continue;
                    }

                    CompleteBoardTravel(token, start, destination, allowCarryPossessions, static () => { }, afterTravel);
                    return;
                }
            }

            if (State.IsPlayerBankruptOnBoard(end, token.PlayerId)
                || (actingPlayerId.HasValue && State.IsPlayerBankruptOnBoard(end, actingPlayerId.Value)))
            {
                return;
            }

            CompleteNewTimelineTravel(token, start, end, allowCarryPossessions, afterTravel);
        }

        // Move a token forward in time by distance boards
        public void TimeTravelFuture(
            Token token,
            int distance,
            bool allowCarryPossessions = false,
            Action<Board, Board>? afterTravel = null,
            bool logEvent = true)
        {
            if (State.IsGameEnded || distance == 0)
            {
                return;
            }

            if (distance < 0)
            {
                TimeTravelPast(token, -distance, allowCarryPossessions, afterTravel);
                return;
            }

            Board? start = token.GetBoard();
            if (logEvent && start != null)
            {
                LogFutureTravel(token, start, distance);
            }

            token.MoveToFuture(distance);
        }

        // Move a token to a different timeline
        public void MultiverseTravel(
            Token token,
            int dimension,
            bool allowCarryPossessions = false,
            Action<Board, Board>? afterTravel = null)
        {
            if (State.IsGameEnded || !State.IsTimelineAvailableToPlayer(dimension, token.PlayerId))
            {
                return;
            }

            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            Board destination = State.Timelines[dimension].Boards[^1];
            CompleteBoardTravel(
                token,
                source,
                destination,
                allowCarryPossessions,
                () => token.MoveTo(State.Definition.GetRequiredSpaceIndex(SpaceCategory.MultiversePortal)),
                afterTravel);
        }

        // Move a token to a different timeline while keeping its board position.
        public void MultiverseTravelSameSpace(
            Token token,
            int dimension,
            bool allowCarryPossessions = false,
            Action<Board, Board>? afterTravel = null)
        {
            if (State.IsGameEnded || !State.IsTimelineAvailableToPlayer(dimension, token.PlayerId))
            {
                return;
            }

            Board? source = token.GetBoard();
            if (source == null)
            {
                return;
            }

            Board destination = State.Timelines[dimension].Boards[^1];
            CompleteBoardTravel(token, source, destination, allowCarryPossessions, static () => { }, afterTravel);
        }

        private void CompleteBoardTravel(
            Token token,
            Board source,
            Board destination,
            bool allowCarryPossessions,
            Action afterMove,
            Action<Board, Board>? afterTravel = null)
        {
            if (State.IsPlayerBankruptOnBoard(destination, token.PlayerId))
            {
                return;
            }

            void MoveWithoutCarry()
            {
                token.MoveTo(destination);
                afterMove();
                afterTravel?.Invoke(source, destination);
            }

            if (!allowCarryPossessions || !CanRequestTravelCarry(token, source, destination))
            {
                MoveWithoutCarry();
                return;
            }

            if (TryRequestTravelCarry(token, source, destination, allowCarryPossessions, selection =>
                {
                    ApplyTravelCarrySelection(token, source, destination, selection);
                    token.MoveTo(destination);
                    afterMove();
                    afterTravel?.Invoke(source, destination);
                }))
            {
                return;
            }

            MoveWithoutCarry();
        }

        private void CompleteNewTimelineTravel(
            Token token,
            Board source,
            Board branchParent,
            bool allowCarryPossessions,
            Action<Board, Board>? afterTravel = null)
        {
            void CreateTimelineAndMove(TravelCarrySelection selection)
            {
                // The timeline cycle is anchored to the turn that created the branch, not the moved token's owner.
                State.Timelines.Add(new Timeline(branchParent, State.Timelines.Count, State.PlayerTurn));
                Board destination = State.Timelines[^1].Boards[^1];
                LogTimelineBranched(token, branchParent);
                ApplyTravelCarrySelection(token, source, destination, selection);
                token.MoveTo(destination);
                State.RebuildActiveTokens();
                afterTravel?.Invoke(source, destination);
            }

            if (TryRequestTravelCarry(token, source, branchParent, allowCarryPossessions, CreateTimelineAndMove))
            {
                return;
            }

            CreateTimelineAndMove(TravelCarrySelection.Empty);
        }

        private bool TryRequestTravelCarry(
            Token token,
            Board source,
            Board destination,
            bool allowCarryPossessions,
            Action<TravelCarrySelection> onConfirmed)
        {
            return allowCarryPossessions
                && CanRequestTravelCarry(token, source, destination)
                && TryRequestTravelCarryCore(token, source, destination, onConfirmed);
        }

        private bool TryRequestTravelCarryCore(
            Token token,
            Board source,
            Board destination,
            Action<TravelCarrySelection> onConfirmed)
        {
            if (TravelCarryUiRequestHandler == null)
            {
                return false;
            }

            Action<TravelCarrySelection> callback = onConfirmed;
            EffectResolutionFrame? frame = null;
            bool completed = false;
            if (_effectResolutionFrames.Count > 0)
            {
                frame = _effectResolutionFrames.Peek();
                frame.PendingOperations++;
                callback = selection =>
                {
                    try
                    {
                        onConfirmed(selection);
                    }
                    finally
                    {
                        if (!completed)
                        {
                            completed = true;
                            frame.PendingOperations--;
                            TryCompleteEffectResolution(frame);
                        }
                    }
                };
            }

            bool handled = TravelCarryUiRequestHandler.Invoke(token, source, destination, callback);
            if (!handled && frame != null && !completed)
            {
                completed = true;
                frame.PendingOperations--;
                TryCompleteEffectResolution(frame);
            }

            return handled;
        }

        private bool CanRequestTravelCarry(Token token, Board source, Board destination)
        {
            if (ReferenceEquals(source, destination)
                || token.PlayerId >= source.Money.Length
                || token.PlayerId >= destination.Money.Length
                || source.Bankruptcies[token.PlayerId]
                || destination.Bankruptcies[token.PlayerId])
            {
                return false;
            }

            return State.TravelCarryMoneyLimit != 0 || State.TravelCarryCardLimit != 0;
        }

        private void ApplyTravelCarrySelection(Token token, Board source, Board destination, TravelCarrySelection selection)
        {
            if (token.PlayerId >= source.Money.Length
                || token.PlayerId >= destination.Money.Length
                || source.Bankruptcies[token.PlayerId]
                || destination.Bankruptcies[token.PlayerId])
            {
                return;
            }

            int moneyToCarry = ClampTravelCarryMoney(source, token.PlayerId, selection.Money);
            if (moneyToCarry > 0)
            {
                source.ChangeMoney(token.PlayerId, -moneyToCarry);
                destination.ChangeMoney(token.PlayerId, moneyToCarry);
            }

            int maxCards = GetEffectiveTravelCarryCardLimit(source, token.PlayerId);
            List<int> selectedIndices = [.. selection.CardIndices];
            selectedIndices.Sort(static (left, right) => right.CompareTo(left));

            int carriedCards = 0;
            foreach (int cardIndex in selectedIndices)
            {
                if (carriedCards >= maxCards
                    || cardIndex < 0
                    || cardIndex >= source.Cards[token.PlayerId].Count)
                {
                    continue;
                }

                Card card = source.Cards[token.PlayerId][cardIndex];
                source.RemoveCard(token.PlayerId, card);
                destination.AddCard(token.PlayerId, card);
                carriedCards++;
            }

            LogTravelCarry(token, source, destination, moneyToCarry, carriedCards);
        }

        private int ClampTravelCarryMoney(Board source, byte playerId, int requestedMoney)
        {
            if (requestedMoney <= 0)
            {
                return 0;
            }

            int availableMoney = Math.Max(0, source.Money[playerId]);
            int limit = State.TravelCarryMoneyLimit == GameState.UnlimitedPossessionCarryLimit
                ? availableMoney
                : Math.Max(0, State.TravelCarryMoneyLimit);
            return Math.Min(requestedMoney, Math.Min(availableMoney, limit));
        }

        private int GetEffectiveTravelCarryCardLimit(Board source, byte playerId)
        {
            int availableCards = source.Cards[playerId].Count;
            return State.TravelCarryCardLimit == GameState.UnlimitedPossessionCarryLimit
                ? availableCards
                : Math.Min(availableCards, Math.Max(0, State.TravelCarryCardLimit));
        }

        // Send a token to jail
        public bool GoToJail(Token token)
        {
            if (State.IsGameEnded)
            {
                return false;
            }

            if (token.JailPasses > 0)
            {
                token.JailPasses--;
                return false;
            }
            token.MoveTo(State.Definition.GetRequiredSpaceIndex(SpaceCategory.Jail));
            token.SetCanRoll(false);
            token.DoublesRolled = 0;
            token.SetJailTurns((byte)State.Spaces[token.SpaceIndex].Values[0]);
            return true;
        }

        private void ForceMoveTokenToPosition(Token token, byte destination, byte inheritedJailTurns = 0)
        {
            ForceMoveTokenToPosition(token, State.Definition.GetPosition(destination), inheritedJailTurns);
        }

        private void ForceMoveTokenToPosition(Token token, BoardPosition destination, byte inheritedJailTurns = 0)
        {
            bool wasImprisoned = token.JailTurns > 0;
            token.MoveTo(destination);
            byte destinationSpaceIndex = State.Definition.GetSpaceIndex(destination);

            if (inheritedJailTurns > 0 && IsJailPosition(destinationSpaceIndex))
            {
                token.DoublesRolled = 0;
                token.SetCanRoll(false);
                token.SetJailTurns(inheritedJailTurns);
                return;
            }

            if (wasImprisoned && !IsJailPosition(destinationSpaceIndex))
            {
                FreeTokenAfterForcedJailExit(token);
            }
        }

        private void FreeTokenAfterForcedJailExit(Token token)
        {
            token.DoublesRolled = 0;
            token.SetJailTurns(0);
        }

        private bool IsJailPosition(byte position)
        {
            return position == State.Definition.GetRequiredSpaceIndex(SpaceCategory.Jail);
        }

        internal int GetJailBailAmount()
        {
            IReadOnlyList<int> values = State.Spaces[State.Definition.GetRequiredSpaceIndex(SpaceCategory.Jail)].Values;
            return values.Count > 1 ? values[1] : 0;
        }

        internal bool CanBailToken(Token token)
        {
            return !State.IsGameEnded && token.JailTurns > 0 && token.GetBoard() != null;
        }

        internal bool TryBailToken(Token token)
        {
            Board? board = token.GetBoard();
            if (board == null || !CanBailToken(token))
            {
                return false;
            }

            board.ChangeMoney(token.PlayerId, -GetJailBailAmount());
            token.DoublesRolled = 0;
            token.SetJailTurns(0);
            token.SetCanRoll(token.PlayerId == State.PlayerTurn);
            return true;
        }

        // Check if a player is bankrupt and handle it accordingly
        public void HandleBankruptcy(byte playerId)
        {
            if (State.IsGameEnded)
            {
                return;
            }

            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Boards[^1].Money[playerId] < 0 && timeline.StartingPlayer == State.PlayerTurn && timeline.FrozenTimer == 0 && !timeline.JustThawed)
                {
                    if (State.HardBankruptcy)
                    {
                        timeline.Boards[^1].Money[playerId] = 0;
                        Bankrupt(playerId);
                        return;
                    }
                    bool wasBankrupt = timeline.Boards[^1].Bankruptcies[playerId];
                    timeline.Boards[^1].Bankrupt(playerId);
                    if (!wasBankrupt)
                    {
                        LogSoftBankruptcy(timeline.Boards[^1], playerId);
                    }
                }
            }
        }

        // Make a player bankrupt across all timelines and add them to the list of bankrupt players
        public void Bankrupt(byte playerId)
        {
            if (State.IsGameEnded)
            {
                return;
            }

            if (State.BankruptPlayers.Contains(playerId))
            {
                return;
            }

            State.BankruptPlayers.Add(playerId);
            LogHardBankruptcy(playerId);

            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Boards.Count > 0)
                {
                    timeline.Boards[^1].Bankrupt(playerId);
                }
            }
        }

        // Calculates all players' total net worths in the game
        public int[] CalculateNetWorth()
        {
            int[] netWorths = new int[State.NPlayers];

            foreach (Board board in GetLivePresentBoards())
            {
                int[] boardNetWorths = board.GetNetWorths();
                for (byte i = 0; i < State.NPlayers; ++i)
                {
                    if (IsPlayerSolventOnBoard(board, i))
                    {
                        netWorths[i] += boardNetWorths[i];
                    }
                }
            }

            return netWorths;
        }

        // Calculates all players' average net worths over all timelines
        public int[] CalculateAverageWorth()
        {
            int[] averageWorths = new int[State.NPlayers];
            int activeTimelineCount = GetLivePresentBoards().Count;
            if (activeTimelineCount == 0)
            {
                return averageWorths;
            }

            int[] netWorths = CalculateNetWorth();
            for (int i = 0; i < State.NPlayers; ++i)
            {
                averageWorths[i] = netWorths[i] / activeTimelineCount;
            }
            return averageWorths;
        }

        // Handle landing on tiles
        public void LandOnProperty(Token token, int roll, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            byte player = token.PlayerId;
            byte position = token.SpaceIndex;

            if (board.Owners[position] == 255)
            {
                if (PropertyLandingUiRequestHandler?.Invoke(token, board, position) == true)
                {
                    return;
                }

                if (IsStreetSpace(position))
                {
                    TryBuyStreet(board, player, position);
                }
                else
                {
                    TryBuySharedProperty(board, player, position);
                }
            }
            else if (board.Owners[position] != player && board.PropertyValues[position] != 0)
            {
                int rent = values[1 + board.PropertyValues[position]];
                board.ChangeMoney(player, -rent);
                board.ChangeMoney(board.Owners[position], rent);
                LogRentPayment(board, player, board.Owners[position], position, rent);
            }
        }

        public void LandOnUtility(Token token, int roll, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            byte player = token.PlayerId;
            byte position = token.SpaceIndex;

            if (board.Owners[position] == 255)
            {
                if (PropertyLandingUiRequestHandler?.Invoke(token, board, position) == true)
                {
                    return;
                }

                TryBuySharedProperty(board, player, position);
            }
            else if (board.Owners[position] != player && board.PropertyValues[position] != 0)
            {
                int multiplier = values[1 + board.PropertyValues[position]];
                int fee = multiplier * roll;
                board.ChangeMoney(player, -fee);
                board.ChangeMoney(board.Owners[position], fee);
                LogRentPayment(board, player, board.Owners[position], position, fee);
            }
        }

        public void LandOnChance(Token token, int roll, IReadOnlyList<int> values)
        {
            DrawAndResolveWeightedDeckCard(token, State.Definition.ChanceDeck);
        }

        public void LandOnCommunityChest(Token token, int roll, IReadOnlyList<int> values)
        {
            DrawAndResolveWeightedDeckCard(token, State.Definition.CommunityChestDeck, addDeferredCardsToHand: true);
        }

        public void LandOnGo(Token token, int roll, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            board?.ChangeMoney(token.PlayerId, values[1]);
        }

        public void LandOnJail(Token token, int roll, IReadOnlyList<int> values)
        {
            GoToJail(token);
        }

        public void LandOnTimeMachine(Token token, int roll, IReadOnlyList<int> values)
        {
            int diceCount = GetSpaceDiceCount(values);
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal => ResolveTimeMachineRoll(token, rolledTotal));
        }

        public void LandOnMultiversePortal(Token token, int roll, IReadOnlyList<int> values)
        {
            List<Board> destinationBoards = GetMultiversePortalDestinationBoards(token);
            if (destinationBoards.Count == 0)
            {
                return;
            }

            if (MultiversePortalChoiceUiRequestHandler?.Invoke(token, destinationBoards) == true)
            {
                return;
            }

            MultiverseTravel(token, destinationBoards[0].Dimension, allowCarryPossessions: true);
        }

        public void LandOnCrime(Token token, int roll, IReadOnlyList<int> values)
        {
            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            int missedTheftPenalty = values.Count > 0 ? values[0] : 0;
            int stealAmount = values.Count > 1 ? values[1] : 0;
            List<byte> absentPlayers = GetCrimeTargetPlayers(token, board);

            if (absentPlayers.Count == 0)
            {
                board.ChangeMoney(token.PlayerId, -missedTheftPenalty);
                return;
            }

            if (CrimeChoiceUiRequestHandler?.Invoke(token, board, absentPlayers, stealAmount) == true)
            {
                return;
            }

            ResolveCrimeChoice(token, board, absentPlayers[0], stealAmount);
        }

        internal void ResolveCrimeChoice(Token token, Board board, byte targetPlayerId, int stealAmount)
        {
            if (!CanStealFromPlayer(token, board, targetPlayerId))
            {
                return;
            }

            board.ChangeMoney(token.PlayerId, stealAmount);
            board.ChangeMoney(targetPlayerId, -stealAmount);
            LogEvent(
                EventLogCategory.Money,
                $"{PlayerName(token.PlayerId)} stole ${stealAmount} from {PlayerName(targetPlayerId)} in Timeline {board.Dimension + 1}",
                2,
                EventLogTarget.ForBoard(board, token.PlayerId));
        }

        public void LandOnTravelToFuture(Token token, int roll, IReadOnlyList<int> values)
        {
            int diceCount = GetSpaceDiceCount(values);
            BeginSpaceDiceRollSequence(token, diceCount, rolledTotal => ResolveTravelToFutureRoll(token, values, rolledTotal));
        }

        // Handle drawing cards
        public void DrawAdvanceCard(Token token, IReadOnlyList<int> values)
        {
            int distance = values[0] - token.SpaceIndex;

            if (distance < 0)
            {
                distance += State.BoardSize;
            }

            AdvanceToken(token, distance);
        }

        public void DrawMoneyCard(Token token, IReadOnlyList<int> values)
        {
            token.GetBoard()?.ChangeMoney(token.PlayerId, values[0]);
        }

        private void DrawAndResolveWeightedDeckCard(
            Token token,
            IReadOnlyList<CardDefinition> definitions,
            bool addDeferredCardsToHand = false,
            Action? afterResolved = null)
        {
            CardDefinition? definition = ChooseWeightedCardDefinition(definitions);
            if (definition == null)
            {
                afterResolved?.Invoke();
                return;
            }

            Card drawnCard = CreateCard(definition);
            LogCardDrawn(token, drawnCard);

            void ResolveDrawnCard()
            {
                if (drawnCard.EffectKind == CardEffectKind.None && addDeferredCardsToHand)
                {
                    token.GetBoard()?.AddCard(token.PlayerId, drawnCard);
                    afterResolved?.Invoke();
                    return;
                }

                ResolveEffectAndThen(() => drawnCard.ApplyEffect(token), afterResolved);
            }

            if (CardDrawUiRequestHandler != null)
            {
                bool previewResolved = false;
                void ResolveDrawnCardAfterPreviewCore()
                {
                    if (previewResolved)
                    {
                        return;
                    }

                    previewResolved = true;
                    ResolveDrawnCard();
                }

                Action resolveDrawnCardAfterPreview = RegisterPendingEffectCallback(ResolveDrawnCardAfterPreviewCore);
                if (CardDrawUiRequestHandler.Invoke(token, drawnCard, resolveDrawnCardAfterPreview))
                {
                    return;
                }

                resolveDrawnCardAfterPreview();
                return;
            }

            ResolveDrawnCard();
        }

        internal void ResolveEffectAndThen(Action effect, Action? afterResolved = null)
        {
            EffectResolutionFrame? parentFrame = _effectResolutionFrames.Count > 0
                ? _effectResolutionFrames.Peek()
                : null;
            if (parentFrame != null)
            {
                parentFrame.PendingOperations++;
            }

            EffectResolutionFrame frame = new()
            {
                AfterResolved = () =>
                {
                    try
                    {
                        afterResolved?.Invoke();
                    }
                    finally
                    {
                        if (parentFrame != null)
                        {
                            parentFrame.PendingOperations--;
                            TryCompleteEffectResolution(parentFrame);
                        }
                    }
                }
            };

            _effectResolutionFrames.Push(frame);
            try
            {
                effect();
            }
            finally
            {
                frame.EffectReturned = true;
                TryCompleteEffectResolution(frame);
            }
        }

        private Action RegisterPendingEffectCallback(Action callback)
        {
            if (_effectResolutionFrames.Count == 0)
            {
                return callback;
            }

            EffectResolutionFrame frame = _effectResolutionFrames.Peek();
            frame.PendingOperations++;
            bool completed = false;
            return () =>
            {
                try
                {
                    callback();
                }
                finally
                {
                    if (!completed)
                    {
                        completed = true;
                        frame.PendingOperations--;
                        TryCompleteEffectResolution(frame);
                    }
                }
            };
        }

        internal Action<T> RegisterPendingEffectCallback<T>(Action<T> callback)
        {
            if (_effectResolutionFrames.Count == 0)
            {
                return callback;
            }

            EffectResolutionFrame frame = _effectResolutionFrames.Peek();
            frame.PendingOperations++;
            bool completed = false;
            return value =>
            {
                try
                {
                    callback(value);
                }
                finally
                {
                    if (!completed)
                    {
                        completed = true;
                        frame.PendingOperations--;
                        TryCompleteEffectResolution(frame);
                    }
                }
            };
        }

        private Action<T1, T2> RegisterPendingEffectCallback<T1, T2>(Action<T1, T2> callback)
        {
            if (_effectResolutionFrames.Count == 0)
            {
                return callback;
            }

            EffectResolutionFrame frame = _effectResolutionFrames.Peek();
            frame.PendingOperations++;
            bool completed = false;
            return (first, second) =>
            {
                try
                {
                    callback(first, second);
                }
                finally
                {
                    if (!completed)
                    {
                        completed = true;
                        frame.PendingOperations--;
                        TryCompleteEffectResolution(frame);
                    }
                }
            };
        }

        private void TryCompleteEffectResolution(EffectResolutionFrame frame)
        {
            if (!frame.EffectReturned || frame.PendingOperations > 0)
            {
                return;
            }

            if (_effectResolutionFrames.Count > 0 && ReferenceEquals(_effectResolutionFrames.Peek(), frame))
            {
                _effectResolutionFrames.Pop();
            }
            else
            {
                return;
            }

            Action? afterResolved = frame.AfterResolved;
            frame.AfterResolved = null;
            afterResolved?.Invoke();
            if (_effectResolutionFrames.Count == 0)
            {
                EffectResolutionCompleted?.Invoke();
            }
        }

        private CardDefinition? ChooseWeightedCardDefinition(IReadOnlyList<CardDefinition> definitions)
        {
            int totalWeight = 0;
            foreach (CardDefinition definition in definitions)
            {
                totalWeight += definition.Weight;
            }

            if (totalWeight <= 0)
            {
                return null;
            }

            int roll = State.Rng.Next(totalWeight);
            foreach (CardDefinition definition in definitions)
            {
                if (definition.Weight <= 0)
                {
                    continue;
                }

                if (roll < definition.Weight)
                {
                    return definition;
                }

                roll -= definition.Weight;
            }

            return null;
        }

        private void ApplyTripleRollReward(Token token)
        {
            token.JailPasses = (byte)Math.Clamp(token.JailPasses + TripleRollJailPassReward, 0, byte.MaxValue);
            token.GetBoard()?.ChangeMoney(token.PlayerId, TripleRollMoneyReward);
        }

        private List<Board> GetMultiversePortalDestinationBoards(Token token)
        {
            List<Board> destinationBoards = [];
            if (State.Timelines.Count <= 1)
            {
                return destinationBoards;
            }

            foreach (Timeline timeline in State.Timelines)
            {
                if (timeline.Ended
                    || timeline.Dimension == token.Dimension
                    || timeline.Boards.Count == 0)
                {
                    continue;
                }

                if (!State.IsTimelineAvailableToPlayer(timeline.Dimension, token.PlayerId))
                {
                    continue;
                }

                destinationBoards.Add(timeline.Boards[^1]);
            }

            return destinationBoards;
        }

        private List<byte> GetCrimeTargetPlayers(Token token, Board board)
        {
            List<byte> targets = [];
            for (byte playerId = 0; playerId < State.NPlayers; ++playerId)
            {
                if (CanStealFromPlayer(token, board, playerId))
                {
                    targets.Add(playerId);
                }
            }

            return targets;
        }

        private bool CanStealFromPlayer(Token token, Board board, byte targetPlayerId)
        {
            return targetPlayerId < State.NPlayers
                && targetPlayerId != token.PlayerId
                && targetPlayerId < board.Bankruptcies.Length
                && !board.Bankruptcies[targetPlayerId]
                && !board.GetPresentPlayers().Contains(targetPlayerId);
        }

        private bool IsStreetOwnedBy(Board board, byte spaceIndex, byte owner)
        {
            return IsStreetSpace(spaceIndex)
                && spaceIndex < board.Owners.Length
                && board.Owners[spaceIndex] == owner;
        }

        private bool IsSharedPropertyOwnedBy(Board board, byte spaceIndex, byte owner)
        {
            return IsSharedPropertySpace(spaceIndex)
                && spaceIndex < board.Owners.Length
                && board.Owners[spaceIndex] == owner;
        }

        private bool IsStreetSpace(byte spaceIndex)
        {
            return spaceIndex < State.BoardSize
                && State.Spaces[spaceIndex].Category <= SpaceCategory.DarkBlueStreet;
        }

        private bool IsSharedPropertySpace(byte spaceIndex)
        {
            return spaceIndex < State.BoardSize
                && State.Spaces[spaceIndex].Category is SpaceCategory.Railroad
                    or SpaceCategory.ElectricCompany
                    or SpaceCategory.WaterWorks;
        }

        private int GetStreetPrice(byte spaceIndex)
        {
            return GetSpaceValue(spaceIndex, 0);
        }

        private int GetStreetMortgageValue(byte spaceIndex)
        {
            return GetSpaceValue(spaceIndex, 1);
        }

        private int GetStreetHouseCost(byte spaceIndex)
        {
            return GetSpaceValue(spaceIndex, 9);
        }

        private int GetStreetHouseSellPrice(byte spaceIndex)
        {
            int explicitSellPrice = GetSpaceValue(spaceIndex, 10);
            return explicitSellPrice > 0 ? explicitSellPrice : GetStreetHouseCost(spaceIndex) / 2;
        }

        private int GetSpaceValue(byte spaceIndex, int index)
        {
            if (spaceIndex >= State.BoardSize)
            {
                return 0;
            }

            IReadOnlyList<int> values = State.Spaces[spaceIndex].Values;
            return index >= 0 && index < values.Count ? values[index] : 0;
        }

        private IReadOnlyList<byte>? GetStreetBlock(byte spaceIndex)
        {
            foreach (IReadOnlyList<byte> block in State.Definition.Blocks)
            {
                foreach (byte blockSpaceIndex in block)
                {
                    if (blockSpaceIndex == spaceIndex)
                    {
                        return block;
                    }
                }
            }

            return null;
        }

        private int GetStreetBlockUpgradeCost(Board board, byte spaceIndex)
        {
            IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
            if (block == null)
            {
                return 0;
            }

            int upgradeableStreets = 0;
            foreach (byte blockSpaceIndex in block)
            {
                if (board.PropertyValues[blockSpaceIndex] is > 0 and < 7)
                {
                    upgradeableStreets++;
                }
            }

            return upgradeableStreets * GetStreetHouseCost(spaceIndex);
        }

        private bool HasHouseOnAnotherStreetInBlock(Board board, byte spaceIndex)
        {
            IReadOnlyList<byte>? block = GetStreetBlock(spaceIndex);
            if (block == null)
            {
                return false;
            }

            foreach (byte blockSpaceIndex in block)
            {
                if (blockSpaceIndex != spaceIndex && board.PropertyValues[blockSpaceIndex] > 2)
                {
                    return true;
                }
            }

            return false;
        }

        private static int GetStreetDevelopment(byte propertyValue)
        {
            return propertyValue > 2 ? propertyValue - 2 : 0;
        }

        private void BeginSpaceDiceRollSequence(
            Token token,
            int diceCount,
            Action<int> applyRollEffect,
            bool applyEffectAfterFailedTripleDoubles = false)
        {
            if (TryRequestSpaceDiceRoll(token, diceCount, (rolledTotal, rolledDice) =>
                ContinueSpaceDiceRollSequence(
                    token,
                    diceCount,
                    0,
                    0,
                    applyRollEffect,
                    applyEffectAfterFailedTripleDoubles,
                    rolledTotal,
                    rolledDice)))
            {
                return;
            }

            ResolveSpaceDiceRollSequence(token, diceCount, 0, 0, applyRollEffect, applyEffectAfterFailedTripleDoubles);
        }

        private void ContinueSpaceDiceRollSequence(
            Token token,
            int diceCount,
            int consecutiveDoublesRolled,
            int accumulatedTotal,
            Action<int> applyRollEffect,
            bool applyEffectAfterFailedTripleDoubles,
            int rolledTotal,
            int[] rolledDice)
        {
            if (TriplesRolled(rolledDice))
            {
                ApplyTripleRollReward(token);
            }

            int updatedAccumulatedTotal = accumulatedTotal + rolledTotal;
            bool rolledDoubles = DoublesRolled(rolledDice);
            int updatedConsecutiveDoublesRolled = consecutiveDoublesRolled;
            if (rolledDoubles)
            {
                updatedConsecutiveDoublesRolled++;
                if (updatedConsecutiveDoublesRolled >= 3 && GoToJail(token))
                {
                    if (applyEffectAfterFailedTripleDoubles)
                    {
                        applyRollEffect(updatedAccumulatedTotal);
                    }

                    return;
                }
            }

            if (!rolledDoubles)
            {
                applyRollEffect(updatedAccumulatedTotal);
                return;
            }

            if (TryRequestSpaceDiceRoll(token, diceCount, (nextRolledTotal, nextRolledDice) =>
                ContinueSpaceDiceRollSequence(
                    token,
                    diceCount,
                    updatedConsecutiveDoublesRolled,
                    updatedAccumulatedTotal,
                    applyRollEffect,
                    applyEffectAfterFailedTripleDoubles,
                    nextRolledTotal,
                    nextRolledDice)))
            {
                return;
            }

            ResolveSpaceDiceRollSequence(
                token,
                diceCount,
                updatedConsecutiveDoublesRolled,
                updatedAccumulatedTotal,
                applyRollEffect,
                applyEffectAfterFailedTripleDoubles);
        }

        private void ResolveSpaceDiceRollSequence(
            Token token,
            int diceCount,
            int consecutiveDoublesRolled,
            int accumulatedTotal,
            Action<int> applyRollEffect,
            bool applyEffectAfterFailedTripleDoubles)
        {
            int currentConsecutiveDoublesRolled = consecutiveDoublesRolled;
            int currentAccumulatedTotal = accumulatedTotal;

            while (true)
            {
                (int total, int[] dice) rolled = RollDice(diceCount, []);
                if (TriplesRolled(rolled.dice))
                {
                    ApplyTripleRollReward(token);
                }

                currentAccumulatedTotal += rolled.total;
                bool rolledDoubles = DoublesRolled(rolled.dice);
                if (rolledDoubles)
                {
                    currentConsecutiveDoublesRolled++;
                    if (currentConsecutiveDoublesRolled >= 3 && GoToJail(token))
                    {
                        if (applyEffectAfterFailedTripleDoubles)
                        {
                            applyRollEffect(currentAccumulatedTotal);
                        }

                        return;
                    }
                }

                if (!rolledDoubles)
                {
                    applyRollEffect(currentAccumulatedTotal);
                    return;
                }
            }
        }

        private bool TryRequestSpaceDiceRoll(Token token, int diceCount, Action<int, int[]> onRolled)
        {
            if (DiceRollUiRequestHandler == null)
            {
                return false;
            }

            Action<int, int[]> callback = onRolled;
            EffectResolutionFrame? frame = null;
            bool completed = false;
            if (_effectResolutionFrames.Count > 0)
            {
                frame = _effectResolutionFrames.Peek();
                frame.PendingOperations++;
                callback = (rolledTotal, rolledDice) =>
                {
                    try
                    {
                        onRolled(rolledTotal, rolledDice);
                    }
                    finally
                    {
                        if (!completed)
                        {
                            completed = true;
                            frame.PendingOperations--;
                            TryCompleteEffectResolution(frame);
                        }
                    }
                };
            }

            bool handled = DiceRollUiRequestHandler.Invoke(token, diceCount, false, callback);
            if (!handled && frame != null && !completed)
            {
                completed = true;
                frame.PendingOperations--;
                TryCompleteEffectResolution(frame);
            }

            return handled;
        }

        private static int GetSpaceDiceCount(IReadOnlyList<int> values)
        {
            return values.Count > 0 ? Math.Max(1, values[0]) : 1;
        }

        private void ResolveTimeMachineRoll(Token token, int rolledTotal)
        {
            TimeTravelPast(token, rolledTotal, allowCarryPossessions: true);
        }

        private void ResolveTravelToFutureRoll(Token token, IReadOnlyList<int> values, int rolledTotal)
        {
            int costPerStep = values.Count > 1 ? values[1] : 0;
            token.GetBoard()?.ChangeMoney(token.PlayerId, -Math.Abs(costPerStep * rolledTotal));
            TimeTravelFuture(token, rolledTotal, allowCarryPossessions: true);
        }
    }
}


