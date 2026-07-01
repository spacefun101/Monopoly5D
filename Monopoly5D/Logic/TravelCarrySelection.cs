using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed class TravelCarrySelection
    {
        public TravelCarrySelection(int money, IReadOnlyList<int>? cardIndices = null)
        {
            Money = money;
            CardIndices = cardIndices == null ? [] : [.. cardIndices];
        }

        public int Money { get; }
        public IReadOnlyList<int> CardIndices { get; }

        public static TravelCarrySelection Empty { get; } = new(0, []);
    }
}
