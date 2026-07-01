using System;
using System.Collections.Generic;
using System.Text;

namespace Monopoly5D
{
    // Represents a card that can be drawn by players, with a title, description, and effect
    public class Card
    {
        public string Title { get; }
        public string Description { get; }
        public IReadOnlyList<int> Values { get; }
        public CardVisualKind VisualKind { get; }
        public CardEffectKind EffectKind { get; }
        public Action<Token, IReadOnlyList<int>>? Effect { get; }
        public Card(string title, string description, int[] values, Action<Token, IReadOnlyList<int>>? effect, CardVisualKind visualKind = CardVisualKind.EmptyTest, CardEffectKind effectKind = CardEffectKind.None)
        {
            Title = title;
            Description = description;
            Values = values;
            VisualKind = visualKind;
            EffectKind = effectKind;
            Effect = effect;
        }

        public Card(Card card)
        {
            Title = card.Title;
            Description = card.Description;
            Values = card.Values;
            VisualKind = card.VisualKind;
            EffectKind = card.EffectKind;
            Effect = card.Effect;
        }

        public void ApplyEffect(Token token)
        {
            Effect?.Invoke(token, Values);
        }
    }
}
