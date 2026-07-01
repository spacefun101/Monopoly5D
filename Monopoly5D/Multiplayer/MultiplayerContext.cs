using System;
using System.Collections.Generic;
using System.Windows;

namespace Monopoly5D
{
    internal sealed class MultiplayerContext
    {
        private readonly HashSet<byte> _connectedPlayers = [];
        private readonly HashSet<byte> _cheatAccessPlayers = [];
        private readonly Dictionary<byte, MultiplayerCursorState> _remoteCursors = [];

        public MultiplayerRole Role { get; private set; }
        public byte LocalPlayerId { get; private set; }
        public byte HostPlayerId { get; private set; }

        public bool IsEnabled => Role != MultiplayerRole.None;
        public bool IsHost => Role == MultiplayerRole.Host;
        public bool IsGuest => Role == MultiplayerRole.Guest;
        public IReadOnlyCollection<byte> ConnectedPlayers => _connectedPlayers;
        public IReadOnlyCollection<byte> CheatAccessPlayers => _cheatAccessPlayers;
        public IReadOnlyDictionary<byte, MultiplayerCursorState> RemoteCursors => _remoteCursors;

        public event Action? Changed;
        public event Action<byte, bool>? PlayerConnectionChanged;
        public event Action<byte>? RemoteCursorChanged;
        public event Action<Point>? LocalCursorMoved;

        public void Disable()
        {
            Role = MultiplayerRole.None;
            LocalPlayerId = 0;
            HostPlayerId = 0;
            _connectedPlayers.Clear();
            _cheatAccessPlayers.Clear();
            _remoteCursors.Clear();
            Changed?.Invoke();
        }

        public void ConfigureHost(byte localPlayerId)
        {
            Configure(MultiplayerRole.Host, localPlayerId, localPlayerId);
        }

        public void ConfigureGuest(byte localPlayerId, byte hostPlayerId = 0)
        {
            Configure(MultiplayerRole.Guest, localPlayerId, hostPlayerId);
        }

        public byte GetViewPlayerId(GameState state)
        {
            return IsEnabled ? LocalPlayerId : state.PlayerTurn;
        }

        public bool IsLocalPlayersTurn(GameState state)
        {
            return !IsEnabled || LocalPlayerId == state.PlayerTurn;
        }

        public bool CanControlPlayer(byte playerId)
        {
            return !IsEnabled || playerId == LocalPlayerId;
        }

        public bool CanSaveOrLoad => !IsEnabled || IsHost;
        public bool CanUseAutosave => !IsEnabled || IsHost;
        public bool CanUseSecretCheatPasscode => !IsEnabled || IsHost;
        public bool CanKickPlayers => IsEnabled && IsHost;

        public bool CanOpenCheats()
        {
            return !IsEnabled
                || _cheatAccessPlayers.Contains(LocalPlayerId);
        }

        public bool IsConnected(byte playerId)
        {
            return !IsEnabled || _connectedPlayers.Contains(playerId);
        }

        public bool SetPlayerConnected(byte playerId, bool isConnected)
        {
            bool changed = isConnected
                ? _connectedPlayers.Add(playerId)
                : _connectedPlayers.Remove(playerId);
            if (!changed)
            {
                return false;
            }

            PlayerConnectionChanged?.Invoke(playerId, isConnected);
            Changed?.Invoke();
            return true;
        }

        public bool GrantCheatAccess(byte playerId)
        {
            if (_cheatAccessPlayers.Add(playerId))
            {
                Changed?.Invoke();
                return true;
            }

            return false;
        }

        public bool RevokeCheatAccess(byte playerId)
        {
            if (_cheatAccessPlayers.Remove(playerId))
            {
                Changed?.Invoke();
                return true;
            }

            return false;
        }

        public void UpdateRemoteCursor(byte playerId, Point worldPosition)
        {
            if (CanControlPlayer(playerId))
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            if (_remoteCursors.TryGetValue(playerId, out MultiplayerCursorState? state))
            {
                state.Update(worldPosition, now);
            }
            else
            {
                _remoteCursors[playerId] = new MultiplayerCursorState(playerId, worldPosition, now);
            }

            RemoteCursorChanged?.Invoke(playerId);
        }

        public void RemoveRemoteCursor(byte playerId)
        {
            if (_remoteCursors.Remove(playerId))
            {
                RemoteCursorChanged?.Invoke(playerId);
            }
        }

        public void PublishLocalCursor(Point worldPosition)
        {
            if (IsEnabled)
            {
                LocalCursorMoved?.Invoke(worldPosition);
            }
        }

        private void Configure(MultiplayerRole role, byte localPlayerId, byte hostPlayerId)
        {
            Role = role;
            LocalPlayerId = localPlayerId;
            HostPlayerId = hostPlayerId;
            _connectedPlayers.Clear();
            _connectedPlayers.Add(localPlayerId);
            _cheatAccessPlayers.Clear();
            _remoteCursors.Clear();

            Changed?.Invoke();
        }
    }
}
