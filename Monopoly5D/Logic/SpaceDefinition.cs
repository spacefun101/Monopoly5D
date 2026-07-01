using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public sealed class SpaceDefinition
    {
        public string Name { get; }
        public SpaceCategory Category { get; }
        public bool Buildable { get; }
        public IReadOnlyList<int> Values { get; }
        public SpaceEffectKind EffectKind { get; }

        public SpaceDefinition(string name, SpaceCategory category, bool buildable, IReadOnlyList<int> values, SpaceEffectKind effectKind)
        {
            Name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("Space name is required.", nameof(name)) : name;
            Category = category;
            Buildable = buildable;
            Values = values == null ? [] : [.. values];
            EffectKind = effectKind;
        }
    }
}
