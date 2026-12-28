using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public class Board
    {
        public GameState State { get; }

        // The dimension and month of this board
        public int Dimension { get; }
        public int Month { get; }

        // Players who are bankrupt on this board
        public bool[] Bankruptcies { get; }

        // Tokens present on this board
        public List<Token> Tokens { get; } = [];
        // Tokens scheduled to arrive in future months
        public List<Token> FutureTokens { get; } = [];

        // Player money and cards
        public int[] Money { get; }
        public List<Card>[] Cards { get; }

        // Property ownership and development state
        // Owners[i] = 255 means unowned
        // Streets: PropertyValues[i] = 0 means mortgaged, 1 means no block, 2 means block owned with no houses,
        // 3-6 means that many-2 houses, and 7 means hotel
        // Railroads and utilities: PropertyValues[i] = 0 means mortgaged, otherwise it is the number owned in that block
        public byte[] Owners { get; }
        public byte[] PropertyValues { get; }

        // Reference to the parent board (null for initial board)
        public Board? Parent { get; private set; }

        // Creates the initial board
        public Board(GameState state)
        {
            State = state;
            Dimension = 0;
            Month = 0;

            Parent = null;

            Bankruptcies = new bool[State.NPlayers];
            Money = new int[State.NPlayers];
            Cards = new List<Card>[State.NPlayers];

            for (byte i = 0; i < State.NPlayers; ++i)
            {
                Tokens.Add(new Token(i, State.Definition.StartSpaceIndex, this));
                Bankruptcies[i] = false;
                Money[i] = State.Definition.StartingMoney;
                Cards[i] = [];
            }

            Owners = new byte[State.BoardSize];
            PropertyValues = new byte[State.BoardSize];

            for (int i = 0; i < State.BoardSize; ++i)
            {
                Owners[i] = 255;
                PropertyValues[i] = 1;
            }
        }

        // Creates a new board branched from the parent board into a new dimension
        public Board(Board parent, int dimension)
        {
            State = parent.State;

            // Set up basic properties
            Parent = parent;
            Dimension = dimension;
            Month = parent.Month + 1;

            // Copy tokens from parent
            foreach (Token token in parent.Tokens)
            {
                new Token(token).MoveTo(this);
            }
            foreach (Token token in parent.FutureTokens)
            {
                Token futureToken = new(token);
                futureToken.SetCanRoll(false);
                FutureTokens.Add(futureToken);
            }

            // Copy money, cards, and bankruptcies from parent
            Bankruptcies = new bool[State.NPlayers];
            Money = new int[State.NPlayers];
            Cards = new List<Card>[State.NPlayers];
            for (byte i = 0; i < State.NPlayers; ++i)
            {
                Bankruptcies[i] = parent.Bankruptcies[i];
                Money[i] = parent.Money[i];
                Cards[i] = [];
                foreach (Card card in parent.Cards[i])
                {
                    Cards[i].Add(card);
                }
            }

            // Copy properties from parent
            Owners = new byte[State.BoardSize];
            PropertyValues = new byte[State.BoardSize];
            for (int i = 0; i < State.BoardSize; ++i)
            {
                Owners[i] = parent.Owners[i];
                PropertyValues[i] = parent.PropertyValues[i];
            }
        }

        // Creates a board from saved data
        internal Board(GameState state, int dimension, int month, Board? parent,
            bool[] bankruptcies, int[] money, List<Card>[] cards, byte[] owners, byte[] propertyValues)
        {
            State = state;
            Dimension = dimension;
            Month = month;
            Parent = parent;

            Bankruptcies = bankruptcies;
            Money = money;
            Cards = cards;
            Owners = owners;
            PropertyValues = propertyValues;
        }

        internal void SetParent(Board? parent)
        {
            Parent = parent;
        }

        // Creates a new board one step into the future of the parent board
        public Board(Board parent) : this(parent, parent.Dimension) { }

        // Returns a list of player IDs who have tokens on this board
        public List<byte> GetPresentPlayers()
        {
            List<byte> presentPlayers = [];
            foreach (Token t in Tokens)
            {
                if (!CountsAsPresent(t))
                {
                    continue;
                }

                if (!presentPlayers.Contains(t.PlayerId))
                {
                    presentPlayers.Add(t.PlayerId);
                }
            }
            return presentPlayers;
        }

        public bool HasPresentPlayer(byte playerId)
        {
            foreach (Token token in Tokens)
            {
                if (token.PlayerId == playerId && CountsAsPresent(token))
                {
                    return true;
                }
            }

            return false;
        }

        private bool CountsAsPresent(Token token)
        {
            return token.GetBoard() == this
                && (State.JailPresent || token.JailTurns == 0);
        }

        // Returns whether a player owns all properties in a color group on this board
        public bool OwnsBlock(byte playerId, int blockIndex)
        {
            foreach (byte spaceIndex in State.Definition.Blocks[blockIndex])
            {
                if (Owners[spaceIndex] != playerId)
                {
                    return false;
                }
            }
            return true;
        }

        public bool CanBuildHouse(byte spaceIndex)
        {
            if (spaceIndex >= State.BoardSize || !State.Spaces[spaceIndex].Buildable)
            {
                return false;
            }

            if (Owners[spaceIndex] == 255 || PropertyValues[spaceIndex] == 0 || PropertyValues[spaceIndex] >= 7)
            {
                return false;
            }

            int blockIndex = GetBlockIndex(spaceIndex);
            if (blockIndex < 0 || !OwnsBlock(Owners[spaceIndex], blockIndex))
            {
                return false;
            }

            int targetDevelopment = GetStreetDevelopment(spaceIndex);
            foreach (byte blockSpaceIndex in State.Definition.Blocks[blockIndex])
            {
                if (PropertyValues[blockSpaceIndex] == 0 || GetStreetDevelopment(blockSpaceIndex) < targetDevelopment)
                {
                    return false;
                }
            }

            return true;
        }

        public bool CanRemoveHouse(byte spaceIndex)
        {
            if (spaceIndex >= State.BoardSize || !State.Spaces[spaceIndex].Buildable)
            {
                return false;
            }

            if (Owners[spaceIndex] == 255 || PropertyValues[spaceIndex] <= 2)
            {
                return false;
            }

            int blockIndex = GetBlockIndex(spaceIndex);
            if (blockIndex < 0)
            {
                return false;
            }

            byte owner = Owners[spaceIndex];
            int targetDevelopment = GetStreetDevelopment(spaceIndex);
            foreach (byte blockSpaceIndex in State.Definition.Blocks[blockIndex])
            {
                if (Owners[blockSpaceIndex] != owner)
                {
                    continue;
                }

                if (GetStreetDevelopment(blockSpaceIndex) > targetDevelopment)
                {
                    return false;
                }
            }

            return true;
        }

        public bool CanUpgradeBlock(byte spaceIndex)
        {
            if (spaceIndex >= State.BoardSize || !State.Spaces[spaceIndex].Buildable)
            {
                return false;
            }

            int blockIndex = GetBlockIndex(spaceIndex);
            byte owner = Owners[spaceIndex];
            if (blockIndex < 0 || owner == 255 || !OwnsBlock(owner, blockIndex))
            {
                return false;
            }

            int lowestDevelopment = int.MaxValue;
            int highestDevelopment = int.MinValue;
            bool hasUpgradeableStreet = false;
            foreach (byte blockSpaceIndex in State.Definition.Blocks[blockIndex])
            {
                if (PropertyValues[blockSpaceIndex] == 0)
                {
                    return false;
                }

                int development = GetStreetDevelopment(blockSpaceIndex);
                lowestDevelopment = Math.Min(lowestDevelopment, development);
                highestDevelopment = Math.Max(highestDevelopment, development);

                if (PropertyValues[blockSpaceIndex] < 7)
                {
                    hasUpgradeableStreet = true;
                }
            }

            return hasUpgradeableStreet && highestDevelopment - lowestDevelopment <= 1;
        }

        public bool CanDowngradeBlock(byte spaceIndex)
        {
            if (spaceIndex >= State.BoardSize || !State.Spaces[spaceIndex].Buildable)
            {
                return false;
            }

            int blockIndex = GetBlockIndex(spaceIndex);
            byte owner = Owners[spaceIndex];
            if (blockIndex < 0 || owner == 255 || !OwnsBlock(owner, blockIndex))
            {
                return false;
            }

            int commonDevelopment = -1;
            bool hasDowngradeableStreet = false;
            foreach (byte blockSpaceIndex in State.Definition.Blocks[blockIndex])
            {
                if (PropertyValues[blockSpaceIndex] == 0)
                {
                    return false;
                }

                int development = GetStreetDevelopment(blockSpaceIndex);
                if (commonDevelopment < 0)
                {
                    commonDevelopment = development;
                }
                else if (development != commonDevelopment)
                {
                    return false;
                }

                if (PropertyValues[blockSpaceIndex] > 2)
                {
                    hasDowngradeableStreet = true;
                }
            }

            return hasDowngradeableStreet;
        }

        // Calculates the rent on a certain tile
        public int GetRent(byte position, int roll = 1)
        {
            if (PropertyValues[position] == 0)
            {
                return 0;
            }
            return State.Spaces[position].Values[1 + PropertyValues[position]] * roll;
        }

        // Calculates net worths for all players on this board
        public int[] GetNetWorths()
        {
            int[] netWorths = new int[State.NPlayers];
            for (byte i = 0; i < State.NPlayers; ++i)
            {
                netWorths[i] = Money[i];
            }

            for (int i = 0; i < State.BoardSize; ++i)
            {
                byte owner = Owners[i];
                if (owner != 255 && PropertyValues[i] != 0)
                {
                    netWorths[owner] += State.Spaces[i].Values[0];
                    if (State.Spaces[i].Buildable)
                    {
                        IReadOnlyList<int> values = State.Spaces[i].Values;
                        int houseCost = values.Count >= 2 ? values[^2] : values[^1];
                        netWorths[owner] += Math.Max(PropertyValues[i] - 2, 0) * houseCost;
                    }
                }
            }
            return netWorths;
        }

        // Handles bankruptcy for a player on this board
        public void Bankrupt(byte playerId)
        {
            if (State.IsGameEnded) return;
            for (int i = 0; i < Tokens.Count; ++i)
            {
                if (Tokens[i].PlayerId == playerId)
                {
                    Tokens[i].Destroy();
                    --i;
                }
            }

            for (int i = 0; i < FutureTokens.Count; ++i)
            {
                if (FutureTokens[i].PlayerId == playerId)
                {
                    FutureTokens[i].Destroy();
                    --i;
                }
            }

            for (int i = 0; i < State.BoardSize; ++i)
            {
                if (Owners[i] == playerId)
                {
                    byte spaceIndex = checked((byte)i);
                    SetHouses(spaceIndex, 1);
                    SetOwner(spaceIndex, 255);
                }
            }

            Bankruptcies[playerId] = true;
            SetMoney(playerId, 0);
            ClearCards(playerId);
        }

        // Changes the money of a player on this board
        public void ChangeMoney(byte playerId, int amount)
        {
            if (State.IsGameEnded) return;
            if (Bankruptcies[playerId])
                return;
            Money[playerId] += amount;
            State.NotifyMoneyChanged(this, playerId);
        }

        // Sets the money of a player on this board
        public void SetMoney(byte playerId, int amount)
        {
            if (State.IsGameEnded) return;
            if (Bankruptcies[playerId])
            {
                Money[playerId] = 0;
                State.NotifyMoneyChanged(this, playerId);
                return;
            }

            Money[playerId] = amount;
            State.NotifyMoneyChanged(this, playerId);
        }

        // Adds a card to a player's hand on this board
        public void AddCard(byte playerId, Card card)
        {
            if (State.IsGameEnded) return;
            if (Bankruptcies[playerId])
                return;
            Cards[playerId].Add(card);
            State.NotifyCardsChanged(this, playerId);
        }

        // Removes a card from a player's hand on this board
        public void RemoveCard(byte playerId, Card card)
        {
            if (State.IsGameEnded) return;
            Cards[playerId].Remove(card);
            State.NotifyCardsChanged(this, playerId);
        }

        // Clears all cards from a player's hand on this board
        public void ClearCards(byte playerId)
        {
            if (State.IsGameEnded) return;
            Cards[playerId].Clear();
            State.NotifyCardsChanged(this, playerId);
        }

        // Sets the owner of a property on this board
        public void SetOwner(byte spaceIndex, byte playerId)
        {
            if (State.IsGameEnded) return;
            Owners[spaceIndex] = playerId;
            RefreshBlockPropertyValues(spaceIndex);
            State.NotifyPropertyChanged(this, spaceIndex);
        }

        // Sets the house count of a property on this board
        public void SetHouses(byte spaceIndex, byte houseCount)
        {
            if (State.IsGameEnded) return;
            if ((houseCount <= 7 && State.Spaces[spaceIndex].Buildable) || houseCount <= 1)
            {
                PropertyValues[spaceIndex] = houseCount;
                RefreshBlockPropertyValues(spaceIndex);
            }
            State.NotifyPropertyChanged(this, spaceIndex);
        }

        // Adds a house to a property on this board
        public void AddHouse(byte spaceIndex)
        {
            if (State.IsGameEnded) return;
            if (!CanBuildHouse(spaceIndex))
            {
                return;
            }

            RefreshBlockPropertyValues(spaceIndex);
            PropertyValues[spaceIndex]++;
            State.NotifyPropertyChanged(this, spaceIndex);
        }

        // Removes a house from a property on this board
        public void RemoveHouse(byte spaceIndex)
        {
            if (State.IsGameEnded) return;
            if (!CanRemoveHouse(spaceIndex))
            {
                return;
            }

            PropertyValues[spaceIndex]--;
            RefreshBlockPropertyValues(spaceIndex);
            State.NotifyPropertyChanged(this, spaceIndex);
        }

        public void UpgradeBlock(byte spaceIndex)
        {
            if (State.IsGameEnded) return;
            RefreshBlockPropertyValues(spaceIndex);
            if (!CanUpgradeBlock(spaceIndex))
            {
                return;
            }

            foreach (byte blockSpaceIndex in State.Definition.Blocks[GetBlockIndex(spaceIndex)])
            {
                if (PropertyValues[blockSpaceIndex] >= 7)
                {
                    continue;
                }

                PropertyValues[blockSpaceIndex]++;
                State.NotifyPropertyChanged(this, blockSpaceIndex);
            }
        }

        public void DowngradeBlock(byte spaceIndex)
        {
            if (State.IsGameEnded) return;
            RefreshBlockPropertyValues(spaceIndex);
            if (!CanDowngradeBlock(spaceIndex))
            {
                return;
            }

            foreach (byte blockSpaceIndex in State.Definition.Blocks[GetBlockIndex(spaceIndex)])
            {
                if (PropertyValues[blockSpaceIndex] <= 2)
                {
                    continue;
                }

                PropertyValues[blockSpaceIndex]--;
                State.NotifyPropertyChanged(this, blockSpaceIndex);
            }
        }

        private int GetBlockIndex(byte spaceIndex)
        {
            for (int i = 0; i < State.Definition.Blocks.Count; ++i)
            {
                foreach (byte blockSpaceIndex in State.Definition.Blocks[i])
                {
                    if (blockSpaceIndex == spaceIndex)
                    {
                        return i;
                    }
                }
            }

            return -1;
        }

        private int GetStreetDevelopment(byte spaceIndex)
        {
            if (!State.Spaces[spaceIndex].Buildable || PropertyValues[spaceIndex] <= 2)
            {
                return 0;
            }

            return PropertyValues[spaceIndex] - 2;
        }

        private void RefreshBlockPropertyValues(byte spaceIndex)
        {
            int blockIndex = GetBlockIndex(spaceIndex);
            if (blockIndex < 0)
            {
                return;
            }

            IReadOnlyList<byte> block = State.Definition.Blocks[blockIndex];
            if (State.Spaces[block[0]].Buildable)
            {
                RefreshStreetBlockPropertyValues(block);
                return;
            }

            RefreshSharedPropertyValues(block);
        }

        private void RefreshStreetBlockPropertyValues(IReadOnlyList<byte> block)
        {
            byte blockOwner = Owners[block[0]];
            bool ownedBySinglePlayer = blockOwner != 255;

            for (int i = 1; i < block.Count; ++i)
            {
                if (Owners[block[i]] != blockOwner)
                {
                    ownedBySinglePlayer = false;
                    break;
                }
            }

            foreach (byte spaceIndex in block)
            {
                if (PropertyValues[spaceIndex] > 2)
                {
                    continue;
                }

                if (Owners[spaceIndex] == 255)
                {
                    UpdatePropertyValue(spaceIndex, 1);
                    continue;
                }

                if (PropertyValues[spaceIndex] == 0)
                {
                    continue;
                }

                UpdatePropertyValue(spaceIndex, ownedBySinglePlayer ? (byte)2 : (byte)1);
            }
        }

        private void RefreshSharedPropertyValues(IReadOnlyList<byte> block)
        {
            foreach (byte spaceIndex in block)
            {
                if (Owners[spaceIndex] == 255)
                {
                    UpdatePropertyValue(spaceIndex, 1);
                    continue;
                }

                if (PropertyValues[spaceIndex] == 0)
                {
                    continue;
                }

                UpdatePropertyValue(spaceIndex, CountBlockOwnership(block, Owners[spaceIndex]));
            }
        }

        private byte CountBlockOwnership(IReadOnlyList<byte> block, byte playerId)
        {
            byte ownedCount = 0;
            foreach (byte spaceIndex in block)
            {
                if (Owners[spaceIndex] == playerId)
                {
                    ownedCount++;
                }
            }

            return ownedCount;
        }

        private void UpdatePropertyValue(byte spaceIndex, byte propertyValue)
        {
            if (PropertyValues[spaceIndex] == propertyValue)
            {
                return;
            }

            PropertyValues[spaceIndex] = propertyValue;
            State.NotifyPropertyChanged(this, spaceIndex);
        }
    }
}

