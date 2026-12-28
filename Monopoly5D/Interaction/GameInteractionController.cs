using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Windows.Threading;
using Monopoly5D.Trading;

namespace Monopoly5D
{
    internal sealed class GameInteractionController : IDisposable
    {
        private enum AutorollPhase
        {
            None,
            FocusDelay,
            WaitingForOverlay,
            PostRollDelay
        }

        private const int ManualRollDiceCount = 2;
        private const double AutorollOverlayPollMs = 100.0;
        private const double AutorollRemoteResponseGraceMs = 700.0;
        private const double RemoteChoiceFollowUpHudSuppressMs = 650.0;
        private static readonly TimeSpan RemoteChoiceTimeout = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan RemoteChoiceTimeoutPollInterval = TimeSpan.FromSeconds(15);
        private const string CommandAdvanceTurn = MultiplayerCommandTypes.AdvanceTurn;
        private const string CommandRollToken = MultiplayerCommandTypes.RollToken;
        private const string CommandBailToken = MultiplayerCommandTypes.BailToken;
        private const string CommandBuyStreet = MultiplayerCommandTypes.BuyStreet;
        private const string CommandBuySharedProperty = MultiplayerCommandTypes.BuySharedProperty;
        private const string CommandBuyStreetHouse = MultiplayerCommandTypes.BuyStreetHouse;
        private const string CommandUpgradeStreetBlock = MultiplayerCommandTypes.UpgradeStreetBlock;
        private const string CommandPayStreetMortgage = MultiplayerCommandTypes.PayStreetMortgage;
        private const string CommandMortgageStreet = MultiplayerCommandTypes.MortgageStreet;
        private const string CommandSellStreetHouse = MultiplayerCommandTypes.SellStreetHouse;
        private const string CommandPaySharedPropertyMortgage = MultiplayerCommandTypes.PaySharedPropertyMortgage;
        private const string CommandMortgageSharedProperty = MultiplayerCommandTypes.MortgageSharedProperty;
        private const string CommandStartArmageddon = MultiplayerCommandTypes.StartArmageddon;
        private const string CommandDonateArmageddon = MultiplayerCommandTypes.DonateArmageddon;

        private static readonly JsonSerializerOptions MultiplayerCommandJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed record PendingRemoteChoice(
            byte PlayerId,
            DateTime CreatedUtc,
            Action<MultiplayerChoiceResponsePayload> OnResponse,
            Action OnFailure);

        private readonly record struct RemotePropertyLandingPrompt(
            int Dimension,
            int Month,
            byte PlayerId,
            byte SpaceIndex);

        private readonly GameSession _session;
        private readonly GameEngine _engine;
        private readonly GameVisuals _renderer;
        private readonly DispatcherTimer _autorollTimer;
        private readonly DispatcherTimer _remoteChoiceTimeoutTimer;
        private readonly Dictionary<Guid, PendingRemoteChoice> _pendingRemoteChoices = [];
        private readonly HashSet<byte> _playersWaitingForChoiceSequence = [];
        private readonly Dictionary<MultiplayerTokenReference, IDisposable> _remoteDrawnCardPreviews = [];
        private readonly Dictionary<MultiplayerTokenReference, MultiplayerCardReference> _pendingRemoteDrawnCardPreviews = [];
        private readonly HashSet<RemotePropertyLandingPrompt> _remotePropertyLandingPrompts = [];
        private readonly HashSet<MultiplayerTokenReference> _locallyBailedTokens = [];
        private readonly HashSet<DispatcherTimer> _autorollCardTimers = [];

        private List<MultiplayerTokenReference>? _autorollSnapshot;
        private int _autorollIndex;
        private Token? _pendingAutorollToken;
        private MultiplayerTokenReference? _pendingAutorollTokenReference;
        private int _pendingAutorollRollTotal;
        private int[]? _pendingAutorollRollDice;
        private UiOverlay? _autorollPromptOverlay;
        private AutorollPhase _autorollPhase;
        private AutorollPhase _autorollPhaseAfterOverlayWait;
        private bool _autorollPaused;
        private bool _autorollCameraSnapEnabled = true;
        private long _multiplayerSnapshotRestoreCount;
        private long _autorollRemoteStartSnapshotRestoreCount;
        private DateTime _autorollRemoteWaitStartedUtc;
        private DateTime _autorollLastBlockingActivityUtc;
        private bool _autorollAwaitingRemoteResolution;
        private bool _autorollSawRemoteBlockingActivity;

        public GameInteractionController(GameSession session, GameVisuals renderer)
        {
            _session = session;
            _engine = session.Engine;
            _renderer = renderer;
            _autorollTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(AppSettingsStore.Current.AutorollStepDelayMs)
            };
            _autorollTimer.Tick += HandleAutorollTimerTick;
            _remoteChoiceTimeoutTimer = new DispatcherTimer
            {
                Interval = RemoteChoiceTimeoutPollInterval
            };
            _remoteChoiceTimeoutTimer.Tick += HandleRemoteChoiceTimeoutTimerTick;

            _engine.DiceRollUiRequestHandler = TryShowDiceRollOverlay;
            _engine.PropertyLandingUiRequestHandler = HandlePropertyLandingRequested;
            _engine.TravelCarryUiRequestHandler = HandleTravelCarryRequested;
            _engine.MultiversePortalChoiceUiRequestHandler = HandleMultiversePortalChoiceRequested;
            _engine.CrimeChoiceUiRequestHandler = HandleCrimeChoiceRequested;
            _engine.TokenAdvanceAnimationHandler = HandleTokenAdvanceAnimationRequested;
            _engine.CardDrawUiRequestHandler = HandleCardDrawRequested;
            _engine.BoardChoiceUiRequestHandler = HandleBoardChoiceRequested;
            _engine.PropertyChoiceUiRequestHandler = HandlePropertyChoiceRequested;
            _engine.TokenChoiceUiRequestHandler = HandleTokenChoiceRequested;
            _engine.PlayerChoiceUiRequestHandler = HandlePlayerChoiceRequested;
            _engine.CardChoiceUiRequestHandler = HandleCardChoiceRequested;
            _engine.IntegerChoiceUiRequestHandler = HandleIntegerChoiceRequested;
            _engine.AuctionUiRequestHandler = StartAuction;
            _engine.ArmageddonUiRequestHandler = StartArmageddon;
            _engine.EffectResolutionCompleted += HandleEffectResolutionCompleted;
            _renderer.TokenInteractionRequested += HandleTokenInteractionRequested;
            _renderer.BoardInteractionRequested += HandleBoardInteractionRequested;
            _renderer.SpaceInteractionRequested += HandleSpaceInteractionRequested;
            _renderer.BankInteractionRequested += HandleBankInteractionRequested;
            _renderer.SubmitInteractionRequested += HandleSubmitInteractionRequested;
            _renderer.TradeInteractionRequested += HandleTradeInteractionRequested;
            _renderer.PortfolioInteractionRequested += HandlePortfolioInteractionRequested;
            _renderer.AutorollInteractionRequested += HandleAutorollInteractionRequested;
            _renderer.HeldCardInteractionRequested += HandleHeldCardInteractionRequested;
            _renderer.MultiplayerCommandRequested += HandleRendererMultiplayerCommandRequested;
            _session.MultiplayerCommandReceived += HandleMultiplayerCommandReceived;
            _session.MultiplayerSnapshotMetadataReceived += HandleMultiplayerSnapshotMetadataReceived;
            _session.Multiplayer.PlayerConnectionChanged += HandleMultiplayerPlayerConnectionChanged;
        }

        public void Dispose()
        {
            foreach (DispatcherTimer timer in _autorollCardTimers)
            {
                timer.Stop();
            }
            _autorollCardTimers.Clear();
            _engine.EffectResolutionCompleted -= HandleEffectResolutionCompleted;
            _playersWaitingForChoiceSequence.Clear();
            _autorollTimer.Stop();
            _autorollTimer.Tick -= HandleAutorollTimerTick;
            _remoteChoiceTimeoutTimer.Stop();
            _remoteChoiceTimeoutTimer.Tick -= HandleRemoteChoiceTimeoutTimerTick;

            _engine.DiceRollUiRequestHandler = null;
            _engine.PropertyLandingUiRequestHandler = null;
            _engine.TravelCarryUiRequestHandler = null;
            _engine.MultiversePortalChoiceUiRequestHandler = null;
            _engine.CrimeChoiceUiRequestHandler = null;
            _engine.TokenAdvanceAnimationHandler = null;
            _engine.CardDrawUiRequestHandler = null;
            _engine.BoardChoiceUiRequestHandler = null;
            _engine.PropertyChoiceUiRequestHandler = null;
            _engine.TokenChoiceUiRequestHandler = null;
            _engine.PlayerChoiceUiRequestHandler = null;
            _engine.CardChoiceUiRequestHandler = null;
            _engine.IntegerChoiceUiRequestHandler = null;
            _engine.AuctionUiRequestHandler = null;
            _engine.ArmageddonUiRequestHandler = null;
            _renderer.TokenInteractionRequested -= HandleTokenInteractionRequested;
            _renderer.BoardInteractionRequested -= HandleBoardInteractionRequested;
            _renderer.SpaceInteractionRequested -= HandleSpaceInteractionRequested;
            _renderer.BankInteractionRequested -= HandleBankInteractionRequested;
            _renderer.SubmitInteractionRequested -= HandleSubmitInteractionRequested;
            _renderer.TradeInteractionRequested -= HandleTradeInteractionRequested;
            _renderer.PortfolioInteractionRequested -= HandlePortfolioInteractionRequested;
            _renderer.AutorollInteractionRequested -= HandleAutorollInteractionRequested;
            _renderer.HeldCardInteractionRequested -= HandleHeldCardInteractionRequested;
            _renderer.MultiplayerCommandRequested -= HandleRendererMultiplayerCommandRequested;
            _session.MultiplayerCommandReceived -= HandleMultiplayerCommandReceived;
            _session.MultiplayerSnapshotMetadataReceived -= HandleMultiplayerSnapshotMetadataReceived;
            _session.Multiplayer.PlayerConnectionChanged -= HandleMultiplayerPlayerConnectionChanged;
            _pendingRemoteChoices.Clear();
            _remotePropertyLandingPrompts.Clear();
            ClearRemoteDrawnCardPreviews();

            ResetAutorollState(clearPromptOverlay: false);
        }

        internal bool TryHandleAutorollRequested()
        {
            if (_engine.State.IsGameEnded || !_renderer.CanUseTurnActions())
            {
                return false;
            }

            if (TryTogglePausedAutoroll())
            {
                return true;
            }

            return ShowAutorollPrompt();
        }

        internal bool TryTogglePausedAutoroll()
        {
            if (_engine.State.IsGameEnded || !_renderer.CanUseTurnActions())
            {
                return false;
            }

            if (!IsAutorollActive)
            {
                return false;
            }

            if (_autorollPaused)
            {
                ResumeAutoroll();
            }
            else
            {
                PauseAutorollForUserInteraction();
            }

            return true;
        }

        internal bool PauseAutorollForUserInteraction()
        {
            if (!IsAutorollActive || _autorollPaused)
            {
                return false;
            }

            _autorollPaused = true;
            _autorollTimer.Stop();
            return true;
        }

        internal void NotifyManualCameraControlUsed()
        {
            if (!IsAutorollActive)
            {
                return;
            }

            _autorollCameraSnapEnabled = false;
        }

        internal bool TryCancelAutoroll()
        {
            bool hadAutorollState = IsAutorollActive || _autorollPromptOverlay != null;

            if (_autorollPromptOverlay != null)
            {
                UiOverlay promptOverlay = _autorollPromptOverlay;
                _autorollPromptOverlay = null;
                promptOverlay.Close(UiOverlayCloseReason.Programmatic);
            }

            ResetAutorollState();
            return hadAutorollState;
        }

        private bool IsAutorollActive => _autorollSnapshot != null;

        private void HandleTokenInteractionRequested(Token token)
        {
            if (_engine.State.IsGameEnded || !_renderer.CanControlPlayer(token.PlayerId))
            {
                return;
            }

            TryCancelAutoroll();

            if (!TryShowDiceRollOverlay(token, ManualRollDiceCount, true, (rolledTotal, rolledDice, playedRollCards) =>
            {
                if (TrySendGuestRollCommand(token, rolledTotal, rolledDice, playedRollCards))
                {
                    return;
                }

                _engine.RollToMove(token, rolledTotal, rolledDice);
            }))
            {
                return;
            }
        }

        private void HandleSubmitInteractionRequested()
        {
            if (_engine.State.IsGameEnded
                || !_renderer.CanUseTurnActions()
                || _engine.State.ActiveTokens.Count != 0
                || _renderer.HasActiveArmageddon)
            {
                return;
            }

            if (TrySendGuestCommand(CommandAdvanceTurn, new PlayerCommandPayload(_renderer.GetViewPlayerId())))
            {
                return;
            }

            ClearRemotePropertyLandingPrompts(_engine.State.PlayerTurn);
            _engine.AdvanceTurn();
        }

        private void HandleBoardInteractionRequested(Board board)
        {
            PauseAutorollForUserInteraction();
            _renderer.ShowBoardHoldingsOverlay(board);
        }

        private void HandleBankInteractionRequested(Board board, byte playerId)
        {
            PauseAutorollForUserInteraction();
            _renderer.ShowPlayerHoldingsOverlay(board, playerId);
        }

        private void HandleSpaceInteractionRequested(Board board, byte spaceIndex)
        {
            if (spaceIndex >= _engine.State.BoardSize)
            {
                return;
            }

            PauseAutorollForUserInteraction();

            byte owner = board.Owners[spaceIndex];
            byte currentPlayer = _renderer.GetViewPlayerId();
            SpaceCategory category = _engine.State.Spaces[spaceIndex].Category;
            if (IsStreetCategory(category))
            {
                if (!_engine.State.IsGameEnded && owner == currentPlayer)
                {
                    ShowStreetManagementOverlay(board, spaceIndex, currentPlayer);
                    return;
                }

                _renderer.ShowStreetCardOverlay(board, spaceIndex);
                return;
            }

            if (IsSharedPropertyCategory(category))
            {
                if (!_engine.State.IsGameEnded && owner == currentPlayer)
                {
                    ShowSharedPropertyManagementOverlay(board, spaceIndex, currentPlayer);
                    return;
                }

                _renderer.ShowSharedPropertyCardOverlay(board, spaceIndex);
                return;
            }

            _renderer.ShowSpaceInfoCardOverlay(spaceIndex);
        }

        private void HandleAutorollInteractionRequested()
        {
            if (_engine.State.IsGameEnded || !_renderer.CanUseTurnActions())
            {
                return;
            }

            TryHandleAutorollRequested();
        }

        private void HandleTradeInteractionRequested()
        {
            if (_engine.State.IsGameEnded)
            {
                return;
            }

            PauseAutorollForUserInteraction();
            _renderer.ShowTradeMenuOverlay(_renderer.GetViewPlayerId());
        }

        private void HandlePortfolioInteractionRequested()
        {
            PauseAutorollForUserInteraction();
            _renderer.ShowPortfolioOverlay(_renderer.GetViewPlayerId());
        }

        private bool TryShowDiceRollOverlay(Token token, int diceCount, bool allowUserClose, Action<int, int[]> onRolled)
        {
            return TryShowDiceRollOverlay(token, diceCount, allowUserClose, (rolledTotal, rolledDice, _) => onRolled(rolledTotal, rolledDice));
        }

        private bool TryShowDiceRollOverlay(Token token, int diceCount, bool allowUserClose, Action<int, int[], IReadOnlyList<Card>> onRolled)
        {
            if (_engine.State.IsGameEnded)
            {
                return false;
            }

            if (IsAutorollActive && !_autorollPaused && AppSettingsStore.Current.AutorollBonusEffectRolls
                && _renderer.CanControlPlayer(token.PlayerId))
            {
                (int total, int[] dice) = _engine.RollDice(diceCount, []);
                onRolled(total, dice, []);
                return true;
            }

            if (!_renderer.CanControlPlayer(token.PlayerId))
            {
                return TryRequestRemoteDiceRoll(token, diceCount, onRolled);
            }

            Board? board = token.GetBoard();
            if (board == null)
            {
                return false;
            }

            return ShowDiceRollOverlayForLocalPlayer(token, board, diceCount, allowUserClose, onRolled);
        }

        private bool ShowDiceRollOverlayForLocalPlayer(Token token, Board board, int diceCount, bool allowUserClose, Action<int, int[]> onRolled)
        {
            return ShowDiceRollOverlayForLocalPlayer(token, board, diceCount, allowUserClose, (rolledTotal, rolledDice, _) => onRolled(rolledTotal, rolledDice));
        }

        private bool ShowDiceRollOverlayForLocalPlayer(Token token, Board board, int diceCount, bool allowUserClose, Action<int, int[], IReadOnlyList<Card>> onRolled)
        {
            if (_engine.State.IsGameEnded || !_renderer.CanControlPlayer(token.PlayerId))
            {
                return false;
            }

            Func<Token, bool>? bailToken = allowUserClose ? TryBailTokenFromRollOverlay : null;
            IReadOnlyList<Card> completedRollCards = [];
            _renderer.ShowDiceRollOverlay(
                token,
                board,
                token.PlayerId,
                diceCount,
                _engine.RollDice,
                (rolledTotal, rolledDice) =>
                {
                    PublishTokenRollPreviewClear(token);
                    onRolled(rolledTotal, rolledDice, completedRollCards);
                },
                (_, rolledDice) => PublishTokenRollPreview(token, rolledDice),
                bailToken,
                _engine.GetJailBailAmount(),
                allowUserClose,
                _renderer.DiceRollAnimationsEnabled,
                cards => completedRollCards = [.. cards]);
            return true;
        }

        private bool HandleTokenAdvanceAnimationRequested(Token token, int distance, double speedPixelsPerSecond, bool animate, Action onCompleted)
        {
            if (animate)
            {
                PublishTokenAdvancePreview(token, distance, speedPixelsPerSecond);
            }

            return _renderer.TryAnimateTokenAdvance(token, distance, speedPixelsPerSecond, animate, onCompleted);
        }

        private bool HandlePropertyLandingRequested(Token token, Board board, byte spaceIndex)
        {
            SpaceCategory category = _engine.State.Spaces[spaceIndex].Category;
            bool isStreet = IsStreetCategory(category);
            bool isSharedProperty = IsSharedPropertyCategory(category);
            if (!isStreet && !isSharedProperty)
            {
                return false;
            }

            bool canBuy = isStreet
                ? _engine.CanBuyStreet(board, token.PlayerId, spaceIndex)
                : _engine.CanBuySharedProperty(board, token.PlayerId, spaceIndex);
            if (_renderer.CanControlPlayer(token.PlayerId) && TryGetAutorollPropertyAction(canBuy, out bool buy))
            {
                if (buy)
                {
                    ExecuteBoardSpaceCommand(isStreet ? CommandBuyStreet : CommandBuySharedProperty,
                        board, token.PlayerId, spaceIndex, () =>
                        {
                            if (isStreet) _engine.TryBuyStreet(board, token.PlayerId, spaceIndex);
                            else _engine.TryBuySharedProperty(board, token.PlayerId, spaceIndex);
                        });
                }
                else
                {
                    TrySendGuestCommand(MultiplayerCommandTypes.LeaveProperty,
                        new BoardSpaceCommandPayload(board.Dimension, board.Month, token.PlayerId, spaceIndex));
                }
                return true;
            }

            if (_renderer.IsMultiplayerHost && !_renderer.CanControlPlayer(token.PlayerId))
            {
                _remotePropertyLandingPrompts.Add(new RemotePropertyLandingPrompt(
                    board.Dimension,
                    board.Month,
                    token.PlayerId,
                    spaceIndex));
                _ = _session.SendMultiplayerCommandAsync(
                    MultiplayerCommandTypes.PropertyLandingRequest,
                    JsonSerializer.Serialize(
                        new MultiplayerPropertyLandingRequestPayload(
                            board.Dimension,
                            board.Month,
                            token.PlayerId,
                            spaceIndex,
                            token.PlayerId < board.Money.Length ? board.Money[token.PlayerId] : null,
                            canBuy,
                            _engine.CanAuctionProperty(board, spaceIndex)),
                        MultiplayerCommandJsonOptions));
                return true;
            }

            List<StreetCardActionSpec> actionButtons = [];
            if (!_engine.State.ForceAuctions)
            {
                actionButtons.Add(new("Leave", StreetActionButtonKind.Leave));
            }

            actionButtons.AddRange(
            [
                new(
                    "Buy",
                    StreetActionButtonKind.Buy,
                    () => ExecuteBoardSpaceCommand(
                        isStreet ? CommandBuyStreet : CommandBuySharedProperty,
                        board,
                        token.PlayerId,
                        spaceIndex,
                        () =>
                        {
                            if (isStreet)
                            {
                                _engine.TryBuyStreet(board, token.PlayerId, spaceIndex);
                                return;
                            }

                            _engine.TryBuySharedProperty(board, token.PlayerId, spaceIndex);
                        }),
                    isStreet
                        ? !_engine.CanBuyStreet(board, token.PlayerId, spaceIndex)
                        : !_engine.CanBuySharedProperty(board, token.PlayerId, spaceIndex)),
                new(
                    "Auction",
                    StreetActionButtonKind.Auction,
                    () => StartAuction(board, spaceIndex, token.PlayerId),
                    !_engine.CanAuctionProperty(board, spaceIndex))
            ]);

            if (isStreet)
            {
                _renderer.ShowStreetCardOverlay(board, spaceIndex, actionButtons, selectInitialActionButton: !_engine.State.ForceAuctions);
            }
            else
            {
                _renderer.ShowSharedPropertyCardOverlay(board, spaceIndex, actionButtons, selectInitialActionButton: !_engine.State.ForceAuctions);
            }

            return true;
        }

        private bool TryGetAutorollPropertyAction(bool canBuy, out bool buy)
        {
            buy = false;
            if (!IsAutorollActive || _autorollPaused)
            {
                return false;
            }

            AppSettings settings = AppSettingsStore.Current;
            if (settings.AutorollBuyProperties && canBuy)
            {
                buy = true;
                return true;
            }

            return settings.AutorollLeaveProperties && !_engine.State.ForceAuctions;
        }

        private bool StartAuction(Board board, byte spaceIndex, byte hostPlayerId)
        {
            if (_engine.State.IsGameEnded)
            {
                return false;
            }

            if (_renderer.IsMultiplayerGuest
                && TrySendGuestCommand(MultiplayerCommandTypes.StartAuction, new BoardSpaceCommandPayload(board.Dimension, board.Month, hostPlayerId, spaceIndex)))
            {
                return true;
            }

            IReadOnlyList<byte> participants = _engine.GetAuctionParticipantOrder(board, hostPlayerId);
            if (participants.Count == 0 || !_engine.CanAuctionProperty(board, spaceIndex))
            {
                return false;
            }

            _engine.LogAuctionStarted(board, spaceIndex, hostPlayerId);

            if (_renderer.IsMultiplayerHost)
            {
                _ = _session.SendMultiplayerCommandAsync(
                    MultiplayerCommandTypes.OpenAuction,
                    JsonSerializer.Serialize(
                        new BoardSpaceCommandPayload(board.Dimension, board.Month, hostPlayerId, spaceIndex),
                        MultiplayerCommandJsonOptions));
            }

            bool shouldAutoOpen = ShouldAutoOpenAuction(participants);
            if (shouldAutoOpen)
            {
                _renderer.ShowAuctionOverlay(
                    board,
                    spaceIndex,
                    hostPlayerId,
                    participants,
                    (winnerPlayerId, winningBid) => _engine.ResolveAuction(board, spaceIndex, hostPlayerId, winnerPlayerId, winningBid),
                    _engine.GetAuctionHostPayment,
                    broadcastMultiplayerActions: _renderer.IsMultiplayerEnabled);
            }
            else if (_renderer.IsMultiplayerHost)
            {
                _renderer.StartHeadlessAuctionOverlay(
                    board,
                    spaceIndex,
                    hostPlayerId,
                    participants,
                    (winnerPlayerId, winningBid) => _engine.ResolveAuction(board, spaceIndex, hostPlayerId, winnerPlayerId, winningBid),
                    _engine.GetAuctionHostPayment,
                    broadcastMultiplayerActions: true);
            }

            return true;
        }

        private bool ShouldAutoOpenAuction(IReadOnlyList<byte> participants)
        {
            if (!_renderer.IsMultiplayerEnabled)
            {
                return true;
            }

            foreach (byte playerId in participants)
            {
                if (_renderer.CanControlPlayer(playerId))
                {
                    return true;
                }
            }

            return false;
        }

        private bool StartArmageddon(Token token, Board board, int targetAmount, int durationSeconds, int inputMax)
        {
            if (_engine.State.IsGameEnded)
            {
                return false;
            }

            _renderer.FocusCameraOnBoard(board);
            bool shown = _renderer.ShowArmageddonDisplay(
                board,
                targetAmount,
                durationSeconds,
                inputMax,
                (playerId, amount) =>
                {
                    if (TrySendGuestCommand(CommandDonateArmageddon, new BoardPlayerAmountCommandPayload(board.Dimension, board.Month, playerId, amount)))
                    {
                        return true;
                    }

                    bool donated = _engine.TryDonateToArmageddon(board, playerId, amount);
                    if (donated && _renderer.IsMultiplayerHost)
                    {
                        _ = _session.SendMultiplayerCommandAsync(
                            CommandDonateArmageddon,
                            JsonSerializer.Serialize(
                                new BoardPlayerAmountCommandPayload(board.Dimension, board.Month, playerId, amount),
                                MultiplayerCommandJsonOptions));
                    }

                    return donated;
                },
                saved =>
                {
                    if (!saved)
                    {
                        _engine.EndTimeline(board);
                    }
                });

            if (shown && _renderer.IsMultiplayerHost)
            {
                _ = _session.SendMultiplayerCommandAsync(
                    CommandStartArmageddon,
                    JsonSerializer.Serialize(
                        new MultiplayerArmageddonCommandPayload(board.Dimension, board.Month, targetAmount, durationSeconds, inputMax),
                        MultiplayerCommandJsonOptions));
            }

            return shown;
        }

        private bool HandleBoardChoiceRequested(Token token, IReadOnlyList<Board> boards, string title, Action<Board> onSelected)
        {
            List<Board> selectableBoards = [.. boards.Where(board => IsSelectableChoiceBoardForPlayer(board, token.PlayerId))];
            if (selectableBoards.Count == 0)
            {
                return false;
            }

            if (TryRequestRemoteBoardChoice(token, selectableBoards, title, onSelected))
            {
                return true;
            }

            _renderer.ShowBoardChoiceOverlay(selectableBoards, token.Dimension, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool HandlePropertyChoiceRequested(Token token, Board board, IReadOnlyList<byte> spaceIndices, string title, Action<byte> onSelected)
        {
            if (spaceIndices.Count == 0)
            {
                return false;
            }

            if (TryRequestRemotePropertyChoice(token, board, spaceIndices, title, onSelected))
            {
                return true;
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowPropertyChoiceOverlay(board, spaceIndices, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool HandleTokenChoiceRequested(Token token, Board board, IReadOnlyList<Token> tokens, string title, Action<Token> onSelected)
        {
            if (tokens.Count == 0)
            {
                return false;
            }

            if (TryRequestRemoteTokenChoice(token, board, tokens, title, onSelected))
            {
                return true;
            }

            List<Board> tokenBoards = [];
            foreach (Token choice in tokens)
            {
                Board? choiceBoard = choice.GetBoard();
                if (choiceBoard != null && !tokenBoards.Contains(choiceBoard))
                {
                    tokenBoards.Add(choiceBoard);
                }
            }

            if (tokenBoards.Count <= 1)
            {
                Board targetBoard = tokenBoards.Count == 1 ? tokenBoards[0] : board;
                if (!IsSelectableChoiceBoardForPlayer(targetBoard, token.PlayerId))
                {
                    return false;
                }

                _renderer.FocusCameraOnBoard(targetBoard);
                _renderer.ShowTokenChoiceOverlay(targetBoard, tokens, title, onSelected, allowUserClose: false);
                return true;
            }

            tokenBoards = [.. tokenBoards.Where(choiceBoard => IsSelectableChoiceBoardForPlayer(choiceBoard, token.PlayerId))];
            if (tokenBoards.Count == 0)
            {
                return false;
            }

            _renderer.ShowBoardChoiceOverlay(tokenBoards, token.Dimension, title, selectedBoard =>
            {
                List<Token> boardTokens = [.. tokens.Where(choice => ReferenceEquals(choice.GetBoard(), selectedBoard))];
                if (boardTokens.Count == 0)
                {
                    return;
                }

                _renderer.FocusCameraOnBoard(selectedBoard);
                _renderer.ShowTokenChoiceOverlay(selectedBoard, boardTokens, title, onSelected, allowUserClose: false);
            }, allowUserClose: false);
            return true;
        }

        private bool HandlePlayerChoiceRequested(Token token, Board board, IReadOnlyList<byte> playerIds, string title, Action<byte> onSelected)
        {
            if (playerIds.Count == 0)
            {
                return false;
            }

            if (TryRequestRemotePlayerChoice(token, board, playerIds, title, onSelected))
            {
                return true;
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowBankChoiceOverlay(board, playerIds, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool HandleCardChoiceRequested(Token token, Board board, IReadOnlyList<Card> cards, string title, Action<Card> onSelected)
        {
            if (cards.Count == 0)
            {
                return false;
            }

            if (TryRequestRemoteCardChoice(token, board, cards, title, onSelected))
            {
                return true;
            }

            _renderer.ShowCardChoiceOverlay(cards, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool HandleIntegerChoiceRequested(
            Token token,
            Board board,
            int min,
            int max,
            string title,
            string? detailText,
            Func<int, bool>? canConfirm,
            Action<int> onSelected)
        {
            if (max < min)
            {
                return false;
            }

            if (TryRequestRemoteIntegerChoice(token, board, min, max, title, detailText, canConfirm, onSelected))
            {
                return true;
            }

            _renderer.ShowIntegerChoiceOverlay(title, min, max, onSelected, allowUserClose: false, detailText, canConfirm);
            return true;
        }

        private bool HandleMultiversePortalChoiceRequested(Token token, IReadOnlyList<Board> destinationBoards)
        {
            List<Board> selectableBoards = [.. destinationBoards.Where(board => IsSelectableChoiceBoardForPlayer(board, token.PlayerId))];
            if (selectableBoards.Count == 0)
            {
                return false;
            }

            if (TryRequestRemoteBoardChoice(token, selectableBoards, "Choose a timeline to travel to", selectedBoard =>
                _engine.MultiverseTravel(token, selectedBoard.Dimension, allowCarryPossessions: true)))
            {
                return true;
            }

            _renderer.ShowMultiversePortalChoiceOverlay(
                token.Dimension,
                selectableBoards,
                selectedBoard => _engine.MultiverseTravel(token, selectedBoard.Dimension, allowCarryPossessions: true),
                allowUserClose: false);
            return true;
        }

        private bool HandleTravelCarryRequested(Token token, Board source, Board destination, Action<TravelCarrySelection> onConfirmed)
        {
            if (TryRequestRemoteTravelCarryChoice(token, source, destination, onConfirmed))
            {
                return true;
            }

            _renderer.ShowTravelCarryOverlay(token, source, destination, onConfirmed);
            return true;
        }

        private bool IsSelectableChoiceBoardForPlayer(Board board, byte playerId)
        {
            return _engine.State.IsTimelineAvailableToPlayer(board.Dimension, playerId);
        }

        private bool HandleCrimeChoiceRequested(Token token, Board board, IReadOnlyList<byte> targetPlayers, int stealAmount)
        {
            if (TryRequestRemotePlayerChoice(token, board, targetPlayers, "Choose a player to burglarize", targetPlayerId =>
                _engine.ResolveCrimeChoice(token, board, targetPlayerId, stealAmount)))
            {
                return true;
            }

            _renderer.ShowCrimeChoiceOverlay(
                board,
                targetPlayers,
                targetPlayerId => _engine.ResolveCrimeChoice(token, board, targetPlayerId, stealAmount),
                allowUserClose: false);
            return true;
        }

        private bool HandleCardDrawRequested(Token token, Card card, Action onResolved)
        {
            PublishDrawnCardPreview(token, card);

            IDisposable? drawnCardPreview = null;
            bool resolved = false;
            void ResolveCardDraw()
            {
                if (resolved)
                {
                    return;
                }

                resolved = true;
                drawnCardPreview?.Dispose();
                drawnCardPreview = null;
                PublishDrawnCardPreviewClear(token);
                onResolved();
            }

            if (ShouldAutorollCards() && _renderer.CanControlPlayer(token.PlayerId))
            {
                bool inspecting = false;
                drawnCardPreview = _renderer.ShowDrawnCardPreview(token, card, _ =>
                {
                    if (inspecting || resolved)
                    {
                        return;
                    }

                    inspecting = true;
                    _renderer.ShowPlayableCardOverlay(card, _ => ResolveCardDraw(), reserveButtonArea: false);
                });
                ScheduleAutorollCardResolution(() =>
                {
                    if (!inspecting)
                    {
                        ResolveCardDraw();
                    }
                });
                return true;
            }

            if (TryRequestRemoteCardPreview(token, card, ResolveCardDraw))
            {
                drawnCardPreview = _renderer.ShowDrawnCardPreview(
                    token,
                    card,
                    _ => _renderer.ShowPlayableCardOverlay(card, reserveButtonArea: false));
                return true;
            }

            CardDisplayOverlaySurface surface = _renderer.ShowPlayableCardOverlay(
                card,
                _ => ResolveCardDraw(),
                allowUserClose: true,
                reserveButtonArea: false);
            drawnCardPreview = _renderer.ShowDrawnCardPreview(token, card, _ => surface.SelectDefaultButton());
            return true;
        }

        private bool ShouldAutorollCards() => IsAutorollActive && !_autorollPaused && AppSettingsStore.Current.AutorollHandleCards;

        private void ScheduleAutorollCardResolution(Action resolve)
        {
            DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(AppSettingsStore.Current.AutorollStepDelayMs) };
            _autorollCardTimers.Add(timer);
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                _autorollCardTimers.Remove(timer);
                resolve();
            };
            timer.Start();
        }

        private void HandleHeldCardInteractionRequested(Board board, byte playerId, Card card)
        {
            PauseAutorollForUserInteraction();

            bool canPlay = CanPlayHeldCard(board, playerId, card);
            _renderer.ShowHeldCardOverlay(
                card,
                () => PlayHeldCard(board, playerId, card),
                isPlayDeactivated: !canPlay);
        }

        private bool CanPlayHeldCard(Board board, byte playerId, Card card)
        {
            return CanPlayHeldCard(board, playerId, card, requireLocalControl: true);
        }

        private bool CanPlayHeldCard(Board board, byte playerId, Card card, bool requireLocalControl)
        {
            if (_engine.State.IsGameEnded || !IsPlayableHandContext(board, playerId, card, requireLocalControl) || IsRollModifierCard(card))
            {
                return false;
            }

            if (IsDnaSampleCard(card))
            {
                return false;
            }

            return card.VisualKind switch
            {
                _ when card.EffectKind == CardEffectKind.Money => true,
                CardVisualKind.PocketWormhole => GetPlayerTokens(board, playerId).Any(static token => token.JailTurns > 0),
                CardVisualKind.LaserRifle => GetLaserRifleTargets(board, playerId).Count > 0 && GetPlayerTokens(board, playerId).Count > 0,
                CardVisualKind.CopperSpear => GetCopperSpearTargets(board, playerId).Count > 0,
                CardVisualKind.ArcheologicalEvidence => GetOtherTokens(board, playerId).Count > 0,
                CardVisualKind.PortalGun => GetPortalGunTargetsWithDestinations(board, playerId).Count > 0,
                CardVisualKind.FluxCapacitor => CanPlayFluxCapacitor(board, playerId, card),
                CardVisualKind.DnaSplicer => GetDnaSplicerTargets(board, playerId).Count > 0,
                CardVisualKind.CloningVat => CanPlayCloningVat(board, playerId, card),
                CardVisualKind.AncientSundial => GetPortalGunTargets(board).Count > 0,
                CardVisualKind.GreekFire => GetGreekFireTargets(board).Count > 0,
                CardVisualKind.SuicidePod => GetPlayerTokens(board, playerId).Count > 0 && GetInheritanceTargets(board, playerId).Count > 0,
                CardVisualKind.IceAger => TryGetTimeline(board.Dimension, out Timeline? timeline) && timeline != null && !timeline.Ended,
                CardVisualKind.TimeDilator => _engine.State.Timelines.Any(timeline =>
                    timeline.Dimension != board.Dimension
                    && !timeline.Ended),
                _ => false
            };
        }

        private void PlayHeldCard(Board board, byte playerId, Card card)
        {
            PlayHeldCard(board, playerId, card, requireLocalControl: true);
        }

        private void PlayHeldCard(Board board, byte playerId, Card card, bool requireLocalControl)
        {
            if (!CanPlayHeldCard(board, playerId, card, requireLocalControl))
            {
                return;
            }

            if (requireLocalControl && TrySendGuestHeldCardCommand(board, playerId, card))
            {
                return;
            }

            if (card.EffectKind == CardEffectKind.Money)
            {
                if (TryRemoveHeldCard(board, playerId, card))
                {
                    int amount = card.Values.Count > 0 ? card.Values[0] : 0;
                    board.ChangeMoney(playerId, amount);
                }

                return;
            }

            _engine.ResolveEffectAndThen(() => PlayHeldCardEffect(board, playerId, card));
        }

        private void PlayHeldCardEffect(Board board, byte playerId, Card card)
        {
            switch (card.VisualKind)
            {
                case CardVisualKind.PocketWormhole:
                    PlayPocketWormhole(board, playerId, card);
                    break;
                case CardVisualKind.LaserRifle:
                    PlayLaserRifle(board, playerId, card);
                    break;
                case CardVisualKind.CopperSpear:
                    PlayCopperSpear(board, playerId, card);
                    break;
                case CardVisualKind.ArcheologicalEvidence:
                    PlayArcheologicalEvidence(board, playerId, card);
                    break;
                case CardVisualKind.PortalGun:
                    PlayPortalGun(board, playerId, card);
                    break;
                case CardVisualKind.FluxCapacitor:
                    PlayFluxCapacitor(board, playerId, card);
                    break;
                case CardVisualKind.DnaSplicer:
                    PlayDnaSplicer(board, playerId, card);
                    break;
                case CardVisualKind.CloningVat:
                    PlayCloningVat(board, playerId, card);
                    break;
                case CardVisualKind.AncientSundial:
                    PlayAncientSundial(board, playerId, card);
                    break;
                case CardVisualKind.GreekFire:
                    PlayGreekFire(board, playerId, card);
                    break;
                case CardVisualKind.SuicidePod:
                    PlaySuicidePod(board, playerId, card);
                    break;
                case CardVisualKind.IceAger:
                    PlayIceAger(board, playerId, card);
                    break;
                case CardVisualKind.TimeDilator:
                    PlayTimeDilator(board, playerId, card);
                    break;
            }
        }

        private void PlayPocketWormhole(Board board, byte playerId, Card card)
        {
            List<Token> jailedTokens = [.. GetPlayerTokens(board, playerId).Where(static token => token.JailTurns > 0)];
            ChooseToken(board, playerId, jailedTokens, "Choose a token to free", token =>
            {
                if (!TryRemoveHeldCard(board, playerId, card))
                {
                    return;
                }

                token.SetJailTurns(0);
                token.DoublesRolled = 0;
                token.SetCanRoll(token.PlayerId == _engine.State.PlayerTurn);
            });
        }

        private void PlayLaserRifle(Board board, byte playerId, Card card)
        {
            List<Token> targets = GetLaserRifleTargets(board, playerId);
            ChooseToken(board, playerId, targets, "Choose a token to eliminate", target =>
            {
                if (!TryRemoveHeldCard(board, playerId, card))
                {
                    return;
                }

                Token? actor = GetPlayerTokens(board, playerId).FirstOrDefault();
                target.Destroy();

                if (actor == null || actor.Dimension < 0)
                {
                    return;
                }

                if (!TryShowDiceRollOverlay(actor, 1, false, (_, rolledDice) =>
                {
                    if (rolledDice.Length > 0 && rolledDice[0] % 2 == 0)
                    {
                        _engine.GoToJail(actor);
                    }
                }))
                {
                    (int total, int[] dice) rolled = _engine.RollDice(1, []);
                    if (rolled.dice.Length > 0 && rolled.dice[0] % 2 == 0)
                    {
                        _engine.GoToJail(actor);
                    }
                }
            });
        }

        private void PlayCopperSpear(Board board, byte playerId, Card card)
        {
            List<Token> targets = GetCopperSpearTargets(board, playerId);
            ChooseToken(board, playerId, targets, "Choose a nearby token to eliminate", target =>
            {
                Token? actor = GetPlayerTokens(board, playerId).FirstOrDefault(token => token.Position == target.Position);
                if (actor == null || !TryRemoveHeldCard(board, playerId, card))
                {
                    return;
                }

                int payout = card.Values.Count > 0 ? card.Values[0] : 300;
                byte targetPlayer = target.PlayerId;
                target.Destroy();
                board.ChangeMoney(playerId, payout);
                board.ChangeMoney(targetPlayer, -payout);
                _engine.GoToJail(actor);
            });
        }

        private void PlayArcheologicalEvidence(Board board, byte playerId, Card card)
        {
            ChooseToken(board, playerId, GetOtherTokens(board, playerId), "Choose a token to send to jail", target =>
            {
                if (TryRemoveHeldCard(board, playerId, card))
                {
                    _engine.GoToJail(target);
                }
            });
        }

        private void PlayPortalGun(Board board, byte playerId, Card card)
        {
            List<Token> targets = GetPortalGunTargetsWithDestinations(board, playerId);
            ChooseToken(board, playerId, targets, "Choose a token to portal", target =>
            {
                List<Board> destinations = GetPortalDestinationBoards(target.PlayerId, board.Dimension, playerId);
                if (destinations.Count == 0)
                {
                    return;
                }

                ChooseBoard(
                    board,
                    playerId,
                    destinations,
                    "Choose a destination timeline",
                    destination =>
                    {
                        if (TryRemoveHeldCard(board, playerId, card))
                        {
                            _engine.MultiverseTravelSameSpace(target, destination.Dimension, allowCarryPossessions: false);
                        }
                    });
            });
        }

        private void PlayFluxCapacitor(Board board, byte playerId, Card card)
        {
            int distance = card.Values.Count > 0 ? Math.Abs(card.Values[0]) : 4;
            int cost = card.Values.Count > 1 ? Math.Abs(card.Values[1]) : 200;
            List<Token> tokens = GetPlayerTokens(board, playerId);
            ChooseToken(board, playerId, tokens, "Choose a token to send back in time", token =>
            {
                if (!TryRemoveHeldCard(board, playerId, card))
                {
                    return;
                }

                _engine.TimeTravelPast(
                    token,
                    distance,
                    allowCarryPossessions: true,
                    afterTravel: (travelSource, travelDestination) =>
                    {
                        travelSource.ChangeMoney(playerId, -cost);
                        travelDestination.ChangeMoney(playerId, -cost);
                    });
            });
        }

        private void PlayDnaSplicer(Board board, byte playerId, Card card)
        {
            ChooseToken(board, playerId, GetDnaSplicerTargets(board, playerId), "Choose a player to sample", target =>
            {
                if (target.DNASpliced || !board.Cards[playerId].Contains(card))
                {
                    return;
                }

                target.DNASpliced = true;
                _engine.State.NotifyTokenUpdated(target);
                _engine.LogCardPlayed(board, playerId, card);
                string playerName = _renderer.GetPlayerDisplayName(target.PlayerId);
                Card sample = new(
                    "DNA Sample",
                    $"A sample of {playerName}'s DNA.",
                    [(int)target.PlayerId],
                    null,
                    GetDnaSampleVisualKind(target.PlayerId),
                    CardEffectKind.None);
                board.AddCard(playerId, sample);
            });
        }

        private void PlayCloningVat(Board board, byte playerId, Card card)
        {
            List<Token> tokens = GetPlayerTokens(board, playerId);
            List<Card> samples = GetValidDnaSamples(board, playerId);
            if (samples.Count == 0 || tokens.Count == 0)
            {
                return;
            }

            ChooseCard(board, playerId, samples, "Choose DNA sample", sample =>
            {
                ChooseToken(board, playerId, tokens, "Choose where to place the clone", token =>
                {
                    if (!TryGetDnaSamplePlayerId(sample, out byte clonePlayerId)
                        || _engine.State.IsPlayerBankruptOnBoard(board, clonePlayerId)
                        || playerId >= board.Cards.Length
                        || !board.Cards[playerId].Contains(sample)
                        || !board.Cards[playerId].Contains(card))
                    {
                        return;
                    }

                    int cost = card.Values.Count > 0 ? Math.Abs(card.Values[0]) : 50;
                    if (board.Money[playerId] < cost) return;
                    _engine.LogCardPlayed(board, playerId, card);
                    board.RemoveCard(playerId, sample);
                    board.ChangeMoney(playerId, -cost);
                    Token clone = new(clonePlayerId, token.Position, board) { DNASpliced = true };
                    board.Tokens.Add(clone);
                    clone.SetCanRoll(clone.PlayerId == _engine.State.PlayerTurn);
                    _engine.State.RebuildActiveTokens();
                });
            });
        }

        private void PlayAncientSundial(Board board, byte playerId, Card card)
        {
            int distance = card.Values.Count > 0 ? Math.Abs(card.Values[0]) : 4;
            ChooseToken(board, playerId, GetPortalGunTargets(board), "Choose a token to send forward", target =>
            {
                if (TryRemoveHeldCard(board, playerId, card))
                {
                    _engine.TimeTravelFuture(target, distance);
                }
            });
        }

        private void PlayGreekFire(Board board, byte playerId, Card card)
        {
            ChooseProperty(
                board,
                playerId,
                GetGreekFireTargets(board),
                "Choose a developed street to burn",
                spaceIndex =>
                {
                    if (!TryRemoveHeldCard(board, playerId, card) || board.PropertyValues[spaceIndex] <= 2)
                    {
                        return;
                    }

                    board.SetHouses(spaceIndex, GetBurnedStreetPropertyValue(board, spaceIndex));
                });
        }

        private byte GetBurnedStreetPropertyValue(Board board, byte spaceIndex)
        {
            byte owner = board.Owners[spaceIndex];
            if (owner == 255)
            {
                return 1;
            }

            foreach (IReadOnlyList<byte> block in _engine.State.Definition.Blocks)
            {
                if (!block.Contains(spaceIndex))
                {
                    continue;
                }

                return block.All(blockSpaceIndex => board.Owners[blockSpaceIndex] == owner)
                    ? (byte)2
                    : (byte)1;
            }

            return 1;
        }

        private void PlaySuicidePod(Board board, byte playerId, Card card)
        {
            List<byte> inheritanceTargets = GetInheritanceTargets(board, playerId);
            if (inheritanceTargets.Count == 0)
            {
                return;
            }

            ChooseToken(board, playerId, GetPlayerTokens(board, playerId), "Choose a token to sacrifice", token =>
            {
                ChoosePlayer(
                    board,
                    playerId,
                    inheritanceTargets,
                    "Choose who receives the inheritance",
                    targetPlayerId =>
                    {
                        if (!TryRemoveHeldCard(board, playerId, card))
                        {
                            return;
                        }

                        int inheritance = card.Values.Count > 0 ? Math.Abs(card.Values[0]) : 250;
                        token.Destroy();
                        board.ChangeMoney(playerId, -inheritance);
                        board.ChangeMoney(targetPlayerId, inheritance);
                    });
            });
        }

        private void PlayIceAger(Board board, byte playerId, Card card)
        {
            if (!TryGetTimeline(board.Dimension, out Timeline? timeline) || timeline == null || !TryRemoveHeldCard(board, playerId, card))
            {
                return;
            }

            byte months = (byte)Math.Max(0, card.Values.Count > 0 ? card.Values[0] : 5);
            timeline.Freeze(months);
        }

        private void PlayTimeDilator(Board board, byte playerId, Card card)
        {
            if (!TryRemoveHeldCard(board, playerId, card))
            {
                return;
            }

            byte months = (byte)Math.Max(0, card.Values.Count > 0 ? card.Values[0] : 2);
            foreach (Timeline timeline in _engine.State.Timelines)
            {
                if (!timeline.Ended && timeline.Dimension != board.Dimension)
                {
                    timeline.Freeze(months);
                }
            }
        }

        private bool IsPlayableHandContext(Board board, byte playerId, Card card)
        {
            return IsPlayableHandContext(board, playerId, card, requireLocalControl: true);
        }

        private bool IsPlayableHandContext(Board board, byte playerId, Card card, bool requireLocalControl)
        {
            return (!requireLocalControl || _renderer.CanControlPlayer(playerId))
                && playerId == _engine.State.PlayerTurn
                && playerId < board.Cards.Length
                && playerId < board.Bankruptcies.Length
                && (!_engine.State.StrictPresence || board.HasPresentPlayer(playerId))
                && !board.Bankruptcies[playerId]
                && !board.State.BankruptPlayers.Contains(playerId)
                && board.Cards[playerId].Contains(card);
        }

        private bool TryRemoveHeldCard(Board board, byte playerId, Card card)
        {
            if (playerId >= board.Cards.Length || !board.Cards[playerId].Contains(card))
            {
                return false;
            }

            board.RemoveCard(playerId, card);
            _engine.LogCardPlayed(board, playerId, card);
            return true;
        }

        private bool TryResolveAuthoritativeRollTotal(
            Board? board,
            byte playerId,
            IReadOnlyList<int> dice,
            IReadOnlyList<MultiplayerCardReference>? playedCards,
            int baseDiceCount,
            int? suppliedTotal,
            out int total)
        {
            total = 0;
            if (dice.Count == 0 || dice.Any(static face => face is < 1 or > 6))
            {
                return false;
            }

            IReadOnlyList<MultiplayerCardReference> references = playedCards ?? Array.Empty<MultiplayerCardReference>();
            List<Card> matchedCards = [];
            int expectedDiceCount = Math.Max(1, baseDiceCount);
            if (references.Count > 0)
            {
                if (board == null || playerId >= board.Cards.Length)
                {
                    return false;
                }

                foreach (MultiplayerCardReference reference in references)
                {
                    Card? card = board.Cards[playerId].FirstOrDefault(candidate =>
                        !matchedCards.Contains(candidate)
                        && MatchesCardReference(candidate, reference));
                    if (card == null || !IsRollModifierCard(card))
                    {
                        return false;
                    }

                    if (card.VisualKind == CardVisualKind.ObjectVaporizer && expectedDiceCount <= 1)
                    {
                        return false;
                    }

                    expectedDiceCount = ApplyRollCardDiceCount(card, expectedDiceCount);
                    matchedCards.Add(card);
                }
            }

            if (dice.Count != expectedDiceCount)
            {
                return false;
            }

            total = dice.Sum();
            foreach (Card card in matchedCards)
            {
                total = ApplyRollCardTotal(card, total);
            }

            if (suppliedTotal.HasValue && suppliedTotal.Value != total)
            {
                return false;
            }

            foreach (Card card in matchedCards)
            {
                TryRemoveHeldCard(board!, playerId, card);
            }

            return true;
        }

        private static int ApplyRollCardDiceCount(Card card, int diceCount)
        {
            return card.VisualKind switch
            {
                CardVisualKind.ObjectVaporizer => Math.Max(1, diceCount - 1),
                CardVisualKind.RasBlessing => diceCount + 1,
                _ => diceCount
            };
        }

        private static int ApplyRollCardTotal(Card card, int total)
        {
            return card.VisualKind switch
            {
                CardVisualKind.QuantumRigging => 7,
                CardVisualKind.HyperspaceEngine => total * 2,
                CardVisualKind.RomanChariot => total + 3,
                CardVisualKind.TarPit => total - 3,
                CardVisualKind.AntimatterDice => -total,
                CardVisualKind.ReturnToMonkey => 0,
                _ => total
            };
        }

        private static bool IsRollModifierCard(Card card)
        {
            return card.VisualKind is CardVisualKind.ObjectVaporizer
                or CardVisualKind.RasBlessing
                or CardVisualKind.QuantumRigging
                or CardVisualKind.HyperspaceEngine
                or CardVisualKind.ManyWorldsAdvantage
                or CardVisualKind.RomanChariot
                or CardVisualKind.TarPit
                or CardVisualKind.AntimatterDice
                or CardVisualKind.ReturnToMonkey;
        }

        private bool CanPlayFluxCapacitor(Board board, byte playerId, Card card)
        {
            int cost = card.Values.Count > 1 ? Math.Abs(card.Values[1]) : 200;
            return board.Money[playerId] >= cost
                && GetPlayerTokens(board, playerId).Count > 0
                && board.Parent != null;
        }

        private bool CanPlayCloningVat(Board board, byte playerId, Card card)
        {
            int cost = card.Values.Count > 0 ? Math.Abs(card.Values[0]) : 50;
            return board.Money[playerId] >= cost
                && GetPlayerTokens(board, playerId).Count > 0
                && GetValidDnaSamples(board, playerId).Count > 0;
        }

        private List<Token> GetPlayerTokens(Board board, byte playerId)
        {
            return [.. board.Tokens.Where(token => token.PlayerId == playerId && token.GetBoard() == board)];
        }

        private List<Token> GetOtherTokens(Board board, byte playerId)
        {
            return [.. board.Tokens.Where(token => token.PlayerId != playerId && token.GetBoard() == board)];
        }

        private List<Token> GetPortalGunTargets(Board board)
        {
            return [.. board.Tokens.Where(token => token.GetBoard() == board)];
        }

        private List<Token> GetPortalGunTargetsWithDestinations(Board board, byte choosingPlayerId)
        {
            return [.. GetPortalGunTargets(board).Where(target =>
                GetPortalDestinationBoards(target.PlayerId, board.Dimension, choosingPlayerId).Count > 0)];
        }

        private List<Token> GetLaserRifleTargets(Board board, byte playerId)
        {
            return [.. board.Tokens.Where(token =>
                token.GetBoard() == board
                && token.PlayerId != playerId
                && CountPresentTokens(token.PlayerId) >= 5)];
        }

        private List<Token> GetCopperSpearTargets(Board board, byte playerId)
        {
            HashSet<BoardPosition> playerPositions = [.. GetPlayerTokens(board, playerId).Select(static token => token.Position)];
            return [.. board.Tokens.Where(token =>
                token.GetBoard() == board
                && token.PlayerId != playerId
                && playerPositions.Contains(token.Position)
                && CountPresentTokens(token.PlayerId) >= 5)];
        }

        private List<Token> GetDnaSplicerTargets(Board board, byte playerId)
        {
            HashSet<BoardPosition> playerPositions = [.. GetPlayerTokens(board, playerId).Select(static token => token.Position)];
            return [.. board.Tokens.Where(token =>
                token.GetBoard() == board
                && token.PlayerId != playerId
                && !token.DNASpliced
                && playerPositions.Contains(token.Position))];
        }

        private List<Card> GetDnaSamples(Board board, byte playerId)
        {
            return playerId >= board.Cards.Length
                ? []
                : [.. board.Cards[playerId].Where(IsDnaSampleCard)];
        }

        private List<Card> GetValidDnaSamples(Board board, byte playerId)
        {
            return [.. GetDnaSamples(board, playerId).Where(card =>
                TryGetDnaSamplePlayerId(card, out byte samplePlayerId)
                && !_engine.State.IsPlayerBankruptOnBoard(board, samplePlayerId))];
        }

        private bool TryGetDnaSamplePlayerId(Card card, out byte playerId)
        {
            playerId = 0;
            if (card.Values.Count == 0 || card.Values[0] < 0 || card.Values[0] >= _engine.State.NPlayers)
            {
                return false;
            }

            playerId = (byte)card.Values[0];
            return true;
        }

        private static bool IsDnaSampleCard(Card card)
        {
            return card.VisualKind is CardVisualKind.DnaSample
                or CardVisualKind.DnaSamplePlayer1
                or CardVisualKind.DnaSamplePlayer2
                or CardVisualKind.DnaSamplePlayer3
                or CardVisualKind.DnaSamplePlayer4
                or CardVisualKind.DnaSamplePlayer5
                or CardVisualKind.DnaSamplePlayer6
                or CardVisualKind.DnaSamplePlayer7
                or CardVisualKind.DnaSamplePlayer8;
        }

        private static CardVisualKind GetDnaSampleVisualKind(byte playerId)
        {
            return playerId switch
            {
                0 => CardVisualKind.DnaSamplePlayer1,
                1 => CardVisualKind.DnaSamplePlayer2,
                2 => CardVisualKind.DnaSamplePlayer3,
                3 => CardVisualKind.DnaSamplePlayer4,
                4 => CardVisualKind.DnaSamplePlayer5,
                5 => CardVisualKind.DnaSamplePlayer6,
                6 => CardVisualKind.DnaSamplePlayer7,
                7 => CardVisualKind.DnaSamplePlayer8,
                _ => CardVisualKind.DnaSample
            };
        }

        private List<byte> GetGreekFireTargets(Board board)
        {
            List<byte> targets = [];
            for (int i = 0; i < board.State.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if (IsStreetCategory(_engine.State.Spaces[spaceIndex].Category) && board.PropertyValues[spaceIndex] > 2)
                {
                    targets.Add(spaceIndex);
                }
            }

            return targets;
        }

        private List<byte> GetInheritanceTargets(Board board, byte playerId)
        {
            List<byte> targets = [];
            for (byte candidate = 0; candidate < _engine.State.NPlayers; ++candidate)
            {
                if (candidate != playerId
                    && candidate < board.Bankruptcies.Length
                    && !board.Bankruptcies[candidate]
                    && !board.State.BankruptPlayers.Contains(candidate))
                {
                    targets.Add(candidate);
                }
            }

            return targets;
        }

        private int CountPresentTokens(byte playerId)
        {
            int count = 0;
            foreach (Timeline timeline in _engine.State.Timelines)
            {
                if (timeline.Boards.Count == 0)
                {
                    continue;
                }

                count += timeline.Boards[^1].Tokens.Count(token => token.PlayerId == playerId);
            }

            return count;
        }

        private List<Board> GetPortalDestinationBoards(byte movingPlayerId, int currentDimension, byte? choosingPlayerId = null)
        {
            List<Board> destinationBoards = [];
            foreach (Timeline timeline in _engine.State.Timelines)
            {
                if (timeline.Ended || timeline.Dimension == currentDimension || timeline.Boards.Count == 0)
                {
                    continue;
                }

                if (_engine.State.IsTimelineAvailableToPlayer(timeline.Dimension, movingPlayerId)
                    && (!choosingPlayerId.HasValue || _engine.State.IsTimelineAvailableToPlayer(timeline.Dimension, choosingPlayerId.Value)))
                {
                    destinationBoards.Add(timeline.Boards[^1]);
                }
            }

            return destinationBoards;
        }

        private bool TryGetTimeline(int dimension, out Timeline? timeline)
        {
            timeline = null;
            foreach (Timeline candidate in _engine.State.Timelines)
            {
                if (candidate.Dimension == dimension)
                {
                    timeline = candidate;
                    return true;
                }
            }

            return false;
        }

        private bool ChooseBoard(Board board, byte playerId, IReadOnlyList<Board> boards, string title, Action<Board> onSelected)
        {
            List<Board> selectableBoards = [.. boards.Where(choice => IsSelectableChoiceBoardForPlayer(choice, playerId))];
            if (selectableBoards.Count == 0)
            {
                return false;
            }

            onSelected = _engine.RegisterPendingEffectCallback(onSelected);

            if (TryGetChoiceActorToken(board, playerId, out Token? actorToken) && actorToken != null)
            {
                return HandleBoardChoiceRequested(actorToken, selectableBoards, title, onSelected);
            }

            _renderer.ShowBoardChoiceOverlay(selectableBoards, board.Dimension, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool ChooseProperty(Board board, byte playerId, IReadOnlyList<byte> spaceIndices, string title, Action<byte> onSelected)
        {
            if (spaceIndices.Count == 0)
            {
                return false;
            }

            onSelected = _engine.RegisterPendingEffectCallback(onSelected);

            if (TryGetChoiceActorToken(board, playerId, out Token? actorToken) && actorToken != null)
            {
                return HandlePropertyChoiceRequested(actorToken, board, spaceIndices, title, onSelected);
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowPropertyChoiceOverlay(board, spaceIndices, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool ChoosePlayer(Board board, byte playerId, IReadOnlyList<byte> playerIds, string title, Action<byte> onSelected)
        {
            if (playerIds.Count == 0)
            {
                return false;
            }

            onSelected = _engine.RegisterPendingEffectCallback(onSelected);

            if (TryGetChoiceActorToken(board, playerId, out Token? actorToken) && actorToken != null)
            {
                return HandlePlayerChoiceRequested(actorToken, board, playerIds, title, onSelected);
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowBankChoiceOverlay(board, playerIds, title, onSelected, allowUserClose: false);
            return true;
        }

        private bool ChooseCard(Board board, byte playerId, IReadOnlyList<Card> cards, string title, Action<Card> onSelected)
        {
            if (cards.Count == 0)
            {
                return false;
            }

            onSelected = _engine.RegisterPendingEffectCallback(onSelected);

            if (TryGetChoiceActorToken(board, playerId, out Token? actorToken) && actorToken != null)
            {
                return HandleCardChoiceRequested(actorToken, board, cards, title, onSelected);
            }

            _renderer.ShowCardChoiceOverlay(cards, title, onSelected, allowUserClose: false);
            return true;
        }

        private void ChooseToken(Board board, byte playerId, IReadOnlyList<Token> tokens, string title, Action<Token> onSelected)
        {
            if (tokens.Count == 0)
            {
                return;
            }

            onSelected = _engine.RegisterPendingEffectCallback(onSelected);

            if (TryGetChoiceActorToken(board, playerId, out Token? actorToken) && actorToken != null)
            {
                HandleTokenChoiceRequested(actorToken, board, tokens, title, onSelected);
                return;
            }

            _renderer.ShowTokenChoiceOverlay(board, tokens, title, onSelected, allowUserClose: false);
        }

        private bool TryGetChoiceActorToken(Board board, byte playerId, out Token? token)
        {
            token = GetPlayerTokens(board, playerId).FirstOrDefault();
            return token != null;
        }

        private void ShowStreetManagementOverlay(Board board, byte spaceIndex, byte playerId)
        {
            List<StreetCardActionSpec> actionButtons =
            [
                new(
                    "Buy House",
                    StreetActionButtonKind.BuyHouse,
                    () => ExecuteBoardSpaceCommand(
                        CommandBuyStreetHouse,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryBuyStreetHouse(board, playerId, spaceIndex)),
                    !_engine.CanBuyStreetHouse(board, playerId, spaceIndex)),
                new(
                    "Upgrade Block",
                    StreetActionButtonKind.UpgradeBlock,
                    () => ExecuteBoardSpaceCommand(
                        CommandUpgradeStreetBlock,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryUpgradeStreetBlock(board, playerId, spaceIndex)),
                    !_engine.CanUpgradeStreetBlock(board, playerId, spaceIndex))
            ];

            if (board.PropertyValues[spaceIndex] == 0)
            {
                actionButtons.Add(new(
                    "Pay Mortgage",
                    StreetActionButtonKind.PayMortgage,
                    () => ExecuteBoardSpaceCommand(
                        CommandPayStreetMortgage,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryPayStreetMortgage(board, playerId, spaceIndex)),
                    !_engine.CanPayStreetMortgage(board, playerId, spaceIndex)));
            }
            else if (board.PropertyValues[spaceIndex] <= 2)
            {
                actionButtons.Add(new(
                    "Mortgage",
                    StreetActionButtonKind.Mortgage,
                    () => ExecuteBoardSpaceCommand(
                        CommandMortgageStreet,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryMortgageStreet(board, playerId, spaceIndex)),
                    !_engine.CanMortgageStreet(board, playerId, spaceIndex)));
            }
            else
            {
                actionButtons.Add(new(
                    "Sell House",
                    StreetActionButtonKind.SellHouse,
                    () => ExecuteBoardSpaceCommand(
                        CommandSellStreetHouse,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TrySellStreetHouse(board, playerId, spaceIndex)),
                    !_engine.CanSellStreetHouse(board, playerId, spaceIndex)));
            }

            _renderer.ShowStreetCardOverlay(board, spaceIndex, actionButtons);
        }

        private void ShowSharedPropertyManagementOverlay(Board board, byte spaceIndex, byte playerId)
        {
            List<StreetCardActionSpec> actionButtons = [];

            if (board.PropertyValues[spaceIndex] == 0)
            {
                actionButtons.Add(new(
                    "Pay Mortgage",
                    StreetActionButtonKind.PayMortgage,
                    () => ExecuteBoardSpaceCommand(
                        CommandPaySharedPropertyMortgage,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryPaySharedPropertyMortgage(board, playerId, spaceIndex)),
                    !_engine.CanPaySharedPropertyMortgage(board, playerId, spaceIndex)));
            }
            else
            {
                actionButtons.Add(new(
                    "Mortgage",
                    StreetActionButtonKind.Mortgage,
                    () => ExecuteBoardSpaceCommand(
                        CommandMortgageSharedProperty,
                        board,
                        playerId,
                        spaceIndex,
                        () => _engine.TryMortgageSharedProperty(board, playerId, spaceIndex)),
                    !_engine.CanMortgageSharedProperty(board, playerId, spaceIndex)));
            }

            _renderer.ShowSharedPropertyCardOverlay(board, spaceIndex, actionButtons);
        }

        private bool TryRequestRemoteBoardChoice(Token token, IReadOnlyList<Board> boards, string title, Action<Board> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Board,
                    token.PlayerId,
                    token.Dimension,
                    token.Month,
                    title,
                    [.. boards.Select(static board => board.Dimension)],
                    [.. boards.Select(static board => board.Month)],
                    [],
                    [],
                    [],
                    [],
                    0,
                    0,
                    null),
                response =>
                {
                    if (response.SelectionIndex >= 0 && response.SelectionIndex < boards.Count)
                    {
                        onSelected(boards[response.SelectionIndex]);
                    }
                });
        }

        private bool TryRequestRemotePropertyChoice(Token token, Board board, IReadOnlyList<byte> spaceIndices, string title, Action<byte> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Property,
                    token.PlayerId,
                    board.Dimension,
                    board.Month,
                    title,
                    [],
                    [],
                    [.. spaceIndices],
                    [],
                    [],
                    [],
                    0,
                    0,
                    null),
                response =>
                {
                    if (response.SelectionIndex >= 0 && response.SelectionIndex < spaceIndices.Count)
                    {
                        onSelected(spaceIndices[response.SelectionIndex]);
                    }
                });
        }

        private bool TryRequestRemoteTokenChoice(Token token, Board board, IReadOnlyList<Token> tokens, string title, Action<Token> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Token,
                    token.PlayerId,
                    board.Dimension,
                    board.Month,
                    title,
                    [],
                    [],
                    [],
                    [.. tokens.Select(CreateTokenReference)],
                    [],
                    [],
                    0,
                    0,
                    null),
                response =>
                {
                    if (response.SelectionIndex >= 0 && response.SelectionIndex < tokens.Count)
                    {
                        onSelected(tokens[response.SelectionIndex]);
                    }
                });
        }

        private bool TryRequestRemotePlayerChoice(Token token, Board board, IReadOnlyList<byte> playerIds, string title, Action<byte> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Player,
                    token.PlayerId,
                    board.Dimension,
                    board.Month,
                    title,
                    [],
                    [],
                    [],
                    [],
                    [.. playerIds],
                    [],
                    0,
                    0,
                    null),
                response =>
                {
                    if (response.SelectionIndex >= 0 && response.SelectionIndex < playerIds.Count)
                    {
                        onSelected(playerIds[response.SelectionIndex]);
                    }
                });
        }

        private bool TryRequestRemoteCardChoice(Token token, Board board, IReadOnlyList<Card> cards, string title, Action<Card> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Card,
                    token.PlayerId,
                    board.Dimension,
                    board.Month,
                    title,
                    [],
                    [],
                    [],
                    [],
                    [],
                    [.. cards.Select(CreateCardReference)],
                    0,
                    0,
                    null),
                response =>
                {
                    if (response.SelectionIndex >= 0 && response.SelectionIndex < cards.Count)
                    {
                        onSelected(cards[response.SelectionIndex]);
                    }
                });
        }

        private bool TryRequestRemoteCardPreview(Token token, Card card, Action onResolved)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.CardPreview,
                    token.PlayerId,
                    token.Dimension,
                    token.Month,
                    string.Empty,
                    [],
                    [],
                    [],
                    [],
                    [],
                    [CreateCardReference(card)],
                    0,
                    0,
                    null),
                _ => onResolved(),
                onResolved);
        }

        private bool TryRequestRemoteIntegerChoice(
            Token token,
            Board board,
            int min,
            int max,
            string title,
            string? detailText,
            Func<int, bool>? canConfirm,
            Action<int> onSelected)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.Integer,
                    token.PlayerId,
                    board.Dimension,
                    board.Month,
                    title,
                    [],
                    [],
                    [],
                    [],
                    [],
                    [],
                    min,
                    max,
                    detailText),
                response =>
                {
                    int value = Math.Clamp(response.Value, min, max);
                    if (canConfirm == null || canConfirm(value))
                    {
                        onSelected(value);
                    }
                });
        }

        private bool TryRequestRemoteDiceRoll(Token token, int diceCount, Action<int, int[], IReadOnlyList<Card>> onRolled)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.DiceRoll,
                    token.PlayerId,
                    token.Dimension,
                    token.Month,
                    string.Empty,
                    [],
                    [],
                    [],
                    [CreateTokenReference(token)],
                    [],
                    [],
                    Math.Max(1, diceCount),
                    0,
                    null),
                response =>
                {
                    int[] dice = response.CardIndices.Where(static value => value is >= 1 and <= 6).ToArray();
                    if (dice.Length == 0)
                    {
                        return;
                    }

                    if (!TryResolveAuthoritativeRollTotal(
                        token.GetBoard(),
                        token.PlayerId,
                        dice,
                        response.Cards,
                        Math.Max(1, diceCount),
                        response.Value,
                        out int total))
                    {
                        (int fallbackTotal, int[] fallbackDice) = _engine.RollDice(Math.Max(1, diceCount), []);
                        onRolled(fallbackTotal, fallbackDice, []);
                        return;
                    }

                    onRolled(total, dice, []);
                },
                () =>
                {
                    (int fallbackTotal, int[] fallbackDice) = _engine.RollDice(Math.Max(1, diceCount), []);
                    onRolled(fallbackTotal, fallbackDice, []);
                });
        }

        private bool TryRequestRemoteTravelCarryChoice(Token token, Board source, Board destination, Action<TravelCarrySelection> onConfirmed)
        {
            return TrySendRemoteChoiceRequest(
                token,
                new MultiplayerChoiceRequestPayload(
                    Guid.NewGuid(),
                    MultiplayerChoiceKind.TravelCarry,
                    token.PlayerId,
                    source.Dimension,
                    source.Month,
                    string.Empty,
                    [destination.Dimension],
                    [destination.Month],
                    [],
                    [CreateTokenReference(token)],
                    [],
                    [],
                    0,
                    0,
                    null),
                response => onConfirmed(new TravelCarrySelection(response.Money, response.CardIndices)),
                () => onConfirmed(new TravelCarrySelection(0, [])));
        }

        private bool TrySendRemoteChoiceRequest(
            Token token,
            MultiplayerChoiceRequestPayload request,
            Action<MultiplayerChoiceResponsePayload> onResponse,
            Action? onFailure = null)
        {
            if (!_renderer.IsMultiplayerHost || _renderer.CanControlPlayer(token.PlayerId))
            {
                return false;
            }

            _pendingRemoteChoices[request.RequestId] = new PendingRemoteChoice(
                token.PlayerId,
                DateTime.UtcNow,
                onResponse,
                onFailure ?? (() => { }));
            _playersWaitingForChoiceSequence.Add(token.PlayerId);
            EnsureRemoteChoiceTimeoutTimerRunning();
            _ = _session.SendMultiplayerCommandAsync(
                MultiplayerCommandTypes.ChoiceRequest,
                JsonSerializer.Serialize(request, MultiplayerCommandJsonOptions));
            return true;
        }

        private void HandleMultiplayerPlayerConnectionChanged(byte playerId, bool isConnected)
        {
            if (!isConnected)
            {
                _playersWaitingForChoiceSequence.Remove(playerId);
                FailPendingRemoteChoicesForPlayer(playerId);
            }
        }

        private void HandleEffectResolutionCompleted()
        {
            _renderer.CompleteChoiceSequence();
            CompleteRemoteChoiceSequences();
        }

        private void CompleteRemoteChoiceSequences()
        {
            if (_engine.HasPendingEffectResolution || !_renderer.IsMultiplayerHost)
            {
                return;
            }

            foreach (byte playerId in _playersWaitingForChoiceSequence.ToArray())
            {
                if (_pendingRemoteChoices.Values.Any(choice => choice.PlayerId == playerId))
                {
                    continue;
                }

                _playersWaitingForChoiceSequence.Remove(playerId);
                _ = _session.SendMultiplayerCommandAsync(
                    MultiplayerCommandTypes.ChoiceSequenceCompleted,
                    JsonSerializer.Serialize(new ChoiceSequenceCompletedPayload(playerId), MultiplayerCommandJsonOptions));
            }
        }

        private void HandleRemoteChoiceTimeoutTimerTick(object? sender, EventArgs e)
        {
            if (_pendingRemoteChoices.Count == 0)
            {
                _remoteChoiceTimeoutTimer.Stop();
                return;
            }

            DateTime timeoutCutoffUtc = DateTime.UtcNow - RemoteChoiceTimeout;
            List<Guid> timedOutRequestIds = [.. _pendingRemoteChoices
                .Where(pair => pair.Value.CreatedUtc <= timeoutCutoffUtc)
                .Select(static pair => pair.Key)];

            foreach (Guid requestId in timedOutRequestIds)
            {
                FailPendingRemoteChoice(requestId);
            }

            if (_pendingRemoteChoices.Count == 0)
            {
                _remoteChoiceTimeoutTimer.Stop();
            }
        }

        private void EnsureRemoteChoiceTimeoutTimerRunning()
        {
            if (!_remoteChoiceTimeoutTimer.IsEnabled)
            {
                _remoteChoiceTimeoutTimer.Start();
            }
        }

        private void FailPendingRemoteChoicesForPlayer(byte playerId)
        {
            List<Guid> requestIds = [.. _pendingRemoteChoices
                .Where(pair => pair.Value.PlayerId == playerId)
                .Select(static pair => pair.Key)];

            foreach (Guid requestId in requestIds)
            {
                FailPendingRemoteChoice(requestId);
            }

            if (_pendingRemoteChoices.Count == 0)
            {
                _remoteChoiceTimeoutTimer.Stop();
            }
        }

        private void FailPendingRemoteChoice(Guid requestId)
        {
            if (!_pendingRemoteChoices.Remove(requestId, out PendingRemoteChoice? pendingChoice))
            {
                return;
            }

            InvokePendingRemoteChoiceFailure(pendingChoice);
            CompleteRemoteChoiceSequences();
        }

        private static void InvokePendingRemoteChoiceFailure(PendingRemoteChoice pendingChoice)
        {
            try
            {
                pendingChoice.OnFailure();
            }
            catch
            {
                // Failure callbacks are fallback paths; never let one broken callback pin the game.
            }
        }

        private void ApplyChoiceRequestCommand(MultiplayerCommandMessage command)
        {
            MultiplayerChoiceRequestPayload? request = DeserializeCommandPayload<MultiplayerChoiceRequestPayload>(command);
            if (request == null
                || command.PlayerId != _session.Multiplayer.HostPlayerId
                || !_renderer.CanControlPlayer(request.PlayerId))
            {
                return;
            }

            NoteAutorollRemoteInputRequested();

            switch (request.Kind)
            {
                case MultiplayerChoiceKind.Board:
                    ShowRemoteBoardChoice(request);
                    break;
                case MultiplayerChoiceKind.Property:
                    ShowRemotePropertyChoice(request);
                    break;
                case MultiplayerChoiceKind.Token:
                    ShowRemoteTokenChoice(request);
                    break;
                case MultiplayerChoiceKind.Player:
                    ShowRemotePlayerChoice(request);
                    break;
                case MultiplayerChoiceKind.Card:
                    ShowRemoteCardChoice(request);
                    break;
                case MultiplayerChoiceKind.CardPreview:
                    ShowRemoteCardPreview(request);
                    break;
                case MultiplayerChoiceKind.Integer:
                    if (request.Max < request.Min)
                    {
                        SendChoiceFailureResponse(request.RequestId);
                        break;
                    }

                    _renderer.ShowIntegerChoiceOverlay(
                        request.Title,
                        request.Min,
                        request.Max,
                        value => SendChoiceResponse(request.RequestId, selectionIndex: -1, value),
                        allowUserClose: false,
                        request.DetailText);
                    break;
                case MultiplayerChoiceKind.DiceRoll:
                    ShowRemoteDiceRollChoice(request);
                    break;
                case MultiplayerChoiceKind.TravelCarry:
                    ShowRemoteTravelCarryChoice(request);
                    break;
                default:
                    SendChoiceFailureResponse(request.RequestId);
                    break;
            }
        }

        private void ApplyChoiceResponseCommand(MultiplayerCommandMessage command)
        {
            MultiplayerChoiceResponsePayload? response = DeserializeCommandPayload<MultiplayerChoiceResponsePayload>(command);
            if (response == null
                || response.PlayerId != command.PlayerId
                || !_pendingRemoteChoices.TryGetValue(response.RequestId, out PendingRemoteChoice? pendingChoice)
                || pendingChoice.PlayerId != command.PlayerId)
            {
                return;
            }

            _pendingRemoteChoices.Remove(response.RequestId);
            if (_pendingRemoteChoices.Count == 0)
            {
                _remoteChoiceTimeoutTimer.Stop();
            }

            if (!response.Succeeded)
            {
                InvokePendingRemoteChoiceFailure(pendingChoice);
                CompleteRemoteChoiceSequences();
                return;
            }

            pendingChoice.OnResponse(response);
            CompleteRemoteChoiceSequences();
        }

        private void ShowRemoteBoardChoice(MultiplayerChoiceRequestPayload request)
        {
            List<(Board Board, int Index)> choices = [];
            int count = Math.Min(request.BoardDimensions.Length, request.BoardMonths.Length);
            for (int i = 0; i < count; ++i)
            {
                if (TryFindBoard(request.BoardDimensions[i], request.BoardMonths[i], out Board? board) && board != null)
                {
                    if (!_engine.State.IsTimelineAvailableToPlayer(board.Dimension, request.PlayerId))
                    {
                        continue;
                    }

                    choices.Add((board, i));
                }
            }

            if (choices.Count == 0)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            _renderer.ShowBoardChoiceOverlay(
                [.. choices.Select(static choice => choice.Board)],
                request.ReferenceDimension,
                request.Title,
                board =>
                {
                    int index = choices.FindIndex(choice => ReferenceEquals(choice.Board, board));
                    if (index >= 0)
                    {
                        SendChoiceResponse(request.RequestId, choices[index].Index);
                    }
                },
                allowUserClose: false);
        }

        private void ShowRemotePropertyChoice(MultiplayerChoiceRequestPayload request)
        {
            if (!TryFindBoard(request.ReferenceDimension, request.ReferenceMonth, out Board? board) || board == null)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowPropertyChoiceOverlay(
                board,
                request.SpaceIndices,
                request.Title,
                spaceIndex =>
                {
                    int selectedIndex = Array.IndexOf(request.SpaceIndices, spaceIndex);
                    if (selectedIndex >= 0)
                    {
                        SendChoiceResponse(request.RequestId, selectedIndex);
                    }
                },
                allowUserClose: false);
        }

        private void ShowRemoteTokenChoice(MultiplayerChoiceRequestPayload request)
        {
            List<(Token Token, int Index)> choices = [];
            for (int i = 0; i < request.Tokens.Length; ++i)
            {
                if (TryFindToken(request.Tokens[i], out Token? token) && token != null)
                {
                    choices.Add((token, i));
                }
            }

            if (choices.Count == 0)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            List<Board> tokenBoards = [];
            foreach ((Token token, _) in choices)
            {
                Board? board = token.GetBoard();
                if (board != null && !tokenBoards.Contains(board))
                {
                    tokenBoards.Add(board);
                }
            }

            void ShowTokensOnBoard(Board board)
            {
                List<(Token Token, int Index)> boardChoices = [.. choices.Where(choice => ReferenceEquals(choice.Token.GetBoard(), board))];
                _renderer.FocusCameraOnBoard(board);
                _renderer.ShowTokenChoiceOverlay(
                    board,
                    [.. boardChoices.Select(static choice => choice.Token)],
                    request.Title,
                    selectedToken =>
                    {
                        int selectedIndex = boardChoices.FindIndex(choice => ReferenceEquals(choice.Token, selectedToken));
                        if (selectedIndex >= 0)
                        {
                            SendChoiceResponse(request.RequestId, boardChoices[selectedIndex].Index);
                        }
                    },
                    allowUserClose: false);
            }

            if (tokenBoards.Count == 1)
            {
                ShowTokensOnBoard(tokenBoards[0]);
            }
            else
            {
                _renderer.ShowBoardChoiceOverlay(tokenBoards, request.ReferenceDimension, request.Title, ShowTokensOnBoard, allowUserClose: false);
            }
        }

        private void ShowRemotePlayerChoice(MultiplayerChoiceRequestPayload request)
        {
            if (!TryFindBoard(request.ReferenceDimension, request.ReferenceMonth, out Board? board) || board == null)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowBankChoiceOverlay(
                board,
                request.PlayerIds,
                request.Title,
                playerId =>
                {
                    int selectedIndex = Array.IndexOf(request.PlayerIds, playerId);
                    if (selectedIndex >= 0)
                    {
                        SendChoiceResponse(request.RequestId, selectedIndex);
                    }
                },
                allowUserClose: false);
        }

        private void ShowRemoteCardChoice(MultiplayerChoiceRequestPayload request)
        {
            List<Card> cards = [.. request.Cards.Select(CreateCardFromReference)];
            if (cards.Count == 0)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            _renderer.ShowCardChoiceOverlay(
                cards,
                request.Title,
                selectedCard =>
                {
                    int selectedIndex = cards.IndexOf(selectedCard);
                    if (selectedIndex >= 0)
                    {
                        SendChoiceResponse(request.RequestId, selectedIndex);
                    }
                },
                allowUserClose: false);
        }

        private void ShowRemoteCardPreview(MultiplayerChoiceRequestPayload request)
        {
            if (request.Cards.Length == 0)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            Card card = CreateCardFromReference(request.Cards[0]);
            if (ShouldAutorollCards())
            {
                ScheduleAutorollCardResolution(() => SendChoiceResponse(request.RequestId, selectionIndex: -1));
                return;
            }

            _renderer.ShowPlayableCardOverlay(
                card,
                _ => SendChoiceResponse(request.RequestId, selectionIndex: -1),
                allowUserClose: true,
                reserveButtonArea: false);
        }

        private void ShowRemoteDiceRollChoice(MultiplayerChoiceRequestPayload request)
        {
            if (request.Tokens.Length == 0
                || !TryFindToken(request.Tokens[0], out Token? token, allowPositionMismatch: true)
                || token == null)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            Board? board = token.GetBoard();
            if (board == null)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            int diceCount = Math.Max(1, request.Min);
            if (IsAutorollActive && !_autorollPaused && AppSettingsStore.Current.AutorollBonusEffectRolls)
            {
                (int total, int[] dice) = _engine.RollDice(diceCount, []);
                SendChoiceResponse(request.RequestId, selectionIndex: -1, value: total, cardIndices: dice);
                return;
            }

            ShowDiceRollOverlayForLocalPlayer(
                token,
                board,
                diceCount,
                allowUserClose: false,
                (rolledTotal, rolledDice, playedRollCards) => SendChoiceResponse(
                    request.RequestId,
                    selectionIndex: -1,
                    value: rolledTotal,
                    money: 0,
                    cardIndices: [.. rolledDice],
                    cards: [.. playedRollCards.Select(CreateCardReference)]));
        }

        private void ShowRemoteTravelCarryChoice(MultiplayerChoiceRequestPayload request)
        {
            if (request.Tokens.Length == 0
                || request.BoardDimensions.Length == 0
                || request.BoardMonths.Length == 0
                || !TryFindToken(request.Tokens[0], out Token? token, allowPositionMismatch: true)
                || token == null
                || !TryFindBoard(request.ReferenceDimension, request.ReferenceMonth, out Board? source)
                || source == null
                || !TryFindBoard(request.BoardDimensions[0], request.BoardMonths[0], out Board? destination)
                || destination == null)
            {
                SendChoiceFailureResponse(request.RequestId);
                return;
            }

            _renderer.ShowTravelCarryOverlay(token, source, destination, selection =>
                SendChoiceResponse(request.RequestId, selectionIndex: -1, value: 0, selection.Money, [.. selection.CardIndices]));
        }

        private void SendChoiceResponse(
            Guid requestId,
            int selectionIndex,
            int value = 0,
            int money = 0,
            int[]? cardIndices = null,
            MultiplayerCardReference[]? cards = null,
            bool succeeded = true)
        {
            _renderer.WaitForChoiceSequence();
            MultiplayerChoiceResponsePayload response = new(
                requestId,
                selectionIndex,
                value,
                money,
                cardIndices ?? [],
                cards,
                _session.Multiplayer.LocalPlayerId,
                succeeded);
            _ = _session.SendMultiplayerCommandAsync(
                MultiplayerCommandTypes.ChoiceResponse,
                JsonSerializer.Serialize(response, MultiplayerCommandJsonOptions));
        }

        private void SendChoiceFailureResponse(Guid requestId)
        {
            SendChoiceResponse(requestId, selectionIndex: -1, succeeded: false);
        }

        private static MultiplayerTokenReference CreateTokenReference(Token token)
        {
            Board? board = token.GetBoard();
            return new MultiplayerTokenReference(
                token.Dimension,
                token.Month,
                token.PlayerId,
                token.Position,
                board?.Tokens.IndexOf(token) ?? -1);
        }

        private static MultiplayerCardReference CreateCardReference(Card card)
        {
            return new MultiplayerCardReference(
                card.Title,
                card.Description,
                [.. card.Values],
                card.VisualKind,
                card.EffectKind);
        }

        private static Card CreateCardFromReference(MultiplayerCardReference reference)
        {
            return new Card(
                reference.Title,
                reference.Description,
                [.. reference.Values],
                effect: null,
                reference.VisualKind,
                reference.EffectKind);
        }

        private static bool MatchesCardReference(Card card, MultiplayerCardReference reference)
        {
            return card.Title == reference.Title
                && card.Description == reference.Description
                && card.VisualKind == reference.VisualKind
                && card.EffectKind == reference.EffectKind
                && card.Values.SequenceEqual(reference.Values);
        }

        private bool TryConsumeRemotePropertyLandingPrompt(BoardSpaceCommandPayload payload)
        {
            return _remotePropertyLandingPrompts.Remove(new RemotePropertyLandingPrompt(
                payload.Dimension,
                payload.Month,
                payload.PlayerId,
                payload.SpaceIndex));
        }

        private void ClearRemotePropertyLandingPrompts(byte playerId)
        {
            _remotePropertyLandingPrompts.RemoveWhere(prompt => prompt.PlayerId == playerId);
        }

        private static bool IsLandingOnlyBoardCommand(string commandType)
        {
            return commandType is CommandBuyStreet or CommandBuySharedProperty;
        }

        private void ExecuteBoardSpaceCommand(string commandType, Board board, byte playerId, byte spaceIndex, Action localAction)
        {
            if (TrySendGuestCommand(commandType, new BoardSpaceCommandPayload(board.Dimension, board.Month, playerId, spaceIndex)))
            {
                return;
            }

            localAction();
        }

        private bool TrySendGuestRollCommand(
            Token token,
            int rolledTotal,
            int[] rolledDice,
            IReadOnlyList<Card> playedRollCards)
        {
            if (!_renderer.IsMultiplayerGuest)
            {
                return false;
            }

            TokenRollCommandPayload? payload = CreateTokenRollPayload(token, rolledDice, rolledTotal, playedRollCards);
            if (payload == null)
            {
                return false;
            }

            payload = payload with
            {
                PaidBail = ConsumeLocalBailState(token)
            };

            return TrySendGuestCommand(CommandRollToken, payload);
        }

        private bool TryBailTokenFromRollOverlay(Token token)
        {
            if (!_engine.TryBailToken(token))
            {
                return false;
            }

            if (_renderer.IsMultiplayerGuest)
            {
                MultiplayerTokenReference reference = CreateTokenReference(token);
                _locallyBailedTokens.Add(reference);
                TrySendGuestCommand(CommandBailToken, new TokenReferenceCommandPayload(reference));
            }

            return true;
        }

        private bool ConsumeLocalBailState(Token token)
        {
            MultiplayerTokenReference reference = CreateTokenReference(token);
            if (!_locallyBailedTokens.Remove(reference))
            {
                return false;
            }

            return true;
        }

        private TokenRollCommandPayload? CreateTokenRollPayload(Token token, IReadOnlyList<int> dice)
        {
            return CreateTokenRollPayload(token, dice, total: null, playedRollCards: []);
        }

        private TokenRollCommandPayload? CreateTokenRollPayload(
            Token token,
            IReadOnlyList<int> dice,
            int? total,
            IReadOnlyList<Card> playedRollCards)
        {
            Board? board = token.GetBoard();
            if (board == null || dice.Count == 0)
            {
                return null;
            }

            return new TokenRollCommandPayload(
                board.Dimension,
                board.Month,
                token.PlayerId,
                token.Position,
                board.Tokens.IndexOf(token),
                [.. dice],
                PaidBail: false,
                Total: total,
                PlayedCards: [.. playedRollCards.Select(CreateCardReference)]);
        }

        private void PublishTokenRollPreview(Token token, IReadOnlyList<int> dice)
        {
            if (!_renderer.IsMultiplayerEnabled)
            {
                return;
            }

            TokenRollCommandPayload? payload = CreateTokenRollPayload(token, dice);
            if (payload == null)
            {
                return;
            }

            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.TokenRollPreview, payloadJson);
        }

        private void PublishTokenRollPreviewClear(Token token)
        {
            PublishTokenRollPreviewClear(CreateTokenReference(token));
        }

        private void PublishTokenRollPreviewClear(MultiplayerTokenReference tokenReference)
        {
            if (!_renderer.IsMultiplayerEnabled)
            {
                return;
            }

            TokenReferenceCommandPayload payload = new(tokenReference);
            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.TokenRollPreviewClear, payloadJson);
        }

        private void PublishDrawnCardPreview(Token token, Card card)
        {
            if (!_renderer.IsMultiplayerEnabled)
            {
                return;
            }

            DrawnCardPreviewCommandPayload payload = new(
                CreateTokenReference(token),
                CreateCardReference(card));
            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.DrawnCardPreview, payloadJson);
        }

        private void PublishDrawnCardPreviewClear(Token token)
        {
            if (!_renderer.IsMultiplayerEnabled)
            {
                return;
            }

            TokenReferenceCommandPayload payload = new(CreateTokenReference(token));
            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.DrawnCardPreviewClear, payloadJson);
        }

        private void PublishTokenAdvancePreview(Token token, int distance, double speedPixelsPerSecond)
        {
            if (!_renderer.IsMultiplayerHost || distance == 0)
            {
                return;
            }

            Board? board = token.GetBoard();
            if (board == null)
            {
                return;
            }

            TokenAdvancePreviewCommandPayload payload = new(
                board.Dimension,
                board.Month,
                token.PlayerId,
                token.Position,
                board.Tokens.IndexOf(token),
                distance,
                speedPixelsPerSecond);
            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(MultiplayerCommandTypes.TokenAdvancePreview, payloadJson);
        }

        private bool TrySendGuestHeldCardCommand(Board board, byte playerId, Card card)
        {
            if (!_renderer.IsMultiplayerGuest || playerId >= board.Cards.Length)
            {
                return false;
            }

            int cardIndex = board.Cards[playerId].IndexOf(card);
            if (cardIndex < 0)
            {
                return false;
            }

            HeldCardCommandPayload payload = new(
                board.Dimension,
                board.Month,
                playerId,
                cardIndex,
                CreateCardReference(card));
            return TrySendGuestCommand(MultiplayerCommandTypes.PlayHeldCard, payload);
        }

        private bool TrySendGuestCommand(string commandType, object payload)
        {
            if (!_renderer.IsMultiplayerGuest)
            {
                return false;
            }

            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            _ = _session.SendMultiplayerCommandAsync(commandType, payloadJson);
            return true;
        }

        private void HandleRendererMultiplayerCommandRequested(string commandType, string payloadJson)
        {
            _ = _session.SendMultiplayerCommandAsync(commandType, payloadJson);
        }

        private void HandleMultiplayerCommandReceived(MultiplayerCommandMessage command)
        {
            if (_engine.State.IsGameEnded && command.CommandType != MultiplayerCommandTypes.GameEnded)
            {
                return;
            }

            switch (command.CommandType)
            {
                case MultiplayerCommandTypes.ChoiceRequest:
                    ApplyChoiceRequestCommand(command);
                    return;
                case MultiplayerCommandTypes.ChoiceResponse:
                    ApplyChoiceResponseCommand(command);
                    return;
                case MultiplayerCommandTypes.ChoiceSequenceCompleted:
                    if (command.PlayerId == _session.Multiplayer.HostPlayerId
                        && DeserializeCommandPayload<ChoiceSequenceCompletedPayload>(command)?.PlayerId == _session.Multiplayer.LocalPlayerId)
                    {
                        _renderer.CompleteChoiceSequence();
                    }
                    return;
                case MultiplayerCommandTypes.GameEnded:
                    ApplyGameEndedCommand(command);
                    return;
                case MultiplayerCommandTypes.TokenRollPreview:
                    ApplyTokenRollPreviewCommand(command);
                    return;
                case MultiplayerCommandTypes.TokenRollPreviewClear:
                    ApplyTokenRollPreviewClearCommand(command);
                    return;
                case MultiplayerCommandTypes.TokenAdvancePreview:
                    ApplyTokenAdvancePreviewCommand(command);
                    return;
                case MultiplayerCommandTypes.DrawnCardPreview:
                    ApplyDrawnCardPreviewCommand(command);
                    return;
                case MultiplayerCommandTypes.DrawnCardPreviewClear:
                    ApplyDrawnCardPreviewClearCommand(command);
                    return;
                case MultiplayerCommandTypes.ChatMessage:
                    ApplyChatMessageCommand(command);
                    return;
                case MultiplayerCommandTypes.PropertyLandingRequest:
                    ApplyPropertyLandingRequestCommand(command);
                    return;
                case MultiplayerCommandTypes.OpenAuction:
                    ApplyOpenAuctionCommand(command);
                    return;
                case CommandStartArmageddon:
                    ApplyStartArmageddonCommand(command);
                    return;
                case CommandDonateArmageddon:
                    if (!_renderer.IsMultiplayerHost)
                    {
                        ApplyArmageddonDonationPreviewCommand(command);
                        return;
                    }

                    break;
                case MultiplayerCommandTypes.AuctionAction:
                    ApplyAuctionActionCommand(command);
                    return;
                case MultiplayerCommandTypes.TradeSaveDraft:
                case MultiplayerCommandTypes.TradeProposeDraft:
                    ApplyTradeProposalCommand(command);
                    return;
                case MultiplayerCommandTypes.TradeAccept:
                case MultiplayerCommandTypes.TradeRevokeAcceptance:
                case MultiplayerCommandTypes.TradeReject:
                case MultiplayerCommandTypes.TradeRemoveDraft:
                    ApplyTradeGroupCommand(command);
                    return;
                default:
                    break;
            }

            if (!_renderer.IsMultiplayerHost)
            {
                return;
            }

            switch (command.CommandType)
            {
                case CommandAdvanceTurn:
                    ApplyAdvanceTurnCommand(command);
                    break;
                case CommandRollToken:
                    ApplyRollTokenCommand(command);
                    break;
                case CommandBailToken:
                    ApplyBailTokenCommand(command);
                    break;
                case CommandBuyStreet:
                case CommandBuySharedProperty:
                case MultiplayerCommandTypes.LeaveProperty:
                case CommandBuyStreetHouse:
                case CommandUpgradeStreetBlock:
                case CommandPayStreetMortgage:
                case CommandMortgageStreet:
                case CommandSellStreetHouse:
                case CommandPaySharedPropertyMortgage:
                case CommandMortgageSharedProperty:
                    ApplyBoardSpaceCommand(command);
                    break;
                case CommandDonateArmageddon:
                    ApplyArmageddonDonationCommand(command);
                    break;
                case MultiplayerCommandTypes.StartAuction:
                    ApplyStartAuctionCommand(command);
                    break;
                case MultiplayerCommandTypes.PlayHeldCard:
                    ApplyPlayHeldCardCommand(command);
                    break;
                default:
                    break;
            }
        }

        private void ApplyChatMessageCommand(MultiplayerCommandMessage command)
        {
            MultiplayerChatMessageCommandPayload? payload = DeserializeCommandPayload<MultiplayerChatMessageCommandPayload>(command);
            if (payload == null || payload.FromPlayer != command.PlayerId)
            {
                return;
            }

            _renderer.ReceiveMultiplayerChatMessage(payload);
        }

        private void ApplyAdvanceTurnCommand(MultiplayerCommandMessage command)
        {
            PlayerCommandPayload? payload = DeserializeCommandPayload<PlayerCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || command.PlayerId != _engine.State.PlayerTurn
                || _engine.State.ActiveTokens.Count != 0
                || _renderer.HasActiveArmageddon
                || _engine.State.IsGameEnded)
            {
                return;
            }

            ClearRemotePropertyLandingPrompts(payload.PlayerId);
            _engine.AdvanceTurn();
        }

        private void ApplyRollTokenCommand(MultiplayerCommandMessage command)
        {
            TokenRollCommandPayload? payload = DeserializeCommandPayload<TokenRollCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || payload.Dice.Length == 0
                || _engine.State.IsGameEnded)
            {
                return;
            }

            if (!TryFindToken(payload, out Token? token) || token == null || !token.CanRoll)
            {
                return;
            }

            if (!TryResolveAuthoritativeRollTotal(
                token.GetBoard(),
                payload.PlayerId,
                payload.Dice,
                payload.PlayedCards,
                ManualRollDiceCount,
                payload.Total,
                out int total))
            {
                return;
            }

            if (payload.PaidBail)
            {
                _engine.TryBailToken(token);
            }

            _engine.RollToMove(token, total, payload.Dice);
        }

        private void ApplyBailTokenCommand(MultiplayerCommandMessage command)
        {
            TokenReferenceCommandPayload? payload = DeserializeCommandPayload<TokenReferenceCommandPayload>(command);
            if (payload == null
                || payload.Token.PlayerId != command.PlayerId
                || _engine.State.IsGameEnded)
            {
                return;
            }

            if (TryFindToken(payload.Token, out Token? token) && token != null)
            {
                _engine.TryBailToken(token);
            }
        }

        private void ApplyTokenRollPreviewCommand(MultiplayerCommandMessage command)
        {
            TokenRollCommandPayload? payload = DeserializeCommandPayload<TokenRollCommandPayload>(command);
            if (payload == null
                || payload.Dice.Length == 0
                || !TryFindToken(payload, out Token? token, allowPositionMismatch: true)
                || token == null)
            {
                return;
            }

            _renderer.ShowTokenRollPreview(token, payload.Dice, persistsThroughRender: true);
        }

        private void ApplyTokenRollPreviewClearCommand(MultiplayerCommandMessage command)
        {
            TokenReferenceCommandPayload? payload = DeserializeCommandPayload<TokenReferenceCommandPayload>(command);
            if (payload == null)
            {
                return;
            }

            _renderer.ClearTokenRollPreview(
                payload.Token.Dimension,
                payload.Token.Month,
                payload.Token.PlayerId,
                payload.Token.Position,
                payload.Token.TokenIndex);
        }

        private void ApplyTokenAdvancePreviewCommand(MultiplayerCommandMessage command)
        {
            TokenAdvancePreviewCommandPayload? payload = DeserializeCommandPayload<TokenAdvancePreviewCommandPayload>(command);
            if (payload == null
                || payload.Distance == 0
                || !TryFindToken(payload, out Token? token)
                || token == null)
            {
                return;
            }

            _renderer.TryPreviewTokenAdvance(token, payload.Distance, payload.SpeedPixelsPerSecond);
        }

        private void ApplyDrawnCardPreviewCommand(MultiplayerCommandMessage command)
        {
            DrawnCardPreviewCommandPayload? payload = DeserializeCommandPayload<DrawnCardPreviewCommandPayload>(command);
            if (payload == null)
            {
                return;
            }

            ShowOrQueueRemoteDrawnCardPreview(payload.Token, payload.Card);
        }

        private void ShowOrQueueRemoteDrawnCardPreview(
            MultiplayerTokenReference tokenReference,
            MultiplayerCardReference cardReference)
        {
            if (!TryFindToken(tokenReference, out Token? token) || token == null)
            {
                _pendingRemoteDrawnCardPreviews[tokenReference] = cardReference;
                return;
            }

            _pendingRemoteDrawnCardPreviews.Remove(tokenReference);
            ClearRemoteDrawnCardPreview(tokenReference);
            Card card = CreateCardFromReference(cardReference);
            IDisposable? preview = _renderer.ShowDrawnCardPreview(
                token,
                card,
                _ => _renderer.ShowPlayableCardOverlay(card, reserveButtonArea: false));
            if (preview != null)
            {
                _remoteDrawnCardPreviews[tokenReference] = preview;
            }
        }

        private void ApplyDrawnCardPreviewClearCommand(MultiplayerCommandMessage command)
        {
            TokenReferenceCommandPayload? payload = DeserializeCommandPayload<TokenReferenceCommandPayload>(command);
            if (payload == null)
            {
                return;
            }

            _pendingRemoteDrawnCardPreviews.Remove(payload.Token);
            ClearRemoteDrawnCardPreview(payload.Token);
        }

        private void HandleMultiplayerSnapshotMetadataReceived(SaveGameMetadata metadata)
        {
            Interlocked.Increment(ref _multiplayerSnapshotRestoreCount);
            TryShowPendingRemoteDrawnCardPreviews();
        }

        private void TryShowPendingRemoteDrawnCardPreviews()
        {
            if (_pendingRemoteDrawnCardPreviews.Count == 0)
            {
                return;
            }

            foreach ((MultiplayerTokenReference tokenReference, MultiplayerCardReference cardReference)
                in _pendingRemoteDrawnCardPreviews.ToArray())
            {
                ShowOrQueueRemoteDrawnCardPreview(tokenReference, cardReference);
            }
        }

        private void ApplyBoardSpaceCommand(MultiplayerCommandMessage command)
        {
            BoardSpaceCommandPayload? payload = DeserializeCommandPayload<BoardSpaceCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || payload.SpaceIndex >= _engine.State.BoardSize
                || _engine.State.IsGameEnded)
            {
                return;
            }

            if (command.CommandType == MultiplayerCommandTypes.LeaveProperty && _engine.State.ForceAuctions)
            {
                return;
            }

            if ((IsLandingOnlyBoardCommand(command.CommandType) || command.CommandType == MultiplayerCommandTypes.LeaveProperty)
                && !TryConsumeRemotePropertyLandingPrompt(payload))
            {
                return;
            }

            switch (command.CommandType)
            {
                case MultiplayerCommandTypes.LeaveProperty:
                    break;
                case CommandBuyStreet:
                    _engine.TryBuyStreet(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandBuySharedProperty:
                    _engine.TryBuySharedProperty(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandBuyStreetHouse:
                    _engine.TryBuyStreetHouse(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandUpgradeStreetBlock:
                    _engine.TryUpgradeStreetBlock(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandPayStreetMortgage:
                    _engine.TryPayStreetMortgage(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandMortgageStreet:
                    _engine.TryMortgageStreet(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandSellStreetHouse:
                    _engine.TrySellStreetHouse(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandPaySharedPropertyMortgage:
                    _engine.TryPaySharedPropertyMortgage(board, payload.PlayerId, payload.SpaceIndex);
                    break;
                case CommandMortgageSharedProperty:
                    _engine.TryMortgageSharedProperty(board, payload.PlayerId, payload.SpaceIndex);
                    break;
            }
        }

        private void ApplyArmageddonDonationCommand(MultiplayerCommandMessage command)
        {
            BoardPlayerAmountCommandPayload? payload = DeserializeCommandPayload<BoardPlayerAmountCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null)
            {
                return;
            }

            if (_engine.TryDonateToArmageddon(board, payload.PlayerId, payload.Amount))
            {
                _renderer.ApplyArmageddonDonationPreview(board, payload.PlayerId, payload.Amount);
            }
        }

        private void ApplyArmageddonDonationPreviewCommand(MultiplayerCommandMessage command)
        {
            BoardPlayerAmountCommandPayload? payload = DeserializeCommandPayload<BoardPlayerAmountCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null)
            {
                return;
            }

            _renderer.ApplyArmageddonDonationPreview(board, payload.PlayerId, payload.Amount);
        }

        private void ApplyStartArmageddonCommand(MultiplayerCommandMessage command)
        {
            if (_renderer.IsMultiplayerHost)
            {
                return;
            }

            MultiplayerArmageddonCommandPayload? payload = DeserializeCommandPayload<MultiplayerArmageddonCommandPayload>(command);
            if (payload == null
                || command.PlayerId != _session.Multiplayer.HostPlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || _engine.State.IsGameEnded)
            {
                return;
            }

            _renderer.FocusCameraOnBoard(board);
            _renderer.ShowArmageddonDisplay(
                board,
                payload.TargetAmount,
                payload.DurationSeconds,
                payload.InputMax,
                (playerId, amount) =>
                    TrySendGuestCommand(CommandDonateArmageddon, new BoardPlayerAmountCommandPayload(board.Dimension, board.Month, playerId, amount)),
                _ => { });
        }

        private void ApplyPlayHeldCardCommand(MultiplayerCommandMessage command)
        {
            HeldCardCommandPayload? payload = DeserializeCommandPayload<HeldCardCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || payload.PlayerId >= board.Cards.Length)
            {
                return;
            }

            Card? card = null;
            if (payload.CardIndex >= 0
                && payload.CardIndex < board.Cards[payload.PlayerId].Count
                && MatchesCardReference(board.Cards[payload.PlayerId][payload.CardIndex], payload.Card))
            {
                card = board.Cards[payload.PlayerId][payload.CardIndex];
            }
            else
            {
                card = board.Cards[payload.PlayerId].FirstOrDefault(candidate => MatchesCardReference(candidate, payload.Card));
            }

            if (card != null)
            {
                PlayHeldCard(board, payload.PlayerId, card, requireLocalControl: false);
            }
        }

        private void ApplyGameEndedCommand(MultiplayerCommandMessage command)
        {
            if (command.PlayerId != _session.Multiplayer.HostPlayerId)
            {
                return;
            }

            GameEndedCommandPayload? payload = DeserializeCommandPayload<GameEndedCommandPayload>(command);
            if (payload == null)
            {
                return;
            }

            _engine.State.RestoreGameEnd(isGameEnded: true, payload.Winners);
        }

        private void ApplyStartAuctionCommand(MultiplayerCommandMessage command)
        {
            BoardSpaceCommandPayload? payload = DeserializeCommandPayload<BoardSpaceCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || payload.SpaceIndex >= _engine.State.BoardSize)
            {
                return;
            }

            if (!TryConsumeRemotePropertyLandingPrompt(payload))
            {
                return;
            }

            StartAuction(board, payload.SpaceIndex, payload.PlayerId);
        }

        private void ApplyPropertyLandingRequestCommand(MultiplayerCommandMessage command)
        {
            MultiplayerPropertyLandingRequestPayload? payload = DeserializeCommandPayload<MultiplayerPropertyLandingRequestPayload>(command);
            if (payload == null
                || command.PlayerId != _session.Multiplayer.HostPlayerId
                || !_renderer.CanControlPlayer(payload.PlayerId)
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || payload.SpaceIndex >= _engine.State.BoardSize)
            {
                return;
            }

            NoteAutorollRemoteInputRequested();

            SpaceCategory category = _engine.State.Spaces[payload.SpaceIndex].Category;
            bool isStreet = IsStreetCategory(category);
            bool isSharedProperty = IsSharedPropertyCategory(category);
            if (!isStreet && !isSharedProperty)
            {
                return;
            }

            if (payload.PlayerMoney.HasValue && payload.PlayerId < board.Money.Length)
            {
                board.SetMoney(payload.PlayerId, payload.PlayerMoney.Value);
            }

            List<StreetCardActionSpec> actionButtons = [];
            if (!_engine.State.ForceAuctions)
            {
                actionButtons.Add(new("Leave", StreetActionButtonKind.Leave, () =>
                    TrySendGuestCommand(MultiplayerCommandTypes.LeaveProperty,
                        new BoardSpaceCommandPayload(board.Dimension, board.Month, payload.PlayerId, payload.SpaceIndex))));
            }

            bool canBuy = payload.CanBuy
                ?? (isStreet
                    ? _engine.CanBuyStreet(board, payload.PlayerId, payload.SpaceIndex)
                    : _engine.CanBuySharedProperty(board, payload.PlayerId, payload.SpaceIndex));
            if (TryGetAutorollPropertyAction(canBuy, out bool buy))
            {
                if (buy)
                {
                    ExecuteBoardSpaceCommand(isStreet ? CommandBuyStreet : CommandBuySharedProperty,
                        board, payload.PlayerId, payload.SpaceIndex, () => { });
                }
                else
                {
                    TrySendGuestCommand(MultiplayerCommandTypes.LeaveProperty,
                        new BoardSpaceCommandPayload(board.Dimension, board.Month, payload.PlayerId, payload.SpaceIndex));
                }
                return;
            }
            bool canAuction = payload.CanAuction ?? _engine.CanAuctionProperty(board, payload.SpaceIndex);

            actionButtons.AddRange(
            [
                new(
                    "Buy",
                    StreetActionButtonKind.Buy,
                    () => ExecuteBoardSpaceCommand(
                        isStreet ? CommandBuyStreet : CommandBuySharedProperty,
                        board,
                        payload.PlayerId,
                        payload.SpaceIndex,
                        () =>
                        {
                            if (isStreet)
                            {
                                _engine.TryBuyStreet(board, payload.PlayerId, payload.SpaceIndex);
                                return;
                            }

                            _engine.TryBuySharedProperty(board, payload.PlayerId, payload.SpaceIndex);
                        }),
                    !canBuy),
                new(
                    "Auction",
                    StreetActionButtonKind.Auction,
                    () => StartAuction(board, payload.SpaceIndex, payload.PlayerId),
                    !canAuction)
            ]);

            if (isStreet)
            {
                _renderer.ShowStreetCardOverlay(board, payload.SpaceIndex, actionButtons, selectInitialActionButton: !_engine.State.ForceAuctions);
            }
            else
            {
                _renderer.ShowSharedPropertyCardOverlay(board, payload.SpaceIndex, actionButtons, selectInitialActionButton: !_engine.State.ForceAuctions);
            }
        }

        private void ApplyOpenAuctionCommand(MultiplayerCommandMessage command)
        {
            BoardSpaceCommandPayload? payload = DeserializeCommandPayload<BoardSpaceCommandPayload>(command);
            if (payload == null
                || command.PlayerId != _session.Multiplayer.HostPlayerId
                || !TryFindBoard(payload.Dimension, payload.Month, out Board? board)
                || board == null
                || payload.SpaceIndex >= _engine.State.BoardSize)
            {
                return;
            }

            IReadOnlyList<byte> participants = _engine.GetAuctionParticipantOrder(board, payload.PlayerId);
            if (participants.Count == 0)
            {
                return;
            }

            if (!_renderer.IsMultiplayerHost)
            {
                _engine.LogAuctionStarted(board, payload.SpaceIndex, payload.PlayerId);
            }

            if (ShouldAutoOpenAuction(participants))
            {
                _renderer.ShowMultiplayerAuctionOverlay(board, payload.SpaceIndex, payload.PlayerId, participants);
            }
            else
            {
                _renderer.StartSpectatedAuction(board, payload.SpaceIndex, payload.PlayerId, participants);
            }
        }

        private void ApplyAuctionActionCommand(MultiplayerCommandMessage command)
        {
            MultiplayerAuctionActionPayload? payload = DeserializeCommandPayload<MultiplayerAuctionActionPayload>(command);
            if (payload == null || payload.ActorPlayerId != command.PlayerId)
            {
                return;
            }

            _renderer.TryApplyMultiplayerAuctionAction(payload);
        }

        private void ApplyTradeProposalCommand(MultiplayerCommandMessage command)
        {
            if (_engine.State.IsGameEnded)
            {
                return;
            }

            MultiplayerTradeProposalCommandPayload? payload = DeserializeCommandPayload<MultiplayerTradeProposalCommandPayload>(command);
            if (payload == null || payload.PlayerId != command.PlayerId)
            {
                return;
            }

            TradeProposal proposal;
            try
            {
                proposal = GamePersistence.LoadTradeProposalFromJson(_engine.State, _engine, payload.ProposalJson);
            }
            catch (Exception)
            {
                return;
            }

            if (proposal.GetOtherPlayer(payload.PlayerId) == null)
            {
                proposal.Dispose();
                return;
            }

            if (command.CommandType == MultiplayerCommandTypes.TradeProposeDraft)
            {
                _engine.State.Marketplace.ProposeDraft(proposal, payload.PlayerId);
            }
            else
            {
                _engine.State.Marketplace.SaveDraft(proposal);
            }
        }

        private void ApplyTradeGroupCommand(MultiplayerCommandMessage command)
        {
            if (_engine.State.IsGameEnded)
            {
                return;
            }

            MultiplayerTradeGroupCommandPayload? payload = DeserializeCommandPayload<MultiplayerTradeGroupCommandPayload>(command);
            if (payload == null
                || payload.PlayerId != command.PlayerId
                || !Guid.TryParse(payload.TradeGroupId, out Guid tradeGroupId))
            {
                return;
            }

            TradeProposal? proposal = _engine.State.Marketplace.FindProposal(tradeGroupId);
            if (proposal == null || proposal.GetOtherPlayer(payload.PlayerId) == null)
            {
                return;
            }

            switch (command.CommandType)
            {
                case MultiplayerCommandTypes.TradeAccept:
                    _engine.State.Marketplace.AcceptTrade(proposal, payload.PlayerId);
                    break;
                case MultiplayerCommandTypes.TradeRevokeAcceptance:
                    _engine.State.Marketplace.RevokeTradeAcceptance(proposal, payload.PlayerId);
                    break;
                case MultiplayerCommandTypes.TradeReject:
                    _engine.State.Marketplace.RejectTrade(proposal);
                    break;
                case MultiplayerCommandTypes.TradeRemoveDraft:
                    _engine.State.Marketplace.RemoveDraft(proposal);
                    break;
            }
        }

        private static T? DeserializeCommandPayload<T>(MultiplayerCommandMessage command)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(command.PayloadJson, MultiplayerCommandJsonOptions);
            }
            catch (JsonException)
            {
                return default;
            }
            catch (NotSupportedException)
            {
                return default;
            }
        }

        private void ClearRemoteDrawnCardPreview(MultiplayerTokenReference tokenReference)
        {
            if (!_remoteDrawnCardPreviews.Remove(tokenReference, out IDisposable? preview))
            {
                return;
            }

            preview.Dispose();
        }

        private void ClearRemoteDrawnCardPreviews()
        {
            _pendingRemoteDrawnCardPreviews.Clear();
            foreach (IDisposable preview in _remoteDrawnCardPreviews.Values)
            {
                preview.Dispose();
            }

            _remoteDrawnCardPreviews.Clear();
        }

        private bool TryFindBoard(int dimension, int month, out Board? board)
        {
            board = null;
            if (dimension < 0 || dimension >= _engine.State.Timelines.Count)
            {
                return false;
            }

            Timeline timeline = _engine.State.Timelines[dimension];
            board = timeline.Boards.FirstOrDefault(candidate => candidate.Month == month);
            return board != null;
        }

        private bool TryFindToken(TokenRollCommandPayload payload, out Token? token, bool allowPositionMismatch = false)
        {
            token = null;
            if (!TryFindBoard(payload.Dimension, payload.Month, out Board? board) || board == null)
            {
                return false;
            }

            if (payload.TokenIndex >= 0
                && payload.TokenIndex < board.Tokens.Count
                && MatchesTokenPayload(board.Tokens[payload.TokenIndex], payload))
            {
                token = board.Tokens[payload.TokenIndex];
                return true;
            }

            token = board.Tokens.FirstOrDefault(candidate => MatchesTokenPayload(candidate, payload));
            if (token != null)
            {
                return true;
            }

            if (!allowPositionMismatch)
            {
                return false;
            }

            if (payload.TokenIndex >= 0
                && payload.TokenIndex < board.Tokens.Count
                && MatchesTokenPayloadOwner(board.Tokens[payload.TokenIndex], payload))
            {
                token = board.Tokens[payload.TokenIndex];
                return true;
            }

            List<Token> ownerMatches = [.. board.Tokens.Where(candidate => MatchesTokenPayloadOwner(candidate, payload))];
            if (ownerMatches.Count != 1)
            {
                return false;
            }

            token = ownerMatches[0];
            return true;
        }

        private bool TryFindToken(TokenAdvancePreviewCommandPayload payload, out Token? token)
        {
            token = null;
            if (!TryFindBoard(payload.Dimension, payload.Month, out Board? board) || board == null)
            {
                return false;
            }

            if (payload.TokenIndex >= 0
                && payload.TokenIndex < board.Tokens.Count
                && MatchesTokenPayload(board.Tokens[payload.TokenIndex], payload))
            {
                token = board.Tokens[payload.TokenIndex];
                return true;
            }

            token = board.Tokens.FirstOrDefault(candidate => MatchesTokenPayload(candidate, payload));
            return token != null;
        }

        private bool TryFindToken(MultiplayerTokenReference reference, out Token? token, bool allowPositionMismatch = false)
        {
            token = null;
            if (!TryFindBoard(reference.Dimension, reference.Month, out Board? board) || board == null)
            {
                return false;
            }

            if (reference.TokenIndex >= 0
                && reference.TokenIndex < board.Tokens.Count
                && MatchesTokenReference(board.Tokens[reference.TokenIndex], reference))
            {
                token = board.Tokens[reference.TokenIndex];
                return true;
            }

            token = board.Tokens.FirstOrDefault(candidate => MatchesTokenReference(candidate, reference));
            if (token != null)
            {
                return true;
            }

            if (!allowPositionMismatch)
            {
                return false;
            }

            if (reference.TokenIndex >= 0
                && reference.TokenIndex < board.Tokens.Count
                && MatchesTokenReferenceOwner(board.Tokens[reference.TokenIndex], reference))
            {
                token = board.Tokens[reference.TokenIndex];
                return true;
            }

            token = board.Tokens.FirstOrDefault(candidate => MatchesTokenReferenceOwner(candidate, reference));
            return token != null;
        }

        private static bool MatchesTokenPayload(Token token, TokenRollCommandPayload payload)
        {
            return token.PlayerId == payload.PlayerId
                && token.Position == payload.Position
                && token.Dimension == payload.Dimension
                && token.Month == payload.Month;
        }

        private static bool MatchesTokenPayloadOwner(Token token, TokenRollCommandPayload payload)
        {
            return token.PlayerId == payload.PlayerId
                && token.Dimension == payload.Dimension
                && token.Month == payload.Month;
        }

        private static bool MatchesTokenPayload(Token token, TokenAdvancePreviewCommandPayload payload)
        {
            return token.PlayerId == payload.PlayerId
                && token.Position == payload.Position
                && token.Dimension == payload.Dimension
                && token.Month == payload.Month;
        }

        private static bool MatchesTokenReference(Token token, MultiplayerTokenReference reference)
        {
            return token.PlayerId == reference.PlayerId
                && token.Position == reference.Position
                && token.Dimension == reference.Dimension
                && token.Month == reference.Month;
        }

        private static bool MatchesTokenReferenceOwner(Token token, MultiplayerTokenReference reference)
        {
            return token.PlayerId == reference.PlayerId
                && token.Dimension == reference.Dimension
                && token.Month == reference.Month;
        }

        private static bool IsStreetCategory(SpaceCategory category)
        {
            return category <= SpaceCategory.DarkBlueStreet;
        }

        private static bool IsSharedPropertyCategory(SpaceCategory category)
        {
            return category is SpaceCategory.Railroad
                or SpaceCategory.ElectricCompany
                or SpaceCategory.WaterWorks;
        }

        private bool ShowAutorollPrompt()
        {
            if (_autorollPromptOverlay != null)
            {
                return true;
            }

            _autorollPromptOverlay = _renderer.ShowAutorollConfirmOverlay(
                StartAutorollFromSnapshot,
                _ => _autorollPromptOverlay = null);
            return true;
        }

        private void StartAutorollFromSnapshot()
        {
            ResetAutorollState();
            _autorollSnapshot = [.. _engine.State.ActiveTokens.Select(CreateTokenReference)];
            _autorollIndex = 0;
            _autorollCameraSnapEnabled = true;
            QueueNextAutorollToken();
        }

        private void ResumeAutoroll()
        {
            if (!IsAutorollActive || !_autorollPaused)
            {
                return;
            }

            _autorollPaused = false;
            _autorollCameraSnapEnabled = true;

            if (HasBlockingRendererActivity())
            {
                _autorollPhaseAfterOverlayWait = _autorollPhase == AutorollPhase.None
                    ? AutorollPhase.None
                    : _autorollPhase;
                _autorollPhase = AutorollPhase.WaitingForOverlay;
                StartAutorollTimer(AutorollOverlayPollMs);
                return;
            }

            switch (_autorollPhase)
            {
                case AutorollPhase.FocusDelay:
                case AutorollPhase.PostRollDelay:
                    StartAutorollTimer(AppSettingsStore.Current.AutorollStepDelayMs);
                    break;
                case AutorollPhase.WaitingForOverlay:
                    StartAutorollTimer(AutorollOverlayPollMs);
                    break;
                default:
                    QueueNextAutorollToken();
                    break;
            }
        }

        private void QueueNextAutorollToken()
        {
            if (!IsAutorollActive || _autorollPaused || _autorollSnapshot == null)
            {
                return;
            }

            if (_engine.State.IsGameEnded)
            {
                ResetAutorollState();
                return;
            }

            if (AppSettingsStore.Current.AutorollAddNewRolls)
            {
                _autorollSnapshot = [.. _engine.State.ActiveTokens
                    .Where(token => CanAutorollToken(token, out _))
                    .Select(CreateTokenReference)];
                _autorollIndex = 0;
            }

            while (_autorollIndex < _autorollSnapshot.Count)
            {
                MultiplayerTokenReference reference = _autorollSnapshot[_autorollIndex++];
                if (!TryFindToken(reference, out Token? candidate, allowPositionMismatch: true)
                    || candidate == null
                    || !CanAutorollToken(candidate, out Board? board)
                    || board == null)
                {
                    continue;
                }

                _pendingAutorollToken = candidate;
                _pendingAutorollTokenReference = reference;
                if (_autorollCameraSnapEnabled)
                {
                    _renderer.FocusCameraOnBoard(board);
                }
                (int total, int[] dice) rolled = _engine.RollDice(ManualRollDiceCount, []);
                _pendingAutorollRollTotal = rolled.total;
                _pendingAutorollRollDice = rolled.dice;
                _renderer.ShowTokenRollPreview(candidate, rolled.dice);
                PublishTokenRollPreview(candidate, rolled.dice);
                _autorollPhase = AutorollPhase.FocusDelay;
                StartAutorollTimer(AppSettingsStore.Current.AutorollStepDelayMs);
                return;
            }

            ResetAutorollState();
        }

        private void ExecutePendingAutorollRoll()
        {
            Token? token = _pendingAutorollToken;
            MultiplayerTokenReference? tokenReference = _pendingAutorollTokenReference;
            int rolledTotal = _pendingAutorollRollTotal;
            int[] rolledDice = _pendingAutorollRollDice ?? [];
            _pendingAutorollToken = null;
            _pendingAutorollTokenReference = null;
            _pendingAutorollRollTotal = 0;
            _pendingAutorollRollDice = null;

            if (tokenReference != null)
            {
                PublishTokenRollPreviewClear(tokenReference);
                if (!TryFindToken(tokenReference, out Token? resolvedToken, allowPositionMismatch: true)
                    || resolvedToken == null)
                {
                    token = null;
                }
                else
                {
                    token = resolvedToken;
                }
            }
            else if (token != null)
            {
                PublishTokenRollPreviewClear(token);
            }

            _renderer.ClearTokenRollPreview();

            if (token == null || !CanAutorollToken(token, out _))
            {
                QueueNextAutorollToken();
                return;
            }

            if (rolledDice.Length == 0)
            {
                QueueNextAutorollToken();
                return;
            }

            if (TrySendGuestRollCommand(token, rolledTotal, rolledDice, []))
            {
                BeginAutorollRemoteResolutionWait();
                return;
            }

            _engine.RollToMove(token, rolledTotal, rolledDice, AppSettingsStore.Current.AutorollTokenAdvanceSpeedPixelsPerSecond);

            if (HasBlockingRendererActivity())
            {
                _autorollPhaseAfterOverlayWait = AutorollPhase.PostRollDelay;
                _autorollPhase = AutorollPhase.WaitingForOverlay;
                StartAutorollTimer(AutorollOverlayPollMs);
                return;
            }

            _autorollPhase = AutorollPhase.PostRollDelay;
            StartAutorollTimer(AppSettingsStore.Current.AutorollStepDelayMs);
        }

        private void HandleAutorollTimerTick(object? sender, EventArgs e)
        {
            _autorollTimer.Stop();

            if (_autorollPaused || !IsAutorollActive)
            {
                return;
            }

            switch (_autorollPhase)
            {
                case AutorollPhase.FocusDelay:
                    ExecutePendingAutorollRoll();
                    break;
                case AutorollPhase.WaitingForOverlay:
                    if (ShouldKeepWaitingForAutorollRemoteResolution())
                    {
                        StartAutorollTimer(AutorollOverlayPollMs);
                        break;
                    }

                    if (HasBlockingRendererActivity())
                    {
                        StartAutorollTimer(AutorollOverlayPollMs);
                    }
                    else
                    {
                        AutorollPhase nextPhase = _autorollPhaseAfterOverlayWait == AutorollPhase.None
                            ? AutorollPhase.PostRollDelay
                            : _autorollPhaseAfterOverlayWait;
                        _autorollPhaseAfterOverlayWait = AutorollPhase.None;
                        _autorollPhase = nextPhase;

                        if (_autorollPhase == AutorollPhase.None)
                        {
                            QueueNextAutorollToken();
                        }
                        else
                        {
                            StartAutorollTimer(AppSettingsStore.Current.AutorollStepDelayMs);
                        }
                    }
                    break;
                case AutorollPhase.PostRollDelay:
                    QueueNextAutorollToken();
                    break;
                default:
                    break;
            }
        }

        private bool CanAutorollToken(Token token, out Board? board)
        {
            board = token.GetBoard();
            if (board == null || !token.CanRoll)
            {
                return false;
            }

            foreach (Token activeToken in _engine.State.ActiveTokens)
            {
                if (ReferenceEquals(activeToken, token))
                {
                    return true;
                }
            }

            return false;
        }

        private void StartAutorollTimer(double intervalMs)
        {
            _autorollTimer.Stop();
            _autorollTimer.Interval = TimeSpan.FromMilliseconds(intervalMs);
            _autorollTimer.Start();
        }

        private void BeginAutorollRemoteResolutionWait()
        {
            _autorollAwaitingRemoteResolution = true;
            _autorollSawRemoteBlockingActivity = false;
            _autorollRemoteStartSnapshotRestoreCount = Interlocked.Read(ref _multiplayerSnapshotRestoreCount);
            _autorollRemoteWaitStartedUtc = DateTime.UtcNow;
            _autorollLastBlockingActivityUtc = DateTime.MinValue;
            _autorollPhaseAfterOverlayWait = AutorollPhase.PostRollDelay;
            _autorollPhase = AutorollPhase.WaitingForOverlay;
            StartAutorollTimer(AutorollOverlayPollMs);
        }

        private void NoteAutorollRemoteInputRequested()
        {
            if (!_autorollAwaitingRemoteResolution)
            {
                return;
            }

            _autorollSawRemoteBlockingActivity = true;
            _autorollLastBlockingActivityUtc = DateTime.UtcNow;
        }

        private bool ShouldKeepWaitingForAutorollRemoteResolution()
        {
            if (!_autorollAwaitingRemoteResolution)
            {
                return false;
            }

            DateTime now = DateTime.UtcNow;
            if (HasBlockingRendererActivity())
            {
                _autorollSawRemoteBlockingActivity = true;
                _autorollLastBlockingActivityUtc = now;
                return true;
            }

            if (_autorollSawRemoteBlockingActivity)
            {
                if ((now - _autorollLastBlockingActivityUtc).TotalMilliseconds < RemoteChoiceFollowUpHudSuppressMs)
                {
                    return true;
                }

                ClearAutorollRemoteResolutionWait();
                return false;
            }

            bool sawSnapshot = Interlocked.Read(ref _multiplayerSnapshotRestoreCount) > _autorollRemoteStartSnapshotRestoreCount;
            bool pastGraceWindow = (now - _autorollRemoteWaitStartedUtc).TotalMilliseconds >= AutorollRemoteResponseGraceMs;
            if (!sawSnapshot || !pastGraceWindow)
            {
                return true;
            }

            ClearAutorollRemoteResolutionWait();
            return false;
        }

        private void ClearAutorollRemoteResolutionWait()
        {
            _autorollAwaitingRemoteResolution = false;
            _autorollSawRemoteBlockingActivity = false;
            _autorollRemoteStartSnapshotRestoreCount = 0;
            _autorollRemoteWaitStartedUtc = DateTime.MinValue;
            _autorollLastBlockingActivityUtc = DateTime.MinValue;
        }

        private bool HasBlockingRendererActivity()
        {
            return _renderer.HasActiveUiOverlay
                || _renderer.HasActiveWorldChoiceOverlay
                || _renderer.HasActiveTokenMovementAnimation()
                || _autorollCardTimers.Count > 0
                || _engine.HasPendingEffectResolution;
        }

        private void ResetAutorollState(bool clearPromptOverlay = true)
        {
            _autorollTimer.Stop();
            if (_pendingAutorollTokenReference != null)
            {
                PublishTokenRollPreviewClear(_pendingAutorollTokenReference);
            }
            else if (_pendingAutorollToken != null)
            {
                PublishTokenRollPreviewClear(_pendingAutorollToken);
            }

            _renderer.ClearTokenRollPreview();
            _autorollSnapshot = null;
            _autorollIndex = 0;
            _pendingAutorollToken = null;
            _pendingAutorollTokenReference = null;
            _pendingAutorollRollTotal = 0;
            _pendingAutorollRollDice = null;
            _autorollPhase = AutorollPhase.None;
            _autorollPhaseAfterOverlayWait = AutorollPhase.None;
            _autorollPaused = false;
            _autorollCameraSnapEnabled = true;
            ClearAutorollRemoteResolutionWait();

            if (clearPromptOverlay)
            {
                _autorollPromptOverlay = null;
            }
        }
    }
}
