using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private const int ChatEveryoneKey = -1;
        private const int MaxChatMessagesPerChannel = 128;
        private const int MaxChatMessageLength = 256;

        private readonly Dictionary<int, List<ChatMessage>> _chatMessagesByChannel = [];
        private readonly Dictionary<int, int> _chatUnreadByChannel = [];
        private readonly HashSet<Guid> _seenChatMessageIds = [];

        internal bool IsChatOpen => _screenHudPresenter?.IsChatOpen == true;

        internal bool IsChatTextInputFocused => _screenHudPresenter?.IsChatTextInputFocused == true;

        internal bool TryHandleChatKey(Key key, Key mappedNavigationKey, ModifierKeys modifiers, bool isRepeat, bool isToggleKey)
        {
            return _screenHudPresenter?.TryHandleChatKey(key, mappedNavigationKey, modifiers, isRepeat, isToggleKey) == true;
        }

        internal bool TryReleaseChatTextInputFromPointerSource(DependencyObject? source)
        {
            return _screenHudPresenter?.TryReleaseChatTextInputFromPointerSource(source) == true;
        }

        internal bool TryReleaseChatTextInput(bool selectActiveChannelButton)
        {
            return _screenHudPresenter?.TryReleaseChatTextInput(selectActiveChannelButton) == true;
        }

        internal IReadOnlyList<ChatChannelInfo> GetChatChannels()
        {
            List<ChatChannelInfo> channels = [];
            byte localPlayer = GetViewPlayerId();
            channels.Add(new ChatChannelInfo(ChatEveryoneKey, null, "Everyone", true));

            for (byte playerId = 0; playerId < _state.NPlayers; ++playerId)
            {
                if (playerId == localPlayer)
                {
                    continue;
                }

                channels.Add(new ChatChannelInfo(playerId, playerId, GetPlayerDisplayName(playerId), false));
            }

            return channels;
        }

        internal IReadOnlyList<ChatMessage> GetChatMessages(int channelKey)
        {
            return _chatMessagesByChannel.TryGetValue(channelKey, out List<ChatMessage>? messages)
                ? messages
                : [];
        }

        internal int GetChatUnreadCount(int channelKey)
        {
            return _chatUnreadByChannel.TryGetValue(channelKey, out int unread) ? unread : 0;
        }

        internal int GetTotalChatUnreadCount()
        {
            int total = 0;
            foreach (int unread in _chatUnreadByChannel.Values)
            {
                total += unread;
            }

            return total;
        }

        internal void MarkChatChannelRead(int channelKey)
        {
            _chatUnreadByChannel.Remove(channelKey);
        }

        internal bool SendMultiplayerChatMessage(byte? targetPlayer, string text)
        {
            if (!IsMultiplayerEnabled)
            {
                return false;
            }

            string normalizedText = NormalizeChatMessageText(text);
            if (normalizedText.Length == 0)
            {
                return false;
            }

            byte localPlayer = GetViewPlayerId();
            if (targetPlayer == localPlayer || (targetPlayer.HasValue && targetPlayer.Value >= _state.NPlayers))
            {
                return false;
            }

            MultiplayerChatMessageCommandPayload payload = new(
                Guid.NewGuid(),
                localPlayer,
                targetPlayer,
                normalizedText,
                DateTime.UtcNow);

            AddChatMessage(payload, isLocalEcho: true);
            string payloadJson = JsonSerializer.Serialize(payload, MultiplayerCommandJsonOptions);
            MultiplayerCommandRequested?.Invoke(MultiplayerCommandTypes.ChatMessage, payloadJson);
            return true;
        }

        internal void ReceiveMultiplayerChatMessage(MultiplayerChatMessageCommandPayload payload)
        {
            AddChatMessage(payload, isLocalEcho: false);
        }

        private void AddChatMessage(MultiplayerChatMessageCommandPayload payload, bool isLocalEcho)
        {
            if (!_seenChatMessageIds.Add(payload.MessageId) || !IsChatVisibleToLocalPlayer(payload))
            {
                return;
            }

            int channelKey = GetChatChannelKey(payload);
            List<ChatMessage> messages = GetOrCreateChatMessageList(channelKey);
            messages.Add(new ChatMessage(payload.MessageId, payload.FromPlayer, payload.ToPlayer, payload.Text, payload.SentUtc));
            if (messages.Count > MaxChatMessagesPerChannel)
            {
                messages.RemoveRange(0, messages.Count - MaxChatMessagesPerChannel);
            }

            bool fromLocalPlayer = payload.FromPlayer == GetViewPlayerId();
            if (!isLocalEcho && !fromLocalPlayer && _screenHudPresenter?.IsChatChannelOpen(channelKey) != true)
            {
                _chatUnreadByChannel[channelKey] = GetChatUnreadCount(channelKey) + 1;
            }

            _screenHudPresenter?.RefreshChatUi();
        }

        private List<ChatMessage> GetOrCreateChatMessageList(int channelKey)
        {
            if (!_chatMessagesByChannel.TryGetValue(channelKey, out List<ChatMessage>? messages))
            {
                messages = [];
                _chatMessagesByChannel[channelKey] = messages;
            }

            return messages;
        }

        private bool IsChatVisibleToLocalPlayer(MultiplayerChatMessageCommandPayload payload)
        {
            if (payload.ToPlayer == null)
            {
                return true;
            }

            byte localPlayer = GetViewPlayerId();
            return payload.FromPlayer == localPlayer || payload.ToPlayer.Value == localPlayer;
        }

        private int GetChatChannelKey(MultiplayerChatMessageCommandPayload payload)
        {
            if (payload.ToPlayer == null)
            {
                return ChatEveryoneKey;
            }

            byte localPlayer = GetViewPlayerId();
            return payload.FromPlayer == localPlayer ? payload.ToPlayer.Value : payload.FromPlayer;
        }

        private static string NormalizeChatMessageText(string text)
        {
            string normalized = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            return normalized.Length <= MaxChatMessageLength
                ? normalized
                : normalized[..MaxChatMessageLength];
        }

        internal readonly record struct ChatChannelInfo(int Key, byte? TargetPlayer, string Title, bool IsEveryone);

        internal sealed record ChatMessage(Guid Id, byte FromPlayer, byte? ToPlayer, string Text, DateTime SentUtc);
    }
}
