using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using static Monopoly5D.ScreenHudLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private bool _eventLogHudHidden;
        private EventLogEntry? _selectedHudEventLogEntry;

        internal bool IsEventLogHudHidden => _eventLogHudHidden;

        internal bool IsHudEventLogEntrySelected(EventLogEntry entry)
        {
            return _selectedHudEventLogEntry?.Id == entry.Id;
        }

        internal bool TryHandleEventLogHotkey(bool forceFullLog, bool isRepeat)
        {
            if (isRepeat)
            {
                return true;
            }

            if (forceFullLog)
            {
                ShowEventLogOverlay();
                return true;
            }

            if (_eventLogHudHidden)
            {
                ShowEventLogOverlay();
                return true;
            }

            EventLogEntry? latestVisible = GetLatestVisibleClickableHudEventLogEntry();
            if (latestVisible == null)
            {
                ShowEventLogOverlay();
                return true;
            }

            if (_selectedHudEventLogEntry?.Id == latestVisible.Id)
            {
                ShowEventLogOverlay();
                return true;
            }

            _selectedHudEventLogEntry = latestVisible;
            _screenHudPresenter?.RefreshEventLogHud();
            return true;
        }

        public InformationOverlaySurface ShowEventLogOverlay()
        {
            _selectedHudEventLogEntry = null;
            _screenHudPresenter?.RefreshEventLogHud();

            InformationOverlaySpec spec = new("Event Log")
            {
                PanelWidthRatio = EventLogFullPanelWidthRatio,
                UseLinearButtonNavigation = true
            };

            if (_state.EventLog.Entries.Count == 0)
            {
                spec.Add(new InformationTextOverlayItem("No events yet.")
                {
                    TextAlignment = TextAlignment.Center
                });
            }
            else
            {
                spec.Add(new InformationVisualOverlayItem(CreateFullEventLogList));
            }

            return ShowInformationOverlay(spec);
        }

        internal void ShowEventLogEntryDetails(EventLogEntry entry)
        {
            if (!IsEventLogEntryClickable(entry))
            {
                return;
            }

            if (IsGameOverEventLogEntry(entry))
            {
                ShowGameOverOverlay();
                return;
            }

            if (entry.TradeSnapshot != null)
            {
                ShowLoggedTradeOverlay(entry.TradeSnapshot);
                return;
            }

            if (entry.Category == EventLogCategory.Property && TryShowEventLogAuction(entry))
            {
                return;
            }

            if (entry.Category == EventLogCategory.Property && TryShowEventLogPropertyCard(entry))
            {
                return;
            }

            if (entry.Target?.Card != null)
            {
                ShowPlayableCardOverlay(entry.Target.Card, reserveButtonArea: false);
                return;
            }

            TryFocusEventLogTarget(entry);
        }

        internal bool IsEventLogEntryClickable(EventLogEntry entry)
        {
            if (IsGameOverEventLogEntry(entry))
            {
                return true;
            }

            if (entry.Category == EventLogCategory.Game)
            {
                return false;
            }

            if (entry.Category == EventLogCategory.Bankrupt && entry.Target == null)
            {
                return false;
            }

            if (entry.TradeSnapshot != null)
            {
                return true;
            }

            EventLogTarget? target = entry.Target;
            return target?.Card != null
                || target?.Dimension != null
                || target?.SpaceIndex != null;
        }

        private bool TryShowEventLogPropertyCard(EventLogEntry entry)
        {
            if (!TryResolveEventLogTargetBoard(entry, out Board? board)
                || board == null
                || entry.Target?.SpaceIndex == null)
            {
                return false;
            }

            byte spaceIndex = entry.Target.SpaceIndex.Value;
            if (spaceIndex >= _state.Spaces.Length)
            {
                return false;
            }

            SpaceCategory category = _state.Spaces[spaceIndex].Category;
            if (!IsStreetCategory(category) && !IsSharedPropertyCategory(category))
            {
                return false;
            }

            CardDisplayOverlaySurface? surface = null;
            List<StreetCardActionSpec> actionButtons =
            [
                new("View", StreetActionButtonKind.View, () =>
                {
                    surface?.Close(UiOverlayCloseReason.Programmatic);
                    FocusPropertyFromHoldings(board, spaceIndex);
                })
            ];

            surface = IsStreetCategory(category)
                ? ShowStreetCardOverlay(board, spaceIndex, actionButtons)
                : ShowSharedPropertyCardOverlay(board, spaceIndex, actionButtons);
            return true;
        }

        private bool TryShowEventLogAuction(EventLogEntry entry)
        {
            EventLogTarget? target = entry.Target;
            if (entry.Details != EventLogDetails.AuctionStarted
                || !TryResolveEventLogTargetBoard(entry, out Board? board)
                || board == null
                || _engine == null
                || target == null
                || target.SpaceIndex == null
                || target.PlayerId == null)
            {
                return false;
            }

            byte spaceIndex = target.SpaceIndex.Value;
            byte hostPlayerId = target.PlayerId.Value;
            if (spaceIndex >= _state.Spaces.Length || !_engine.CanAuctionProperty(board, spaceIndex)
                || !HasLiveAuction(board, spaceIndex, hostPlayerId))
            {
                return false;
            }

            IReadOnlyList<byte> participants = _engine.GetAuctionParticipantOrder(board, hostPlayerId);
            if (participants.Count == 0)
            {
                return false;
            }

            ShowMultiplayerAuctionOverlay(
                board,
                spaceIndex,
                hostPlayerId,
                participants,
                allowParticipation: false,
                allowUserClose: true,
                trackAsActiveAuction: false,
                observeActiveAuction: true);
            return true;
        }

        internal Brush GetEventLogCategoryBrush(EventLogCategory category)
        {
            return category switch
            {
                EventLogCategory.Game => EventTurnCyan[1],
                EventLogCategory.Trade => EventTradeGreen[1],
                EventLogCategory.Card => EventCardOrange[1],
                EventLogCategory.Bankrupt => EventBankruptGray[1],
                EventLogCategory.Property => EventPropertyYellow[1],
                EventLogCategory.Money => EventMoneyRed[1],
                EventLogCategory.Time => EventTimeBlue[1],
                EventLogCategory.Multiverse => EventMultiversePurple[1],
                EventLogCategory.Token => EventTokenWhite[1],
                _ => LogoWhite[1]
            };
        }

        internal string GetEventLogCategoryLabel(EventLogCategory category)
        {
            return category switch
            {
                EventLogCategory.Game => "Game",
                EventLogCategory.Bankrupt => "Bankrupt",
                _ => category.ToString()
            };
        }

        internal static TimeSpan GetEventLogHudDuration(EventLogEntry entry)
        {
            return entry.Importance switch
            {
                0 => TimeSpan.MaxValue,
                1 => TimeSpan.FromSeconds(30),
                2 => TimeSpan.FromSeconds(12),
                _ => TimeSpan.FromSeconds(5)
            };
        }

        internal List<EventLogEntry> GetVisibleHudEventLogEntries()
        {
            DateTime now = DateTime.UtcNow;
            List<EventLogEntry> entries = [];
            foreach (EventLogEntry entry in _state.EventLog.Entries)
            {
                if (now - entry.CreatedUtc <= GetEventLogHudDuration(entry))
                {
                    entries.Add(entry);
                }
            }

            if (entries.Count > EventLogHudMaxEntries)
            {
                entries.RemoveRange(0, entries.Count - EventLogHudMaxEntries);
            }

            return entries;
        }

        private EventLogEntry? GetLatestVisibleClickableHudEventLogEntry()
        {
            List<EventLogEntry> visibleEntries = GetVisibleHudEventLogEntries();
            for (int i = visibleEntries.Count - 1; i >= 0; --i)
            {
                if (IsEventLogEntryClickable(visibleEntries[i]))
                {
                    return visibleEntries[i];
                }
            }

            return null;
        }

        private void HandleEventLogEntryAdded(EventLogEntry entry)
        {
            _selectedHudEventLogEntry = null;
            _screenHudPresenter?.RefreshEventLogHud();
        }

        private FrameworkElement CreateFullEventLogList()
        {
            StackPanel list = new()
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            IReadOnlyList<EventLogEntry> entries = _state.EventLog.Entries;
            for (int i = entries.Count - 1; i >= 0; --i)
            {
                list.Children.Add(CreateFullEventLogEntryButton(entries[i]));
            }

            return list;
        }

        private FrameworkElement CreateFullEventLogEntryButton(EventLogEntry entry)
        {
            double width = Math.Max(600.0, InformationOverlayLayout.PanelDefaultWidth * EventLogFullPanelWidthRatio - 120.0);
            FrameworkElement content = CreateEventLogEntryContent(
                entry,
                width - 18.0,
                EventLogFullEntryFontSize,
                EventLogFullEntryLineHeight,
                EventLogFullEntryLabelFontSize,
                TextAlignment.Left);
            content.Width = width - 18.0;
            content.Measure(new Size(content.Width, double.PositiveInfinity));
            double height = Math.Max(EventLogFullEntryMinHeight, content.DesiredSize.Height + 12.0);
            bool isClickable = IsEventLogEntryClickable(entry);
            if (!isClickable)
            {
                return new Border
                {
                    Width = width,
                    MinHeight = height,
                    Background = CreateEventLogButtonBrushes()[0],
                    CornerRadius = new CornerRadius(6.0),
                    Padding = new Thickness(9.0, 6.0, 9.0, 6.0),
                    Margin = new Thickness(0.0, 0.0, 0.0, 10.0),
                    Child = content
                };
            }

            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                RadiusX = 6.0,
                RadiusY = 6.0,
                Stroke = Brushes.Transparent,
                StrokeThickness = 0.0,
                SnapsToDevicePixels = true
            };

            GameButton button = new(shape, CreateEventLogButtonBrushes(), [new TextBlock { Text = string.Empty }])
            {
                Tag = entry
            };
            button.Clicked += _ => ShowEventLogEntryDetails(entry);

            if (button.Visual is Canvas canvas)
            {
                Canvas.SetLeft(content, 9.0);
                Canvas.SetTop(content, 6.0);
                canvas.Children.Add(content);
                canvas.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
            }

            return button.Visual;
        }

        internal FrameworkElement CreateEventLogEntryContent(
            EventLogEntry entry,
            double maxWidth,
            double messageFontSize,
            double messageLineHeight,
            double labelFontSize,
            TextAlignment textAlignment)
        {
            Grid row = new()
            {
                MaxWidth = maxWidth,
                HorizontalAlignment = textAlignment == TextAlignment.Right ? HorizontalAlignment.Right : HorizontalAlignment.Left
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });

            TextBlock label = new()
            {
                Text = GetEventLogCategoryLabel(entry.Category),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = labelFontSize,
                Foreground = BorderBlack,
                Background = GetEventLogCategoryBrush(entry.Category),
                Padding = new Thickness(
                    EventLogLabelHorizontalPadding,
                    EventLogLabelTopPadding,
                    EventLogLabelHorizontalPadding,
                    EventLogLabelBottomPadding),
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            TextBlock message = new()
            {
                Text = entry.Message,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = messageFontSize,
                LineHeight = messageLineHeight,
                Foreground = LogoWhite[2],
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = textAlignment,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            Grid.SetColumn(label, 0);
            Grid.SetColumn(message, 1);
            label.Margin = new Thickness(0.0, 0.0, EventLogLabelToMessageGap, 0.0);
            row.Children.Add(label);
            row.Children.Add(message);
            return row;
        }

        private Brush[] CreateEventLogButtonBrushes()
        {
            return UsesLightBackgrounds
                ?
                [
                    new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(135, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(185, 225, 225, 225))
                ]
                :
                [
                    new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(135, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(185, 40, 40, 40))
                ];
        }

        private bool TryFocusEventLogTarget(EventLogEntry entry)
        {
            if (!TryResolveEventLogTargetBoard(entry, out Board? board) || board == null)
            {
                return false;
            }

            if (entry.Target?.SpaceIndex != null)
            {
                FocusPropertyFromHoldings(board, entry.Target.SpaceIndex.Value);
                return true;
            }

            FocusCameraOnBoard(board);
            return true;
        }

        private bool TryResolveEventLogTargetBoard(EventLogEntry entry, out Board? board)
        {
            board = null;
            EventLogTarget? target = entry.Target;
            if (target?.Dimension == null || target.Dimension.Value < 0 || target.Dimension.Value >= _state.Timelines.Count)
            {
                return false;
            }

            Timeline timeline = _state.Timelines[target.Dimension.Value];
            if (target.Month != null)
            {
                foreach (Board candidate in timeline.Boards)
                {
                    if (candidate.Month == target.Month.Value)
                    {
                        board = candidate;
                        break;
                    }
                }
            }

            board ??= timeline.Boards.Count > 0 ? timeline.Boards[^1] : null;
            return board != null;
        }
    }
}
