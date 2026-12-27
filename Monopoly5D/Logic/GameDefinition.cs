using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed class GameDefinition
    {
        public string Name { get; }
        public int StartingMoney { get; }
        public byte StartSpaceIndex { get; }
        public IReadOnlyList<SpaceDefinition> Spaces { get; }
        public IReadOnlyList<IReadOnlyList<byte>> Blocks { get; }
        public IReadOnlyList<CardDefinition> ChanceDeck { get; }
        public IReadOnlyList<CardDefinition> CommunityChestDeck { get; }
        public IReadOnlyList<BoardPosition> SpacePositions { get; }
        private readonly Dictionary<BoardPosition, byte> _spaceIndexByPosition;

        public int BoardSize => Spaces.Count;
        public BoardPosition StartPosition => GetPosition(StartSpaceIndex);

        public GameDefinition(
            string name,
            int startingMoney,
            byte startSpaceIndex,
            IReadOnlyList<SpaceDefinition> spaces,
            IReadOnlyList<IReadOnlyList<byte>> blocks,
            IReadOnlyList<CardDefinition>? chanceDeck = null,
            IReadOnlyList<CardDefinition>? communityChestDeck = null)
        {
            Name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("Game definition name is required.", nameof(name)) : name;
            StartingMoney = startingMoney;
            StartSpaceIndex = startSpaceIndex;
            Spaces = spaces == null ? [] : [.. spaces];

            List<byte[]> blockCopies = [];
            foreach (IReadOnlyList<byte> block in blocks ?? [])
            {
                blockCopies.Add(block == null ? [] : [.. block]);
            }
            Blocks = blockCopies;

            ChanceDeck = chanceDeck == null ? [] : [.. chanceDeck];
            CommunityChestDeck = communityChestDeck == null ? [] : [.. communityChestDeck];
            (SpacePositions, _spaceIndexByPosition) = BuildPositionMappings(Spaces);

            Validate();
        }

        public BoardPosition GetPosition(byte spaceIndex)
        {
            if (spaceIndex >= SpacePositions.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(spaceIndex), "Space index must reference a valid space.");
            }

            return SpacePositions[spaceIndex];
        }

        public byte GetSpaceIndex(BoardPosition position)
        {
            if (!TryGetSpaceIndex(position, out byte spaceIndex))
            {
                throw new ArgumentOutOfRangeException(nameof(position), "Board position must reference a valid space.");
            }

            return spaceIndex;
        }

        public bool TryGetSpaceIndex(BoardPosition position, out byte spaceIndex)
        {
            return _spaceIndexByPosition.TryGetValue(position, out spaceIndex);
        }

        public byte GetRequiredSpaceIndex(SpaceCategory category)
        {
            for (int i = 0; i < Spaces.Count; ++i)
            {
                if (Spaces[i].Category == category)
                {
                    return checked((byte)i);
                }
            }

            throw new InvalidOperationException($"Game definition does not contain a {category} space.");
        }

        public SpaceDefinition GetRequiredSpace(SpaceCategory category)
        {
            return Spaces[GetRequiredSpaceIndex(category)];
        }

        public string GetRequiredSpaceName(SpaceCategory category)
        {
            return GetRequiredSpace(category).Name;
        }

        public int GetRequiredSpaceValue(SpaceCategory category, int valueIndex, int fallback = 0)
        {
            IReadOnlyList<int> values = GetRequiredSpace(category).Values;
            return valueIndex >= 0 && valueIndex < values.Count ? values[valueIndex] : fallback;
        }

        public void Validate()
        {
            if (Spaces.Count == 0)
            {
                throw new InvalidOperationException("Game definition must contain at least one space.");
            }

            if (Spaces.Count > byte.MaxValue)
            {
                throw new InvalidOperationException("Game definition cannot contain more than 255 spaces.");
            }

            if (StartSpaceIndex >= Spaces.Count)
            {
                throw new InvalidOperationException("Start space index must reference a valid space.");
            }

            if (SpacePositions.Count != Spaces.Count)
            {
                throw new InvalidOperationException("Space position mapping must match the number of spaces.");
            }

            if (StartingMoney < 0)
            {
                throw new InvalidOperationException("Starting money cannot be negative.");
            }

            int goCount = 0;
            int jailCount = 0;
            for (int i = 0; i < Spaces.Count; ++i)
            {
                if (Spaces[i] == null)
                {
                    throw new InvalidOperationException($"Space definition at index {i} is null.");
                }

                if (Spaces[i].Category == SpaceCategory.Go)
                {
                    goCount++;
                }
                else if (Spaces[i].Category == SpaceCategory.Jail)
                {
                    jailCount++;
                }

                ValidateSpaceValues(i, Spaces[i]);
            }

            if (goCount != 1)
            {
                throw new InvalidOperationException("Game definition must contain exactly one Go space.");
            }

            if (jailCount != 1)
            {
                throw new InvalidOperationException("Game definition must contain exactly one Jail space.");
            }

            foreach (IReadOnlyList<byte> block in Blocks)
            {
                if (block.Count == 0)
                {
                    throw new InvalidOperationException("Property blocks cannot be empty.");
                }

                foreach (byte index in block)
                {
                    if (index >= Spaces.Count)
                    {
                        throw new InvalidOperationException("Property block contains an out-of-range space index.");
                    }
                }
            }
        }

        private static (IReadOnlyList<BoardPosition> Positions, Dictionary<BoardPosition, byte> Lookup) BuildPositionMappings(
            IReadOnlyList<SpaceDefinition> spaces)
        {
            if (spaces.Count > byte.MaxValue)
            {
                throw new InvalidOperationException("Game definition cannot contain more than 255 spaces.");
            }

            List<BoardPosition> positions = new(spaces.Count);
            Dictionary<BoardPosition, byte> lookup = [];
            for (int i = 0; i < spaces.Count; ++i)
            {
                SpaceDefinition space = spaces[i] ?? throw new InvalidOperationException($"Space definition at index {i} is null.");
                if (space.Section < 0)
                {
                    throw new InvalidOperationException($"Space '{space.Name}' cannot use a negative board section.");
                }

                BoardPosition position = new(space.Section, space.PositionIndex ?? checked((byte)i));
                if (!lookup.TryAdd(position, checked((byte)i)))
                {
                    throw new InvalidOperationException($"Board position {position} is assigned to more than one space.");
                }

                positions.Add(position);
            }

            return (positions, lookup);
        }

        private void ValidateSpaceValues(int index, SpaceDefinition space)
        {
            int requiredValueCount = GetRequiredSpaceValueCount(index, space);
            if (space.Values.Count < requiredValueCount)
            {
                throw new InvalidOperationException(
                    $"Space '{space.Name}' at index {index} requires at least {requiredValueCount} values for {space.EffectKind} gameplay.");
            }
        }

        private int GetRequiredSpaceValueCount(int index, SpaceDefinition space)
        {
            return space.EffectKind switch
            {
                SpaceEffectKind.Go => 2,
                SpaceEffectKind.Jail => 3,
                SpaceEffectKind.Property when IsStreetCategory(space.Category) => 10,
                SpaceEffectKind.Property when space.Category == SpaceCategory.Railroad => GetRequiredSharedPropertyValueCount(index, space),
                SpaceEffectKind.Utility when space.Category is SpaceCategory.ElectricCompany or SpaceCategory.WaterWorks => GetRequiredSharedPropertyValueCount(index, space),
                _ => 0
            };
        }

        private int GetRequiredSharedPropertyValueCount(int index, SpaceDefinition space)
        {
            int blockSize = GetLargestBlockSizeContaining(index);
            if (blockSize <= 0)
            {
                throw new InvalidOperationException(
                    $"Shared property '{space.Name}' at index {index} must belong to a property block.");
            }

            return 2 + blockSize;
        }

        private int GetLargestBlockSizeContaining(int spaceIndex)
        {
            int largestBlockSize = 0;
            foreach (IReadOnlyList<byte> block in Blocks)
            {
                if (block.Contains((byte)spaceIndex))
                {
                    largestBlockSize = Math.Max(largestBlockSize, block.Count);
                }
            }

            return largestBlockSize;
        }

        private static bool IsStreetCategory(SpaceCategory category)
        {
            return category <= SpaceCategory.DarkBlueStreet;
        }
    }
}
