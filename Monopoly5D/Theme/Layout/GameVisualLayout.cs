using System;

namespace Monopoly5D
{
    public sealed class GameVisualLayout
    {
        private static readonly (int, int)[] ClassicHouseLocations =
            [(3, 3), (23, 3), (3, 23), (23, 23), (5, 5)];

        private static readonly (int, int)[] ClassicInactiveTokenLocations =
            [(2, 106), (26, 106), (2, 92), (26, 92), (2, 78), (26, 78), (14, 99), (14, 85)];

        private static readonly (int, int)[] ClassicInactiveTokenCornerLocations =
            [(89, 54), (79, 29), (54, 19), (29, 29), (19, 54), (29, 79), (54, 89), (79, 79)];

        public int BoardSpaceCount { get; init; } = 40;
        public int BoardSize { get; init; } = 600;
        public int BoardSpacing { get; init; } = 150;
        public int BoardSpaceWidth { get; init; } = 40;
        public int BoardSpaceHeight { get; init; } = 120;
        public double BigBorderWidth { get; init; } = 1.0;
        public double SmallBorderWidth { get; init; } = 0.5;
        public int HouseWidth { get; init; } = 14;
        public int HotelWidth { get; init; } = 30;
        public (int, int)[] HouseLocations { get; init; } = CloneLocations(ClassicHouseLocations);
        public int BankMoneyWidth { get; init; } = 120;
        public int BankCardWidth { get; init; } = 40;
        public int BankHeight { get; init; } = 40;
        public (int, int)[] BankLocations { get; init; } = [(220, 340)];
        public int InactiveTokenSize { get; init; } = 12;
        public int ActiveTokenSize { get; init; } = 36;
        public (int, int)[] InactiveTokenLocations { get; init; } = CloneLocations(ClassicInactiveTokenLocations);
        public (int, int)[] InactiveTokenCornerLocations { get; init; } = CloneLocations(ClassicInactiveTokenCornerLocations);
        public (int, int) ActiveTokenLocation { get; init; } = (2, 42);
        public (int, int) ActiveTokenCornerLocation { get; init; } = (42, 42);

        public static GameVisualLayout CreateClassic(int boardSpaceCount, int playerCount, Random? rng = null)
        {
            return new GameVisualLayout
            {
                BoardSpaceCount = boardSpaceCount,
                BankMoneyWidth = playerCount > 4 ? 100 : 120,
                BankLocations = CreateClassicBankLocations(playerCount),
                HouseLocations = CloneLocations(ClassicHouseLocations),
                InactiveTokenLocations = CloneLocations(ClassicInactiveTokenLocations),
                InactiveTokenCornerLocations = CloneLocations(ClassicInactiveTokenCornerLocations),
            };
        }

        public GameVisualLayout Clone()
        {
            return new GameVisualLayout
            {
                BoardSpaceCount = BoardSpaceCount,
                BoardSize = BoardSize,
                BoardSpacing = BoardSpacing,
                BoardSpaceWidth = BoardSpaceWidth,
                BoardSpaceHeight = BoardSpaceHeight,
                BigBorderWidth = BigBorderWidth,
                SmallBorderWidth = SmallBorderWidth,
                HouseWidth = HouseWidth,
                HotelWidth = HotelWidth,
                HouseLocations = CloneLocations(HouseLocations),
                BankMoneyWidth = BankMoneyWidth,
                BankCardWidth = BankCardWidth,
                BankHeight = BankHeight,
                BankLocations = CloneLocations(BankLocations),
                InactiveTokenSize = InactiveTokenSize,
                ActiveTokenSize = ActiveTokenSize,
                InactiveTokenLocations = CloneLocations(InactiveTokenLocations),
                InactiveTokenCornerLocations = CloneLocations(InactiveTokenCornerLocations),
                ActiveTokenLocation = ActiveTokenLocation,
                ActiveTokenCornerLocation = ActiveTokenCornerLocation,
            };
        }

        public void Validate(int expectedBoardSpaceCount, int playerCount)
        {
            if (BoardSpaceCount != expectedBoardSpaceCount)
            {
                throw new ArgumentException("Layout board-space count must match the game state's board size.", nameof(expectedBoardSpaceCount));
            }

            if (BoardSpaceCount == 0 || BoardSpaceCount % 4 != 0)
            {
                throw new InvalidOperationException("Layout board-space count must be a non-zero multiple of four.");
            }

            if (HouseLocations.Length < 5)
            {
                throw new InvalidOperationException("Layout must define at least five house locations.");
            }

            if (BankLocations.Length < playerCount)
            {
                throw new InvalidOperationException("Layout must define enough bank locations for all players.");
            }

            if (InactiveTokenLocations.Length < playerCount)
            {
                throw new InvalidOperationException("Layout must define enough inactive token locations for all players.");
            }

            if (InactiveTokenCornerLocations.Length < playerCount)
            {
                throw new InvalidOperationException("Layout must define enough inactive token corner locations for all players.");
            }
        }

        public (int X, int Y) GetBoardOrigin(int dimension, int month)
        {
            int x = month * (BoardSize + BoardSpacing) + BoardSpacing;
            int y = dimension * (BoardSize + BoardSpacing) + BoardSpacing;
            return (x, y);
        }

        public (int X, int Y) GetSpaceOrigin(byte position)
        {
            int spacesPerSide = GetSpacesPerSide();
            (int x, int y) = (0, 0);
            int rotation = position / spacesPerSide;
            int offset = position % spacesPerSide;

            switch (rotation)
            {
                case 0:
                    x += BoardSize - BoardSpaceHeight - offset * BoardSpaceWidth;
                    y += BoardSize - BoardSpaceHeight;
                    break;
                case 1:
                    y += BoardSize - BoardSpaceHeight - offset * BoardSpaceWidth;
                    break;
                case 2:
                    x += offset * BoardSpaceWidth;
                    if (offset != 0)
                    {
                        x += BoardSpaceHeight - BoardSpaceWidth;
                    }
                    break;
                case 3:
                    x += BoardSize - BoardSpaceHeight;
                    y += offset * BoardSpaceWidth;
                    if (offset != 0)
                    {
                        y += BoardSpaceHeight - BoardSpaceWidth;
                    }
                    break;
            }

            return (x, y);
        }

        public (int X, int Y) GetTokenOrigin(Token token)
        {
            int spacesPerSide = GetSpacesPerSide();
            byte spaceIndex = token.SpaceIndex;
            (int x, int y) = GetSpaceOrigin(spaceIndex);
            int rotation = spaceIndex / spacesPerSide;

            int xOffset;
            int yOffset;
            int size;
            int height = BoardSpaceHeight;
            int width = spaceIndex % spacesPerSide == 0 ? BoardSpaceHeight : BoardSpaceWidth;

            if (token.CanRoll)
            {
                (xOffset, yOffset) = spaceIndex % spacesPerSide == 0 ?
                    ActiveTokenCornerLocation : ActiveTokenLocation;
                size = ActiveTokenSize;
            }
            else
            {
                (xOffset, yOffset) = spaceIndex % spacesPerSide == 0 ?
                    InactiveTokenCornerLocations[token.PlayerId] : InactiveTokenLocations[token.PlayerId];
                size = InactiveTokenSize;
            }

            switch (rotation)
            {
                case 0:
                    x += xOffset;
                    y += yOffset;
                    break;
                case 1:
                    x += height - size - yOffset;
                    y += xOffset;
                    break;
                case 2:
                    x += width - size - xOffset;
                    y += height - size - yOffset;
                    break;
                case 3:
                    x += yOffset;
                    y += width - size - xOffset;
                    break;
            }

            return (x, y);
        }

        public (int X, int Y) GetActiveTokenOrigin(byte position)
        {
            int spacesPerSide = GetSpacesPerSide();
            (int x, int y) = GetSpaceOrigin(position);
            int rotation = position / spacesPerSide;

            (int xOffset, int yOffset) = position % spacesPerSide == 0
                ? ActiveTokenCornerLocation
                : ActiveTokenLocation;
            int size = ActiveTokenSize;
            int height = BoardSpaceHeight;
            int width = position % spacesPerSide == 0 ? BoardSpaceHeight : BoardSpaceWidth;

            switch (rotation)
            {
                case 0:
                    x += xOffset;
                    y += yOffset;
                    break;
                case 1:
                    x += height - size - yOffset;
                    y += xOffset;
                    break;
                case 2:
                    x += width - size - xOffset;
                    y += height - size - yOffset;
                    break;
                case 3:
                    x += yOffset;
                    y += width - size - xOffset;
                    break;
            }

            return (x, y);
        }

        private int GetSpacesPerSide()
        {
            if (BoardSpaceCount == 0 || BoardSpaceCount % 4 != 0)
            {
                throw new InvalidOperationException("Layout board-space count must be a non-zero multiple of four.");
            }

            return BoardSpaceCount / 4;
        }

        private static (int, int)[] CreateClassicBankLocations(int playerCount)
        {
            return playerCount switch
            {
                2 => [(220, 320), (220, 360)],
                3 => [(220, 300), (220, 340), (220, 380)],
                4 => [(220, 280), (220, 320), (220, 360), (220, 400)],
                5 => [(160, 300), (300, 300), (160, 340), (300, 340), (230, 380)],
                6 => [(160, 300), (300, 300), (160, 340), (300, 340), (160, 380), (300, 380)],
                7 => [(160, 280), (300, 280), (160, 320), (300, 320), (160, 360), (300, 360), (230, 400)],
                8 => [(160, 280), (300, 280), (160, 320), (300, 320), (160, 360), (300, 360), (160, 400), (300, 400)],
                _ => [(220, 340)]
            };
        }

        private static (int, int)[] CloneLocations((int, int)[] source)
        {
            return ((int, int)[])source.Clone();
        }

    }
}
