using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Input;

namespace Monopoly5D
{
    internal enum GameKeyBindingAction
    {
        Previous,
        Next,
        Up,
        Down,
        SelectionOut,
        SelectionIn,
        Select,
        Settings,
        Help,
        Submit,
        Trade,
        Portfolio,
        Autoroll,
        Chat,
        BoardFocus,
        CardFocus,
        ResetCamera,
        EventLog,
        TabToken,
        CameraPanUp,
        CameraPanDown,
        CameraPanLeft,
        CameraPanRight,
        CameraZoomIn,
        CameraZoomOut,
        MouseCameraPan,
        PrimaryClick,
        FastModifier,
        FullScreen,
        ToggleHud,
        ResetSettings,
        CloseGame,
        SaveGame,
        QuickCard1,
        QuickCard2,
        QuickCard3,
        QuickCard4,
        QuickCard5,
        QuickCard6,
        QuickCard7,
        QuickCard8,
        QuickCard9,
        QuickCard10
    }

    internal enum GameInputBindingKind
    {
        Key,
        MouseButton
    }

    internal readonly record struct GameInputBinding(
        GameInputBindingKind Kind,
        Key Key,
        MouseButton MouseButton,
        ModifierKeys Modifiers)
    {
        public static GameInputBinding ForKey(Key key, ModifierKeys modifiers = ModifierKeys.None)
        {
            return new GameInputBinding(GameInputBindingKind.Key, key, MouseButton.Left, modifiers);
        }

        public static GameInputBinding ForMouse(MouseButton button)
        {
            return new GameInputBinding(GameInputBindingKind.MouseButton, Key.None, button, ModifierKeys.None);
        }

        public string Serialize()
        {
            return Kind switch
            {
                GameInputBindingKind.MouseButton => $"Mouse:{MouseButton}",
                _ => $"Key:{SerializeModifiers(Modifiers)}{Key}"
            };
        }

        public static bool TryParse(string? value, out GameInputBinding binding)
        {
            binding = default;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            if (value.StartsWith("Mouse:", StringComparison.Ordinal))
            {
                string mouseName = value["Mouse:".Length..];
                if (Enum.TryParse(mouseName, ignoreCase: false, out MouseButton mouseButton))
                {
                    binding = ForMouse(mouseButton);
                    return true;
                }

                return false;
            }

            string keyText = value.StartsWith("Key:", StringComparison.Ordinal)
                ? value["Key:".Length..]
                : value;

            ModifierKeys modifiers = ModifierKeys.None;
            bool consumedModifier;
            do
            {
                consumedModifier = false;
                if (keyText.StartsWith("Control+", StringComparison.Ordinal))
                {
                    modifiers |= ModifierKeys.Control;
                    keyText = keyText["Control+".Length..];
                    consumedModifier = true;
                }
                else if (keyText.StartsWith("Shift+", StringComparison.Ordinal))
                {
                    modifiers |= ModifierKeys.Shift;
                    keyText = keyText["Shift+".Length..];
                    consumedModifier = true;
                }
                else if (keyText.StartsWith("Alt+", StringComparison.Ordinal))
                {
                    modifiers |= ModifierKeys.Alt;
                    keyText = keyText["Alt+".Length..];
                    consumedModifier = true;
                }
            } while (consumedModifier);

            if (Enum.TryParse(keyText, ignoreCase: false, out Key key) && key != Key.None)
            {
                binding = ForKey(key, modifiers);
                return true;
            }

            return false;
        }

        private static string SerializeModifiers(ModifierKeys modifiers)
        {
            string result = string.Empty;
            if (modifiers.HasFlag(ModifierKeys.Control))
            {
                result += "Control+";
            }

            if (modifiers.HasFlag(ModifierKeys.Shift))
            {
                result += "Shift+";
            }

            if (modifiers.HasFlag(ModifierKeys.Alt))
            {
                result += "Alt+";
            }

            return result;
        }
    }

    internal sealed record KeyBindingDefinition(
        GameKeyBindingAction Action,
        string Label,
        string Description,
        GameInputBinding DefaultBinding,
        bool IsRebindable = true,
        bool AllowMouse = false,
        bool AllowModifierChord = false);

    internal enum OnlineServerMode
    {
        PublicServer,
        LanLocal,
        CustomServer
    }

    internal sealed class AppSettings
    {
        public bool KeyboardSelectionNavigationEnabled { get; set; } = true;
        public bool HudVisible { get; set; } = true;
        public bool EventLogHudVisible { get; set; } = true;
        public bool AutosaveAfterTurn { get; set; }
        public bool AutorollAddNewRolls { get; set; }
        public bool AutorollBuyProperties { get; set; }
        public bool AutorollLeaveProperties { get; set; }
        public bool AutorollHandleCards { get; set; }
        public bool AutorollBonusEffectRolls { get; set; }
        public bool ShowMultiplayerCursors { get; set; } = true;
        public bool ShowMultiplayerCursorNames { get; set; } = true;
        public double RemoteCursorScale { get; set; } = 0.72;
        public bool DiceRollAnimationsEnabled { get; set; } = true;
        public bool TokenMovementAnimationsEnabled { get; set; } = true;
        public GameVisualThemeKind VisualTheme { get; set; } = GameVisualThemeKind.Classic;
        public double UIScale { get; set; } = 1.0;
        public double CameraPanPixelsPerTick { get; set; } = 10.0;
        public double CameraFastPanMultiplier { get; set; } = 5.0;
        public double KeyboardZoomFactor { get; set; } = 1.05;
        public double KeyboardFastZoomFactor { get; set; } = 1.15;
        public double MouseWheelZoomFactor { get; set; } = 1.12;
        public double MouseWheelStepsPerTick { get; set; } = 0.35;
        public double BoardFocusZoomMultiplier { get; set; } = 1.0;
        public double DetailFocusZoom { get; set; } = 3.0;
        public double BoardFocusBottomInset { get; set; } = 170.0;
        public double AutorollStepDelayMs { get; set; } = 650.0;
        public double DefaultTokenAdvanceSpeedPixelsPerSecond { get; set; } = 500.0;
        public double AutorollTokenAdvanceSpeedPixelsPerSecond { get; set; } = 800.0;
        public double DiceRollAnimationSpeedMultiplier { get; set; } = 1.0;
        public string OnlineClientId { get; set; } = string.Empty;
        public OnlineServerMode OnlineServerMode { get; set; } = OnlineServerMode.PublicServer;
        public string OnlineCustomServerUrl { get; set; } = string.Empty;
        public string OnlineHostPublicServerUrl { get; set; } = string.Empty;
        public string OnlineJoinServerUrl { get; set; } = string.Empty;
        public Dictionary<string, string> KeyBindings { get; set; } = [];

        internal GameInputBinding GetBinding(GameKeyBindingAction action)
        {
            string keyName = action.ToString();
            if (KeyBindings.TryGetValue(keyName, out string? stored)
                && GameInputBinding.TryParse(stored, out GameInputBinding parsed))
            {
                return parsed;
            }

            return KeyBindingCatalog.GetDefaultBinding(action);
        }

        internal Key GetKey(GameKeyBindingAction action)
        {
            GameInputBinding binding = GetBinding(action);
            if (binding.Kind == GameInputBindingKind.Key && binding.Key != Key.None)
            {
                return binding.Key;
            }

            return KeyBindingCatalog.GetDefaultKey(action);
        }

        internal void SetBinding(GameKeyBindingAction action, GameInputBinding binding)
        {
            KeyBindings[action.ToString()] = binding.Serialize();
        }

        internal void EnsureDefaults()
        {
            if (!Enum.IsDefined(typeof(GameVisualThemeKind), VisualTheme))
            {
                VisualTheme = GameVisualThemeKind.Classic;
            }

            UIScale = Math.Clamp(UIScale, 0.60, 1.60);
            RemoteCursorScale = Math.Clamp(RemoteCursorScale, 0.40, 1.40);
            CameraPanPixelsPerTick = Math.Clamp(CameraPanPixelsPerTick, 1.0, 80.0);
            CameraFastPanMultiplier = Math.Clamp(CameraFastPanMultiplier, 1.0, 10.0);
            KeyboardZoomFactor = Math.Clamp(KeyboardZoomFactor, 1.01, 1.30);
            KeyboardFastZoomFactor = Math.Clamp(KeyboardFastZoomFactor, 1.01, 1.60);
            MouseWheelZoomFactor = Math.Clamp(MouseWheelZoomFactor, 1.01, 1.50);
            MouseWheelStepsPerTick = Math.Clamp(MouseWheelStepsPerTick, 0.05, 2.0);
            BoardFocusZoomMultiplier = Math.Clamp(BoardFocusZoomMultiplier, 0.60, 1.60);
            DetailFocusZoom = Math.Clamp(DetailFocusZoom, 1.0, 6.0);
            BoardFocusBottomInset = Math.Clamp(BoardFocusBottomInset, 0.0, 420.0);
            AutorollStepDelayMs = Math.Clamp(AutorollStepDelayMs, 100.0, 2500.0);
            DefaultTokenAdvanceSpeedPixelsPerSecond = Math.Clamp(DefaultTokenAdvanceSpeedPixelsPerSecond, 150.0, 2000.0);
            AutorollTokenAdvanceSpeedPixelsPerSecond = Math.Clamp(AutorollTokenAdvanceSpeedPixelsPerSecond, 150.0, 2000.0);
            DiceRollAnimationSpeedMultiplier = Math.Clamp(DiceRollAnimationSpeedMultiplier, 0.25, 3.0);
            if (string.IsNullOrWhiteSpace(OnlineClientId))
            {
                OnlineClientId = Guid.NewGuid().ToString("N");
            }

            if (!Enum.IsDefined(typeof(OnlineServerMode), OnlineServerMode))
            {
                OnlineServerMode = OnlineServerMode.PublicServer;
            }

            if (string.IsNullOrWhiteSpace(OnlineCustomServerUrl))
            {
                OnlineCustomServerUrl = !string.IsNullOrWhiteSpace(OnlineJoinServerUrl)
                    ? OnlineJoinServerUrl
                    : OnlineHostPublicServerUrl;
            }

            OnlineCustomServerUrl = MultiplayerServerUrl.NormalizeOrEmpty(OnlineCustomServerUrl);
            OnlineHostPublicServerUrl = MultiplayerServerUrl.NormalizeOrEmpty(OnlineHostPublicServerUrl);
            OnlineJoinServerUrl = MultiplayerServerUrl.NormalizeOrEmpty(OnlineJoinServerUrl);

            foreach (KeyBindingDefinition definition in KeyBindingCatalog.Definitions)
            {
                string keyName = definition.Action.ToString();
                if (!KeyBindings.ContainsKey(keyName))
                {
                    KeyBindings[keyName] = definition.DefaultBinding.Serialize();
                }
            }
        }
    }

    internal static class KeyBindingCatalog
    {
        internal static IReadOnlyList<KeyBindingDefinition> Definitions { get; } =
        [
            new(GameKeyBindingAction.Previous, "Previous / left", "Moves backward through HUD buttons, overlay buttons, trade controls, and similar linear choices.", GameInputBinding.ForKey(Key.A)),
            new(GameKeyBindingAction.Next, "Next / right", "Moves forward through HUD buttons, overlay buttons, trade controls, and similar linear choices.", GameInputBinding.ForKey(Key.D)),
            new(GameKeyBindingAction.Up, "Up / timeline up", "Moves upward in vertical menus and timeline/board choice overlays.", GameInputBinding.ForKey(Key.W)),
            new(GameKeyBindingAction.Down, "Down / timeline down", "Moves downward in vertical menus and timeline/board choice overlays.", GameInputBinding.ForKey(Key.S)),
            new(GameKeyBindingAction.SelectionOut, "Selection outward", "Moves keyboard selection outward from a token or board space when navigating the world.", GameInputBinding.ForKey(Key.Q)),
            new(GameKeyBindingAction.SelectionIn, "Selection inward", "Moves keyboard selection inward from a token or board space when navigating the world.", GameInputBinding.ForKey(Key.E)),
            new(GameKeyBindingAction.Select, "Select / press", "Presses the currently selected button or confirms the focused overlay control.", GameInputBinding.ForKey(Key.Enter)),
            new(GameKeyBindingAction.Settings, "Settings / back", "Opens settings from the HUD and closes most cancelable overlays.", GameInputBinding.ForKey(Key.Escape), IsRebindable: false),
            new(GameKeyBindingAction.Help, "Rules / help", "Opens the rules HUD button. On some keyboards, numpad divide is also accepted.", GameInputBinding.ForKey(Key.Oem2)),
            new(GameKeyBindingAction.Submit, "Submit turn", "Presses the Submit HUD button when it is available.", GameInputBinding.ForKey(Key.Y)),
            new(GameKeyBindingAction.Trade, "Trade menu", "Presses the Trade HUD button.", GameInputBinding.ForKey(Key.T)),
            new(GameKeyBindingAction.Portfolio, "Portfolio", "Presses the Portfolio HUD button.", GameInputBinding.ForKey(Key.P)),
            new(GameKeyBindingAction.Autoroll, "Autoroll", "Starts, pauses, or resumes autoroll. Holding Shift with this binding cancels autoroll.", GameInputBinding.ForKey(Key.O)),
            new(GameKeyBindingAction.Chat, "Chat", "Opens or closes the online multiplayer chat controls.", GameInputBinding.ForKey(Key.OemQuotes)),
            new(GameKeyBindingAction.BoardFocus, "Board focus / world return", "Focuses the selected board or returns selection from HUD/card areas to the world.", GameInputBinding.ForKey(Key.B)),
            new(GameKeyBindingAction.CardFocus, "Card focus / timeline sync", "Selects card UI or switches the card rail to the selected board timeline.", GameInputBinding.ForKey(Key.C)),
            new(GameKeyBindingAction.ResetCamera, "Reset camera", "Resets the camera to the default view.", GameInputBinding.ForKey(Key.R)),
            new(GameKeyBindingAction.EventLog, "Event log", "Selects the latest event or opens the full log. Shift opens the full log immediately.", GameInputBinding.ForKey(Key.Oem3)),
            new(GameKeyBindingAction.TabToken, "Next token / submit fallback", "Cycles active tokens, or selects Submit when there are no active tokens. Shift reverses token cycling.", GameInputBinding.ForKey(Key.Tab)),
            new(GameKeyBindingAction.CameraPanUp, "Camera pan up", "Pans the world camera upward.", GameInputBinding.ForKey(Key.Up)),
            new(GameKeyBindingAction.CameraPanDown, "Camera pan down", "Pans the world camera downward.", GameInputBinding.ForKey(Key.Down)),
            new(GameKeyBindingAction.CameraPanLeft, "Camera pan left", "Pans the world camera left.", GameInputBinding.ForKey(Key.Left)),
            new(GameKeyBindingAction.CameraPanRight, "Camera pan right", "Pans the world camera right.", GameInputBinding.ForKey(Key.Right)),
            new(GameKeyBindingAction.CameraZoomIn, "Camera zoom in", "Zooms the world camera in.", GameInputBinding.ForKey(Key.OemPlus)),
            new(GameKeyBindingAction.CameraZoomOut, "Camera zoom out", "Zooms the world camera out.", GameInputBinding.ForKey(Key.OemMinus)),
            new(GameKeyBindingAction.MouseCameraPan, "Mouse camera pan", "Hold and drag to pan the camera with the pointer.", GameInputBinding.ForMouse(MouseButton.Right), AllowMouse: true),
            new(GameKeyBindingAction.PrimaryClick, "Primary click", "Clicks buttons, tokens, cards, spaces, and most UI controls.", GameInputBinding.ForMouse(MouseButton.Left), IsRebindable: false, AllowMouse: true),
            new(GameKeyBindingAction.FastModifier, "Fast modifier", "Held to scroll, move, or skip faster in many controls.", GameInputBinding.ForKey(Key.LeftShift), IsRebindable: false),
            new(GameKeyBindingAction.FullScreen, "Fullscreen", "Toggles fullscreen mode.", GameInputBinding.ForKey(Key.F11), IsRebindable: false),
            new(GameKeyBindingAction.ToggleHud, "HUD visibility", "Shows or hides the permanent in-game HUD and local cursor.", GameInputBinding.ForKey(Key.F1)),
            new(GameKeyBindingAction.ResetSettings, "Reset settings page", "Resets the currently open settings submenu.", GameInputBinding.ForKey(Key.R, ModifierKeys.Control), IsRebindable: false),
            new(GameKeyBindingAction.CloseGame, "Close game", "Immediately closes the application.", GameInputBinding.ForKey(Key.F4, ModifierKeys.Alt), IsRebindable: false),
            new(GameKeyBindingAction.SaveGame, "Quick save", "Saves to the current local save slot.", GameInputBinding.ForKey(Key.S, ModifierKeys.Control), AllowModifierChord: true),
            new(GameKeyBindingAction.QuickCard1, "Quick card / player 1", "Selects card 1 in the HUD card rail, or player/bank option 1 in board-focused contexts.", GameInputBinding.ForKey(Key.D1)),
            new(GameKeyBindingAction.QuickCard2, "Quick card / player 2", "Selects card 2 in the HUD card rail, or player/bank option 2 in board-focused contexts.", GameInputBinding.ForKey(Key.D2)),
            new(GameKeyBindingAction.QuickCard3, "Quick card / player 3", "Selects card 3 in the HUD card rail, or player/bank option 3 in board-focused contexts.", GameInputBinding.ForKey(Key.D3)),
            new(GameKeyBindingAction.QuickCard4, "Quick card / player 4", "Selects card 4 in the HUD card rail, or player/bank option 4 in board-focused contexts.", GameInputBinding.ForKey(Key.D4)),
            new(GameKeyBindingAction.QuickCard5, "Quick card / player 5", "Selects card 5 in the HUD card rail, or player/bank option 5 in board-focused contexts.", GameInputBinding.ForKey(Key.D5)),
            new(GameKeyBindingAction.QuickCard6, "Quick card / player 6", "Selects card 6 in the HUD card rail, or player/bank option 6 in board-focused contexts.", GameInputBinding.ForKey(Key.D6)),
            new(GameKeyBindingAction.QuickCard7, "Quick card / player 7", "Selects card 7 in the HUD card rail, or player/bank option 7 in board-focused contexts.", GameInputBinding.ForKey(Key.D7)),
            new(GameKeyBindingAction.QuickCard8, "Quick card / player 8", "Selects card 8 in the HUD card rail, or player/bank option 8 in board-focused contexts.", GameInputBinding.ForKey(Key.D8)),
            new(GameKeyBindingAction.QuickCard9, "Quick card 9", "Selects card 9 in the HUD card rail.", GameInputBinding.ForKey(Key.D9)),
            new(GameKeyBindingAction.QuickCard10, "Quick card 10", "Selects card 10 in the HUD card rail.", GameInputBinding.ForKey(Key.D0))
        ];

        internal static GameInputBinding GetDefaultBinding(GameKeyBindingAction action)
        {
            foreach (KeyBindingDefinition definition in Definitions)
            {
                if (definition.Action == action)
                {
                    return definition.DefaultBinding;
                }
            }

            return GameInputBinding.ForKey(Key.None);
        }

        internal static Key GetDefaultKey(GameKeyBindingAction action)
        {
            foreach (KeyBindingDefinition definition in Definitions)
            {
                if (definition.Action == action
                    && definition.DefaultBinding.Kind == GameInputBindingKind.Key)
                {
                    return definition.DefaultBinding.Key;
                }
            }

            return Key.None;
        }

        internal static string FormatBinding(GameInputBinding binding)
        {
            if (binding.Kind == GameInputBindingKind.MouseButton)
            {
                return $"{binding.MouseButton} Mouse";
            }

            string keyName = FormatKey(binding.Key);
            if (binding.Modifiers == ModifierKeys.None)
            {
                return keyName;
            }

            List<string> parts = [];
            if (binding.Modifiers.HasFlag(ModifierKeys.Control))
            {
                parts.Add("Ctrl");
            }

            if (binding.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                parts.Add("Shift");
            }

            if (binding.Modifiers.HasFlag(ModifierKeys.Alt))
            {
                parts.Add("Alt");
            }

            parts.Add(keyName);
            return string.Join("+", parts);
        }

        internal static string FormatKey(Key key)
        {
            return key switch
            {
                Key.Oem2 => "/",
                Key.Oem3 => "~",
                Key.OemQuotes => "'",
                Key.D0 => "0",
                Key.D1 => "1",
                Key.D2 => "2",
                Key.D3 => "3",
                Key.D4 => "4",
                Key.D5 => "5",
                Key.D6 => "6",
                Key.D7 => "7",
                Key.D8 => "8",
                Key.D9 => "9",
                Key.Enter or Key.Return => "Enter",
                Key.Escape => "Esc",
                Key.LeftShift or Key.RightShift => "Shift",
                Key.LeftCtrl or Key.RightCtrl => "Ctrl",
                Key.LeftAlt or Key.RightAlt => "Alt",
                Key.Up => "Up",
                Key.Down => "Down",
                Key.Left => "Left",
                Key.Right => "Right",
                Key.OemPlus => "+",
                Key.OemMinus => "-",
                _ => key.ToString()
            };
        }
    }

    internal static class AppSettingsStore
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private static AppSettings? _current;

        internal static AppSettings Current => _current ??= Load();

        internal static string SettingsPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Monopoly5D", "settings.json");

        internal static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string json = File.ReadAllText(SettingsPath);
                    AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                    if (settings != null)
                    {
                        settings.EnsureDefaults();
                        return settings;
                    }
                }
            }
            catch
            {
                // Corrupt local preferences should not prevent the game from starting.
            }

            AppSettings defaults = new();
            defaults.EnsureDefaults();
            return defaults;
        }

        internal static string GetOnlineClientId()
        {
            AppSettings settings = Current;
            string before = settings.OnlineClientId;
            settings.EnsureDefaults();
            if (!string.Equals(before, settings.OnlineClientId, StringComparison.Ordinal))
            {
                Save(settings);
            }

            return settings.OnlineClientId;
        }

        internal static void Save(AppSettings settings)
        {
            settings.EnsureDefaults();
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(SettingsPath, json);
        }
    }
}
