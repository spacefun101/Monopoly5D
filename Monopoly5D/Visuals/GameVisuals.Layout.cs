namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly GameVisualLayout _layout;

        private byte BoardSpaceCount => _layout.BoardSpaceCount;
        private int BoardSize => _layout.BoardSize;
        private int BoardSpacing => _layout.BoardSpacing;
        private int BoardSpaceWidth => _layout.BoardSpaceWidth;
        private int BoardSpaceHeight => _layout.BoardSpaceHeight;
        private double BigBorderWidth => _layout.BigBorderWidth;
        private double SmallBorderWidth => _layout.SmallBorderWidth;
        private int HouseWidth => _layout.HouseWidth;
        private int HotelWidth => _layout.HotelWidth;
        private (int, int)[] HouseLocations => _layout.HouseLocations;
        private int BankMoneyWidth => _layout.BankMoneyWidth;
        private int BankCardWidth => _layout.BankCardWidth;
        private int BankHeight => _layout.BankHeight;
        private (int, int)[] BankLocations => _layout.BankLocations;
        private int InactiveTokenSize => _layout.InactiveTokenSize;
        private int ActiveTokenSize => _layout.ActiveTokenSize;

        private (int, int) GetRelativeBoardOrigin(int dimension, int month)
            => _layout.GetBoardOrigin(dimension, month);

        private (int, int) GetRelativeSpaceOrigin(byte position)
            => _layout.GetSpaceOrigin(position);

        private (int, int) GetRelativeTokenOrigin(Token token)
            => _layout.GetTokenOrigin(token);

        private (int, int) GetRelativeActiveTokenOrigin(byte position)
            => _layout.GetActiveTokenOrigin(position);
    }
}
