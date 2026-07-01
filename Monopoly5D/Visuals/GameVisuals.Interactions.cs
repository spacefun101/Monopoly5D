using System;
using System.Text.Json;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private static readonly JsonSerializerOptions MultiplayerCommandJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        internal event Action<Token>? TokenInteractionRequested;
        internal event Action<Board>? BoardInteractionRequested;
        internal event Action<Board, byte>? SpaceInteractionRequested;
        internal event Action<Board, byte>? BankInteractionRequested;
        internal event Action? SubmitInteractionRequested;
        internal event Action? TradeInteractionRequested;
        internal event Action? PortfolioInteractionRequested;
        internal event Action? AutorollInteractionRequested;
        internal event Action<Board, byte, Card>? HeldCardInteractionRequested;
        internal event Action<string, string>? MultiplayerCommandRequested;

        [Obsolete("Prefer GameInteractionController or session-level interaction wiring over direct renderer click events.", false)]
        public event Action<Token>? TokenClicked;

        [Obsolete("Prefer GameInteractionController or session-level interaction wiring over direct renderer click events.", false)]
        public event Action<Board>? BoardClicked;

        [Obsolete("Prefer GameInteractionController or session-level interaction wiring over direct renderer click events.", false)]
        public event Action<Board, byte>? SpaceClicked;

        [Obsolete("Prefer GameInteractionController or session-level interaction wiring over direct renderer click events.", false)]
        public event Action<Board, byte>? BankClicked;

        private void HandleTokenButtonClicked(object tag)
        {
            if (tag is not Token token)
            {
                return;
            }
            if (_state.IsGameEnded)
            {
                return;
            }

            TokenInteractionRequested?.Invoke(token);
#pragma warning disable CS0618
            TokenClicked?.Invoke(token);
#pragma warning restore CS0618
        }

        private void HandleBoardButtonClicked(object tag)
        {
            if (tag is not Board board)
            {
                return;
            }

            BoardInteractionRequested?.Invoke(board);
#pragma warning disable CS0618
            BoardClicked?.Invoke(board);
#pragma warning restore CS0618
        }

        private void HandleSpaceButtonClicked(object tag)
        {
            if (tag is not ValueTuple<Board, byte> spaceSelection)
            {
                return;
            }

            SpaceInteractionRequested?.Invoke(spaceSelection.Item1, spaceSelection.Item2);
#pragma warning disable CS0618
            SpaceClicked?.Invoke(spaceSelection.Item1, spaceSelection.Item2);
#pragma warning restore CS0618
        }

        private void HandleBankButtonClicked(object tag)
        {
            if (tag is not ValueTuple<byte, Board> bankSelection)
            {
                return;
            }

            BankInteractionRequested?.Invoke(bankSelection.Item2, bankSelection.Item1);
#pragma warning disable CS0618
            BankClicked?.Invoke(bankSelection.Item2, bankSelection.Item1);
#pragma warning restore CS0618
        }

        private void HandleSubmitButtonClicked()
        {
            if (_state.IsGameEnded)
            {
                return;
            }

            SubmitInteractionRequested?.Invoke();
        }

        private void HandleTradeButtonClicked()
        {
            TradeInteractionRequested?.Invoke();
        }

        private void HandlePortfolioButtonClicked()
        {
            PortfolioInteractionRequested?.Invoke();
        }

        private void HandleAutorollButtonClicked()
        {
            if (_state.IsGameEnded)
            {
                return;
            }

            AutorollInteractionRequested?.Invoke();
        }

        private void HandleHeldCardButtonClicked(Board board, byte playerId, Card card)
        {
            HeldCardInteractionRequested?.Invoke(board, playerId, card);
        }

        internal string GetPlayerDisplayName(byte playerId)
        {
            return GetPlayerName(playerId);
        }

        private void ClearInteractionSubscriptions()
        {
            TokenInteractionRequested = null;
            BoardInteractionRequested = null;
            SpaceInteractionRequested = null;
            BankInteractionRequested = null;
            SubmitInteractionRequested = null;
            TradeInteractionRequested = null;
            PortfolioInteractionRequested = null;
            AutorollInteractionRequested = null;
            HeldCardInteractionRequested = null;
            MultiplayerCommandRequested = null;
            TokenClicked = null;
            BoardClicked = null;
            SpaceClicked = null;
            BankClicked = null;
        }

        private void RequestMultiplayerCommand(string commandType, object payload)
        {
            if (!IsMultiplayerEnabled)
            {
                return;
            }

            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            MultiplayerCommandRequested?.Invoke(commandType, payloadJson);
        }
    }
}
