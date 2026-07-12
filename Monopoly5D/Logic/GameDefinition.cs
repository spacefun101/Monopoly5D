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

        public int BoardSize => Spaces.Count;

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

            Validate();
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
