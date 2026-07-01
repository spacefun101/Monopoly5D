using System;

namespace Monopoly5D.Trading
{
    internal sealed class TradeObject<T>(T value)
    {
        public T Value { get; private set; } = value;
        public bool? IsValid { get; private set; } = null;

        public bool? SeenByOfferer { get; private set; } = null;
        public bool? SeenByOfferee { get; private set; } = null;

        public event Action<TradeObject<T>>? ValidityChanged;

        public event Action<TradeObject<T>>? ValueChanged;

        public void UpdateIsValid(bool isValid)
        {
            if (IsValid == isValid) return;
            IsValid = isValid;
            ValidityChanged?.Invoke(this);
        }

        public void UpdateValue(T value)
        {
            if (Equals(Value, value)) return;
            Value = value;
            ValueChanged?.Invoke(this);
        }

        public void UpdateSeenByOfferer(bool? seen)
        {
            if (SeenByOfferer == seen) return;
            SeenByOfferer = seen;
        }

        public void UpdateSeenByOfferee(bool? seen)
        {
            if (SeenByOfferee == seen) return;
            SeenByOfferee = seen;
        }

        public bool HasUnseenChangeFor(byte playerId, byte offeringPlayer, byte receivingPlayer)
        {
            if (playerId == offeringPlayer)
            {
                return SeenByOfferer == false;
            }

            if (playerId == receivingPlayer)
            {
                return SeenByOfferee == false;
            }

            return false;
        }

        public void MarkSeenBy(byte playerId, byte offeringPlayer, byte receivingPlayer)
        {
            if (playerId == offeringPlayer)
            {
                UpdateSeenByOfferer(true);
            }
            else if (playerId == receivingPlayer)
            {
                UpdateSeenByOfferee(true);
            }
        }

        public void MarkUnseenBy(byte playerId, byte offeringPlayer, byte receivingPlayer)
        {
            if (playerId == offeringPlayer)
            {
                UpdateSeenByOfferer(false);
            }
            else if (playerId == receivingPlayer)
            {
                UpdateSeenByOfferee(false);
            }
        }

        public void MarkSeenByBoth()
        {
            UpdateSeenByOfferer(true);
            UpdateSeenByOfferee(true);
        }

        public void MarkUnseenByBoth()
        {
            UpdateSeenByOfferer(false);
            UpdateSeenByOfferee(false);
        }
    }
}
