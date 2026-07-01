using System;
using System.Collections.Generic;
using System.Text;

namespace Monopoly5D
{
    public class Space
    {
        public string Name { get; }

        public string? Description { get; }

        public SpaceCategory Category { get; }

        public bool Buildable { get; }

        public IReadOnlyList<int> Values { get; }

        public Action<Token, int, IReadOnlyList<int>> Effect { get; }

        public Space(string name, SpaceCategory category, bool buildable, int[] values,
            Action<Token, int, IReadOnlyList<int>> effect)
        {
            Name = name;
            Category = category;
            Buildable = buildable;
            Values = values;
            Effect = effect;
        }

        public void LandedOn(Token token, int roll)
        {
            Effect(token, roll, Values);
        }
    }
}
