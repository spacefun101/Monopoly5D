using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Monopoly5D.Trading;
using static Monopoly5D.PlayerHoldingsOverlayLayout;
using static Monopoly5D.TradeOverlayLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private Brush TradeSetupTextBackdropBrush => CreateTradeSetupBackdropBrush(150);
        private Brush TradeSetupSelectionBackdropBrush => CreateTradeSetupBackdropBrush(118);
        private readonly Dictionary<string, bool> _tradeEditorExpansionStates = [];
        private readonly Dictionary<byte, TradeProposal> _pendingTradeEditorDrafts = [];
        private readonly HashSet<TradeProposal> _tradeDraftsReturningToMenu = [];
        private TradeProposalSetupKeyboardState? _activeTradeProposalSetupKeyboard;

        private sealed class TradeProposalSetupKeyboardState : IDisposable
        {
            private readonly GameVisuals _owner;
            private readonly List<(byte PlayerId, Border Row, Action Select)> _partners = [];
            private int _selectedPartnerRowIndex = -1;
            private bool _isNameSelected;
            private bool _isDisposed;

            public TradeProposalSetupKeyboardState(GameVisuals owner)
            {
                _owner = owner;
            }

            public TextBox? NameBox { get; set; }
            public GameButton? DraftButton { get; set; }
            public FrameworkElement? FocusFallback { get; set; }

            public void AddPartner(byte playerId, Border row, Action select)
            {
                _partners.Add((playerId, row, select));
            }

            public void SelectInitial()
            {
                if (_partners.Count > 0)
                {
                    SelectPartnerRow(0);
                }
                else
                {
                    SelectName();
                }
            }

            public bool TryHandleSelectionKey(Key key, ModifierKeys modifiers)
            {
                if (_isDisposed)
                {
                    return false;
                }

                int direction = key switch
                {
                    Key.A or Key.W => -1,
                    Key.D or Key.S => 1,
                    _ => 0
                };
                if (direction == 0)
                {
                    return false;
                }

                int step = modifiers.HasFlag(ModifierKeys.Shift) ? 5 : 1;
                int count = _partners.Count + 2;
                int currentIndex = GetCurrentIndex(count);
                int nextIndex = currentIndex;
                for (int i = 0; i < Math.Max(1, step); ++i)
                {
                    nextIndex = WrapIndex(nextIndex + direction, count);
                }

                SelectIndex(nextIndex);
                return true;
            }

            public bool HandleEnterKey()
            {
                if (_isDisposed)
                {
                    return false;
                }

                if (Keyboard.FocusedElement is TextBox focusedTextBox && ReferenceEquals(focusedTextBox, NameBox))
                {
                    Keyboard.Focus(FocusFallback);
                    SelectDraftButton();
                    return true;
                }

                if (_isNameSelected)
                {
                    SelectName();
                    return true;
                }

                if (_selectedPartnerRowIndex >= 0 && _selectedPartnerRowIndex < _partners.Count)
                {
                    SelectPartnerRow(_selectedPartnerRowIndex);
                    return true;
                }

                return false;
            }

            public bool HandleEscapeKey()
            {
                if (_isDisposed || NameBox == null || !ReferenceEquals(Keyboard.FocusedElement, NameBox))
                {
                    return false;
                }

                Keyboard.Focus(FocusFallback);
                SelectDraftButton();
                return true;
            }

            public void Dispose()
            {
                if (_isDisposed)
                {
                    return;
                }

                _isDisposed = true;
                ClearPartnerKeyboardHighlight();
                if (DraftButton != null)
                {
                    _owner.UnregisterSelectableButton(DraftButton);
                    DraftButton.Dispose();
                    DraftButton = null;
                }
            }

            private int GetCurrentIndex(int targetCount)
            {
                if (_selectedPartnerRowIndex >= 0)
                {
                    return Math.Min(_selectedPartnerRowIndex, targetCount - 1);
                }

                if (_isNameSelected)
                {
                    return _partners.Count;
                }

                return _partners.Count + 1;
            }

            private void SelectIndex(int index)
            {
                if (index < _partners.Count)
                {
                    SelectPartnerRow(index);
                }
                else if (index == _partners.Count)
                {
                    SelectName();
                }
                else
                {
                    SelectDraftButton();
                }
            }

            private void SelectPartnerRow(int index)
            {
                if (index < 0 || index >= _partners.Count)
                {
                    return;
                }

                ClearPartnerKeyboardHighlight();
                _selectedPartnerRowIndex = index;
                _isNameSelected = false;
                _owner.SetSelectedButton(null);
                Keyboard.Focus(FocusFallback);

                (byte _, Border row, Action select) = _partners[index];
                select();
                row.BorderThickness = new Thickness(Math.Max(row.BorderThickness.Left, PartnerSelectionStrokeThickness));
            }

            private void SelectName()
            {
                _selectedPartnerRowIndex = -1;
                _isNameSelected = true;
                _owner.SetSelectedButton(null);
                if (NameBox != null)
                {
                    Keyboard.Focus(NameBox);
                    NameBox.Focus();
                    NameBox.SelectAll();
                }
            }

            private void SelectDraftButton()
            {
                _selectedPartnerRowIndex = -1;
                _isNameSelected = false;
                Keyboard.Focus(FocusFallback);
                if (DraftButton != null)
                {
                    _owner.SetSelectedButton(DraftButton);
                }
            }

            private void ClearPartnerKeyboardHighlight()
            {
                foreach ((byte _, Border row, Action _) in _partners)
                {
                    row.BorderThickness = new Thickness(0.0);
                }
            }

            private static int WrapIndex(int index, int count)
            {
                return (index % count + count) % count;
            }
        }

        internal InformationOverlaySurface ShowTradeMenuOverlay(byte currentPlayer, bool openPendingDraft = true)
        {
            if (openPendingDraft && TryPopPendingTradeDraft(currentPlayer, out TradeProposal? pendingDraft))
            {
                return ShowTradeEditorOverlay(pendingDraft!, currentPlayer);
            }

            InformationOverlaySurface? surface = null;
            Action<TradeProposal>? refresh = null;

            InformationOverlaySpec BuildSpec()
            {
                return CreateTradeMenuSpec(currentPlayer, () => surface);
            }

            surface = ShowInformationOverlay(BuildSpec(), reason =>
            {
                if (refresh == null)
                {
                    return;
                }

                _state.Marketplace.ProposalAdded -= refresh;
                _state.Marketplace.ProposalRemoved -= refresh;
                _state.Marketplace.ProposalChanged -= refresh;
            });

            refresh = _ => surface?.Rebuild(BuildSpec());
            _state.Marketplace.ProposalAdded += refresh;
            _state.Marketplace.ProposalRemoved += refresh;
            _state.Marketplace.ProposalChanged += refresh;

            return surface;
        }

        internal InformationOverlaySurface ShowLoggedTradeOverlay(EventLogTradeSnapshot snapshot)
        {
            InformationOverlaySurface? surface = null;

            InformationOverlaySpec BuildSpec()
            {
                return CreateLoggedTradeSpec(snapshot, () => surface);
            }

            surface = ShowInformationOverlay(BuildSpec());
            return surface;
        }

        private bool TryPopPendingTradeDraft(byte currentPlayer, out TradeProposal? draft)
        {
            if (_pendingTradeEditorDrafts.TryGetValue(currentPlayer, out draft)
                && draft.IsDraft
                && _state.Marketplace.Proposals.Contains(draft))
            {
                _pendingTradeEditorDrafts.Remove(currentPlayer);
                return true;
            }

            _pendingTradeEditorDrafts.Remove(currentPlayer);
            draft = null;
            return false;
        }

        private InformationOverlaySpec CreateLoggedTradeSpec(
            EventLogTradeSnapshot snapshot,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            string tradeName = string.IsNullOrWhiteSpace(snapshot.Name) ? "Trade" : snapshot.Name;
            InformationOverlaySpec spec = new($"{tradeName}{Environment.NewLine}{GetPlayerName(snapshot.OfferingPlayer)} - {GetPlayerName(snapshot.ReceivingPlayer)}")
            {
                PanelWidth = TradeMenuPanelWidth
            };

            foreach (EventLogTimelineTradeSnapshot timelineTrade in snapshot.TimelineTrades.OrderBy(trade => trade.Dimension))
            {
                spec.Add(CreateLoggedTradeTimelineSection(snapshot, timelineTrade, surfaceProvider));
            }

            if (snapshot.TimelineTrades.Count == 0)
            {
                spec.Add(new InformationTextOverlayItem("This trade did not include any timeline-specific items.")
                {
                    TextAlignment = TextAlignment.Center
                });
            }

            return spec;
        }

        private InformationSectionOverlayItem CreateLoggedTradeTimelineSection(
            EventLogTradeSnapshot snapshot,
            EventLogTimelineTradeSnapshot timelineTrade,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            List<InformationOverlayItem> timelineItems = [];
            if (!timelineTrade.TimelineValid)
            {
                timelineItems.Add(new InformationVisualOverlayItem(CreateTimelineAbsentWarningLabel)
                {
                    Margin = new Thickness(0.0, 0.0, 0.0, TimelineAbsentWarningBottomMargin)
                });
            }

            Board frozenBoard = CreateLoggedTradeBoard(timelineTrade);
            TradeProposal displayProposal = new(_state, snapshot.Name, snapshot.OfferingPlayer, snapshot.ReceivingPlayer);
            byte viewerId = snapshot.OfferingPlayer;
            timelineItems.Add(new InformationRowOverlayItem(
                [
                    new InformationOverlayRowCell(
                        new InformationVisualOverlayItem(() => CreateTradeSideBox(
                            displayProposal,
                            viewerId,
                            "Offered",
                            snapshot.OfferingPlayer,
                            timelineTrade.Dimension,
                            CreateTradeMoneyObject(timelineTrade.OfferedMoney),
                            CreateTradePropertyObjects(timelineTrade.OfferedProperties),
                            CreateTradeCardObjects(timelineTrade.OfferedCards),
                            surfaceProvider,
                            showChangedWarnings: false,
                            hasRemovalWarning: false,
                            boardOverride: frozenBoard))),
                    new InformationOverlayRowCell(
                        new InformationVisualOverlayItem(() => CreateTradeSideBox(
                            displayProposal,
                            viewerId,
                            "Requested",
                            snapshot.ReceivingPlayer,
                            timelineTrade.Dimension,
                            CreateTradeMoneyObject(timelineTrade.RequestedMoney),
                            CreateTradePropertyObjects(timelineTrade.RequestedProperties),
                            CreateTradeCardObjects(timelineTrade.RequestedCards),
                            surfaceProvider,
                            showChangedWarnings: false,
                            hasRemovalWarning: false,
                            boardOverride: frozenBoard)))
                ])
            {
                ColumnSpacing = TimelineTradeRowColumnSpacing
            });

            Brush borderBrush = GetHoldingsPlayerBrush(snapshot.ReceivingPlayer);
            return new InformationSectionOverlayItem($"Timeline {timelineTrade.Dimension + 1}", timelineItems)
            {
                BorderBrush = borderBrush,
                IsExpandedByDefault = true,
                HasInvalidWarning = !timelineTrade.Valid,
                HasChangedWarning = false
            };
        }

        private Board CreateLoggedTradeBoard(EventLogTimelineTradeSnapshot snapshot)
        {
            bool[] bankruptcies = new bool[_state.NPlayers];
            int[] money = new int[_state.NPlayers];
            List<Card>[] cards = new List<Card>[_state.NPlayers];
            for (int i = 0; i < cards.Length; ++i)
            {
                cards[i] = [];
            }

            return new Board(
                _state,
                snapshot.Dimension,
                snapshot.Month,
                parent: null,
                bankruptcies,
                money,
                cards,
                NormalizeLoggedTradeByteArray(snapshot.Owners, _state.BoardSize, 255),
                NormalizeLoggedTradeByteArray(snapshot.PropertyValues, _state.BoardSize, 1));
        }

        private static byte[] NormalizeLoggedTradeByteArray(byte[] source, int expectedLength, byte defaultValue)
        {
            byte[] normalized = new byte[expectedLength];
            for (int i = 0; i < normalized.Length; ++i)
            {
                normalized[i] = i < source.Length ? source[i] : defaultValue;
            }

            return normalized;
        }

        private static TradeObject<int> CreateTradeMoneyObject(EventLogTradeMoneySnapshot snapshot)
        {
            TradeObject<int> money = new(snapshot.Amount);
            money.UpdateIsValid(snapshot.IsValid);
            return money;
        }

        private static List<TradeObject<byte>> CreateTradePropertyObjects(IEnumerable<EventLogTradePropertySnapshot> snapshots)
        {
            List<TradeObject<byte>> properties = [];
            foreach (EventLogTradePropertySnapshot snapshot in snapshots)
            {
                TradeObject<byte> property = new(snapshot.SpaceIndex);
                property.UpdateIsValid(snapshot.IsValid);
                properties.Add(property);
            }

            return properties;
        }

        private static List<TradeObject<Card>> CreateTradeCardObjects(IEnumerable<EventLogTradeCardSnapshot> snapshots)
        {
            List<TradeObject<Card>> cards = [];
            foreach (EventLogTradeCardSnapshot snapshot in snapshots)
            {
                TradeObject<Card> card = new(new Card(snapshot.Card));
                card.UpdateIsValid(snapshot.IsValid);
                cards.Add(card);
            }

            return cards;
        }

        internal IReadOnlyList<InformationOverlayItem> CreateTradeDisplayItems(
            TradeProposal proposal,
            byte viewerId,
            Func<InformationOverlaySurface?>? surfaceProvider = null,
            bool showChangedWarnings = true)
        {
            List<InformationOverlayItem> items = [];
            byte borderPlayer = proposal.GetOtherPlayer(viewerId) ?? proposal.ReceivingPlayer;
            Brush borderBrush = GetHoldingsPlayerBrush(borderPlayer);

            foreach (TimelineTradeProposal timelineTrade in proposal.TimelineTrades.OrderBy(trade => trade.Dimension))
            {
                List<InformationOverlayItem> timelineItems = [];
                AddTimelineAbsentWarningIfNeeded(timelineItems, timelineTrade);
                timelineItems.Add(new InformationRowOverlayItem(
                    [
                        new InformationOverlayRowCell(
                            new InformationVisualOverlayItem(() => CreateTradeSideBox(
                                proposal,
                                viewerId,
                                "Offered",
                                timelineTrade.OfferingPlayer,
                                timelineTrade.Dimension,
                                timelineTrade.OfferedMoney,
                                timelineTrade.OfferedProperties,
                                timelineTrade.OfferedCards,
                                surfaceProvider,
                                showChangedWarnings,
                                showChangedWarnings && timelineTrade.HasUnseenOfferedRemovalFor(viewerId)))),
                        new InformationOverlayRowCell(
                            new InformationVisualOverlayItem(() => CreateTradeSideBox(
                                proposal,
                                viewerId,
                                "Requested",
                                timelineTrade.ReceivingPlayer,
                                timelineTrade.Dimension,
                                timelineTrade.RequestedMoney,
                                timelineTrade.RequestedProperties,
                                timelineTrade.RequestedCards,
                                surfaceProvider,
                                showChangedWarnings,
                                showChangedWarnings && timelineTrade.HasUnseenRequestedRemovalFor(viewerId))))
                    ])
                    {
                        ColumnSpacing = TimelineTradeRowColumnSpacing
                    });

                items.Add(new InformationSectionOverlayItem(
                    $"Timeline {timelineTrade.Dimension + 1}",
                    timelineItems)
                {
                    BorderBrush = borderBrush,
                    IsExpandedByDefault = false,
                    HasInvalidWarning = !timelineTrade.Valid,
                    HasChangedWarning = showChangedWarnings && timelineTrade.HasUnseenChangeFor(viewerId),
                    ExpansionChanged = isExpanded =>
                    {
                        if (isExpanded)
                        {
                            MarkTimelineTradeSeen(timelineTrade, viewerId);
                        }
                    }
                });
            }

            if (items.Count == 0)
            {
                items.Add(new InformationTextOverlayItem("This trade does not include any timeline-specific items yet."));
            }

            return items;
        }

        private InformationOverlaySpec CreateTradeMenuSpec(byte currentPlayer, Func<InformationOverlaySurface?> surfaceProvider)
        {
            InformationOverlaySpec spec = new("Proposed Trades")
            {
                PanelWidth = TradeMenuPanelWidth
            };
            if (!_state.IsGameEnded)
            {
                spec.Add(new InformationVisualOverlayItem(() => CreateProposeTradeRow(currentPlayer))
                {
                    Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
                });
            }

            List<TradeProposal> proposals = _state.Marketplace.Proposals
                .Where(proposal => proposal.IsDraft
                    ? proposal.OfferingPlayer == currentPlayer
                    : proposal.OfferingPlayer == currentPlayer || proposal.ReceivingPlayer == currentPlayer)
                .Reverse()
                .ToList();

            if (proposals.Count == 0)
            {
                spec.Add(new InformationTextOverlayItem("No proposed trades are currently available."));
                return spec;
            }

            foreach (TradeProposal proposal in proposals)
            {
                spec.Add(proposal.IsDraft
                    ? CreateTradeDraftSection(proposal, currentPlayer, surfaceProvider)
                    : CreateTradeProposalSection(proposal, currentPlayer, surfaceProvider));
            }

            return spec;
        }

        private InformationSectionOverlayItem CreateTradeProposalSection(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            byte otherPlayer = proposal.GetOtherPlayer(currentPlayer) ?? proposal.ReceivingPlayer;
            string tradeName = string.IsNullOrWhiteSpace(proposal.Name) ? "Trade" : proposal.Name;
            List<InformationOverlayItem> bodyItems = [];
            if (!_state.IsGameEnded)
            {
                bodyItems.Add(new InformationVisualOverlayItem(() => CreateTradeActionRow(proposal, currentPlayer, surfaceProvider))
                {
                    Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
                });
            }
            bodyItems.AddRange(CreateTradeDisplayItems(proposal, currentPlayer, surfaceProvider));
            bool otherPlayerAccepted = proposal.HasOtherPlayerAccepted(currentPlayer);
            bool currentPlayerAccepted = proposal.HasPlayerAccepted(currentPlayer);

            return new InformationSectionOverlayItem($"{tradeName} - {GetPlayerName(otherPlayer)}", bodyItems)
            {
                BorderBrush = GetHoldingsPlayerBrush(otherPlayer),
                IsExpandedByDefault = false,
                HasInvalidWarning = !proposal.Valid,
                HasChangedWarning = proposal.HasUnseenChangeFor(currentPlayer),
                ExpansionChanged = isExpanded =>
                {
                    if (isExpanded)
                    {
                        proposal.MarkSeenBy(currentPlayer);
                        RefreshScreenHud();
                    }
                },
                TrailingText = otherPlayerAccepted || currentPlayerAccepted ? "\ud83d\udc4d\ufe0e" : null,
                MirrorTrailingText = currentPlayerAccepted && !otherPlayerAccepted,
                TrailingFontSize = AcceptedThumbFontSize
            };
        }

        private InformationSectionOverlayItem CreateTradeDraftSection(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            byte otherPlayer = proposal.GetOtherPlayer(currentPlayer) ?? proposal.ReceivingPlayer;
            string tradeName = string.IsNullOrWhiteSpace(proposal.Name) ? "Draft" : proposal.Name;
            List<InformationOverlayItem> bodyItems = [];
            if (!_state.IsGameEnded)
            {
                bodyItems.Add(new InformationVisualOverlayItem(() => CreateTradeDraftActionRow(proposal, currentPlayer, surfaceProvider))
                {
                    Margin = new Thickness(0.0, 0.0, 0.0, 14.0)
                });
            }
            bodyItems.AddRange(CreateTradeDisplayItems(proposal, currentPlayer, surfaceProvider, showChangedWarnings: false));

            return new InformationSectionOverlayItem($"{tradeName} - {GetPlayerName(otherPlayer)}", bodyItems)
            {
                BorderBrush = GetHoldingsPlayerBrush(otherPlayer),
                Foreground = LogoWhite[0],
                HeaderFontStyle = FontStyles.Italic,
                HeaderFontWeight = FontWeights.Normal,
                IsExpandedByDefault = false,
                HasInvalidWarning = !proposal.Valid,
                HasChangedWarning = false,
                ExpansionChanged = isExpanded =>
                {
                    if (isExpanded)
                    {
                        proposal.MarkSeenBy(currentPlayer);
                        RefreshScreenHud();
                    }
                }
            };
        }

        private FrameworkElement CreateProposeTradeRow(byte currentPlayer)
        {
            return CreateTradeIconTextRow("+", "Propose new trade", () => ShowTradeProposalSetupOverlay(currentPlayer));
        }

        private FrameworkElement CreateTradeIconTextRow(string glyphText, string labelText, Action onClick)
        {
            Grid row = new()
            {
                Width = ContentWidth,
                Height = ProposeRowHeight,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand
            };
            row.MouseLeftButtonDown += (_, e) =>
            {
                onClick();
                e.Handled = true;
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ProposeGlyphWidth) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            TextBlock glyph = new()
            {
                Text = glyphText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = ProposeGlyphFontSize,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false
            };
            Grid.SetColumn(glyph, 0);
            row.Children.Add(glyph);

            TextBlock label = new()
            {
                Text = labelText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = ProposeTextFontSize,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            Grid.SetColumn(label, 1);
            row.Children.Add(label);

            return row;
        }

        private Brush CreateTradeSetupBackdropBrush(byte alpha)
        {
            SolidColorBrush brush = UsesLightBackgrounds
                ? new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255))
                : new SolidColorBrush(Color.FromArgb(alpha, 0, 0, 0));
            brush.Freeze();
            return brush;
        }

        private UiOverlay ShowTradeProposalSetupOverlay(byte currentPlayer)
        {
            byte? selectedPartner = null;
            string tradeName = string.Empty;
            UiOverlay? overlay = null;
            Grid? root = null;
            SizeChangedEventHandler? overlaySizeChangedHandler = null;
            TradeProposalSetupKeyboardState? keyboardState = null;

            overlay = ShowUiOverlay(reason =>
            {
                if (overlay != null && overlaySizeChangedHandler != null)
                {
                    overlay.SizeChanged -= overlaySizeChangedHandler;
                    overlaySizeChangedHandler = null;
                }

                if (ReferenceEquals(_activeTradeProposalSetupKeyboard, keyboardState))
                {
                    _activeTradeProposalSetupKeyboard = null;
                }

                keyboardState?.Dispose();
                keyboardState = null;

                if (root != null && overlay != null)
                {
                    overlay.Children.Remove(root);
                    root = null;
                }
            });

            root = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = Brushes.Transparent,
                Focusable = true
            };
            keyboardState = new TradeProposalSetupKeyboardState(this)
            {
                FocusFallback = root
            };
            _activeTradeProposalSetupKeyboard = keyboardState;

            Viewbox viewbox = new()
            {
                Stretch = Stretch.Uniform,
                StretchDirection = StretchDirection.Both,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Child = CreateTradeProposalSetupPanel(
                    currentPlayer,
                    () => selectedPartner,
                    value => selectedPartner = value,
                    () => tradeName,
                    value => tradeName = value,
                    keyboardState)
            };
            root.Children.Add(viewbox);
            overlay.Children.Add(root);

            void UpdateRootSize()
            {
                if (overlay == null || root == null)
                {
                    return;
                }

                root.Width = Math.Max(0.0, overlay.ActualWidth);
                root.Height = Math.Max(0.0, overlay.ActualHeight);
            }

            overlaySizeChangedHandler = (_, _) => UpdateRootSize();
            overlay.SizeChanged += overlaySizeChangedHandler;
            UpdateRootSize();
            keyboardState.SelectInitial();

            return overlay;
        }

        private FrameworkElement CreateTradeProposalSetupPanel(
            byte currentPlayer,
            Func<byte?> selectedPartnerProvider,
            Action<byte?> setSelectedPartner,
            Func<string> tradeNameProvider,
            Action<string> setTradeName,
            TradeProposalSetupKeyboardState? keyboardState)
        {
            Canvas panel = new()
            {
                Width = SetupDesignWidth,
                Height = SetupDesignHeight,
                Background = Brushes.Transparent
            };

            FrameworkElement partnerTitle = CreateTradeSetupTextBackdrop("Trade Partner:", SetupHeadingFontSize);
            Canvas.SetLeft(partnerTitle, SetupPartnerTitleLeft);
            Canvas.SetTop(partnerTitle, SetupPartnerTitleTop);
            panel.Children.Add(partnerTitle);

            Canvas partnerColumn = new()
            {
                Width = SetupPartnerSelectionWidth,
                Height = SetupDesignHeight - SetupPartnerListTop,
                Background = Brushes.Transparent
            };

            FrameworkElement nameLabel = CreateTradeSetupTextBackdrop("Name of Trade:", SetupHeadingFontSize);
            Canvas.SetLeft(nameLabel, SetupNameLabelLeft);
            Canvas.SetTop(nameLabel, SetupNameLabelTop);
            panel.Children.Add(nameLabel);

            List<Border> partnerSelectionBorders = [];
            Action refreshDraftButton = () => { };
            double rowTop = 0.0;
            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if (playerId == currentPlayer)
                {
                    continue;
                }

                Border row = CreateTradePartnerRow(
                    playerId,
                    selectedPartnerProvider,
                    setSelectedPartner,
                    partnerSelectionBorders,
                    () => refreshDraftButton(),
                    SetupPartnerSelectionWidth);
                partnerSelectionBorders.Add(row);
                byte capturedPlayerId = playerId;
                keyboardState?.AddPartner(capturedPlayerId, row, () =>
                {
                    setSelectedPartner(capturedPlayerId);
                    foreach (Border selectionBorder in partnerSelectionBorders)
                    {
                        selectionBorder.BorderThickness = new Thickness(0.0);
                    }

                    row.BorderThickness = new Thickness(PartnerSelectionStrokeThickness);
                    refreshDraftButton();
                });

                Canvas.SetLeft(row, 0.0);
                Canvas.SetTop(row, rowTop);
                partnerColumn.Children.Add(row);
                rowTop += PartnerRowHeight + PartnerRowGap;
            }
            Canvas.SetLeft(partnerColumn, SetupPartnerListLeft);
            Canvas.SetTop(partnerColumn, SetupPartnerListTop);
            panel.Children.Add(partnerColumn);

            TextBox nameBox = CreateTradeNameTextBox(tradeNameProvider, setTradeName, SetupTradeNameBoxWidth);
            if (keyboardState != null)
            {
                keyboardState.NameBox = nameBox;
            }
            Canvas.SetLeft(nameBox, SetupNameBoxLeft);
            Canvas.SetTop(nameBox, SetupNameBoxTop);
            panel.Children.Add(nameBox);

            GameButton draftButton = CreateLargeTradeButton("Draft", TradeGreen, DraftButtonWidth, DraftButtonHeight, DraftButtonRadius, DraftButtonFontSize);
            if (keyboardState != null)
            {
                keyboardState.DraftButton = draftButton;
                RegisterUiSelectableButton(draftButton);
            }
            refreshDraftButton = () =>
            {
                draftButton.IsDeactivated = selectedPartnerProvider() == null || string.IsNullOrWhiteSpace(tradeNameProvider());
            };

            nameBox.TextChanged += (_, _) => refreshDraftButton();
            draftButton.Clicked += _ =>
            {
                byte? partner = selectedPartnerProvider();
                string name = tradeNameProvider().Trim();
                if (partner == null || string.IsNullOrWhiteSpace(name))
                {
                    return;
                }

                TradeProposal proposal = new(_state, name, currentPlayer, partner.Value);
                ShowTradeEditorOverlay(proposal, currentPlayer);
            };
            refreshDraftButton();

            FrameworkElement draftVisual = draftButton.Visual;
            Canvas.SetLeft(draftVisual, SetupDraftButtonLeft);
            Canvas.SetTop(draftVisual, SetupDraftButtonTop);
            panel.Children.Add(draftVisual);

            return panel;
        }

        private FrameworkElement CreateTradeSetupTextBackdrop(string text, double fontSize)
        {
            TextBlock textBlock = new()
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                IsHitTestVisible = false
            };

            return new Border
            {
                Background = TradeSetupTextBackdropBrush,
                CornerRadius = new CornerRadius(SetupTextBackdropCornerRadius),
                Padding = new Thickness(
                    SetupTextBackdropHorizontalPadding,
                    SetupTextBackdropVerticalPadding,
                    SetupTextBackdropHorizontalPadding,
                    SetupTextBackdropVerticalPadding),
                Child = textBlock,
                IsHitTestVisible = false
            };
        }

        private Border CreateTradePartnerRow(
            byte playerId,
            Func<byte?> selectedPartnerProvider,
            Action<byte?> setSelectedPartner,
            IReadOnlyList<Border> allSelectionBorders,
            Action onSelectionChanged,
            double rowWidth = PartnerRowWidth)
        {
            Border border = new()
            {
                Width = rowWidth,
                Height = PartnerRowHeight,
                Background = TradeSetupSelectionBackdropBrush,
                BorderBrush = LogoWhite[2],
                BorderThickness = new Thickness(selectedPartnerProvider() == playerId ? PartnerSelectionStrokeThickness : 0.0),
                CornerRadius = new CornerRadius(18.0),
                Margin = new Thickness(0.0, 0.0, 0.0, PartnerRowGap),
                Cursor = Cursors.Hand
            };

            Grid row = new()
            {
                Width = rowWidth,
                Height = PartnerRowHeight,
                Background = Brushes.Transparent
            };
            Ellipse color = new()
            {
                Width = PartnerCircleSize,
                Height = PartnerCircleSize,
                Fill = GetHoldingsPlayerBrush(playerId),
                Stroke = LogoWhite[2],
                StrokeThickness = 4.0,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(PartnerCircleLeft, 0.0, 0.0, 0.0),
                IsHitTestVisible = false
            };
            row.Children.Add(color);

            TextBlock name = new()
            {
                Text = GetPlayerName(playerId),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = PartnerNameFontSize,
                Foreground = LogoWhite[2],
                TextDecorations = TextDecorations.Underline,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            name.Margin = new Thickness(PartnerCircleLeft + PartnerNameLeft, 0.0, 0.0, 0.0);
            row.Children.Add(name);

            border.Child = row;
            border.MouseLeftButtonDown += (_, e) =>
            {
                setSelectedPartner(playerId);
                foreach (Border selectionBorder in allSelectionBorders)
                {
                    selectionBorder.BorderThickness = new Thickness(0.0);
                }

                border.BorderThickness = new Thickness(PartnerSelectionStrokeThickness);
                onSelectionChanged();
                e.Handled = true;
            };
            return border;
        }

        private TextBox CreateTradeNameTextBox(Func<string> tradeNameProvider, Action<string> setTradeName, double width = TradeNameBoxWidth)
        {
            TextBox nameBox = new()
            {
                Width = width,
                Height = TradeNameBoxHeight,
                MaxLength = TradeNameBoxMaxLength,
                Text = tradeNameProvider(),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeNameBoxFontSize,
                Foreground = BorderBlack,
                Background = CardWhite[2],
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(3.0),
                Padding = new Thickness(18.0, 6.0, 18.0, 6.0),
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            nameBox.TextChanged += (_, _) => setTradeName(nameBox.Text);
            return nameBox;
        }

        private InformationOverlaySurface ShowTradeEditorOverlay(TradeProposal proposal, byte currentPlayer)
        {
            InformationOverlaySurface? surface = null;

            InformationOverlaySpec BuildSpec()
            {
                return CreateTradeEditorSpec(proposal, currentPlayer, () => surface);
            }

            surface = ShowInformationOverlay(BuildSpec(), _ =>
            {
                bool shouldReturnToMenu = _tradeDraftsReturningToMenu.Remove(proposal);
                if (!_state.IsGameEnded && (!_state.Marketplace.Proposals.Contains(proposal) || proposal.IsDraft))
                {
                    SaveTradeDraft(proposal, currentPlayer);
                    if (!shouldReturnToMenu)
                    {
                        _pendingTradeEditorDrafts[currentPlayer] = proposal;
                    }
                }
            });
            return surface;
        }

        private InformationOverlaySpec CreateTradeEditorSpec(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            string title = $"{proposal.Name}{Environment.NewLine}{GetPlayerName(proposal.OfferingPlayer)} - {GetPlayerName(proposal.ReceivingPlayer)}";
            InformationOverlaySpec spec = new(title)
            {
                PanelWidth = TradeMenuPanelWidth
            };

            spec.Add(new InformationVisualOverlayItem(() => CreateTradeEditorTopButtons(proposal, currentPlayer, surfaceProvider))
            {
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            foreach (TimelineTradeProposal timelineTrade in proposal.TimelineTrades.OrderBy(trade => trade.Dimension))
            {
                spec.Add(CreateTradeEditorTimelineSection(proposal, timelineTrade, currentPlayer, surfaceProvider));
            }

            if (proposal.TimelineTrades.Count == 0)
            {
                spec.Add(new InformationTextOverlayItem("Add a timeline to start building this trade.")
                {
                    TextAlignment = TextAlignment.Center
                });
            }

            return spec;
        }

        private FrameworkElement CreateTradeEditorTopButtons(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            StackPanel row = new()
            {
                Width = ContentWidth,
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            StackPanel actionRow = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            GameButton proposeButton = CreateLargeTradeButton("Propose", TradeGreen, EditorTopButtonWidth, EditorTopButtonHeight, EditorTopButtonRadius, EditorTopButtonFontSize);
            proposeButton.Clicked += _ => ProposeTradeFromEditor(proposal, currentPlayer);
            AddEditorTopButton(actionRow, proposeButton, 0.0);

            GameButton saveButton = CreateLargeTradeButton("Save", StreetAuctionBlue, EditorTopButtonWidth, EditorTopButtonHeight, EditorTopButtonRadius, EditorTopButtonFontSize);
            saveButton.Clicked += _ => SaveTradeDraftAndReturnToMenu(proposal, currentPlayer);
            AddEditorTopButton(actionRow, saveButton, EditorTopActionButtonGap);

            GameButton refreshButton = CreateLargeTradeButton("Refresh", StreetLeaveGray, EditorTopButtonWidth, EditorTopButtonHeight, EditorTopButtonRadius, EditorTopButtonFontSize);
            refreshButton.Clicked += _ => RefreshTradeEditor(proposal, currentPlayer, surfaceProvider);
            AddEditorTopButton(actionRow, refreshButton, EditorTopActionButtonGap);
            row.Children.Add(actionRow);

            FrameworkElement addTimelineRow = CreateTradeIconTextRow("+", "Add Timeline", () => ShowTradeTimelineSelector(proposal, currentPlayer, surfaceProvider));
            AddEditorTopVisual(row, addTimelineRow, EditorTopButtonGap);

            return row;
        }

        private static void AddEditorTopButton(StackPanel row, GameButton button, double leftMargin)
        {
            FrameworkElement visual = button.Visual;
            visual.Margin = new Thickness(leftMargin, 0.0, 0.0, 0.0);
            row.Children.Add(visual);
        }

        private static void AddEditorTopVisual(StackPanel row, FrameworkElement visual, double leftMargin)
        {
            visual.HorizontalAlignment = HorizontalAlignment.Center;
            visual.Margin = new Thickness(0.0, leftMargin, 0.0, 0.0);
            row.Children.Add(visual);
        }

        private InformationSectionOverlayItem CreateTradeEditorTimelineSection(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            List<InformationOverlayItem> bodyItems = [];
            AddTimelineAbsentWarningIfNeeded(bodyItems, timelineTrade);
            bodyItems.Add(CreateTradeEditorCapitalSection(proposal, timelineTrade, currentPlayer));
            bodyItems.Add(CreateTradeEditorPropertiesSection(proposal, timelineTrade, currentPlayer, surfaceProvider));
            bodyItems.Add(CreateTradeEditorCardsSection(proposal, timelineTrade, currentPlayer, surfaceProvider));

            return new InformationSectionOverlayItem(
                $"Timeline {timelineTrade.Dimension + 1}",
                bodyItems)
            {
                BorderBrush = LogoWhite[2],
                HasInvalidWarning = !timelineTrade.Valid,
                HasChangedWarning = timelineTrade.HasUnseenChangeFor(currentPlayer),
                IsExpandedByDefault = GetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}", true),
                ExpansionChanged = isExpanded =>
                {
                    SetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}", isExpanded);
                    if (isExpanded)
                    {
                        timelineTrade.MarkSeenBy(currentPlayer);
                    }
                },
                TrailingText = "\u00D7",
                TrailingForeground = LogoWhite[2],
                TrailingFontSize = TimelineRemoveGlyphFontSize,
                TrailingClick = () =>
                {
                    proposal.RemoveTimelineTrade(timelineTrade.Dimension);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                }
            };
        }

        private bool GetTradeEditorSectionExpanded(TradeProposal proposal, string sectionKey, bool defaultValue)
        {
            return _tradeEditorExpansionStates.TryGetValue(GetTradeEditorSectionKey(proposal, sectionKey), out bool isExpanded)
                ? isExpanded
                : defaultValue;
        }

        private void SetTradeEditorSectionExpanded(TradeProposal proposal, string sectionKey, bool isExpanded)
        {
            _tradeEditorExpansionStates[GetTradeEditorSectionKey(proposal, sectionKey)] = isExpanded;
        }

        private static string GetTradeEditorSectionKey(TradeProposal proposal, string sectionKey)
        {
            return $"{proposal.GetHashCode()}:{sectionKey}";
        }

        private void ShowTradeTimelineSelector(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            List<Board> choices = [];
            foreach (Timeline timeline in _state.Timelines)
            {
                if (!_state.IsTimelineAvailableToPlayer(timeline.Dimension, currentPlayer)
                    || proposal.TimelineTrades.Any(trade => trade.Dimension == timeline.Dimension))
                {
                    continue;
                }

                choices.Add(timeline.Boards[^1]);
            }

            if (choices.Count == 0)
            {
                return;
            }

            FrameworkElement? hiddenEditorRoot = surfaceProvider()?.Overlay.Parent as FrameworkElement;
            Visibility previousVisibility = hiddenEditorRoot?.Visibility ?? Visibility.Visible;
            bool previousHitTest = hiddenEditorRoot?.IsHitTestVisible ?? true;
            if (hiddenEditorRoot != null)
            {
                hiddenEditorRoot.Visibility = Visibility.Hidden;
                hiddenEditorRoot.IsHitTestVisible = false;
            }

            void RestoreEditorOverlay()
            {
                if (hiddenEditorRoot == null)
                {
                    return;
                }

                hiddenEditorRoot.Visibility = previousVisibility;
                hiddenEditorRoot.IsHitTestVisible = previousHitTest;
            }

            ShowBoardChoiceOverlay(choices, -1, "Choose a timeline to add", board =>
            {
                proposal.AddTimelineTrade(board.Dimension);
                RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
            }, RestoreEditorOverlay);
        }

        private void ShowTradePropertyBoardSelector(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            Board? board = GetCurrentTradeBoard(timelineTrade.Dimension);
            if (board == null)
            {
                return;
            }

            List<byte> choices = GetAvailableTradePropertyIndices(timelineTrade);
            if (choices.Count == 0)
            {
                return;
            }

            FocusCameraOnBoard(board);

            FrameworkElement? hiddenEditorRoot = surfaceProvider()?.Overlay.Parent as FrameworkElement;
            Visibility previousVisibility = hiddenEditorRoot?.Visibility ?? Visibility.Visible;
            bool previousHitTest = hiddenEditorRoot?.IsHitTestVisible ?? true;
            if (hiddenEditorRoot != null)
            {
                hiddenEditorRoot.Visibility = Visibility.Hidden;
                hiddenEditorRoot.IsHitTestVisible = false;
            }

            void RestoreEditorOverlay()
            {
                if (hiddenEditorRoot == null)
                {
                    return;
                }

                hiddenEditorRoot.Visibility = previousVisibility;
                hiddenEditorRoot.IsHitTestVisible = previousHitTest;
            }

            ShowPropertyChoiceOverlay(board, choices, "Choose a property to add", spaceIndex =>
            {
                ShowTradePropertyChoiceOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, spaceIndex);
            }, RestoreEditorOverlay);
        }

        private void RebuildTradeEditorSurface(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            surfaceProvider()?.Rebuild(CreateTradeEditorSpec(proposal, currentPlayer, surfaceProvider));
        }

        private static void MarkTimelineTradeSeen(TimelineTradeProposal timelineTrade, byte viewerId)
        {
            timelineTrade.MarkSeenBy(viewerId);
            timelineTrade.MarkCapitalSeenBy(viewerId);
            timelineTrade.MarkPropertiesSeenBy(viewerId);
            timelineTrade.MarkCardsSeenBy(viewerId);
        }

        private static void MarkLocalCapitalEditSeen(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            TradeObject<int> money)
        {
            proposal.MarkSeenBy(currentPlayer);
            timelineTrade.MarkCapitalCategorySeenBy(currentPlayer);
            money.MarkSeenBy(currentPlayer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
        }

        private static void MarkLocalPropertyEditSeen(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            TradeObject<byte>? property = null)
        {
            proposal.MarkSeenBy(currentPlayer);
            timelineTrade.MarkPropertiesCategorySeenBy(currentPlayer);
            property?.MarkSeenBy(currentPlayer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
        }

        private static void MarkLocalCardEditSeen(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            TradeObject<Card>? card = null)
        {
            proposal.MarkSeenBy(currentPlayer);
            timelineTrade.MarkCardsCategorySeenBy(currentPlayer);
            card?.MarkSeenBy(currentPlayer, timelineTrade.OfferingPlayer, timelineTrade.ReceivingPlayer);
        }

        private void ProposeTradeFromEditor(TradeProposal proposal, byte currentPlayer)
        {
            _pendingTradeEditorDrafts.Remove(currentPlayer);
            _tradeDraftsReturningToMenu.Add(proposal);
            proposal.CheckValid();
            ProposeTradeDraft(proposal, currentPlayer);

            ShowTradeMenuOverlay(currentPlayer, openPendingDraft: false);
        }

        private void SaveTradeDraftAndReturnToMenu(TradeProposal proposal, byte currentPlayer)
        {
            _pendingTradeEditorDrafts.Remove(currentPlayer);
            _tradeDraftsReturningToMenu.Add(proposal);
            SaveTradeDraft(proposal, currentPlayer);
            ShowTradeMenuOverlay(currentPlayer, openPendingDraft: false);
        }

        private void RefreshTradeEditor(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            _state.Marketplace.RefreshTrade(proposal);
            RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
        }

        private InformationSectionOverlayItem CreateTradeEditorCapitalSection(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer)
        {
            List<InformationOverlayItem> bodyItems =
            [
                new InformationRowOverlayItem(
                [
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateTradeMoneyEditor(
                        proposal,
                        currentPlayer,
                        "Offered",
                        timelineTrade.OfferingPlayer,
                        timelineTrade.Dimension,
                        timelineTrade.OfferedMoney,
                        timelineTrade.HasUnseenOfferedCapitalRemovalFor(currentPlayer),
                        amount =>
                        {
                            timelineTrade.SetOfferedMoney(amount);
                            MarkLocalCapitalEditSeen(proposal, timelineTrade, currentPlayer, timelineTrade.OfferedMoney);
                        }))),
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateTradeMoneyEditor(
                        proposal,
                        currentPlayer,
                        "Requested",
                        timelineTrade.ReceivingPlayer,
                        timelineTrade.Dimension,
                        timelineTrade.RequestedMoney,
                        timelineTrade.HasUnseenRequestedCapitalRemovalFor(currentPlayer),
                        amount =>
                        {
                            timelineTrade.SetRequestedMoney(amount);
                            MarkLocalCapitalEditSeen(proposal, timelineTrade, currentPlayer, timelineTrade.RequestedMoney);
                        })))
                ])
                {
                    ColumnSpacing = TimelineTradeRowColumnSpacing
                }
            ];

            return new InformationSectionOverlayItem(
                "Capital",
                bodyItems)
            {
                BorderBrush = LogoWhite[2],
                HasInvalidWarning = timelineTrade.HasInvalidCapitalWarning,
                HasChangedWarning = timelineTrade.HasUnseenCapitalChangeFor(currentPlayer),
                IsExpandedByDefault = GetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:capital", true),
                ExpansionChanged = isExpanded =>
                {
                    SetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:capital", isExpanded);
                    if (isExpanded)
                    {
                        timelineTrade.MarkCapitalSeenBy(currentPlayer);
                    }
                }
            };
        }

        private InformationSectionOverlayItem CreateTradeEditorPropertiesSection(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            List<InformationOverlayItem> bodyItems =
            [
                new InformationRowOverlayItem(
                [
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateEditableTradePropertyBox(
                        proposal,
                        currentPlayer,
                        "Offered",
                        timelineTrade.OfferingPlayer,
                        timelineTrade.Dimension,
                        timelineTrade.OfferedProperties,
                        timelineTrade.HasUnseenOfferedPropertyRemovalFor(currentPlayer),
                        property => ShowTradePropertyRemoveOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, property)))),
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateEditableTradePropertyBox(
                        proposal,
                        currentPlayer,
                        "Requested",
                        timelineTrade.ReceivingPlayer,
                        timelineTrade.Dimension,
                        timelineTrade.RequestedProperties,
                        timelineTrade.HasUnseenRequestedPropertyRemovalFor(currentPlayer),
                        property => ShowTradePropertyRemoveOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, property))))
                ])
                {
                    ColumnSpacing = TimelineTradeRowColumnSpacing
                },
                new InformationVisualOverlayItem(() => CreateAvailablePropertiesBox(proposal, timelineTrade, currentPlayer, surfaceProvider))
                {
                    Margin = new Thickness(0.0, 18.0, 0.0, 0.0)
                }
            ];

            return new InformationSectionOverlayItem(
                "Properties",
                bodyItems)
            {
                BorderBrush = LogoWhite[2],
                HasInvalidWarning = timelineTrade.HasInvalidPropertyWarning,
                HasChangedWarning = timelineTrade.HasUnseenPropertyChangeFor(currentPlayer),
                IsExpandedByDefault = GetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:properties", true),
                ExpansionChanged = isExpanded =>
                {
                    SetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:properties", isExpanded);
                    if (isExpanded)
                    {
                        timelineTrade.MarkPropertiesSeenBy(currentPlayer);
                    }
                }
            };
        }

        private InformationSectionOverlayItem CreateTradeEditorCardsSection(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            List<InformationOverlayItem> bodyItems =
            [
                new InformationRowOverlayItem(
                [
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateEditableTradeCardBox(
                        proposal,
                        currentPlayer,
                        "Offered",
                        timelineTrade.OfferingPlayer,
                        timelineTrade.OfferedCards,
                        timelineTrade.HasUnseenOfferedCardRemovalFor(currentPlayer),
                        card => ShowTradeCardRemoveOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, card)))),
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateEditableTradeCardBox(
                        proposal,
                        currentPlayer,
                        "Requested",
                        timelineTrade.ReceivingPlayer,
                        timelineTrade.RequestedCards,
                        timelineTrade.HasUnseenRequestedCardRemovalFor(currentPlayer),
                        card => ShowTradeCardRemoveOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, card))))
                ])
                {
                    ColumnSpacing = TimelineTradeRowColumnSpacing
                },
                new InformationRowOverlayItem(
                [
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateAvailableCardsBox(
                        "Available",
                        timelineTrade.Dimension,
                        timelineTrade.OfferingPlayer,
                        timelineTrade.OfferedCards,
                        card => ShowTradeCardChoiceOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, card.Value, addToOffered: true)))),
                    new InformationOverlayRowCell(new InformationVisualOverlayItem(() => CreateAvailableCardsBox(
                        "Available",
                        timelineTrade.Dimension,
                        timelineTrade.ReceivingPlayer,
                        timelineTrade.RequestedCards,
                        card => ShowTradeCardChoiceOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, card.Value, addToOffered: false))))
                ])
                {
                    ColumnSpacing = TimelineTradeRowColumnSpacing
                }
            ];

            return new InformationSectionOverlayItem(
                "Cards",
                bodyItems)
            {
                BorderBrush = LogoWhite[2],
                HasInvalidWarning = timelineTrade.HasInvalidCardWarning,
                HasChangedWarning = timelineTrade.HasUnseenCardChangeFor(currentPlayer),
                IsExpandedByDefault = GetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:cards", false),
                ExpansionChanged = isExpanded =>
                {
                    SetTradeEditorSectionExpanded(proposal, $"timeline:{timelineTrade.Dimension}:cards", isExpanded);
                    if (isExpanded)
                    {
                        timelineTrade.MarkCardsSeenBy(currentPlayer);
                    }
                }
            };
        }

        private FrameworkElement CreateTradeMoneyEditor(
            TradeProposal proposal,
            byte viewerId,
            string title,
            byte playerId,
            int dimension,
            TradeObject<int> money,
            bool hasRemovalWarning,
            Action<int> setMoney)
        {
            Board? board = GetCurrentTradeBoard(dimension);
            int available = board != null && playerId < board.Money.Length ? board.Money[playerId] : 0;

            StackPanel content = new()
            {
                Width = Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding),
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            content.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeBoxTitleFontSize,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsHitTestVisible = false
            });

            TextBox moneyBox = new()
            {
                Width = MoneyInputBoxWidth,
                Height = MoneyInputBoxHeight,
                Text = FormatMoneyInput(Math.Clamp(money.Value, 0, MoneyInputMaxValue)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = MoneyInputBoxFontSize,
                Foreground = BorderBlack,
                Background = CardWhite[2],
                BorderBrush = BorderBlack,
                BorderThickness = new Thickness(3.0),
                Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0)
            };
            moneyBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsDigit);
            moneyBox.TextChanged += (_, _) =>
            {
                string sanitized = SanitizeMoneyInput(moneyBox.Text);
                string formatted = FormatMoneyInput(string.IsNullOrWhiteSpace(sanitized) ? 0 : int.Parse(sanitized));
                if (moneyBox.Text != formatted)
                {
                    int caret = Math.Min(formatted.Length, Math.Max(1, moneyBox.CaretIndex));
                    moneyBox.Text = formatted;
                    moneyBox.CaretIndex = caret;
                    return;
                }

                setMoney(string.IsNullOrWhiteSpace(sanitized) ? 0 : int.Parse(sanitized));
            };
            Canvas moneyWrapper = new()
            {
                Width = MoneyInputBoxWidth,
                Height = MoneyInputBoxHeight,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0),
                ClipToBounds = false
            };
            moneyWrapper.Children.Add(moneyBox);
            AddMoneyTextWarningMarkers(
                moneyWrapper,
                moneyBox.Text,
                moneyBox.FontFamily,
                moneyBox.FontSize,
                moneyBox.FontWeight,
                moneyBox.FontStyle,
                money.IsValid == false,
                money.HasUnseenChangeFor(viewerId, proposal.OfferingPlayer, proposal.ReceivingPlayer),
                scale: 1.0);
            content.Children.Add(moneyWrapper);

            if (hasRemovalWarning)
            {
                AddTradeRemovedItemsIndicatorToBox(content);
            }

            content.Children.Add(new TextBlock
            {
                Text = $"Available{Environment.NewLine}{FormatMoney(available)}",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = MoneyAvailableFontSize,
                LineHeight = MoneyAvailableLineHeight,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
                IsHitTestVisible = false
            });

            return CreateTradeBoxBorder(playerId, TradeBoxWidth, TradeBoxMinHeight, content);
        }

        private static string SanitizeMoneyInput(string text)
        {
            string digits = new(text.Where(char.IsDigit).ToArray());
            if (digits.Length == 0)
            {
                return string.Empty;
            }

            if (!int.TryParse(digits, out int value))
            {
                value = MoneyInputMaxValue;
            }

            return Math.Min(value, MoneyInputMaxValue).ToString();
        }

        private static string FormatMoneyInput(int value)
        {
            return $"${Math.Clamp(value, 0, MoneyInputMaxValue)}";
        }

        private void ShowTradePropertyChoiceOverlay(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider,
            byte spaceIndex)
        {
            Board? board = GetCurrentTradeBoard(timelineTrade.Dimension);
            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (board == null || parentSurface == null)
            {
                return;
            }

            List<StreetCardActionSpec> actionButtons =
            [
                new("Offer", StreetActionButtonKind.Offer, () =>
                {
                    TradeObject<byte>? property = MoveTradePropertyToSide(timelineTrade, spaceIndex, addToOffered: true);
                    MarkLocalPropertyEditSeen(proposal, timelineTrade, currentPlayer, property);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                }),
                new("Request", StreetActionButtonKind.Request, () =>
                {
                    TradeObject<byte>? property = MoveTradePropertyToSide(timelineTrade, spaceIndex, addToOffered: false);
                    MarkLocalPropertyEditSeen(proposal, timelineTrade, currentPlayer, property);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                }),
                new("View", StreetActionButtonKind.View, () =>
                {
                    parentSurface.Close(UiOverlayCloseReason.Programmatic);
                    FocusPropertyFromHoldings(board, spaceIndex);
                })
            ];

            if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
            {
                ShowStreetCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
            }
            else
            {
                ShowSharedPropertyCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
            }
        }

        private void ShowTradePropertyRemoveOverlay(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider,
            byte spaceIndex)
        {
            Board? board = GetCurrentTradeBoard(timelineTrade.Dimension);
            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (board == null || parentSurface == null)
            {
                return;
            }

            List<StreetCardActionSpec> actionButtons =
            [
                new("Remove", StreetActionButtonKind.Leave, () =>
                {
                    RemoveTradeProperty(timelineTrade, spaceIndex);
                    MarkLocalPropertyEditSeen(proposal, timelineTrade, currentPlayer);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                }),
                new("View", StreetActionButtonKind.View, () =>
                {
                    parentSurface.Close(UiOverlayCloseReason.Programmatic);
                    FocusPropertyFromHoldings(board, spaceIndex);
                })
            ];

            if (IsStreetCategory(_state.Spaces[spaceIndex].Category))
            {
                ShowStreetCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
            }
            else
            {
                ShowSharedPropertyCardOverlayInExistingOverlay(parentSurface.Overlay, board, spaceIndex, actionButtons);
            }
        }

        private void ShowTradeCardChoiceOverlay(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider,
            Card card,
            bool addToOffered)
        {
            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (parentSurface == null)
            {
                return;
            }

            StreetActionButtonKind kind = addToOffered ? StreetActionButtonKind.Offer : StreetActionButtonKind.Request;
            string label = addToOffered ? "Offer" : "Request";
            CardDisplayOverlaySurface surface = ShowPlayableCardOverlayInExistingOverlay(parentSurface.Overlay, card, reserveButtonArea: true);
            AddStreetActionButtons(surface,
            [
                new(label, kind, () =>
                {
                    TradeObject<Card>? tradeCard = AddTradeCardToSide(timelineTrade, card, addToOffered);
                    MarkLocalCardEditSeen(proposal, timelineTrade, currentPlayer, tradeCard);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                })
            ]);
        }

        private void ShowTradeCardRemoveOverlay(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider,
            TradeObject<Card> tradeCard)
        {
            InformationOverlaySurface? parentSurface = surfaceProvider();
            if (parentSurface == null)
            {
                return;
            }

            CardDisplayOverlaySurface surface = ShowPlayableCardOverlayInExistingOverlay(parentSurface.Overlay, tradeCard.Value, reserveButtonArea: true);
            AddStreetActionButtons(surface,
            [
                new("Remove", StreetActionButtonKind.Leave, () =>
                {
                    RemoveTradeCard(timelineTrade, tradeCard);
                    MarkLocalCardEditSeen(proposal, timelineTrade, currentPlayer);
                    RebuildTradeEditorSurface(proposal, currentPlayer, surfaceProvider);
                })
            ]);
        }

        private static TradeObject<byte>? MoveTradePropertyToSide(TimelineTradeProposal timelineTrade, byte spaceIndex, bool addToOffered)
        {
            RemoveTradeProperty(timelineTrade, spaceIndex);
            if (addToOffered)
            {
                timelineTrade.AddOfferedProperty(spaceIndex);
                return timelineTrade.OfferedProperties.LastOrDefault(property => property.Value == spaceIndex);
            }
            else
            {
                timelineTrade.AddRequestedProperty(spaceIndex);
                return timelineTrade.RequestedProperties.LastOrDefault(property => property.Value == spaceIndex);
            }
        }

        private static void RemoveTradeProperty(TimelineTradeProposal timelineTrade, byte spaceIndex)
        {
            timelineTrade.RemoveOfferedProperty(spaceIndex);
            timelineTrade.RemoveRequestedProperty(spaceIndex);
        }

        private static TradeObject<Card>? MoveTradeCardToSide(TimelineTradeProposal timelineTrade, Card card, bool addToOffered)
        {
            RemoveTradeCard(timelineTrade, card);
            return AddTradeCardToSide(timelineTrade, card, addToOffered);
        }

        private static TradeObject<Card>? AddTradeCardToSide(TimelineTradeProposal timelineTrade, Card card, bool addToOffered)
        {
            if (addToOffered)
            {
                timelineTrade.AddOfferedCard(card);
                return timelineTrade.OfferedCards.LastOrDefault(tradeCard => tradeCard.Value == card);
            }
            else
            {
                timelineTrade.AddRequestedCard(card);
                return timelineTrade.RequestedCards.LastOrDefault(tradeCard => tradeCard.Value == card);
            }
        }

        private static void RemoveTradeCard(TimelineTradeProposal timelineTrade, Card card)
        {
            timelineTrade.RemoveOfferedCard(card);
            timelineTrade.RemoveRequestedCard(card);
        }

        private static void RemoveTradeCard(TimelineTradeProposal timelineTrade, TradeObject<Card> tradeCard)
        {
            bool removed = timelineTrade.OfferedCards.Remove(tradeCard);
            removed |= timelineTrade.RequestedCards.Remove(tradeCard);
            if (removed)
            {
                timelineTrade.CheckCardValid();
            }
        }

        private FrameworkElement CreateEditableTradePropertyBox(
            TradeProposal proposal,
            byte viewerId,
            string title,
            byte borderPlayer,
            int dimension,
            IReadOnlyList<TradeObject<byte>> properties,
            bool hasRemovalWarning,
            Action<byte> onPropertyClicked)
        {
            Board? board = GetCurrentTradeBoard(dimension);
            Canvas propertyPanel = board == null
                ? CreateEmptyCanvas(Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding))
                : CreateTradePropertiesPanel(
                    board,
                    properties,
                    Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding),
                    null,
                    onPropertyClicked,
                    TradeMiniVisualScale,
                    proposal,
                    viewerId);

            StackPanel content = CreateTradeBoxContent(title);
            AddCanvasOrEmptyText(content, propertyPanel, "No properties");
            if (hasRemovalWarning)
            {
                AddTradeRemovedItemsIndicatorToBox(content);
            }
            return CreateTradeBoxBorder(borderPlayer, TradeBoxWidth, TradeBoxMinHeight, content);
        }

        private FrameworkElement CreateAvailablePropertiesBox(
            TradeProposal proposal,
            TimelineTradeProposal timelineTrade,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            Board? board = GetCurrentTradeBoard(timelineTrade.Dimension);
            double contentWidth = Math.Max(0.0, AvailableTradeBoxWidth - 2.0 * TradeBoxPadding);
            StackPanel content = CreateTradeBoxContent("Available", contentWidth);
            Canvas propertyPanel = board == null
                ? CreateEmptyCanvas(contentWidth)
                : CreateAvailablePropertiesPanel(board, timelineTrade, contentWidth, spaceIndex =>
                {
                    ShowTradePropertyChoiceOverlay(proposal, timelineTrade, currentPlayer, surfaceProvider, spaceIndex);
                },
                AvailableTradePropertyMiniVisualScale);
            AddCanvasOrEmptyText(content, propertyPanel, "No available properties");
            if (board != null && GetAvailableTradePropertyIndices(timelineTrade).Count > 0)
            {
                GameButton chooseFromBoardButton = CreateLargeTradeButton(
                    "Choose From Board",
                    StreetAuctionBlue,
                    ChooseFromBoardButtonWidth,
                    ChooseFromBoardButtonHeight,
                    ChooseFromBoardButtonRadius,
                    ChooseFromBoardButtonFontSize);
                chooseFromBoardButton.Clicked += _ => ShowTradePropertyBoardSelector(proposal, timelineTrade, currentPlayer, surfaceProvider);

                FrameworkElement visual = chooseFromBoardButton.Visual;
                visual.HorizontalAlignment = HorizontalAlignment.Center;
                visual.Margin = new Thickness(0.0, ChooseFromBoardButtonTopMargin, 0.0, 0.0);
                content.Children.Add(visual);
            }

            return CreateTradeBoxBorder(255, AvailableTradeBoxWidth, AvailableTradeBoxMinHeight, content, LogoWhite[2]);
        }

        private FrameworkElement CreateEditableTradeCardBox(
            TradeProposal proposal,
            byte viewerId,
            string title,
            byte borderPlayer,
            IReadOnlyList<TradeObject<Card>> cards,
            bool hasRemovalWarning,
            Action<TradeObject<Card>> onCardClicked)
        {
            Canvas cardPanel = CreateTradeCardsPanel(
                cards,
                Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding),
                null,
                onCardClicked,
                TradeMiniVisualScale,
                proposal,
                viewerId);
            StackPanel content = CreateTradeBoxContent(title);
            AddCanvasOrEmptyText(content, cardPanel, "No cards");
            if (hasRemovalWarning)
            {
                AddTradeRemovedItemsIndicatorToBox(content);
            }
            return CreateTradeBoxBorder(borderPlayer, TradeBoxWidth, TradeBoxMinHeight, content);
        }

        private FrameworkElement CreateAvailableCardsBox(
            string title,
            int dimension,
            byte playerId,
            IReadOnlyList<TradeObject<Card>> excludedCards,
            Action<TradeObject<Card>> onCardClicked)
        {
            double contentWidth = Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding);
            Canvas cardPanel = CreateAvailableCardsPanel(dimension, playerId, excludedCards, contentWidth, onCardClicked);
            StackPanel content = CreateTradeBoxContent(title);
            AddCanvasOrEmptyText(content, cardPanel, "No available cards");
            return CreateTradeBoxBorder(playerId, TradeBoxWidth, TradeBoxMinHeight, content);
        }

        private StackPanel CreateTradeBoxContent(string title, double? width = null)
        {
            StackPanel content = new()
            {
                Width = width ?? Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding),
                Orientation = Orientation.Vertical
            };
            content.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeBoxTitleFontSize,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsHitTestVisible = false
            });
            return content;
        }

        private void AddCanvasOrEmptyText(StackPanel content, Canvas panel, string emptyText)
        {
            if (panel.Height > 0.0)
            {
                panel.Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0);
                content.Children.Add(panel);
                return;
            }

            content.Children.Add(new TextBlock
            {
                Text = emptyText,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeBoxEmptyFontSize,
                LineHeight = TradeBoxEmptyLineHeight,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0),
                IsHitTestVisible = false
            });
        }

        private Canvas CreateEmptyCanvas(double width)
        {
            return new Canvas
            {
                Width = width,
                Height = 0.0,
                Background = Brushes.Transparent
            };
        }

        private Border CreateTradeBoxBorder(byte playerId, double width, double minHeight, FrameworkElement child, Brush? explicitBorder = null)
        {
            return new Border
            {
                Width = width,
                MinHeight = minHeight,
                BorderBrush = explicitBorder ?? GetHoldingsPlayerBrush(playerId),
                BorderThickness = new Thickness(TradeBoxBorderThickness),
                CornerRadius = new CornerRadius(TradeBoxCornerRadius),
                Padding = new Thickness(TradeBoxPadding),
                Background = Brushes.Transparent,
                Child = child
            };
        }

        private GameButton CreateLargeTradeButton(string text, Brush[] brushes, double width, double height, double radius, double fontSize)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                RadiusX = radius,
                RadiusY = radius,
                Stroke = BorderBlack,
                StrokeThickness = ActionButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Normal,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(
                label,
                text,
                width,
                height,
                fontSize,
                ActionButtonMinFontSize,
                ActionButtonTextHorizontalPadding,
                ActionButtonTextVerticalPadding);

            return new GameButton(shape, brushes, [label]);
        }

        private FrameworkElement CreateTradeActionRow(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            byte otherPlayer = proposal.GetOtherPlayer(currentPlayer) ?? proposal.ReceivingPlayer;
            Brush borderBrush = GetHoldingsPlayerBrush(otherPlayer);

            StackPanel row = new()
            {
                Width = ContentWidth,
                Height = ActionRowHeight,
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            bool currentPlayerAccepted = proposal.HasPlayerAccepted(currentPlayer);
            GameButton accept = CreateTradeActionButton(currentPlayerAccepted ? "Revoke" : "Accept", currentPlayerAccepted ? StreetLeaveGray : TradeAcceptGreen, borderBrush, false, () =>
            {
                if (proposal.HasPlayerAccepted(currentPlayer))
                {
                    RevokeTradeAcceptance(proposal, currentPlayer);
                }
                else
                {
                    AcceptTrade(proposal, currentPlayer);
                }
            },
            ActionButtonWidth);
            GameButton counteroffer = CreateTradeActionButton("Counteroffer", TradeCounterYellow, borderBrush, false, () =>
            {
                TradeProposal counterofferDraft = CreateCounterofferDraft(proposal, currentPlayer);
                ShowTradeEditorOverlay(counterofferDraft, currentPlayer);
            },
            ActionButtonWidth);
            GameButton reject = CreateTradeActionButton("Reject", TradeRejectRed, borderBrush, false, () =>
            {
                RejectTrade(proposal, currentPlayer);
            },
            ActionButtonWidth);

            AddTradeActionButton(row, accept, 0.0);
            AddTradeActionButton(row, counteroffer, ActionButtonHorizontalGap);
            AddTradeActionButton(row, reject, ActionButtonHorizontalGap);
            return row;
        }

        private FrameworkElement CreateTradeDraftActionRow(
            TradeProposal proposal,
            byte currentPlayer,
            Func<InformationOverlaySurface?> surfaceProvider)
        {
            byte otherPlayer = proposal.GetOtherPlayer(currentPlayer) ?? proposal.ReceivingPlayer;
            Brush borderBrush = GetHoldingsPlayerBrush(otherPlayer);

            StackPanel row = new()
            {
                Width = ContentWidth,
                Height = ActionRowHeight,
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            GameButton propose = CreateTradeActionButton("Propose", TradeGreen, borderBrush, false, () =>
            {
                _pendingTradeEditorDrafts.Remove(currentPlayer);
                ProposeTradeDraft(proposal, currentPlayer);
                ShowTradeMenuOverlay(currentPlayer, openPendingDraft: false);
            });
            GameButton edit = CreateTradeActionButton("Edit", StreetAuctionBlue, borderBrush, false, () =>
            {
                ShowTradeEditorOverlay(proposal, currentPlayer);
            });
            GameButton remove = CreateTradeActionButton("Scrap", TradeRejectRed, borderBrush, false, () =>
            {
                _pendingTradeEditorDrafts.Remove(currentPlayer);
                RemoveTradeDraft(proposal, currentPlayer);
            });

            AddTradeActionButton(row, propose, 0.0);
            AddTradeActionButton(row, edit, ActionButtonHorizontalGap);
            AddTradeActionButton(row, remove, ActionButtonHorizontalGap);
            return row;
        }

        private void SaveTradeDraft(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeProposalCommand(MultiplayerCommandTypes.TradeSaveDraft, proposal, currentPlayer);
            _state.Marketplace.SaveDraft(proposal);
        }

        private void ProposeTradeDraft(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeProposalCommand(MultiplayerCommandTypes.TradeProposeDraft, proposal, currentPlayer);
            _state.Marketplace.ProposeDraft(proposal, currentPlayer);
        }

        private void AcceptTrade(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeGroupCommand(MultiplayerCommandTypes.TradeAccept, proposal, currentPlayer);
            _state.Marketplace.AcceptTrade(proposal, currentPlayer);
        }

        private void RevokeTradeAcceptance(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeGroupCommand(MultiplayerCommandTypes.TradeRevokeAcceptance, proposal, currentPlayer);
            _state.Marketplace.RevokeTradeAcceptance(proposal, currentPlayer);
        }

        private void RejectTrade(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeGroupCommand(MultiplayerCommandTypes.TradeReject, proposal, currentPlayer);
            _state.Marketplace.RejectTrade(proposal);
        }

        private void RemoveTradeDraft(TradeProposal proposal, byte currentPlayer)
        {
            if (_state.IsGameEnded) return;
            RequestTradeGroupCommand(MultiplayerCommandTypes.TradeRemoveDraft, proposal, currentPlayer);
            _state.Marketplace.RemoveDraft(proposal);
        }

        private void RequestTradeProposalCommand(string commandType, TradeProposal proposal, byte currentPlayer)
        {
            RequestMultiplayerCommand(
                commandType,
                new MultiplayerTradeProposalCommandPayload(currentPlayer, GamePersistence.SaveTradeProposalToJson(proposal)));
        }

        private void RequestTradeGroupCommand(string commandType, TradeProposal proposal, byte currentPlayer)
        {
            RequestMultiplayerCommand(
                commandType,
                new MultiplayerTradeGroupCommandPayload(currentPlayer, proposal.TradeGroupId.ToString()));
        }

        private static void AddTradeActionButton(StackPanel row, GameButton button, double leftMargin)
        {
            FrameworkElement visual = button.Visual;
            visual.Margin = new Thickness(leftMargin, (ActionRowHeight - ActionButtonHeight) / 2.0, 0.0, 0.0);
            row.Children.Add(visual);
        }

        private GameButton CreateTradeActionButton(
            string text,
            Brush[] brushes,
            Brush borderBrush,
            bool isDeactivated,
            Action onClick,
            double width = ActionButtonWidth)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = ActionButtonHeight,
                RadiusX = ActionButtonRadius,
                RadiusY = ActionButtonRadius,
                Stroke = BorderBlack,
                StrokeThickness = ActionButtonBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Normal,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(
                label,
                text,
                width,
                ActionButtonHeight,
                ActionButtonFontSize,
                ActionButtonMinFontSize,
                ActionButtonTextHorizontalPadding,
                ActionButtonTextVerticalPadding);

            GameButton button = new(shape, brushes, [label])
            {
                IsDeactivated = isDeactivated
            };
            button.Clicked += _ => onClick();
            return button;
        }

        private FrameworkElement CreateTradeSideBox(
            TradeProposal proposal,
            byte viewerId,
            string title,
            byte playerId,
            int dimension,
            TradeObject<int> money,
            IReadOnlyList<TradeObject<byte>> properties,
            IReadOnlyList<TradeObject<Card>> cards,
            Func<InformationOverlaySurface?>? surfaceProvider,
            bool showChangedWarnings,
            bool hasRemovalWarning,
            Board? boardOverride = null)
        {
            double contentWidth = Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding);
            StackPanel content = new()
            {
                Width = contentWidth,
                Orientation = Orientation.Vertical
            };

            content.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeBoxTitleFontSize,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                IsHitTestVisible = false
            });

            bool hasContent = false;
            if (money.Value > 0)
            {
                content.Children.Add(CreateTradeMoneyDisplay(money, proposal, viewerId, showChangedWarnings));
                hasContent = true;
            }

            Board? board = boardOverride ?? GetCurrentTradeBoard(dimension);
            Canvas itemsPanel = CreateTradeSideItemsPanel(board, properties, cards, contentWidth, surfaceProvider, proposal, viewerId, showChangedWarnings);
            if (itemsPanel.Height > 0.0)
            {
                itemsPanel.Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0);
                content.Children.Add(itemsPanel);
                hasContent = true;
            }

            if (hasRemovalWarning)
            {
                AddTradeRemovedItemsIndicatorToBox(content);
                hasContent = true;
            }

            if (!hasContent)
            {
                content.Children.Add(new TextBlock
                {
                    Text = "Nothing",
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = TradeBoxEmptyFontSize,
                    LineHeight = TradeBoxEmptyLineHeight,
                    Foreground = LogoWhite[2],
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0),
                    IsHitTestVisible = false
                });
            }

            return CreateTradeBoxBorder(playerId, TradeBoxWidth, TradeBoxMinHeight, content);
        }

        private FrameworkElement CreateTradeRemovedItemsIndicator()
        {
            StackPanel panel = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            panel.Children.Add(CreateTradeRemovedItemsIndicatorGlyph(new Thickness(0.0, 0.0, TradeRemovedIndicatorGlyphGap, 0.0)));
            panel.Children.Add(new TextBlock
            {
                Text = "Some items were removed",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeRemovedIndicatorFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            });
            panel.Children.Add(CreateTradeRemovedItemsIndicatorGlyph(new Thickness(TradeRemovedIndicatorGlyphGap, 0.0, 0.0, 0.0)));
            return panel;
        }

        private FrameworkElement CreateTradeRemovedItemsIndicatorGlyph(Thickness margin)
        {
            FrameworkElement glyph = CreateWarningGlyphVisual(
                TradeCounterYellow[1],
                TradeRemovedIndicatorGlyphSize,
                TradeWarningGlyphBorderThickness);
            glyph.Margin = margin;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            return glyph;
        }

        private void AddTradeRemovedItemsIndicatorToBox(StackPanel content)
        {
            FrameworkElement indicator = CreateTradeRemovedItemsIndicator();
            indicator.HorizontalAlignment = HorizontalAlignment.Center;
            indicator.Margin = new Thickness(0.0, TradeRemovedIndicatorTopMargin, 0.0, 0.0);
            content.Children.Add(indicator);
        }

        private void AddTimelineAbsentWarningIfNeeded(List<InformationOverlayItem> items, TimelineTradeProposal timelineTrade)
        {
            if (timelineTrade.TimelineValid)
            {
                return;
            }

            items.Add(new InformationVisualOverlayItem(CreateTimelineAbsentWarningLabel)
            {
                Margin = new Thickness(0.0, 0.0, 0.0, TimelineAbsentWarningBottomMargin)
            });
        }

        private FrameworkElement CreateTimelineAbsentWarningLabel()
        {
            StackPanel panel = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };

            panel.Children.Add(CreateTimelineAbsentWarningGlyph(new Thickness(0.0, 0.0, TimelineAbsentWarningGlyphGap, 0.0)));
            panel.Children.Add(new TextBlock
            {
                Text = "A player is absent on this timeline",
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TimelineAbsentWarningFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            });
            panel.Children.Add(CreateTimelineAbsentWarningGlyph(new Thickness(TimelineAbsentWarningGlyphGap, 0.0, 0.0, 0.0)));
            return panel;
        }

        private FrameworkElement CreateTimelineAbsentWarningGlyph(Thickness margin)
        {
            FrameworkElement glyph = CreateWarningGlyphVisual(
                TradeRejectRed[1],
                TimelineAbsentWarningGlyphSize,
                TradeWarningGlyphBorderThickness);
            glyph.Margin = margin;
            glyph.VerticalAlignment = VerticalAlignment.Center;
            return glyph;
        }

        private FrameworkElement CreateTradeMoneyDisplay(TradeObject<int> money, TradeProposal proposal, byte viewerId, bool showChangedWarnings)
        {
            Canvas wrapper = new()
            {
                Width = Math.Max(0.0, TradeBoxWidth - 2.0 * TradeBoxPadding),
                Height = TradeBoxMoneyLineHeight,
                Margin = new Thickness(0.0, TradeItemTopGap, 0.0, 0.0),
                Background = Brushes.Transparent,
                ClipToBounds = false
            };

            TextBlock text = new()
            {
                Text = FormatMoney(money.Value),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = TradeBoxMoneyFontSize,
                LineHeight = TradeBoxMoneyLineHeight,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                Width = wrapper.Width,
                Height = wrapper.Height,
                IsHitTestVisible = false
            };
            wrapper.Children.Add(text);
            AddMoneyTextWarningMarkers(
                wrapper,
                text.Text,
                text.FontFamily,
                text.FontSize,
                text.FontWeight,
                text.FontStyle,
                money.IsValid == false,
                showChangedWarnings && money.HasUnseenChangeFor(viewerId, proposal.OfferingPlayer, proposal.ReceivingPlayer),
                scale: 1.0);
            return wrapper;
        }

        private Canvas CreateTradeSideItemsPanel(
            Board? board,
            IReadOnlyList<TradeObject<byte>> properties,
            IReadOnlyList<TradeObject<Card>> cards,
            double contentWidth,
            Func<InformationOverlaySurface?>? surfaceProvider,
            TradeProposal proposal,
            byte viewerId,
            bool showChangedWarnings)
        {
            Canvas canvas = new()
            {
                Width = contentWidth,
                Background = Brushes.Transparent
            };
            double scale = TradeMiniVisualScale;
            double itemHeight = PropertyCardHeight * scale;
            double propertyWidth = PropertyCardWidth * scale;
            double propertyGap = PropertyCardGap * scale;
            double groupGap = TradeGroupGap * scale;
            double rowGap = TradeItemRowGap * scale;
            double cardStackGap = TradeCardStackGap * scale;
            double x = OwnerMarkerPanelPadding;
            double y = OwnerMarkerPanelPadding;
            double rightEdge = GetTradeItemsRightEdge(contentWidth);
            bool hasAny = false;

            void WrapIfNeeded(double width)
            {
                if (hasAny && x > OwnerMarkerPanelPadding && x + width > rightEdge)
                {
                    x = OwnerMarkerPanelPadding;
                    y += itemHeight + rowGap;
                }
            }

            if (board != null)
            {
                foreach (IReadOnlyList<byte> block in _state.Definition.Blocks)
                {
                    List<TradeObject<byte>> blockProperties = properties
                        .Where(property => property.Value < _state.BoardSize
                            && property.Value < board.PropertyValues.Length
                            && block.Contains(property.Value))
                        .OrderBy(property => GetSpaceNumberInBlock(block, property.Value))
                        .ToList();
                    if (blockProperties.Count == 0)
                    {
                        continue;
                    }

                    double groupWidth = GetScaledPropertyGroupWidth(blockProperties.Count, scale);
                    WrapIfNeeded(groupWidth);

                    for (int i = 0; i < blockProperties.Count; ++i)
                    {
                        TradeObject<byte> property = blockProperties[i];
                        FrameworkElement propertyVisual = CreateTradePropertyMiniVisual(
                            board,
                            property.Value,
                            GetSpaceNumberInBlock(block, property.Value),
                            surfaceProvider,
                            onPropertyClicked: null);
                        propertyVisual = ScaleTradeMiniVisual(propertyVisual, scale, propertyWidth, itemHeight);
                        if (property.IsValid == false)
                        {
                            propertyVisual.Opacity = 0.5;
                        }
                        propertyVisual = AddTradeWarningMarkersToVisual(
                            propertyVisual,
                            propertyWidth,
                            itemHeight,
                            property.IsValid == false,
                            showChangedWarnings && property.HasUnseenChangeFor(viewerId, proposal.OfferingPlayer, proposal.ReceivingPlayer),
                            scale);

                        Canvas.SetLeft(propertyVisual, x + i * (propertyWidth + propertyGap));
                        Canvas.SetTop(propertyVisual, y);
                        canvas.Children.Add(propertyVisual);
                    }

                    x += groupWidth + groupGap;
                    hasAny = true;
                }
            }

            foreach (IGrouping<string, TradeObject<Card>> cardGroup in cards.GroupBy(card => GetCardStackKey(card.Value)))
            {
                TradeObject<Card> firstCardObject = cardGroup.First();
                Card card = firstCardObject.Value;
                int count = cardGroup.Count();
                int visibleCount = Math.Min(count, CardStackMaxVisibleCopies);
                double stackWidth = GetCardStackVisualWidth(visibleCount) * scale;
                WrapIfNeeded(stackWidth);

                GameButton button = CreateTradeCardStackButton(card, firstCardObject, count, visibleCount, surfaceProvider, onCardClicked: null);
                FrameworkElement cardVisual = ScaleTradeMiniVisual(button.Visual, scale, stackWidth, itemHeight);
                if (cardGroup.Any(cardObject => cardObject.IsValid == false))
                {
                    cardVisual.Opacity = 0.5;
                }
                cardVisual = AddTradeWarningMarkersToVisual(
                    cardVisual,
                    stackWidth,
                    itemHeight,
                    cardGroup.Any(cardObject => cardObject.IsValid == false),
                    showChangedWarnings && cardGroup.Any(cardObject => cardObject.HasUnseenChangeFor(viewerId, proposal.OfferingPlayer, proposal.ReceivingPlayer)),
                    scale);

                Canvas.SetLeft(cardVisual, x);
                Canvas.SetTop(cardVisual, y);
                canvas.Children.Add(cardVisual);

                x += stackWidth + cardStackGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + itemHeight + OwnerMarkerPanelPadding : 0.0;
            return canvas;
        }

        private Canvas CreateTradePropertiesPanel(
            Board board,
            IReadOnlyList<TradeObject<byte>> properties,
            double contentWidth,
            Func<InformationOverlaySurface?>? surfaceProvider,
            Action<byte>? onPropertyClicked = null,
            double visualScale = TradeMiniVisualScale,
            TradeProposal? proposal = null,
            byte? viewerId = null,
            bool showChangedWarnings = true)
        {
            Canvas canvas = new()
            {
                Width = contentWidth,
                Background = Brushes.Transparent
            };
            double visualWidth = PropertyCardWidth * visualScale;
            double visualHeight = PropertyCardHeight * visualScale;
            double visualGap = PropertyCardGap * visualScale;
            double groupGap = TradeGroupGap * visualScale;
            double rowGap = TradeItemRowGap * visualScale;
            double x = OwnerMarkerPanelPadding;
            double y = OwnerMarkerPanelPadding;
            double rightEdge = GetTradeItemsRightEdge(contentWidth);
            bool hasAny = false;

            foreach (IReadOnlyList<byte> block in _state.Definition.Blocks)
            {
                List<TradeObject<byte>> blockProperties = properties
                    .Where(property => property.Value < _state.BoardSize
                        && property.Value < board.PropertyValues.Length
                        && block.Contains(property.Value))
                    .OrderBy(property => GetSpaceNumberInBlock(block, property.Value))
                    .ToList();
                if (blockProperties.Count == 0)
                {
                    continue;
                }

                double groupWidth = GetScaledPropertyGroupWidth(blockProperties.Count, visualScale);
                if (hasAny && x > OwnerMarkerPanelPadding && x + groupWidth > rightEdge)
                {
                    x = OwnerMarkerPanelPadding;
                    y += visualHeight + rowGap;
                }

                for (int i = 0; i < blockProperties.Count; ++i)
                {
                    TradeObject<byte> property = blockProperties[i];
                    int groupNumber = GetSpaceNumberInBlock(block, property.Value);
                    FrameworkElement propertyVisual = CreateTradePropertyMiniVisual(
                        board,
                        property.Value,
                        groupNumber,
                        surfaceProvider,
                        onPropertyClicked);
                    propertyVisual = ScaleTradeMiniVisual(propertyVisual, visualScale, visualWidth, visualHeight);
                    if (property.IsValid == false)
                    {
                        propertyVisual.Opacity = 0.5;
                    }
                    if (proposal != null && viewerId.HasValue)
                    {
                        propertyVisual = AddTradeWarningMarkersToVisual(
                            propertyVisual,
                            visualWidth,
                            visualHeight,
                            property.IsValid == false,
                            showChangedWarnings && property.HasUnseenChangeFor(viewerId.Value, proposal.OfferingPlayer, proposal.ReceivingPlayer),
                            visualScale);
                    }

                    Canvas.SetLeft(propertyVisual, x + i * (visualWidth + visualGap));
                    Canvas.SetTop(propertyVisual, y);
                    canvas.Children.Add(propertyVisual);
                }

                x += groupWidth + groupGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + visualHeight + OwnerMarkerPanelPadding : 0.0;
            return canvas;
        }

        private Canvas CreateTradeCardsPanel(
            IReadOnlyList<TradeObject<Card>> cards,
            double contentWidth,
            Func<InformationOverlaySurface?>? surfaceProvider,
            Action<TradeObject<Card>>? onCardClicked = null,
            double visualScale = TradeMiniVisualScale,
            TradeProposal? proposal = null,
            byte? viewerId = null,
            bool showChangedWarnings = true)
        {
            Canvas canvas = new()
            {
                Width = contentWidth,
                Background = Brushes.Transparent
            };
            double stackHeight = CardStackHeight * visualScale;
            double rowGap = TradeItemRowGap * visualScale;
            double stackGap = TradeCardStackGap * visualScale;
            double x = OwnerMarkerPanelPadding;
            double y = OwnerMarkerPanelPadding;
            double rightEdge = GetTradeItemsRightEdge(contentWidth);
            bool hasAny = false;

            foreach (IGrouping<string, TradeObject<Card>> cardGroup in cards.GroupBy(card => GetCardStackKey(card.Value)))
            {
                TradeObject<Card> firstCardObject = cardGroup.First();
                Card card = firstCardObject.Value;
                int count = cardGroup.Count();
                int visibleCount = Math.Min(count, CardStackMaxVisibleCopies);
                double rawStackWidth = GetCardStackVisualWidth(visibleCount);
                double stackWidth = rawStackWidth * visualScale;

                if (hasAny && x > OwnerMarkerPanelPadding && x + stackWidth > rightEdge)
                {
                    x = OwnerMarkerPanelPadding;
                    y += stackHeight + rowGap;
                }

                GameButton button = CreateTradeCardStackButton(card, firstCardObject, count, visibleCount, surfaceProvider, onCardClicked);
                FrameworkElement cardVisual = ScaleTradeMiniVisual(button.Visual, visualScale, stackWidth, stackHeight);
                if (cardGroup.Any(cardObject => cardObject.IsValid == false))
                {
                    cardVisual.Opacity = 0.5;
                }
                if (proposal != null && viewerId.HasValue)
                {
                    cardVisual = AddTradeWarningMarkersToVisual(
                        cardVisual,
                        stackWidth,
                        stackHeight,
                        cardGroup.Any(cardObject => cardObject.IsValid == false),
                        showChangedWarnings && cardGroup.Any(cardObject => cardObject.HasUnseenChangeFor(viewerId.Value, proposal.OfferingPlayer, proposal.ReceivingPlayer)),
                        visualScale);
                }

                Canvas.SetLeft(cardVisual, x);
                Canvas.SetTop(cardVisual, y);
                canvas.Children.Add(cardVisual);

                x += stackWidth + stackGap;
                hasAny = true;
            }

            canvas.Height = hasAny ? y + stackHeight + OwnerMarkerPanelPadding : 0.0;
            return canvas;
        }

        private static FrameworkElement ScaleTradeMiniVisual(FrameworkElement visual, double scale, double width, double height)
        {
            if (Math.Abs(scale - 1.0) < 0.001)
            {
                return visual;
            }

            Canvas wrapper = new()
            {
                Width = width,
                Height = height,
                Background = Brushes.Transparent,
                ClipToBounds = false
            };
            visual.RenderTransform = new ScaleTransform(scale, scale);
            visual.RenderTransformOrigin = new Point(0.0, 0.0);
            wrapper.Children.Add(visual);
            return wrapper;
        }

        private FrameworkElement AddTradeWarningMarkersToVisual(
            FrameworkElement visual,
            double width,
            double height,
            bool hasInvalidWarning,
            bool hasChangedWarning,
            double scale)
        {
            if (!hasInvalidWarning && !hasChangedWarning)
            {
                return visual;
            }

            Canvas wrapper = new()
            {
                Width = width,
                Height = height,
                Background = Brushes.Transparent,
                ClipToBounds = false
            };
            wrapper.Children.Add(visual);
            AddTradeWarningMarkers(wrapper, hasInvalidWarning, hasChangedWarning, scale);
            return wrapper;
        }

        private void AddTradeWarningMarkers(
            Canvas wrapper,
            bool hasInvalidWarning,
            bool hasChangedWarning,
            double scale)
        {
            AddTradeWarningMarkers(wrapper, hasInvalidWarning, hasChangedWarning, scale, wrapper.Width, 0.0);
        }

        private void AddTradeWarningMarkers(
            Canvas wrapper,
            bool hasInvalidWarning,
            bool hasChangedWarning,
            double scale,
            double rightAnchor,
            double topAnchor)
        {
            if (!hasInvalidWarning && !hasChangedWarning)
            {
                return;
            }

            double top = topAnchor + TradeWarningGlyphTop * scale;
            if (hasInvalidWarning)
            {
                AddTradeWarningMarker(wrapper, TradeRejectRed[1], rightAnchor, top, scale);
                top += TradeWarningGlyphVerticalGap * scale;
            }

            if (hasChangedWarning)
            {
                AddTradeWarningMarker(wrapper, TradeCounterYellow[1], rightAnchor, top, scale);
            }
        }

        private void AddMoneyTextWarningMarkers(
            Canvas wrapper,
            string text,
            FontFamily fontFamily,
            double fontSize,
            FontWeight fontWeight,
            FontStyle fontStyle,
            bool hasInvalidWarning,
            bool hasChangedWarning,
            double scale)
        {
            if (!hasInvalidWarning && !hasChangedWarning)
            {
                return;
            }

            FormattedText formatted = GameVisualDrawingHelpers.BuildFormattedText(
                text,
                new Typeface(fontFamily, fontStyle, fontWeight, FontStretches.Normal),
                fontSize,
                BorderBlack,
                PixelsPerDip);
            double textWidth = formatted.WidthIncludingTrailingWhitespace;
            double textHeight = formatted.Height;
            double rightAnchor = wrapper.Width / 2.0 + textWidth / 2.0;
            double topAnchor = Math.Max(0.0, (wrapper.Height - textHeight) / 2.0);
            AddTradeWarningMarkers(wrapper, hasInvalidWarning, hasChangedWarning, scale, rightAnchor, topAnchor);
        }

        private void AddTradeWarningMarker(Canvas wrapper, Brush foreground, double rightAnchor, double top, double scale)
        {
            double markerSize = TradeWarningGlyphSize * scale;
            FrameworkElement warning = CreateWarningGlyphVisual(
                foreground,
                markerSize,
                TradeWarningGlyphBorderThickness * scale);
            Canvas.SetLeft(warning, rightAnchor - markerSize + TradeWarningGlyphRightOverhang * scale);
            Canvas.SetTop(warning, top);
            Panel.SetZIndex(warning, 30);
            wrapper.Children.Add(warning);
        }

        private static double GetScaledPropertyGroupWidth(int count, double scale)
        {
            return count <= 0
                ? 0.0
                : count * PropertyCardWidth * scale + (count - 1) * PropertyCardGap * scale;
        }

        private static double GetTradeItemsRightEdge(double contentWidth)
        {
            return Math.Max(
                OwnerMarkerPanelPadding,
                contentWidth - OwnerMarkerPanelPadding - TradeWarningPanelRightMargin);
        }

        private Canvas CreateAvailablePropertiesPanel(
            Board board,
            TimelineTradeProposal timelineTrade,
            double contentWidth,
            Action<byte> onPropertyClicked,
            double visualScale = TradeMiniVisualScale)
        {
            List<TradeObject<byte>> available = [.. GetAvailableTradePropertyIndices(timelineTrade).Select(spaceIndex => new TradeObject<byte>(spaceIndex))];
            return CreateTradePropertiesPanel(board, available, contentWidth, null, onPropertyClicked, visualScale);
        }

        private List<byte> GetAvailableTradePropertyIndices(TimelineTradeProposal timelineTrade)
        {
            HashSet<byte> usedProperties = [.. timelineTrade.OfferedProperties.Select(property => property.Value)];
            foreach (TradeObject<byte> property in timelineTrade.RequestedProperties)
            {
                usedProperties.Add(property.Value);
            }

            List<byte> available = [];
            for (int i = 0; i < _state.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                if (!usedProperties.Contains(spaceIndex) && IsPropertyCategory(_state.Spaces[spaceIndex].Category))
                {
                    available.Add(spaceIndex);
                }
            }

            return available;
        }

        private Canvas CreateAvailableCardsPanel(
            int dimension,
            byte playerId,
            IReadOnlyList<TradeObject<Card>> excludedCards,
            double contentWidth,
            Action<TradeObject<Card>> onCardClicked)
        {
            Board? board = GetCurrentTradeBoard(dimension);
            if (board == null || playerId >= board.Cards.Length)
            {
                return CreateEmptyCanvas(contentWidth);
            }

            List<Card> availableCards = [.. board.Cards[playerId]];
            foreach (TradeObject<Card> tradeCard in excludedCards)
            {
                availableCards.Remove(tradeCard.Value);
            }

            List<TradeObject<Card>> wrappedCards = [.. availableCards.Select(card => new TradeObject<Card>(card))];
            return CreateTradeCardsPanel(wrappedCards, contentWidth, null, onCardClicked);
        }

        private FrameworkElement CreateTradePropertyMiniVisual(
            Board board,
            byte spaceIndex,
            int groupNumber,
            Func<InformationOverlaySurface?>? surfaceProvider,
            Action<byte>? onPropertyClicked)
        {
            GameButton button;
            if (onPropertyClicked == null)
            {
                button = CreatePropertyMiniButton(board, spaceIndex, groupNumber, surfaceProvider);
            }
            else
            {
                Rectangle shape = new()
                {
                    Width = PropertyCardWidth,
                    Height = PropertyCardHeight,
                    RadiusX = PropertyCardCornerRadius,
                    RadiusY = PropertyCardCornerRadius,
                    Stroke = BorderBlack,
                    StrokeThickness = PropertyCardOuterStrokeThickness,
                    SnapsToDevicePixels = true
                };
                Brush[] brushes =
                [
                    CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 0),
                    CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 1),
                    CreatePropertyMiniBrush(board, spaceIndex, groupNumber, 2)
                ];
                button = new GameButton(shape, brushes)
                {
                    Tag = spaceIndex
                };
                button.Clicked += tag =>
                {
                    if (tag is byte selectedSpaceIndex)
                    {
                        onPropertyClicked(selectedSpaceIndex);
                    }
                };
            }

            Canvas wrapper = new()
            {
                Width = PropertyCardWidth,
                Height = PropertyCardHeight,
                Background = Brushes.Transparent,
                ClipToBounds = false
            };
            wrapper.Children.Add(button.Visual);
            AddOwnerMarker(wrapper, board, spaceIndex);
            return wrapper;
        }

        private void AddOwnerMarker(Canvas wrapper, Board board, byte spaceIndex)
        {
            if (spaceIndex >= board.Owners.Length)
            {
                return;
            }

            byte owner = board.Owners[spaceIndex];
            if (owner >= _state.NPlayers)
            {
                return;
            }

            Ellipse marker = new()
            {
                Width = OwnerMarkerSize,
                Height = OwnerMarkerSize,
                Fill = GetHoldingsPlayerBrush(owner),
                Stroke = BorderBlack,
                StrokeThickness = OwnerMarkerStrokeThickness,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(marker, OwnerMarkerOffset);
            Canvas.SetTop(marker, OwnerMarkerOffset);
            Panel.SetZIndex(marker, 10);
            wrapper.Children.Add(marker);
        }

        private GameButton CreateTradeCardStackButton(
            Card card,
            TradeObject<Card> cardObject,
            int cardCount,
            int visibleCount,
            Func<InformationOverlaySurface?>? surfaceProvider,
            Action<TradeObject<Card>>? onCardClicked)
        {
            if (onCardClicked == null)
            {
                return CreateCardStackButton(card, cardCount, visibleCount, surfaceProvider);
            }

            double width = GetCardStackVisualWidth(visibleCount);
            Rectangle shape = new()
            {
                Width = width,
                Height = CardStackHeight,
                RadiusX = CardStackCornerRadius,
                RadiusY = CardStackCornerRadius,
                SnapsToDevicePixels = true
            };

            Brush[] brushes =
            [
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 0),
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 1),
                CreateCardStackBrush(card.VisualKind, cardCount, visibleCount, width, 2)
            ];

            GameButton button = new(shape, brushes)
            {
                Tag = cardObject
            };
            button.Clicked += tag =>
            {
                if (tag is TradeObject<Card> selectedCard)
                {
                    onCardClicked(selectedCard);
                }
            };
            return button;
        }

        private TradeProposal CreateCounterofferDraft(TradeProposal source, byte currentPlayer)
        {
            bool shouldSwapSides = currentPlayer == source.ReceivingPlayer;
            byte draftOfferingPlayer = shouldSwapSides ? source.ReceivingPlayer : source.OfferingPlayer;
            byte draftReceivingPlayer = shouldSwapSides ? source.OfferingPlayer : source.ReceivingPlayer;
            TradeProposal draft = new(_state, source.Name, draftOfferingPlayer, draftReceivingPlayer);
            draft.SetTradeGroupId(source.TradeGroupId);
            draft.SetDraft(true);
            foreach (TimelineTradeProposal sourceTimeline in source.TimelineTrades)
            {
                draft.AddTimelineTrade(sourceTimeline.Dimension);
                TimelineTradeProposal? draftTimeline = draft.TimelineTrades.FirstOrDefault(trade => trade.Dimension == sourceTimeline.Dimension);
                if (draftTimeline == null)
                {
                    continue;
                }

                CopyCounterofferTimeline(sourceTimeline, draftTimeline, shouldSwapSides);
            }

            draft.MarkSeenByBoth();
            return draft;
        }

        private static void CopyCounterofferTimeline(
            TimelineTradeProposal sourceTimeline,
            TimelineTradeProposal draftTimeline,
            bool shouldSwapSides)
        {
            IReadOnlyList<TradeObject<byte>> sourceOfferedProperties = shouldSwapSides
                ? sourceTimeline.RequestedProperties
                : sourceTimeline.OfferedProperties;
            IReadOnlyList<TradeObject<byte>> sourceRequestedProperties = shouldSwapSides
                ? sourceTimeline.OfferedProperties
                : sourceTimeline.RequestedProperties;
            IReadOnlyList<TradeObject<Card>> sourceOfferedCards = shouldSwapSides
                ? sourceTimeline.RequestedCards
                : sourceTimeline.OfferedCards;
            IReadOnlyList<TradeObject<Card>> sourceRequestedCards = shouldSwapSides
                ? sourceTimeline.OfferedCards
                : sourceTimeline.RequestedCards;

            draftTimeline.SetOfferedMoney(shouldSwapSides
                ? sourceTimeline.RequestedMoney.Value
                : sourceTimeline.OfferedMoney.Value);
            draftTimeline.SetRequestedMoney(shouldSwapSides
                ? sourceTimeline.OfferedMoney.Value
                : sourceTimeline.RequestedMoney.Value);

            foreach (TradeObject<byte> property in sourceOfferedProperties)
            {
                draftTimeline.AddOfferedProperty(property.Value);
            }

            foreach (TradeObject<byte> property in sourceRequestedProperties)
            {
                draftTimeline.AddRequestedProperty(property.Value);
            }

            foreach (TradeObject<Card> card in sourceOfferedCards)
            {
                draftTimeline.AddOfferedCard(card.Value);
            }

            foreach (TradeObject<Card> card in sourceRequestedCards)
            {
                draftTimeline.AddRequestedCard(card.Value);
            }
        }

        private Board? GetCurrentTradeBoard(int dimension)
        {
            if (dimension < 0 || dimension >= _state.Timelines.Count)
            {
                return null;
            }

            Timeline timeline = _state.Timelines[dimension];
            return timeline.Boards.Count == 0 ? null : timeline.Boards[^1];
        }
    }
}
