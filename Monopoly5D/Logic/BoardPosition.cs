using System;

namespace Monopoly5D
{
    public readonly record struct BoardPosition(int Section, byte Index)
    {
        public static BoardPosition Classic(byte index) => new(0, index);

        public override string ToString()
        {
            return $"{Section}:{Index}";
        }
    }
}
