using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed class CardDefinition
    {
        public string Title { get; }
        public string Description { get; }
        public IReadOnlyList<int> Values { get; }
        public CardEffectKind EffectKind { get; }
        public CardVisualKind VisualKind { get; }
        public int Weight { get; }

        public CardDefinition(string title, string description, IReadOnlyList<int> values, CardEffectKind effectKind, CardVisualKind visualKind = CardVisualKind.EmptyTest, int weight = 1)
        {
            Title = string.IsNullOrWhiteSpace(title) ? throw new ArgumentException("Card title is required.", nameof(title)) : title;
            Description = description ?? string.Empty;
            Values = values == null ? [] : [.. values];
            EffectKind = effectKind;
            VisualKind = visualKind;
            Weight = weight < 0 ? throw new ArgumentOutOfRangeException(nameof(weight), weight, "Card weight cannot be negative.") : weight;
        }
    }
}
