using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const double SettingsMenuButtonWidth = 600.0;
        private const double SettingsMenuButtonHeight = 92.0;
        private const double SettingsMenuButtonFontSize = 44.0;
        private const double SettingsMenuButtonGap = 16.0;
        private const double SettingsMenuBorderThickness = 4.0;
        private const double SettingsMenuCornerRadius = 16.0;
        private const double SettingsOptionButtonHeight = 54.0;
        private const double SettingsOptionButtonFontSize = 24.0;
        private const double SettingsSliderRowHeight = 72.0;

        private SettingsMenuPresenter? _activeSettingsMenuPresenter;
        private KeyBindingDefinition? _pendingRebindDefinition;
        private GameButton? _pendingRebindButton;
        private Action? _activeSettingsResetAction;
        private bool _cheatsUnlocked;
        private bool _managePlayersRoomCodeVisible;

        internal event Action? SaveGameRequested;
        internal event Action? SaveAsRequested;
        internal event Action? SynchronizeWithHostRequested;
        internal event Action? QuitToMenuRequested;
        internal event Action? QuitToDesktopRequested;
        internal event Action? VisualThemeChangedRequested;
        internal event Action? FullScreenToggleRequested;
        internal event Action<byte>? OnlinePlayerKickRequested;
        internal event Action<byte>? OnlinePlayerDeleteRequested;
        internal Func<string?>? OnlineJoinCodeNewRequested { get; set; }
        internal Func<OnlinePlayerManagementSnapshot>? OnlinePlayerManagementSnapshotRequested { get; set; }

        public bool DiceRollAnimationsEnabled => _appSettings.DiceRollAnimationsEnabled;

        internal string GetConfiguredKeyName(GameKeyBindingAction action)
        {
            return KeyBindingCatalog.FormatBinding(_appSettings.GetBinding(action));
        }

        public UiOverlay ShowSettingsOverlay()
        {
            SettingsMenuPresenter presenter = new(this);
            _activeSettingsMenuPresenter = presenter;
            return presenter.Show();
        }

        internal bool TryHandleActiveSettingsOverlaySelectionKey(Key key)
        {
            return _activeSettingsMenuPresenter?.TryHandleSelectionKey(key) == true;
        }

        internal bool TryHandleSettingsRebindKey(Key key, ModifierKeys modifiers)
        {
            if (_pendingRebindDefinition == null || _pendingRebindButton == null)
            {
                return false;
            }

            if (key == Key.Escape)
            {
                CancelPendingRebind();
                return true;
            }

            if (key == Key.F11)
            {
                _pendingRebindButton.SetText(0, "Reserved");
                return true;
            }

            if (IsSettingsResetGesture(key, modifiers) || IsCloseGameGesture(key, modifiers))
            {
                _pendingRebindButton.SetText(0, "Reserved");
                return true;
            }

            if (IsModifierOnlyKey(key))
            {
                _pendingRebindButton.SetText(0, "Need key");
                return true;
            }

            ModifierKeys capturedModifiers = _pendingRebindDefinition.AllowModifierChord
                ? NormalizeBindingModifiers(modifiers)
                : ModifierKeys.None;
            if (!_pendingRebindDefinition.AllowModifierChord
                && NormalizeBindingModifiers(modifiers) != ModifierKeys.None)
            {
                _pendingRebindButton.SetText(0, "Plain key");
                return true;
            }

            CommitPendingRebind(GameInputBinding.ForKey(key, capturedModifiers));
            return true;
        }

        internal bool TryHandleSettingsRebindMouse(MouseButton mouseButton)
        {
            if (_pendingRebindDefinition == null || _pendingRebindButton == null)
            {
                return false;
            }

            if (!_pendingRebindDefinition.AllowMouse)
            {
                _pendingRebindButton.SetText(0, "Key only");
                return true;
            }

            if (mouseButton == MouseButton.Left)
            {
                _pendingRebindButton.SetText(0, "Reserved");
                return true;
            }

            CommitPendingRebind(GameInputBinding.ForMouse(mouseButton));
            return true;
        }

        internal bool TryUnlockSettingsCheats()
        {
            if (!CanUseSecretCheatPasscode)
            {
                return false;
            }

            if (_activeSettingsMenuPresenter == null)
            {
                return false;
            }

            if (!_cheatsUnlocked)
            {
                _cheatsUnlocked = true;
                if (IsMultiplayerHost)
                {
                    TryGrantMultiplayerCheatAccess(GetViewPlayerId());
                }

                _activeSettingsMenuPresenter.Rebuild();
            }

            return true;
        }

        internal bool TryHandleSettingsResetHotkey(Key key, ModifierKeys modifiers)
        {
            if (_activeSettingsResetAction == null
                || !IsSettingsResetGesture(key, modifiers))
            {
                return false;
            }

            _activeSettingsResetAction.Invoke();
            return true;
        }

        private InformationOverlaySurface ShowGameOptionsOverlay()
        {
            InformationOverlaySpec spec = new("Game Options")
            {
                PanelWidthRatio = 0.72,
                UseLinearButtonNavigation = true
            };

            spec.Add(new InformationVisualOverlayItem(() => CreateResetSettingsButton("Reset Game Options", ResetGameOptionsAndReopen))
            {
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            spec.Add(new InformationSectionOverlayItem("Interface", [
                new InformationVisualOverlayItem(CreateGameOptionsPanel)
            ]));

            spec.Add(new InformationSectionOverlayItem("Camera Feel", [
                new InformationVisualOverlayItem(CreateCameraOptionsPanel)
            ]));

            spec.Add(new InformationSectionOverlayItem("Animation Pace", [
                new InformationVisualOverlayItem(CreateAnimationOptionsPanel)
            ]));

            spec.Add(new InformationSectionOverlayItem("Autoroll", [
                new InformationTextOverlayItem("Warning: These settings are risky as they remove your agency. Use at your own risk.")
                {
                    FontSize = 18.0,
                    LineHeight = 24.0,
                    TextAlignment = TextAlignment.Center
                },
                new InformationVisualOverlayItem(CreateAutorollOptionsPanel)
            ]));

            return ShowSettingsInformationOverlay(spec, resetAction: ResetGameOptionsAndReopen);
        }

        private InformationOverlaySurface ShowVideoOptionsOverlay()
        {
            InformationOverlaySpec spec = new("Video Options")
            {
                PanelWidthRatio = 0.66,
                UseLinearButtonNavigation = true
            };

            spec.Add(new InformationVisualOverlayItem(() => CreateResetSettingsButton("Reset Video Options", ResetVideoOptionsAndReopen))
            {
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            spec.Add(new InformationVisualOverlayItem(CreateVideoOptionsPanel));
            spec.Add(new InformationVisualOverlayItem(CreateThemeOptionsPanel));

            return ShowSettingsInformationOverlay(spec, resetAction: ResetVideoOptionsAndReopen);
        }

        private InformationOverlaySurface ShowControlsOverlay()
        {
            InformationOverlaySpec spec = new("Controls")
            {
                PanelWidthRatio = 0.72,
                UseLinearButtonNavigation = true
            };

            spec.Add(new InformationVisualOverlayItem(() => CreateResetSettingsButton("Reset Controls", ResetControlsAndReopen))
            {
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            spec.Add(new InformationTextOverlayItem($"Click a binding, then press the key or mouse button to assign. {GetConfiguredKeyName(GameKeyBindingAction.Settings)} cancels rebinding. Some safety-critical controls are listed but locked.")
            {
                FontSize = 18.0,
                LineHeight = 23.0,
                TextAlignment = TextAlignment.Center
            });
            spec.Add(new InformationVisualOverlayItem(CreateControlsPanel));
            return ShowSettingsInformationOverlay(spec, CancelPendingRebind, ResetControlsAndReopen);
        }

        private InformationOverlaySurface ShowNetworkOptionsOverlay()
        {
            InformationOverlaySpec spec = new("Network Options")
            {
                PanelWidthRatio = 0.70,
                UseLinearButtonNavigation = true
            };

            spec.Add(new InformationVisualOverlayItem(() => CreateResetSettingsButton("Reset Network Options", ResetNetworkOptionsAndReopen))
            {
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            spec.Add(new InformationTextOverlayItem("Public Server is the normal online mode and uses the official endpoint automatically. LAN / Local is for same-network testing. Custom Server is for a future VPS/Azure endpoint or temporary tunnel override.")
            {
                FontSize = 18.0,
                LineHeight = 24.0,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 0.0, 18.0)
            });

            spec.Add(new InformationVisualOverlayItem(CreateNetworkOptionsPanel));
            return ShowSettingsInformationOverlay(spec, resetAction: ResetNetworkOptionsAndReopen);
        }

        private InformationOverlaySurface ShowManagePlayersOverlay()
        {
            InformationOverlaySpec spec = new("Manage Players")
            {
                PanelWidthRatio = 0.74,
                UseLinearButtonNavigation = true
            };

            spec.Add(new InformationTextOverlayItem("Use this host-only panel to invite replacements, kick a connection from a player slot, or permanently remove a player from the game.")
            {
                FontSize = 18.0,
                LineHeight = 24.0,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
            });
            spec.Add(new InformationVisualOverlayItem(CreateManagePlayersPanel));
            return ShowSettingsInformationOverlay(spec);
        }

        private InformationOverlaySurface ShowSettingsInformationOverlay(
            InformationOverlaySpec spec,
            Action? beforeReturn = null,
            Action? resetAction = null)
        {
            _activeSettingsResetAction = resetAction;
            return ShowInformationOverlay(spec, reason =>
            {
                beforeReturn?.Invoke();
                _activeSettingsResetAction = null;
                if (reason is UiOverlayCloseReason.EscapeKey or UiOverlayCloseReason.CloseButton)
                {
                    ShowSettingsOverlay();
                }
            });
        }

        private FrameworkElement CreateResetSettingsButton(string text, Action onReset)
        {
            GameButton button = CreateSettingsTextButton(
                $"{text} ({KeyBindingCatalog.FormatBinding(KeyBindingCatalog.GetDefaultBinding(GameKeyBindingAction.ResetSettings))})",
                430.0,
                SettingsOptionButtonHeight,
                21.0);
            button.Clicked += _ => onReset();
            FrameworkElement visual = button.Visual;
            visual.HorizontalAlignment = HorizontalAlignment.Center;
            return visual;
        }

        private void ResetGameOptionsAndReopen()
        {
            AppSettings defaults = new();
            _appSettings.KeyboardSelectionNavigationEnabled = defaults.KeyboardSelectionNavigationEnabled;
            _appSettings.HudVisible = defaults.HudVisible;
            _appSettings.EventLogHudVisible = defaults.EventLogHudVisible;
            _appSettings.CameraPanPixelsPerTick = defaults.CameraPanPixelsPerTick;
            _appSettings.CameraFastPanMultiplier = defaults.CameraFastPanMultiplier;
            _appSettings.KeyboardZoomFactor = defaults.KeyboardZoomFactor;
            _appSettings.KeyboardFastZoomFactor = defaults.KeyboardFastZoomFactor;
            _appSettings.MouseWheelZoomFactor = defaults.MouseWheelZoomFactor;
            _appSettings.MouseWheelStepsPerTick = defaults.MouseWheelStepsPerTick;
            _appSettings.BoardFocusZoomMultiplier = defaults.BoardFocusZoomMultiplier;
            _appSettings.DetailFocusZoom = defaults.DetailFocusZoom;
            _appSettings.BoardFocusBottomInset = defaults.BoardFocusBottomInset;
            _appSettings.AutorollStepDelayMs = defaults.AutorollStepDelayMs;
            _appSettings.AutorollAddNewRolls = defaults.AutorollAddNewRolls;
            _appSettings.AutorollBuyProperties = defaults.AutorollBuyProperties;
            _appSettings.AutorollLeaveProperties = defaults.AutorollLeaveProperties;
            _appSettings.AutorollHandleCards = defaults.AutorollHandleCards;
            _appSettings.AutorollBonusEffectRolls = defaults.AutorollBonusEffectRolls;
            _appSettings.DefaultTokenAdvanceSpeedPixelsPerSecond = defaults.DefaultTokenAdvanceSpeedPixelsPerSecond;
            _appSettings.AutorollTokenAdvanceSpeedPixelsPerSecond = defaults.AutorollTokenAdvanceSpeedPixelsPerSecond;
            _appSettings.DiceRollAnimationSpeedMultiplier = defaults.DiceRollAnimationSpeedMultiplier;
            KeyboardSelectionNavigationEnabled = _appSettings.KeyboardSelectionNavigationEnabled;
            _eventLogHudHidden = !_appSettings.EventLogHudVisible;
            RefreshHudVisibility();
            AppSettingsStore.Save(_appSettings);
            ReopenSettingsOverlay(ShowGameOptionsOverlay);
        }

        private void ResetVideoOptionsAndReopen()
        {
            AppSettings defaults = new();
            bool themeChanged = _appSettings.VisualTheme != defaults.VisualTheme;
            _appSettings.DiceRollAnimationsEnabled = defaults.DiceRollAnimationsEnabled;
            _appSettings.TokenMovementAnimationsEnabled = defaults.TokenMovementAnimationsEnabled;
            _appSettings.ShowMultiplayerCursors = defaults.ShowMultiplayerCursors;
            _appSettings.ShowMultiplayerCursorNames = defaults.ShowMultiplayerCursorNames;
            _appSettings.RemoteCursorScale = defaults.RemoteCursorScale;
            _appSettings.VisualTheme = defaults.VisualTheme;
            _appSettings.UIScale = defaults.UIScale;
            RefreshScreenHud();
            RefreshRemoteCursors();
            AppSettingsStore.Save(_appSettings);
            if (themeChanged && VisualThemeChangedRequested != null)
            {
                VisualThemeChangedRequested.Invoke();
            }
            else
            {
                ReopenSettingsOverlay(ShowVideoOptionsOverlay);
            }
        }

        private void ResetControlsAndReopen()
        {
            CancelPendingRebind();
            _appSettings.KeyBindings.Clear();
            _appSettings.EnsureDefaults();
            AppSettingsStore.Save(_appSettings);
            ReopenSettingsOverlay(ShowControlsOverlay);
        }

        private void ResetNetworkOptionsAndReopen()
        {
            AppSettings defaults = new();
            _appSettings.OnlineServerMode = defaults.OnlineServerMode;
            _appSettings.OnlineCustomServerUrl = defaults.OnlineCustomServerUrl;
            _appSettings.OnlineHostPublicServerUrl = defaults.OnlineHostPublicServerUrl;
            _appSettings.OnlineJoinServerUrl = defaults.OnlineJoinServerUrl;
            AppSettingsStore.Save(_appSettings);
            ReopenSettingsOverlay(ShowNetworkOptionsOverlay);
        }

        private void ReopenSettingsOverlay(Func<InformationOverlaySurface> showOverlay)
        {
            TryCloseActiveUiOverlay(UiOverlayCloseReason.Programmatic);
            showOverlay();
        }

        private FrameworkElement CreateGameOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateToggleOptionRow(
                "Keyboard selection navigation",
                () => _appSettings.KeyboardSelectionNavigationEnabled,
                value =>
                {
                    _appSettings.KeyboardSelectionNavigationEnabled = value;
                    KeyboardSelectionNavigationEnabled = value;
                }));

            panel.Children.Add(CreateToggleOptionRow(
                "Show HUD",
                $"Shows the permanent in-game HUD and local cursor. {KeyBindingCatalog.FormatBinding(_appSettings.GetBinding(GameKeyBindingAction.ToggleHud))} toggles this during a game.",
                () => _appSettings.HudVisible,
                value =>
                {
                    _appSettings.HudVisible = value;
                    RefreshHudVisibility();
                }));

            panel.Children.Add(CreateToggleOptionRow(
                "Show HUD event log",
                () => _appSettings.EventLogHudVisible,
                value =>
                {
                    _appSettings.EventLogHudVisible = value;
                    _eventLogHudHidden = !value;
                    RefreshScreenHud();
                }));

            if (CanUseAutosave)
            {
                panel.Children.Add(CreateToggleOptionRow(
                    "Autosave after turn",
                    "Requires the game to be saved to a slot first. If no slot exists yet, use Save As before relying on autosave.",
                    () => _appSettings.AutosaveAfterTurn,
                    value => _appSettings.AutosaveAfterTurn = value));
            }

            return panel;
        }

        private FrameworkElement CreateCameraOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateSliderOptionRow(
                "Arrow-key pan speed",
                "Pixels moved per camera tick before the fast modifier.",
                () => _appSettings.CameraPanPixelsPerTick,
                value => _appSettings.CameraPanPixelsPerTick = value,
                1.0,
                80.0,
                1.0,
                "0"));
            panel.Children.Add(CreateSliderOptionRow(
                "Fast pan multiplier",
                "Multiplier applied while the fast modifier is held.",
                () => _appSettings.CameraFastPanMultiplier,
                value => _appSettings.CameraFastPanMultiplier = value,
                1.0,
                10.0,
                0.25,
                "0.##x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Keyboard zoom step",
                "Zoom factor applied each tick while zoom-in or zoom-out is held.",
                () => _appSettings.KeyboardZoomFactor,
                value => _appSettings.KeyboardZoomFactor = value,
                1.01,
                1.30,
                0.01,
                "0.00x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Fast keyboard zoom step",
                "Zoom factor applied while the fast modifier is held.",
                () => _appSettings.KeyboardFastZoomFactor,
                value => _appSettings.KeyboardFastZoomFactor = value,
                1.01,
                1.60,
                0.01,
                "0.00x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Mouse-wheel zoom step",
                "Zoom factor per wheel notch.",
                () => _appSettings.MouseWheelZoomFactor,
                value => _appSettings.MouseWheelZoomFactor = value,
                1.01,
                1.50,
                0.01,
                "0.00x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Mouse-wheel smoothing",
                "Maximum wheel notches consumed per camera tick.",
                () => _appSettings.MouseWheelStepsPerTick,
                value => _appSettings.MouseWheelStepsPerTick = value,
                0.05,
                2.0,
                0.05,
                "0.00"));
            panel.Children.Add(CreateSliderOptionRow(
                "Board auto zoom",
                "Multiplier applied when automatically fitting a board to the screen.",
                () => _appSettings.BoardFocusZoomMultiplier,
                value => _appSettings.BoardFocusZoomMultiplier = value,
                0.60,
                1.60,
                0.05,
                "0.00x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Token/property auto zoom",
                "Zoom level used when automatically focusing a token or property.",
                () => _appSettings.DetailFocusZoom,
                value => _appSettings.DetailFocusZoom = value,
                1.0,
                6.0,
                0.1,
                "0.0x"));
            panel.Children.Add(CreateSliderOptionRow(
                "Board focus HUD inset",
                "Extra bottom space reserved when focusing a full board.",
                () => _appSettings.BoardFocusBottomInset,
                value => _appSettings.BoardFocusBottomInset = value,
                0.0,
                420.0,
                5.0,
                "$0 px"));
            return panel;
        }

        private FrameworkElement CreateAnimationOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateSliderOptionRow(
                "Autoroll delay",
                "Pause between autoroll camera focus, token rolls, and post-roll steps.",
                () => _appSettings.AutorollStepDelayMs,
                value => _appSettings.AutorollStepDelayMs = value,
                100.0,
                2500.0,
                25.0,
                "0 ms"));
            panel.Children.Add(CreateSliderOptionRow(
                "Default token speed",
                "Token movement speed used by normal rolls and card-driven advances.",
                () => _appSettings.DefaultTokenAdvanceSpeedPixelsPerSecond,
                value => _appSettings.DefaultTokenAdvanceSpeedPixelsPerSecond = value,
                150.0,
                2000.0,
                25.0,
                "0 px/s"));
            panel.Children.Add(CreateSliderOptionRow(
                "Autoroll token speed",
                "Token movement speed used while autorolling.",
                () => _appSettings.AutorollTokenAdvanceSpeedPixelsPerSecond,
                value => _appSettings.AutorollTokenAdvanceSpeedPixelsPerSecond = value,
                150.0,
                2000.0,
                25.0,
                "0 px/s"));
            panel.Children.Add(CreateSliderOptionRow(
                "Dice animation speed",
                "Multiplier for the dice rolling animation duration and face-change pacing.",
                () => _appSettings.DiceRollAnimationSpeedMultiplier,
                value => _appSettings.DiceRollAnimationSpeedMultiplier = value,
                0.25,
                3.0,
                0.05,
                "0.00x"));
            return panel;
        }

        private FrameworkElement CreateAutorollOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateToggleOptionRow("Automatically Add New Rolls", "Keep rolling newly active tokens until none can roll.",
                () => _appSettings.AutorollAddNewRolls, value => _appSettings.AutorollAddNewRolls = value));
            panel.Children.Add(CreateToggleOptionRow("Automatically Buy Properties", "Buy unowned properties when you can afford them.",
                () => _appSettings.AutorollBuyProperties, value => _appSettings.AutorollBuyProperties = value));
            panel.Children.Add(CreateToggleOptionRow("Automatically Leave Properties", "Leave unowned properties if not bought. Force Auctions still applies.",
                () => _appSettings.AutorollLeaveProperties, value => _appSettings.AutorollLeaveProperties = value));
            panel.Children.Add(CreateToggleOptionRow("Automatically Handle Cards", "Skip drawn-card popups unless a choice is required.",
                () => _appSettings.AutorollHandleCards, value => _appSettings.AutorollHandleCards = value));
            panel.Children.Add(CreateToggleOptionRow("Autoroll Bonus Effect Rolls", "Roll dice for bonus effects without opening the roll screen.",
                () => _appSettings.AutorollBonusEffectRolls, value => _appSettings.AutorollBonusEffectRolls = value));
            return panel;
        }

        private FrameworkElement CreateVideoOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateToggleOptionRow(
                "Dice roll animations",
                () => _appSettings.DiceRollAnimationsEnabled,
                value => _appSettings.DiceRollAnimationsEnabled = value));

            panel.Children.Add(CreateToggleOptionRow(
                "Token movement animations",
                () => _appSettings.TokenMovementAnimationsEnabled,
                value => _appSettings.TokenMovementAnimationsEnabled = value));

            panel.Children.Add(CreateSliderOptionRow(
                "UI scale",
                "Scales HUD controls, card popups, and information overlays.",
                () => _appSettings.UIScale,
                value =>
                {
                    _appSettings.UIScale = value;
                    RefreshScreenHud();
                    RefreshActiveInformationOverlayScale();
                },
                0.60,
                1.60,
                0.05,
                "0.00x"));

            panel.Children.Add(CreateButtonOptionRow(
                "Fullscreen",
                "Toggles fullscreen mode. This is the same action as F11.",
                "Toggle",
                () => FullScreenToggleRequested?.Invoke()));

            if (IsMultiplayerEnabled)
            {
                panel.Children.Add(CreateToggleOptionRow(
                    "Show player cursors",
                    () => _appSettings.ShowMultiplayerCursors,
                    value =>
                    {
                        _appSettings.ShowMultiplayerCursors = value;
                        RefreshRemoteCursors();
                    }));

                panel.Children.Add(CreateToggleOptionRow(
                    "Show cursor names",
                    () => _appSettings.ShowMultiplayerCursorNames,
                    value =>
                    {
                        _appSettings.ShowMultiplayerCursorNames = value;
                        RefreshRemoteCursors();
                    }));

                panel.Children.Add(CreateSliderOptionRow(
                    "Remote cursor scale",
                    "Scales other players' cursor icons and name labels.",
                    () => _appSettings.RemoteCursorScale,
                    value =>
                    {
                        _appSettings.RemoteCursorScale = value;
                        RefreshRemoteCursors();
                    },
                    0.40,
                    1.40,
                    0.05,
                    "0.00x"));
            }

            return panel;
        }

        private FrameworkElement CreateThemeOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateThemeOptionRow());
            return panel;
        }

        private FrameworkElement CreateNetworkOptionsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateNetworkModeOptionRow());
            panel.Children.Add(CreateNetworkServerUrlOptionRow());
            return panel;
        }

        private FrameworkElement CreateManagePlayersPanel()
        {
            OnlinePlayerManagementSnapshot snapshot = OnlinePlayerManagementSnapshotRequested?.Invoke()
                ?? new OnlinePlayerManagementSnapshot();
            StackPanel panel = CreateOptionStackPanel();
            panel.Children.Add(CreateManagePlayersRoomCodeRow(snapshot.RoomCode));

            foreach (OnlinePlayerManagementEntry entry in snapshot.Players)
            {
                panel.Children.Add(CreateManagePlayerRow(entry));
            }

            return panel;
        }

        private FrameworkElement CreateManagePlayersRoomCodeRow(string roomCode)
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, 20.0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120.0, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120.0, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120.0, GridUnitType.Pixel) });

            string displayCode = string.IsNullOrWhiteSpace(roomCode)
                ? "No active room code"
                : _managePlayersRoomCodeVisible ? roomCode : new string('*', roomCode.Length);
            StackPanel labelStack = new()
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
            };
            labelStack.Children.Add(CreateSettingsOptionLabel("Room Code", 24.0, FontWeights.SemiBold));
            labelStack.Children.Add(CreateSettingsOptionLabel(displayCode, 34.0, FontWeights.Bold));
            Grid.SetColumn(labelStack, 0);
            row.Children.Add(labelStack);

            GameButton newButton = CreateSettingsTextButton("New", 104.0, SettingsOptionButtonHeight, 20.0);
            newButton.IsDeactivated = string.IsNullOrWhiteSpace(roomCode) || OnlineJoinCodeNewRequested == null;
            newButton.Clicked += _ =>
            {
                string? newCode = OnlineJoinCodeNewRequested?.Invoke();
                if (!string.IsNullOrWhiteSpace(newCode))
                {
                    _managePlayersRoomCodeVisible = true;
                    ReopenSettingsOverlay(ShowManagePlayersOverlay);
                }
            };
            FrameworkElement newVisual = newButton.Visual;
            newVisual.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
            newVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(newVisual, 1);
            row.Children.Add(newVisual);

            GameButton toggleButton = CreateSettingsTextButton(_managePlayersRoomCodeVisible ? "Hide" : "Show", 104.0, SettingsOptionButtonHeight, 20.0);
            toggleButton.Clicked += _ =>
            {
                _managePlayersRoomCodeVisible = !_managePlayersRoomCodeVisible;
                ReopenSettingsOverlay(ShowManagePlayersOverlay);
            };
            FrameworkElement toggleVisual = toggleButton.Visual;
            toggleVisual.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
            toggleVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(toggleVisual, 2);
            row.Children.Add(toggleVisual);

            GameButton copyButton = CreateSettingsTextButton("Copy", 104.0, SettingsOptionButtonHeight, 20.0);
            copyButton.IsDeactivated = string.IsNullOrWhiteSpace(roomCode);
            copyButton.Clicked += _ =>
            {
                if (!string.IsNullOrWhiteSpace(roomCode))
                {
                    Clipboard.SetText(roomCode);
                }
            };
            FrameworkElement copyVisual = copyButton.Visual;
            copyVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(copyVisual, 3);
            row.Children.Add(copyVisual);
            return row;
        }

        private FrameworkElement CreateManagePlayerRow(OnlinePlayerManagementEntry entry)
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = 70.0,
                Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(54.0, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128.0, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(128.0, GridUnitType.Pixel) });

            Ellipse colorDot = new()
            {
                Width = 38.0,
                Height = 38.0,
                Fill = GetPlayerPaletteBrushes(entry.ColorIndex)[1],
                Stroke = LogoWhite[1],
                StrokeThickness = 2.0,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(colorDot, 0);
            row.Children.Add(colorDot);

            StackPanel textStack = new()
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
            };
            textStack.Children.Add(CreateSettingsOptionLabel(entry.Name, 24.0, FontWeights.SemiBold));
            TextBlock status = CreateSettingsOptionLabel(GetManagePlayerStatus(entry), 15.0, FontWeights.Normal);
            status.Opacity = 0.82;
            textStack.Children.Add(status);
            Grid.SetColumn(textStack, 1);
            row.Children.Add(textStack);

            if (!entry.IsHost && entry.IsConnected)
            {
                GameButton kickButton = CreateSettingsTextButton("Kick", 112.0, SettingsOptionButtonHeight, 20.0);
                kickButton.IsDeactivated = entry.IsDeleted;
                kickButton.Clicked += _ =>
                {
                    OnlinePlayerKickRequested?.Invoke(entry.PlayerId);
                    ReopenSettingsOverlay(ShowManagePlayersOverlay);
                };
                FrameworkElement kickVisual = kickButton.Visual;
                kickVisual.HorizontalAlignment = HorizontalAlignment.Right;
                kickVisual.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
                Grid.SetColumn(kickVisual, 2);
                row.Children.Add(kickVisual);
            }

            GameButton deleteButton = CreateSettingsTextButton("Delete", 112.0, SettingsOptionButtonHeight, 18.0);
            deleteButton.IsDeactivated = entry.IsHost || entry.IsLocalHost || entry.IsDeleted;
            deleteButton.Clicked += _ =>
            {
                OnlinePlayerDeleteRequested?.Invoke(entry.PlayerId);
                ReopenSettingsOverlay(ShowManagePlayersOverlay);
            };
            FrameworkElement deleteVisual = deleteButton.Visual;
            deleteVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(deleteVisual, 3);
            row.Children.Add(deleteVisual);
            return row;
        }

        private Brush[] GetPlayerPaletteBrushes(byte colorIndex)
        {
            return colorIndex switch
            {
                0 => PlayerRed,
                1 => PlayerOrange,
                2 => PlayerYellow,
                3 => PlayerGreen,
                4 => PlayerCyan,
                5 => PlayerBlue,
                6 => PlayerPurple,
                7 => PlayerMagenta,
                _ => BankruptcyGray
            };
        }

        private static string GetManagePlayerStatus(OnlinePlayerManagementEntry entry)
        {
            if (entry.IsLocalHost)
            {
                return "Host";
            }

            if (entry.IsDeleted)
            {
                return entry.IsConnected ? "Removed, watching" : "Removed";
            }

            if (!entry.IsConnected)
            {
                return "Available";
            }

            return entry.IsConnected ? "Connected" : "Disconnected";
        }

        private FrameworkElement CreateThemeOptionRow()
        {
            Grid row = CreateSettingsOptionRowGrid();
            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(
                "Visual theme",
                "Changes only the color palette. The red-green-safe theme keeps the same style while improving contrast for common red-green colorblindness.");
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            ComboBox comboBox = CreateThemeComboBox();
            comboBox.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(comboBox, 1);
            row.Children.Add(comboBox);
            return row;
        }

        private FrameworkElement CreateNetworkModeOptionRow()
        {
            Grid row = CreateSettingsOptionRowGrid();
            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(
                "Online server mode",
                $"Default: Public Server ({MultiplayerServerUrl.DefaultPublicServerUrl}). Switch to LAN / Local for same-network testing.");
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            ComboBox comboBox = CreateSettingsComboBox(260.0);
            AddNetworkModeComboBoxItem(comboBox, OnlineServerMode.PublicServer, "Public Server");
            AddNetworkModeComboBoxItem(comboBox, OnlineServerMode.LanLocal, "LAN / Local");
            AddNetworkModeComboBoxItem(comboBox, OnlineServerMode.CustomServer, "Custom Server");
            comboBox.SelectedIndex = _appSettings.OnlineServerMode switch
            {
                OnlineServerMode.PublicServer => 0,
                OnlineServerMode.LanLocal => 1,
                OnlineServerMode.CustomServer => 2,
                _ => 0
            };
            comboBox.SelectionChanged += (_, _) =>
            {
                if (comboBox.SelectedItem is ComboBoxItem item && item.Tag is OnlineServerMode mode)
                {
                    _appSettings.OnlineServerMode = mode;
                    AppSettingsStore.Save(_appSettings);
                }
            };

            comboBox.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(comboBox, 1);
            row.Children.Add(comboBox);
            return row;
        }

        private FrameworkElement CreateNetworkServerUrlOptionRow()
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(420.0, GridUnitType.Pixel) });

            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(
                "Custom server URL",
                "Only used when Online server mode is Custom Server. The app will append /multiplayer automatically.");
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            TextBox textBox = new()
            {
                Text = _appSettings.OnlineCustomServerUrl,
                Width = 400.0,
                Height = SettingsOptionButtonHeight,
                MaxLength = 256,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 18.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = BorderBlack,
                Background = CardWhite[1],
                BorderBrush = LogoWhite[1],
                BorderThickness = new Thickness(SettingsMenuBorderThickness),
                Padding = new Thickness(12.0, 0.0, 8.0, 0.0),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            textBox.LostKeyboardFocus += (_, _) => SaveCustomServerUrl(textBox.Text);
            textBox.KeyDown += (_, e) =>
            {
                if (e.Key is Key.Enter or Key.Return or Key.Tab or Key.Escape)
                {
                    SaveCustomServerUrl(textBox.Text);
                    Keyboard.ClearFocus();
                    e.Handled = true;
                }
            };
            Grid.SetColumn(textBox, 1);
            row.Children.Add(textBox);
            return row;
        }

        private ComboBox CreateThemeComboBox()
        {
            ComboBox comboBox = CreateSettingsComboBox(230.0);

            AddThemeComboBoxItem(comboBox, GameVisualThemeKind.Classic);
            AddThemeComboBoxItem(comboBox, GameVisualThemeKind.RedGreenColorblind);
            AddThemeComboBoxItem(comboBox, GameVisualThemeKind.Light);
            comboBox.SelectedIndex = GetThemeComboBoxIndex(_appSettings.VisualTheme);
            comboBox.SelectionChanged += (_, _) =>
            {
                if (comboBox.SelectedItem is ComboBoxItem item && item.Tag is GameVisualThemeKind themeKind)
                {
                    ApplyVisualTheme(themeKind);
                }
            };

            return comboBox;
        }

        private ComboBox CreateSettingsComboBox(double width)
        {
            return new ComboBox
            {
                Width = width,
                Height = SettingsOptionButtonHeight,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 20.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = BorderBlack,
                Background = CardWhite[1],
                BorderBrush = LogoWhite[1],
                BorderThickness = new Thickness(SettingsMenuBorderThickness),
                Padding = new Thickness(12.0, 0.0, 8.0, 0.0),
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
        }

        private void SaveCustomServerUrl(string value)
        {
            _appSettings.OnlineCustomServerUrl = MultiplayerServerUrl.NormalizeOrEmpty(value);
            AppSettingsStore.Save(_appSettings);
        }

        private static void AddThemeComboBoxItem(ComboBox comboBox, GameVisualThemeKind themeKind)
        {
            comboBox.Items.Add(new ComboBoxItem
            {
                Content = GetThemeDisplayName(themeKind),
                Tag = themeKind,
            });
        }

        private static void AddNetworkModeComboBoxItem(ComboBox comboBox, OnlineServerMode mode, string label)
        {
            comboBox.Items.Add(new ComboBoxItem
            {
                Content = label,
                Tag = mode
            });
        }

        private static int GetThemeComboBoxIndex(GameVisualThemeKind themeKind)
        {
            return themeKind switch
            {
                GameVisualThemeKind.Classic => 0,
                GameVisualThemeKind.RedGreenColorblind => 1,
                GameVisualThemeKind.Light => 2,
                _ => 0,
            };
        }

        private FrameworkElement CreateControlsPanel()
        {
            StackPanel panel = CreateOptionStackPanel();
            foreach (KeyBindingDefinition definition in KeyBindingCatalog.Definitions)
            {
                panel.Children.Add(CreateKeyBindingOptionRow(definition));
            }

            return panel;
        }

        private StackPanel CreateOptionStackPanel()
        {
            return new StackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
        }

        private FrameworkElement CreateToggleOptionRow(string label, Func<bool> getter, Action<bool> setter)
        {
            return CreateToggleOptionRow(label, null, getter, setter);
        }

        private FrameworkElement CreateToggleOptionRow(string label, string? description, Func<bool> getter, Action<bool> setter)
        {
            Grid row = CreateSettingsOptionRowGrid();
            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(label, description);
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            GameButton button = CreateSettingsTextButton(GetToggleText(getter()), 170.0, SettingsOptionButtonHeight, SettingsOptionButtonFontSize);
            button.Clicked += _ =>
            {
                setter(!getter());
                AppSettingsStore.Save(_appSettings);
                button.SetText(0, GetToggleText(getter()));
            };

            FrameworkElement buttonVisual = button.Visual;
            buttonVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(buttonVisual, 1);
            row.Children.Add(buttonVisual);
            return row;
        }

        private FrameworkElement CreateButtonOptionRow(string label, string? description, string buttonText, Action onClick)
        {
            Grid row = CreateSettingsOptionRowGrid();
            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(label, description);
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            GameButton button = CreateSettingsTextButton(buttonText, 170.0, SettingsOptionButtonHeight, SettingsOptionButtonFontSize);
            button.Clicked += _ => onClick();

            FrameworkElement buttonVisual = button.Visual;
            buttonVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(buttonVisual, 1);
            row.Children.Add(buttonVisual);
            return row;
        }

        private FrameworkElement CreateKeyBindingOptionRow(KeyBindingDefinition definition)
        {
            Grid row = CreateSettingsOptionRowGrid();
            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(definition.Label, definition.Description);
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            GameButton button = CreateSettingsTextButton(
                KeyBindingCatalog.FormatBinding(_appSettings.GetBinding(definition.Action)),
                210.0,
                SettingsOptionButtonHeight,
                20.0);
            button.IsDeactivated = !definition.IsRebindable;
            button.Clicked += _ =>
            {
                if (!definition.IsRebindable)
                {
                    return;
                }

                BeginPendingRebind(definition, button);
            };

            FrameworkElement buttonVisual = button.Visual;
            buttonVisual.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(buttonVisual, 1);
            row.Children.Add(buttonVisual);
            return row;
        }

        private Grid CreateSettingsOptionRowGrid()
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230.0, GridUnitType.Pixel) });
            return row;
        }

        private FrameworkElement CreateSettingsOptionLabelBlock(string title, string? description)
        {
            StackPanel stack = new()
            {
                Orientation = Orientation.Vertical,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0.0, 0.0, 18.0, 0.0)
            };

            stack.Children.Add(CreateSettingsOptionLabel(title, 24.0, FontWeights.SemiBold));
            if (!string.IsNullOrWhiteSpace(description))
            {
                TextBlock detail = CreateSettingsOptionLabel(description, 15.0, FontWeights.Normal);
                detail.Opacity = 0.82;
                detail.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
                stack.Children.Add(detail);
            }

            return stack;
        }

        private TextBlock CreateSettingsOptionLabel(string text, double fontSize, FontWeight fontWeight)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = fontSize,
                FontWeight = fontWeight,
                Foreground = LogoWhite[2],
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0.0)
            };
        }

        private FrameworkElement CreateSliderOptionRow(
            string label,
            string description,
            Func<double> getter,
            Action<double> setter,
            double minimum,
            double maximum,
            double tickFrequency,
            string valueFormat)
        {
            Grid row = new()
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = SettingsSliderRowHeight,
                Margin = new Thickness(0.0, 0.0, 0.0, 16.0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330.0, GridUnitType.Pixel) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(116.0, GridUnitType.Pixel) });

            FrameworkElement labelVisual = CreateSettingsOptionLabelBlock(label, description);
            Grid.SetColumn(labelVisual, 0);
            row.Children.Add(labelVisual);

            Slider slider = new()
            {
                Minimum = minimum,
                Maximum = maximum,
                TickFrequency = tickFrequency,
                IsSnapToTickEnabled = true,
                Value = Math.Clamp(getter(), minimum, maximum),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8.0, 0.0, 14.0, 0.0)
            };
            Grid.SetColumn(slider, 1);
            row.Children.Add(slider);

            TextBlock valueText = CreateSettingsOptionLabel(FormatSliderValue(slider.Value, valueFormat), 20.0, FontWeights.SemiBold);
            valueText.TextAlignment = TextAlignment.Right;
            valueText.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(valueText, 2);
            row.Children.Add(valueText);

            slider.ValueChanged += (_, e) =>
            {
                double value = Math.Round(e.NewValue / tickFrequency) * tickFrequency;
                value = Math.Clamp(value, minimum, maximum);
                setter(value);
                valueText.Text = FormatSliderValue(value, valueFormat);
                AppSettingsStore.Save(_appSettings);
            };

            return row;
        }

        private static string FormatSliderValue(double value, string format)
        {
            if (format.Contains('$', StringComparison.Ordinal))
            {
                return format.Replace("$0", value.ToString("0"));
            }

            return value.ToString(format);
        }

        private static string GetToggleText(bool isOn)
        {
            return isOn ? "[x] On" : "[ ] Off";
        }

        private void ApplyVisualTheme(GameVisualThemeKind themeKind)
        {
            if (_appSettings.VisualTheme == themeKind)
            {
                return;
            }

            _appSettings.VisualTheme = themeKind;
            AppSettingsStore.Save(_appSettings);
            if (VisualThemeChangedRequested != null)
            {
                VisualThemeChangedRequested.Invoke();
            }
            else
            {
                ReopenSettingsOverlay(ShowVideoOptionsOverlay);
            }
        }

        private static string GetThemeDisplayName(GameVisualThemeKind themeKind)
        {
            return themeKind switch
            {
                GameVisualThemeKind.Classic => "Classic",
                GameVisualThemeKind.RedGreenColorblind => "Red-Green Safe",
                GameVisualThemeKind.Light => "Light",
                _ => "Classic"
            };
        }

        private GameButton CreateSettingsTextButton(string text, double width, double height, double fontSize)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                RadiusX = SettingsMenuCornerRadius,
                RadiusY = SettingsMenuCornerRadius,
                Stroke = LogoWhite[1],
                StrokeThickness = SettingsMenuBorderThickness,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.Normal,
                Foreground = LogoWhite[2],
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(label, text, width, height, fontSize, 12.0, 18.0, 8.0);

            return new GameButton(shape, CreateSettingsButtonBrushes(), [label]);
        }

        private GameButton CreateOverlayActionButton(string text, Brush[] brushes, double width, double height, double fontSize)
        {
            Rectangle shape = new()
            {
                Width = width,
                Height = height,
                RadiusX = height / 2.0,
                RadiusY = height / 2.0,
                Stroke = BorderBlack,
                StrokeThickness = 3.0,
                SnapsToDevicePixels = true
            };

            TextBlock label = new()
            {
                FontFamily = new FontFamily("Segoe UI"),
                FontWeight = FontWeights.SemiBold,
                Foreground = BorderBlack,
                IsHitTestVisible = false
            };
            GameVisualDrawingHelpers.FitTextToBox(label, text, width, height, fontSize, 12.0, 14.0, 8.0);

            GameButton button = new(shape, brushes, [label]);
            return button;
        }

        private bool HasPlayableState()
        {
            return _state.NPlayers > 0 && _state.Timelines.Count > 0;
        }

        private static Brush[] CreateSettingsButtonBrushes()
        {
            Brush[] brushes = AppSettingsStore.Current.VisualTheme == GameVisualThemeKind.Light
                ?
                [
                    new SolidColorBrush(Color.FromArgb(215, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)),
                    new SolidColorBrush(Color.FromArgb(195, 255, 255, 255))
                ]
                :
                [
                    new SolidColorBrush(Color.FromArgb(205, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(155, 0, 0, 0)),
                    new SolidColorBrush(Color.FromArgb(188, 0, 0, 0))
                ];

            foreach (Brush brush in brushes)
            {
                brush.Freeze();
            }

            return brushes;
        }

        private void BeginPendingRebind(KeyBindingDefinition definition, GameButton button)
        {
            if (_pendingRebindButton != null && _pendingRebindDefinition != null)
            {
                _pendingRebindButton.SetText(0, KeyBindingCatalog.FormatBinding(_appSettings.GetBinding(_pendingRebindDefinition.Action)));
            }

            _pendingRebindDefinition = definition;
            _pendingRebindButton = button;
            button.SetText(0, definition.AllowMouse ? "Press input" : "Press key");
        }

        private void CommitPendingRebind(GameInputBinding binding)
        {
            if (_pendingRebindDefinition == null || _pendingRebindButton == null)
            {
                return;
            }

            _appSettings.SetBinding(_pendingRebindDefinition.Action, binding);
            AppSettingsStore.Save(_appSettings);
            _pendingRebindButton.SetText(0, KeyBindingCatalog.FormatBinding(binding));
            _pendingRebindDefinition = null;
            _pendingRebindButton = null;
        }

        private void CancelPendingRebind()
        {
            if (_pendingRebindDefinition != null && _pendingRebindButton != null)
            {
                _pendingRebindButton.SetText(0, KeyBindingCatalog.FormatBinding(_appSettings.GetBinding(_pendingRebindDefinition.Action)));
            }

            _pendingRebindDefinition = null;
            _pendingRebindButton = null;
        }

        private static bool IsModifierOnlyKey(Key key)
        {
            return key is Key.LeftShift or Key.RightShift
                or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftAlt or Key.RightAlt
                or Key.LWin or Key.RWin;
        }

        private static ModifierKeys NormalizeBindingModifiers(ModifierKeys modifiers)
        {
            return modifiers & (ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt);
        }

        private static bool IsSettingsResetGesture(Key key, ModifierKeys modifiers)
        {
            GameInputBinding binding = KeyBindingCatalog.GetDefaultBinding(GameKeyBindingAction.ResetSettings);
            return binding.Kind == GameInputBindingKind.Key
                && key == binding.Key
                && NormalizeBindingModifiers(modifiers) == NormalizeBindingModifiers(binding.Modifiers);
        }

        private static bool IsCloseGameGesture(Key key, ModifierKeys modifiers)
        {
            GameInputBinding binding = KeyBindingCatalog.GetDefaultBinding(GameKeyBindingAction.CloseGame);
            return binding.Kind == GameInputBindingKind.Key
                && key == binding.Key
                && NormalizeBindingModifiers(modifiers) == NormalizeBindingModifiers(binding.Modifiers);
        }

        private sealed class SettingsMenuPresenter : IDisposable
        {
            private readonly GameVisuals _owner;
            private readonly List<GameButton> _buttons = [];
            private UiOverlay? _overlay;
            private Grid? _root;
            private StackPanel? _buttonStack;
            private SizeChangedEventHandler? _sizeChangedHandler;
            private bool _disposed;

            public SettingsMenuPresenter(GameVisuals owner)
            {
                _owner = owner;
            }

            public UiOverlay Show()
            {
                _overlay = _owner.ShowUiOverlay(reason =>
                {
                    if (ReferenceEquals(_owner._activeSettingsMenuPresenter, this))
                    {
                        _owner._activeSettingsMenuPresenter = null;
                    }

                    Dispose();
                }, allowUserClose: true);

                _root = new Grid
                {
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                    Background = Brushes.Transparent
                };

                _buttonStack = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    LayoutTransform = new ScaleTransform(_owner.CurrentUIScale, _owner.CurrentUIScale)
                };

                _root.Children.Add(_buttonStack);
                _overlay.Children.Add(_root);

                _sizeChangedHandler = (_, _) => UpdateRootSize();
                _overlay.SizeChanged += _sizeChangedHandler;
                UpdateRootSize();
                Rebuild();
                return _overlay;
            }

            public void Rebuild()
            {
                if (_disposed || _buttonStack == null)
                {
                    return;
                }

                ClearButtons();
                _buttonStack.Children.Clear();

                AddButton("Game Options", () => _owner.ShowGameOptionsOverlay());
                AddButton("Video Options", () => _owner.ShowVideoOptionsOverlay());
                AddButton("Controls", () => _owner.ShowControlsOverlay());
                bool hasPlayableState = _owner.HasPlayableState();
                if (!hasPlayableState)
                {
                    AddButton("Network Options", () => _owner.ShowNetworkOptionsOverlay());
                }

                if (hasPlayableState && _owner.IsMultiplayerHost)
                {
                    AddButton("Manage Players", () => _owner.ShowManagePlayersOverlay());
                }

                if (hasPlayableState && _owner.CanSaveOrLoad)
                {
                    AddButton("Save Game", () => _owner.SaveGameRequested?.Invoke());
                    AddButton("Save As", () => _owner.SaveAsRequested?.Invoke());
                }
                else if (hasPlayableState && _owner.IsMultiplayerGuest)
                {
                    AddButton("Synchronize with Host", () => _owner.SynchronizeWithHostRequested?.Invoke());
                }
                AddButton("Quit to Main Menu", () => _owner.QuitToMenuRequested?.Invoke());
                AddButton("Quit to Desktop", () => _owner.QuitToDesktopRequested?.Invoke());

                if (_owner._cheatsUnlocked || (_owner.IsMultiplayerEnabled && _owner.CanOpenCheatMenu()))
                {
                    AddButton("Cheats", () => _owner.ShowCheatOverlay(), isDeactivated: !_owner.HasPlayableState());
                }

                UpdateRootSize();
            }

            public bool TryHandleSelectionKey(Key key)
            {
                if (_disposed || _buttons.Count == 0)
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

                int currentIndex = _buttons.IndexOf(_owner.SelectedButton!);
                int nextIndex = currentIndex < 0
                    ? (direction > 0 ? 0 : _buttons.Count - 1)
                    : currentIndex;

                for (int i = 0; i < _buttons.Count; ++i)
                {
                    if (currentIndex >= 0)
                    {
                        nextIndex = (nextIndex + direction + _buttons.Count) % _buttons.Count;
                    }

                    GameButton candidate = _buttons[nextIndex];
                    if (!candidate.IsDeactivated)
                    {
                        _owner.SetSelectedButton(candidate);
                        return true;
                    }

                    if (currentIndex < 0)
                    {
                        nextIndex = (nextIndex + direction + _buttons.Count) % _buttons.Count;
                    }
                }

                return false;
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (_overlay != null && _sizeChangedHandler != null)
                {
                    _overlay.SizeChanged -= _sizeChangedHandler;
                    _sizeChangedHandler = null;
                }

                ClearButtons();
                if (_buttonStack != null)
                {
                    _buttonStack.Children.Clear();
                    _buttonStack = null;
                }

                if (_root != null && _overlay != null)
                {
                    _overlay.Children.Remove(_root);
                    _root = null;
                }
            }

            private void AddButton(string text, Action onClick, bool isDeactivated = false)
            {
                if (_buttonStack == null)
                {
                    return;
                }

                GameButton button = _owner.CreateSettingsTextButton(
                    text,
                    SettingsMenuButtonWidth,
                    SettingsMenuButtonHeight,
                    SettingsMenuButtonFontSize);
                button.IsDeactivated = isDeactivated;
                button.Clicked += _ => onClick();
                FrameworkElement visual = button.Visual;
                visual.Margin = new Thickness(0.0, 0.0, 0.0, SettingsMenuButtonGap);
                _owner.RegisterUiSelectableButton(button);
                _buttons.Add(button);
                _buttonStack.Children.Add(visual);
            }

            private void ClearButtons()
            {
                foreach (GameButton button in _buttons)
                {
                    _owner.UnregisterSelectableButton(button);
                    button.Dispose();
                }

                _buttons.Clear();
            }

            private void UpdateRootSize()
            {
                if (_overlay == null || _root == null)
                {
                    return;
                }

                _root.Width = Math.Max(0.0, _overlay.ActualWidth);
                _root.Height = Math.Max(0.0, _overlay.ActualHeight);

                if (_buttonStack?.LayoutTransform is ScaleTransform scale)
                {
                    double naturalHeight = _buttons.Count * SettingsMenuButtonHeight
                        + Math.Max(0, _buttons.Count - 1) * SettingsMenuButtonGap;
                    double availableWidth = Math.Max(1.0, _root.Width * 0.92);
                    double availableHeight = Math.Max(1.0, _root.Height * 0.92);
                    double fitScale = Math.Min(availableWidth / SettingsMenuButtonWidth, availableHeight / Math.Max(1.0, naturalHeight));
                    double effectiveScale = Math.Clamp(Math.Min(_owner.CurrentUIScale, fitScale), 0.35, 2.0);
                    scale.ScaleX = effectiveScale;
                    scale.ScaleY = effectiveScale;
                }
            }
        }
    }
}
