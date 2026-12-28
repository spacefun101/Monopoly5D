using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Monopoly5D.Trading;

namespace Monopoly5D
{
    internal static class GamePersistence
    {
        private const int SnapshotVersion = 12;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true
        };

        private static readonly JsonSerializerOptions CompactSerializerOptions = new()
        {
            WriteIndented = false
        };

        private static readonly Action<Token, IReadOnlyList<int>> NoCardEffect = static (_, _) => { };

        public static void Save(GameSession session, string path)
        {
            Save(session, path, metadata: null);
        }

        public static void Save(GameSession session, string path, SaveGameMetadata? metadata)
        {
            GameSnapshot snapshot = CreateSnapshot(session.State, metadata);

            string? directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonSerializer.Serialize(snapshot, SerializerOptions);
            WriteTextAtomically(path, json);
        }

        private static void WriteTextAtomically(string path, string contents)
        {
            string tempPath = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(tempPath, contents);
                if (File.Exists(path))
                {
                    File.Replace(tempPath, path, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(tempPath, path);
                }
            }
            finally
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
        }

        public static GameSession Load(string path, IProgress<double>? progress = null)
        {
            ReportProgress(progress, 0.02);
            string json = File.ReadAllText(path);
            ReportProgress(progress, 0.08);
            return LoadFromJson(json, progress);
        }

        internal static string SaveToJson(GameSession session, SaveGameMetadata? metadata = null)
        {
            GameSnapshot snapshot = CreateSnapshot(session.State, metadata);
            return JsonSerializer.Serialize(snapshot, CompactSerializerOptions);
        }

        internal static object CaptureSnapshot(GameSession session, SaveGameMetadata metadata)
        {
            return CreateSnapshot(session.State, metadata);
        }

        internal static string SerializeCapturedSnapshot(object snapshot)
        {
            if (snapshot is not GameSnapshot gameSnapshot)
            {
                throw new InvalidDataException("Captured data was not a valid game snapshot.");
            }

            return JsonSerializer.Serialize(gameSnapshot, CompactSerializerOptions);
        }

        internal static GameSession LoadFromJson(string json, IProgress<double>? progress = null)
        {
            ReportProgress(progress, 0.12);
            GameSnapshot? snapshot = JsonSerializer.Deserialize<GameSnapshot>(json, SerializerOptions);
            if (snapshot == null)
            {
                throw new InvalidDataException("Failed to parse saved game.");
            }
            if (snapshot.Version < 1 || snapshot.Version > SnapshotVersion)
            {
                throw new InvalidDataException($"Unsupported save version: {snapshot.Version}.");
            }

            MigrateCloningVatCost(snapshot);

            GameSession session = snapshot.Version >= 2 && snapshot.Definition != null
                ? new(DeserializeDefinition(snapshot.Definition))
                : new();
            ReportProgress(progress, 0.18);
            RestoreSnapshot(session, snapshot, progress);
            return session;
        }

        internal static SaveGameMetadata? RestoreFromJson(GameSession session, string json)
        {
            return RestoreFromPreparedSnapshot(session, PrepareSnapshotForRestore(json));
        }

        internal static object PrepareSnapshotForRestore(string json)
        {
            GameSnapshot? snapshot = JsonSerializer.Deserialize<GameSnapshot>(json, SerializerOptions);
            if (snapshot == null)
            {
                throw new InvalidDataException("Failed to parse saved game.");
            }

            if (snapshot.Version < 1 || snapshot.Version > SnapshotVersion)
            {
                throw new InvalidDataException($"Unsupported save version: {snapshot.Version}.");
            }

            MigrateCloningVatCost(snapshot);

            return snapshot;
        }

        private static void MigrateCloningVatCost(GameSnapshot snapshot)
        {
            if (snapshot.Version >= 12) return;

            static void UpdateCard(CardSnapshot card)
            {
                if (card.VisualKind == CardVisualKind.CloningVat && card.Values is [200, ..])
                {
                    card.Values[0] = 50;
                    card.Description = "Keep this card. Play and spend $50 and a DNA sample to create that player's token at one of your tokens. Clones cannot be spliced.";
                }
            }

            foreach (CardSnapshot card in (snapshot.ChanceDeck ?? []).Concat(snapshot.CommunityChestDeck ?? [])) UpdateCard(card);
            foreach (TimelineSnapshot timeline in snapshot.Timelines ?? [])
            {
                foreach (BoardSnapshot board in timeline.Boards ?? [])
                {
                    foreach (List<CardSnapshot> cards in board.Cards ?? [])
                    {
                        foreach (CardSnapshot card in cards ?? []) UpdateCard(card);
                    }
                }
            }

            if (snapshot.Definition != null)
            {
                foreach (CardDefinitionSnapshot card in (snapshot.Definition.ChanceDeck ?? []).Concat(snapshot.Definition.CommunityChestDeck ?? []))
                {
                    if (card.VisualKind == CardVisualKind.CloningVat && card.Values is [200, ..])
                    {
                        card.Values[0] = 50;
                        card.Description = "Keep this card. Play and spend $50 and a DNA sample to create that player's token at one of your tokens. Clones cannot be spliced.";
                    }
                }
            }
        }

        internal static SaveGameMetadata? RestoreFromPreparedSnapshot(GameSession session, object preparedSnapshot)
        {
            if (preparedSnapshot is not GameSnapshot snapshot)
            {
                throw new InvalidDataException("Prepared save data was not a valid game snapshot.");
            }

            RestoreSnapshot(session, snapshot);
            return snapshot.Metadata;
        }

        internal static (SaveGameMetadata? Metadata, SnapshotRestoreChanges Changes) RestoreFromPreparedSnapshotIncremental(
            GameSession session,
            object preparedSnapshot)
        {
            if (preparedSnapshot is not GameSnapshot snapshot)
            {
                throw new InvalidDataException("Prepared save data was not a valid game snapshot.");
            }

            SnapshotRestoreChanges changes = new();
            if (!CanRestoreSnapshotIncrementally(session.State, snapshot))
            {
                RestoreSnapshot(session, snapshot);
                changes.RequiresFullRender = true;
                changes.RefreshHud = true;
                changes.RefreshMultiplayerContext = true;
                return (snapshot.Metadata, changes);
            }

            try
            {
                RestoreSnapshotIncremental(session, snapshot, changes);
            }
            catch (InvalidDataException)
            {
                RestoreSnapshot(session, snapshot);
                changes = new SnapshotRestoreChanges
                {
                    RequiresFullRender = true,
                    RefreshHud = true,
                    RefreshMultiplayerContext = true
                };
            }

            return (snapshot.Metadata, changes);
        }

        internal static string SaveTradeProposalToJson(TradeProposal proposal)
        {
            TradeProposalSnapshot snapshot = SerializeTradeProposal(proposal);
            return JsonSerializer.Serialize(snapshot, SerializerOptions);
        }

        internal static TradeProposal LoadTradeProposalFromJson(GameState state, GameEngine engine, string json)
        {
            TradeProposalSnapshot? snapshot = JsonSerializer.Deserialize<TradeProposalSnapshot>(json, SerializerOptions);
            if (snapshot == null)
            {
                throw new InvalidDataException("Failed to parse trade proposal.");
            }

            return RestoreTradeProposal(state, snapshot, engine);
        }

        public static SaveGameMetadata? ReadMetadata(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            string json = File.ReadAllText(path);
            GameSnapshot? snapshot = JsonSerializer.Deserialize<GameSnapshot>(json, SerializerOptions);
            return snapshot?.Metadata;
        }

        private static GameSnapshot CreateSnapshot(GameState state, SaveGameMetadata? metadata)
        {
            GameSnapshot snapshot = new()
            {
                Version = SnapshotVersion,
                NPlayers = state.NPlayers,
                HardBankruptcy = state.HardBankruptcy,
                JailPresent = state.JailPresent,
                ForceAuctions = state.ForceAuctions,
                StrictPresence = state.StrictPresence,
                WinCondition = state.WinCondition,
                TravelCarryMoneyLimit = state.TravelCarryMoneyLimit,
                TravelCarryCardLimit = state.TravelCarryCardLimit,
                PlayerTurn = state.PlayerTurn,
                IsGameEnded = state.IsGameEnded,
                Winners = [.. state.Winners],
                Definition = SerializeDefinition(state.Definition),
                BankruptPlayers = [.. state.BankruptPlayers],
                ChanceDeck = SerializeCardList(state.ChanceDeck),
                CommunityChestDeck = SerializeCardList(state.CommunityChestDeck),
                Marketplace = SerializeMarketplace(state.Marketplace),
                Metadata = metadata,
                EventLog = SerializeEventLog(state.EventLog)
            };

            foreach (Timeline timeline in state.Timelines)
            {
                TimelineSnapshot timelineSnapshot = new()
                {
                    Dimension = timeline.Dimension,
                    StartingPlayer = timeline.StartingPlayer,
                    FrozenTimer = timeline.FrozenTimer,
                    Ended = timeline.Ended
                };

                foreach (Board board in timeline.Boards)
                {
                    BoardSnapshot boardSnapshot = new()
                    {
                        Dimension = board.Dimension,
                        Month = board.Month,
                        ParentDimension = board.Parent?.Dimension,
                        ParentMonth = board.Parent?.Month,
                        Bankruptcies = [.. board.Bankruptcies],
                        Money = [.. board.Money],
                        Owners = [.. board.Owners],
                        PropertyValues = [.. board.PropertyValues],
                        Cards = SerializeCards(board.Cards),
                        Tokens = [.. board.Tokens.Select(SerializeToken)],
                        FutureTokens = [.. board.FutureTokens.Select(SerializeToken)]
                    };

                    timelineSnapshot.Boards.Add(boardSnapshot);
                }

                snapshot.Timelines.Add(timelineSnapshot);
            }

            return snapshot;
        }

        private static void RestoreSnapshot(GameSession session, GameSnapshot snapshot, IProgress<double>? progress = null)
        {
            GameState state = session.State;
            GameEngine engine = session.Engine;
            ReportProgress(progress, 0.20);

            state.NPlayers = snapshot.NPlayers;
            state.HardBankruptcy = snapshot.HardBankruptcy;
            state.JailPresent = snapshot.Version >= 6 ? snapshot.JailPresent : true;
            state.ForceAuctions = snapshot.Version >= 8 && snapshot.ForceAuctions;
            state.StrictPresence = snapshot.Version >= 9 ? snapshot.StrictPresence : true;
            state.WinCondition = snapshot.WinCondition;
            state.TravelCarryMoneyLimit = snapshot.Version >= 4 ? snapshot.TravelCarryMoneyLimit : 1000;
            state.TravelCarryCardLimit = snapshot.Version >= 4 ? snapshot.TravelCarryCardLimit : 3;
            if (snapshot.Metadata?.PlayerNames is { Length: > 0 } playerNames)
            {
                state.SetPlayerNames(playerNames);
            }

            state.PlayerTurn = snapshot.PlayerTurn < state.NPlayers ? snapshot.PlayerTurn : (byte)0;
            state.ClearGameEnd();

            state.BankruptPlayers.Clear();
            state.BankruptPlayers.AddRange(snapshot.BankruptPlayers ?? []);

            state.Marketplace.Clear();
            state.Timelines.Clear();
            state.Blocks.Clear();
            state.ChanceDeck.Clear();
            state.CommunityChestDeck.Clear();
            Array.Clear(state.Spaces, 0, state.Spaces.Length);

            engine.SetupSpaces();
            engine.SetupDecks();
            ReportProgress(progress, 0.28);

            state.ChanceDeck.Clear();
            state.ChanceDeck.AddRange(DeserializeCardList(snapshot.ChanceDeck, engine));
            state.CommunityChestDeck.Clear();
            state.CommunityChestDeck.AddRange(DeserializeCardList(snapshot.CommunityChestDeck, engine));
            ReportProgress(progress, 0.34);

            List<TimelineSnapshot> timelineSnapshots = (snapshot.Timelines ?? [])
                .OrderBy(t => t.Dimension)
                .ToList();
            int totalTimelines = Math.Max(1, timelineSnapshots.Count);
            int totalBoards = Math.Max(1, timelineSnapshots.Sum(t => t.Boards?.Count ?? 0));
            int restoredTimelines = 0;
            int restoredBoards = 0;
            int restoredTokenBoards = 0;

            Dictionary<(int Dimension, int Month), Board> boardLookup = [];
            Dictionary<(int Dimension, int Month), BoardSnapshot> boardSnapshotLookup = [];

            foreach (TimelineSnapshot timelineSnapshot in timelineSnapshots)
            {
                if (timelineSnapshot.Dimension != state.Timelines.Count)
                {
                    throw new InvalidDataException("Timeline dimensions are not contiguous.");
                }

                List<BoardSnapshot> boardSnapshots = (timelineSnapshot.Boards ?? [])
                    .OrderBy(b => b.Month)
                    .ToList();
                if (boardSnapshots.Count == 0)
                {
                    throw new InvalidDataException("Every timeline must contain at least one board.");
                }

                Timeline timeline = new(state, timelineSnapshot.Dimension, timelineSnapshot.StartingPlayer);
                timeline.RestoreFrozenTimer(timelineSnapshot.FrozenTimer);
                timeline.Ended = snapshot.Version >= 5 && timelineSnapshot.Ended;
                state.Timelines.Add(timeline);
                ++restoredTimelines;
                ReportProgress(progress, Lerp(0.34, 0.44, restoredTimelines / (double)totalTimelines));

                foreach (BoardSnapshot boardSnapshot in boardSnapshots)
                {
                    List<Card>[] cards = DeserializeCards(boardSnapshot.Cards, state.NPlayers, engine);

                    Board board = new(
                        state,
                        boardSnapshot.Dimension,
                        boardSnapshot.Month,
                        parent: null,
                        bankruptcies: NormalizeArray(boardSnapshot.Bankruptcies, state.NPlayers, false),
                        money: NormalizeArray(boardSnapshot.Money, state.NPlayers, 0),
                        cards: cards,
                        owners: NormalizeOwnerArray(boardSnapshot.Owners, state.BoardSize, state.NPlayers),
                        propertyValues: NormalizeArray(boardSnapshot.PropertyValues, state.BoardSize, (byte)1));

                    timeline.Boards.Add(board);
                    boardLookup[(board.Dimension, board.Month)] = board;
                    boardSnapshotLookup[(board.Dimension, board.Month)] = boardSnapshot;
                    ++restoredBoards;
                    ReportProgress(progress, Lerp(0.44, 0.68, restoredBoards / (double)totalBoards));
                }
            }

            foreach ((int dimension, int month) in boardLookup.Keys.ToList())
            {
                Board board = boardLookup[(dimension, month)];
                BoardSnapshot boardSnapshot = boardSnapshotLookup[(dimension, month)];

                if (boardSnapshot.ParentDimension.HasValue && boardSnapshot.ParentMonth.HasValue
                    && boardLookup.TryGetValue((boardSnapshot.ParentDimension.Value, boardSnapshot.ParentMonth.Value), out Board? parent))
                {
                    board.SetParent(parent);
                }

                board.Tokens.Clear();
                foreach (TokenSnapshot tokenSnapshot in boardSnapshot.Tokens ?? [])
                {
                    board.Tokens.Add(DeserializeToken(tokenSnapshot, state));
                }

                board.FutureTokens.Clear();
                foreach (TokenSnapshot tokenSnapshot in boardSnapshot.FutureTokens ?? [])
                {
                    board.FutureTokens.Add(DeserializeToken(tokenSnapshot, state));
                }

                ++restoredTokenBoards;
                ReportProgress(progress, Lerp(0.68, 0.82, restoredTokenBoards / (double)totalBoards));
            }

            state.RestoreGameEnd(snapshot.Version >= 5 && snapshot.IsGameEnded, snapshot.Winners);
            ReportProgress(progress, 0.86);
            RestoreMarketplace(state, snapshot.Marketplace, engine);
            ReportProgress(progress, 0.92);
            state.EventLog.Restore(DeserializeEventLog(snapshot.EventLog, engine));
            state.RebuildActiveTokens();
            ReportProgress(progress, 0.98);
        }

        private static bool CanRestoreSnapshotIncrementally(GameState state, GameSnapshot snapshot)
        {
            if (state.NPlayers != snapshot.NPlayers || state.Timelines.Count == 0)
            {
                return false;
            }

            List<TimelineSnapshot> timelineSnapshots = (snapshot.Timelines ?? [])
                .OrderBy(t => t.Dimension)
                .ToList();
            if (timelineSnapshots.Count < state.Timelines.Count)
            {
                return false;
            }

            for (int i = 0; i < state.Timelines.Count; ++i)
            {
                Timeline timeline = state.Timelines[i];
                TimelineSnapshot timelineSnapshot = timelineSnapshots[i];
                if (timelineSnapshot.Dimension != timeline.Dimension
                    || timelineSnapshot.StartingPlayer != timeline.StartingPlayer)
                {
                    return false;
                }

                List<BoardSnapshot> boardSnapshots = (timelineSnapshot.Boards ?? [])
                    .OrderBy(b => b.Month)
                    .ToList();
                if (boardSnapshots.Count < timeline.Boards.Count)
                {
                    return false;
                }

                for (int boardIndex = 0; boardIndex < timeline.Boards.Count; ++boardIndex)
                {
                    Board board = timeline.Boards[boardIndex];
                    BoardSnapshot boardSnapshot = boardSnapshots[boardIndex];
                    if (boardSnapshot.Dimension != board.Dimension
                        || boardSnapshot.Month != board.Month
                        || !BoardParentMatchesSnapshot(board, boardSnapshot))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private static void RestoreSnapshotIncremental(
            GameSession session,
            GameSnapshot snapshot,
            SnapshotRestoreChanges changes)
        {
            GameState state = session.State;
            GameEngine engine = session.Engine;

            bool gameEndChanged = state.IsGameEnded != (snapshot.Version >= 5 && snapshot.IsGameEnded)
                || !state.Winners.SequenceEqual(snapshot.Winners ?? []);

            state.NPlayers = snapshot.NPlayers;
            if (state.HardBankruptcy != snapshot.HardBankruptcy
                || state.JailPresent != (snapshot.Version >= 6 ? snapshot.JailPresent : true)
                || state.ForceAuctions != (snapshot.Version >= 8 && snapshot.ForceAuctions)
                || state.StrictPresence != (snapshot.Version >= 9 ? snapshot.StrictPresence : true)
                || state.WinCondition != snapshot.WinCondition
                || state.TravelCarryMoneyLimit != (snapshot.Version >= 4 ? snapshot.TravelCarryMoneyLimit : 1000)
                || state.TravelCarryCardLimit != (snapshot.Version >= 4 ? snapshot.TravelCarryCardLimit : 3))
            {
                changes.RefreshHud = true;
            }

            state.HardBankruptcy = snapshot.HardBankruptcy;
            state.JailPresent = snapshot.Version >= 6 ? snapshot.JailPresent : true;
            state.ForceAuctions = snapshot.Version >= 8 && snapshot.ForceAuctions;
            state.StrictPresence = snapshot.Version >= 9 ? snapshot.StrictPresence : true;
            state.WinCondition = snapshot.WinCondition;
            state.TravelCarryMoneyLimit = snapshot.Version >= 4 ? snapshot.TravelCarryMoneyLimit : 1000;
            state.TravelCarryCardLimit = snapshot.Version >= 4 ? snapshot.TravelCarryCardLimit : 3;

            if (snapshot.Metadata?.PlayerNames is { Length: > 0 } playerNames
                && PlayerNamesChanged(state, playerNames))
            {
                state.SetPlayerNames(playerNames);
                changes.RefreshHud = true;
                changes.RefreshMultiplayerContext = true;
            }

            if (state.PlayerTurn != snapshot.PlayerTurn)
            {
                state.PlayerTurn = snapshot.PlayerTurn;
                changes.RefreshHud = true;
                changes.RefreshMultiplayerContext = true;
            }

            if (!state.BankruptPlayers.SequenceEqual(snapshot.BankruptPlayers ?? []))
            {
                state.BankruptPlayers.Clear();
                state.BankruptPlayers.AddRange(snapshot.BankruptPlayers ?? []);
                foreach (Timeline timeline in state.Timelines)
                {
                    foreach (Board board in timeline.Boards)
                    {
                        changes.MarkAllBanks(board, state.NPlayers);
                    }
                }

                changes.RefreshHud = true;
            }

            RestoreDeckIfChanged(state.ChanceDeck, snapshot.ChanceDeck, engine);
            RestoreDeckIfChanged(state.CommunityChestDeck, snapshot.CommunityChestDeck, engine);

            Dictionary<(int Dimension, int Month), Board> boardLookup = [];
            foreach (Timeline timeline in state.Timelines)
            {
                foreach (Board board in timeline.Boards)
                {
                    boardLookup[(board.Dimension, board.Month)] = board;
                }
            }

            List<TimelineSnapshot> timelineSnapshots = (snapshot.Timelines ?? [])
                .OrderBy(t => t.Dimension)
                .ToList();
            foreach (TimelineSnapshot timelineSnapshot in timelineSnapshots)
            {
                RestoreTimelineIncremental(state, engine, timelineSnapshot, boardLookup, changes);
            }

            if (gameEndChanged)
            {
                state.RestoreGameEnd(snapshot.Version >= 5 && snapshot.IsGameEnded, snapshot.Winners);
                changes.RefreshHud = true;
            }
            else
            {
                state.RebuildActiveTokens();
            }

            state.Marketplace.Clear();
            RestoreMarketplace(state, snapshot.Marketplace, engine);
            state.EventLog.Restore(DeserializeEventLog(snapshot.EventLog, engine));
            changes.RefreshHud = true;
            MarkChangedPastBoardsForFullRender(state, changes);
        }

        private static void RestoreTimelineIncremental(
            GameState state,
            GameEngine engine,
            TimelineSnapshot timelineSnapshot,
            Dictionary<(int Dimension, int Month), Board> boardLookup,
            SnapshotRestoreChanges changes)
        {
            if (timelineSnapshot.Dimension > state.Timelines.Count)
            {
                throw new InvalidDataException("Timeline dimensions are not contiguous.");
            }

            Timeline timeline;
            bool isNewTimeline = timelineSnapshot.Dimension == state.Timelines.Count;
            if (isNewTimeline)
            {
                timeline = new Timeline(state, timelineSnapshot.Dimension, timelineSnapshot.StartingPlayer);
                state.Timelines.Add(timeline);
                changes.MarkTimeline(timeline);
                changes.RefreshHud = true;
            }
            else
            {
                timeline = state.Timelines[timelineSnapshot.Dimension];
                if (timeline.StartingPlayer != timelineSnapshot.StartingPlayer)
                {
                    throw new InvalidDataException("Timeline starting player changed.");
                }
            }

            bool ended = timelineSnapshot.Ended;
            if (timeline.FrozenTimer != timelineSnapshot.FrozenTimer || timeline.Ended != ended)
            {
                timeline.RestoreFrozenTimer(timelineSnapshot.FrozenTimer);
                timeline.Ended = ended;
                changes.MarkTimeline(timeline);
                changes.RefreshHud = true;
            }

            List<BoardSnapshot> boardSnapshots = (timelineSnapshot.Boards ?? [])
                .OrderBy(b => b.Month)
                .ToList();
            if (boardSnapshots.Count == 0)
            {
                throw new InvalidDataException("Every timeline must contain at least one board.");
            }

            if (boardSnapshots.Count < timeline.Boards.Count)
            {
                throw new InvalidDataException("Snapshot removed boards from a timeline.");
            }

            for (int i = 0; i < boardSnapshots.Count; ++i)
            {
                BoardSnapshot boardSnapshot = boardSnapshots[i];
                if (i < timeline.Boards.Count)
                {
                    Board board = timeline.Boards[i];
                    if (board.Dimension != boardSnapshot.Dimension
                        || board.Month != boardSnapshot.Month
                        || !BoardParentMatchesSnapshot(board, boardSnapshot))
                    {
                        throw new InvalidDataException("Board identity changed.");
                    }

                    RestoreBoardIncremental(board, boardSnapshot, engine, changes);
                    continue;
                }

                Board? parent = ResolveBoardParent(boardSnapshot, boardLookup);
                Board newBoard = new(
                    state,
                    boardSnapshot.Dimension,
                    boardSnapshot.Month,
                    parent,
                    NormalizeArray(boardSnapshot.Bankruptcies, state.NPlayers, false),
                    NormalizeArray(boardSnapshot.Money, state.NPlayers, 0),
                    DeserializeCards(boardSnapshot.Cards, state.NPlayers, engine),
                    NormalizeOwnerArray(boardSnapshot.Owners, state.BoardSize, state.NPlayers),
                    NormalizeArray(boardSnapshot.PropertyValues, state.BoardSize, (byte)1));

                foreach (TokenSnapshot tokenSnapshot in boardSnapshot.Tokens ?? [])
                {
                    newBoard.Tokens.Add(DeserializeToken(tokenSnapshot, state));
                }

                foreach (TokenSnapshot tokenSnapshot in boardSnapshot.FutureTokens ?? [])
                {
                    newBoard.FutureTokens.Add(DeserializeToken(tokenSnapshot, state));
                }

                timeline.Boards.Add(newBoard);
                boardLookup[(newBoard.Dimension, newBoard.Month)] = newBoard;
                changes.MarkTimeline(timeline);
                changes.RefreshHud = true;
            }
        }

        private static void RestoreBoardIncremental(
            Board board,
            BoardSnapshot boardSnapshot,
            GameEngine engine,
            SnapshotRestoreChanges changes)
        {
            bool[] bankruptcies = NormalizeArray(boardSnapshot.Bankruptcies, board.State.NPlayers, false);
            for (byte playerId = 0; playerId < bankruptcies.Length; ++playerId)
            {
                if (board.Bankruptcies[playerId] == bankruptcies[playerId])
                {
                    continue;
                }

                board.Bankruptcies[playerId] = bankruptcies[playerId];
                changes.MarkBank(board, playerId);
            }

            int[] money = NormalizeArray(boardSnapshot.Money, board.State.NPlayers, 0);
            for (byte playerId = 0; playerId < money.Length; ++playerId)
            {
                if (board.Money[playerId] == money[playerId])
                {
                    continue;
                }

                board.Money[playerId] = money[playerId];
                changes.MarkBank(board, playerId);
            }

            List<CardSnapshot>[] cardSnapshots = boardSnapshot.Cards ?? [];
            for (byte playerId = 0; playerId < board.Cards.Length; ++playerId)
            {
                List<CardSnapshot>? playerCardSnapshots = playerId < cardSnapshots.Length ? cardSnapshots[playerId] : null;
                if (CardListsMatch(board.Cards[playerId], playerCardSnapshots))
                {
                    continue;
                }

                board.Cards[playerId].Clear();
                board.Cards[playerId].AddRange(DeserializeCardList(playerCardSnapshots, engine));
                changes.MarkBank(board, playerId);
                changes.RefreshHud = true;
            }

            byte[] owners = NormalizeOwnerArray(boardSnapshot.Owners, board.State.BoardSize, board.State.NPlayers);
            byte[] propertyValues = NormalizeArray(boardSnapshot.PropertyValues, board.State.BoardSize, (byte)1);
            for (int i = 0; i < board.State.BoardSize; ++i)
            {
                byte spaceIndex = checked((byte)i);
                bool changed = false;
                if (board.Owners[spaceIndex] != owners[spaceIndex])
                {
                    board.Owners[spaceIndex] = owners[spaceIndex];
                    changed = true;
                }

                if (board.PropertyValues[spaceIndex] != propertyValues[spaceIndex])
                {
                    board.PropertyValues[spaceIndex] = propertyValues[spaceIndex];
                    changed = true;
                }

                if (changed)
                {
                    changes.MarkSpace(board, spaceIndex);
                    changes.RefreshHud = true;
                }
            }

            RestoreBoardTokensIncremental(board, boardSnapshot, changes);
        }

        private static void RestoreBoardTokensIncremental(
            Board board,
            BoardSnapshot boardSnapshot,
            SnapshotRestoreChanges changes)
        {
            bool tokensChanged = !TokenListsMatch(board.Tokens, boardSnapshot.Tokens)
                || !TokenListsMatch(board.FutureTokens, boardSnapshot.FutureTokens);
            if (!tokensChanged)
            {
                return;
            }

            foreach (Token token in board.Tokens)
            {
                changes.RemovedTokenVisuals.Add(token);
            }

            board.Tokens.Clear();
            foreach (TokenSnapshot tokenSnapshot in boardSnapshot.Tokens ?? [])
            {
                board.Tokens.Add(DeserializeToken(tokenSnapshot, board.State));
            }

            board.FutureTokens.Clear();
            foreach (TokenSnapshot tokenSnapshot in boardSnapshot.FutureTokens ?? [])
            {
                board.FutureTokens.Add(DeserializeToken(tokenSnapshot, board.State));
            }

            foreach (Token token in board.Tokens)
            {
                changes.UpdatedTokenVisuals.Add(token);
            }

            changes.RefreshHud = true;
        }

        private static void RestoreDeckIfChanged(List<Card> deck, List<CardSnapshot>? snapshots, GameEngine engine)
        {
            if (CardListsMatch(deck, snapshots))
            {
                return;
            }

            deck.Clear();
            deck.AddRange(DeserializeCardList(snapshots, engine));
        }

        private static Board? ResolveBoardParent(BoardSnapshot boardSnapshot, Dictionary<(int Dimension, int Month), Board> boardLookup)
        {
            if (!boardSnapshot.ParentDimension.HasValue || !boardSnapshot.ParentMonth.HasValue)
            {
                return null;
            }

            if (!boardLookup.TryGetValue((boardSnapshot.ParentDimension.Value, boardSnapshot.ParentMonth.Value), out Board? parent))
            {
                throw new InvalidDataException("Board parent was missing from snapshot.");
            }

            return parent;
        }

        private static bool BoardParentMatchesSnapshot(Board board, BoardSnapshot snapshot)
        {
            if (!snapshot.ParentDimension.HasValue || !snapshot.ParentMonth.HasValue)
            {
                return board.Parent == null;
            }

            return board.Parent != null
                && board.Parent.Dimension == snapshot.ParentDimension.Value
                && board.Parent.Month == snapshot.ParentMonth.Value;
        }

        private static bool PlayerNamesChanged(GameState state, IReadOnlyList<string> names)
        {
            for (byte playerId = 0; playerId < state.NPlayers; ++playerId)
            {
                string snapshotName = playerId < names.Count ? names[playerId] : $"Player{playerId + 1}";
                if (!string.Equals(state.GetPlayerName(playerId), snapshotName, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool CardListsMatch(IReadOnlyList<Card> cards, IReadOnlyList<CardSnapshot>? snapshots)
        {
            int snapshotCount = snapshots?.Count ?? 0;
            if (cards.Count != snapshotCount)
            {
                return false;
            }

            if (snapshots == null)
            {
                return true;
            }

            for (int i = 0; i < cards.Count; ++i)
            {
                if (!CardMatchesSnapshot(cards[i], snapshots[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool CardMatchesSnapshot(Card card, CardSnapshot snapshot)
        {
            return string.Equals(card.Title, snapshot.Title ?? string.Empty, StringComparison.Ordinal)
                && string.Equals(card.Description, snapshot.Description ?? string.Empty, StringComparison.Ordinal)
                && card.VisualKind == snapshot.VisualKind
                && card.EffectKind == ResolveCardEffectKind(snapshot)
                && card.Values.SequenceEqual(snapshot.Values ?? []);
        }

        private static bool TokenListsMatch(IReadOnlyList<Token> tokens, IReadOnlyList<TokenSnapshot>? snapshots)
        {
            int snapshotCount = snapshots?.Count ?? 0;
            if (tokens.Count != snapshotCount)
            {
                return false;
            }

            if (snapshots == null)
            {
                return true;
            }

            for (int i = 0; i < tokens.Count; ++i)
            {
                if (!TokenMatchesSnapshot(tokens[i], snapshots[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TokenMatchesSnapshot(Token token, TokenSnapshot snapshot)
        {
            return token.PlayerId == snapshot.PlayerId
                && token.Position == ResolveTokenSnapshotPosition(snapshot, token.State)
                && token.Month == snapshot.Month
                && token.Dimension == snapshot.Dimension
                && token.CanRoll == snapshot.CanRoll
                && token.JailTurns == snapshot.JailTurns
                && token.DoublesRolled == snapshot.DoublesRolled
                && token.JailPasses == snapshot.JailPasses
                && token.DNASpliced == (snapshot.DNASpliced || snapshot.DnaSampledThisTurn);
        }

        private static void MarkChangedPastBoardsForFullRender(GameState state, SnapshotRestoreChanges changes)
        {
            foreach (Board board in changes.SpaceVisuals.Keys.Concat(changes.BankVisuals.Keys).Distinct())
            {
                if (!IsLatestBoard(state, board))
                {
                    changes.RequiresFullRender = true;
                    return;
                }
            }

            foreach (Token token in changes.UpdatedTokenVisuals)
            {
                Board? board = token.GetBoard();
                if (board != null && !IsLatestBoard(state, board))
                {
                    changes.RequiresFullRender = true;
                    return;
                }
            }
        }

        private static bool IsLatestBoard(GameState state, Board board)
        {
            return board.Dimension >= 0
                && board.Dimension < state.Timelines.Count
                && state.Timelines[board.Dimension].Boards.Count > 0
                && ReferenceEquals(state.Timelines[board.Dimension].Boards[^1], board);
        }

        private static void ReportProgress(IProgress<double>? progress, double value)
        {
            progress?.Report(Math.Clamp(value, 0.0, 1.0));
        }

        private static double Lerp(double start, double end, double amount)
        {
            return start + (end - start) * Math.Clamp(amount, 0.0, 1.0);
        }

        private static TokenSnapshot SerializeToken(Token token)
        {
            return new TokenSnapshot
            {
                PlayerId = token.PlayerId,
                Position = token.SpaceIndex,
                PositionSection = token.Position.Section,
                PositionIndex = token.Position.Index,
                Month = token.Month,
                Dimension = token.Dimension,
                CanRoll = token.CanRoll,
                JailTurns = token.JailTurns,
                DoublesRolled = token.DoublesRolled,
                JailPasses = token.JailPasses,
                DNASpliced = token.DNASpliced
            };
        }

        private static Token DeserializeToken(TokenSnapshot snapshot, GameState state)
        {
            if (snapshot.PlayerId >= state.NPlayers)
            {
                throw new InvalidDataException("Saved token contains an invalid player id.");
            }

            BoardPosition position = ResolveTokenSnapshotPosition(snapshot, state);
            if (!state.Definition.TryGetSpaceIndex(position, out _))
            {
                throw new InvalidDataException("Saved token contains an invalid board position.");
            }

            return new Token(
                state,
                snapshot.PlayerId,
                position,
                snapshot.Month,
                snapshot.Dimension,
                snapshot.CanRoll,
                snapshot.JailTurns,
                snapshot.DoublesRolled,
                snapshot.JailPasses,
                snapshot.DNASpliced || snapshot.DnaSampledThisTurn);
        }

        private static BoardPosition ResolveTokenSnapshotPosition(TokenSnapshot snapshot, GameState state)
        {
            if (snapshot.PositionIndex.HasValue)
            {
                return new BoardPosition(snapshot.PositionSection ?? 0, snapshot.PositionIndex.Value);
            }

            if (snapshot.Position >= state.BoardSize)
            {
                throw new InvalidDataException("Saved token contains an invalid legacy board position.");
            }

            return state.Definition.GetPosition(snapshot.Position);
        }

        private static List<CardSnapshot> SerializeCardList(List<Card> cards)
        {
            List<CardSnapshot> snapshots = [];
            foreach (Card card in cards)
            {
                snapshots.Add(new CardSnapshot
                {
                    Title = card.Title,
                    Description = card.Description,
                    Values = [.. card.Values],
                    VisualKind = card.VisualKind,
                    EffectKind = card.EffectKind,
                    EffectName = card.Effect?.Method.Name ?? string.Empty
                });
            }

            return snapshots;
        }

        private static List<Card> DeserializeCardList(List<CardSnapshot>? snapshots, GameEngine engine)
        {
            List<Card> cards = [];
            foreach (CardSnapshot snapshot in snapshots ?? [])
            {
                CardEffectKind effectKind = ResolveCardEffectKind(snapshot);
                cards.Add(new Card(
                    snapshot.Title ?? string.Empty,
                    snapshot.Description ?? string.Empty,
                    snapshot.Values ?? [],
                    ResolveCardEffect(snapshot, engine),
                    snapshot.VisualKind,
                    effectKind));
            }

            return cards;
        }

        private static List<CardSnapshot>[] SerializeCards(List<Card>[] cards)
        {
            List<CardSnapshot>[] result = new List<CardSnapshot>[cards.Length];
            for (int i = 0; i < cards.Length; ++i)
            {
                result[i] = [];
                foreach (Card card in cards[i])
                {
                    result[i].Add(new CardSnapshot
                    {
                        Title = card.Title,
                        Description = card.Description,
                        Values = [.. card.Values],
                        VisualKind = card.VisualKind,
                        EffectKind = card.EffectKind,
                        EffectName = card.Effect?.Method.Name ?? string.Empty
                    });
                }
            }

            return result;
        }

        private static List<Card>[] DeserializeCards(List<CardSnapshot>[]? snapshots, int nPlayers, GameEngine engine)
        {
            List<Card>[] cards = new List<Card>[nPlayers];
            for (int i = 0; i < nPlayers; ++i)
            {
                cards[i] = [];
                if (snapshots == null || i >= snapshots.Length)
                {
                    continue;
                }

                foreach (CardSnapshot snapshot in snapshots[i])
                {
                    CardEffectKind effectKind = ResolveCardEffectKind(snapshot);
                    cards[i].Add(new Card(
                        snapshot.Title ?? string.Empty,
                        snapshot.Description ?? string.Empty,
                        snapshot.Values ?? [],
                        ResolveCardEffect(snapshot, engine),
                        snapshot.VisualKind,
                        effectKind));
                }
            }

            return cards;
        }

        private static MarketplaceSnapshot SerializeMarketplace(Marketplace marketplace)
        {
            MarketplaceSnapshot snapshot = new();
            foreach (TradeProposal proposal in marketplace.Proposals)
            {
                snapshot.Proposals.Add(SerializeTradeProposal(proposal));
            }

            return snapshot;
        }

        private static TradeProposalSnapshot SerializeTradeProposal(TradeProposal proposal)
        {
            TradeProposalSnapshot snapshot = new()
            {
                Name = proposal.Name,
                OfferingPlayer = proposal.OfferingPlayer,
                ReceivingPlayer = proposal.ReceivingPlayer,
                TradeGroupId = proposal.TradeGroupId.ToString(),
                IsDraft = proposal.IsDraft,
                SeenByOfferer = proposal.SeenByOfferer,
                SeenByOfferee = proposal.SeenByOfferee,
                AcceptedPlayers = [.. proposal.AcceptedPlayers]
            };

            foreach (TimelineTradeProposal timelineTrade in proposal.TimelineTrades)
            {
                snapshot.TimelineTrades.Add(SerializeTimelineTradeProposal(timelineTrade));
            }

            return snapshot;
        }

        private static TimelineTradeProposalSnapshot SerializeTimelineTradeProposal(TimelineTradeProposal timelineTrade)
        {
            TimelineTradeProposalSnapshot snapshot = new()
            {
                Dimension = timelineTrade.Dimension,
                OfferedMoney = timelineTrade.OfferedMoney.Value,
                RequestedMoney = timelineTrade.RequestedMoney.Value,
                SeenByOfferer = timelineTrade.SeenByOfferer,
                SeenByOfferee = timelineTrade.SeenByOfferee,
                CapitalSeenByOfferer = timelineTrade.CapitalSeenByOfferer,
                CapitalSeenByOfferee = timelineTrade.CapitalSeenByOfferee,
                PropertiesSeenByOfferer = timelineTrade.PropertiesSeenByOfferer,
                PropertiesSeenByOfferee = timelineTrade.PropertiesSeenByOfferee,
                CardsSeenByOfferer = timelineTrade.CardsSeenByOfferer,
                CardsSeenByOfferee = timelineTrade.CardsSeenByOfferee,
                CapitalRemovalSeenByOfferer = timelineTrade.CapitalRemovalSeenByOfferer,
                CapitalRemovalSeenByOfferee = timelineTrade.CapitalRemovalSeenByOfferee,
                PropertiesRemovalSeenByOfferer = timelineTrade.PropertiesRemovalSeenByOfferer,
                PropertiesRemovalSeenByOfferee = timelineTrade.PropertiesRemovalSeenByOfferee,
                CardsRemovalSeenByOfferer = timelineTrade.CardsRemovalSeenByOfferer,
                CardsRemovalSeenByOfferee = timelineTrade.CardsRemovalSeenByOfferee,
                OfferedCapitalRemovalSeenByOfferer = timelineTrade.OfferedCapitalRemovalSeenByOfferer,
                OfferedCapitalRemovalSeenByOfferee = timelineTrade.OfferedCapitalRemovalSeenByOfferee,
                RequestedCapitalRemovalSeenByOfferer = timelineTrade.RequestedCapitalRemovalSeenByOfferer,
                RequestedCapitalRemovalSeenByOfferee = timelineTrade.RequestedCapitalRemovalSeenByOfferee,
                OfferedPropertiesRemovalSeenByOfferer = timelineTrade.OfferedPropertiesRemovalSeenByOfferer,
                OfferedPropertiesRemovalSeenByOfferee = timelineTrade.OfferedPropertiesRemovalSeenByOfferee,
                RequestedPropertiesRemovalSeenByOfferer = timelineTrade.RequestedPropertiesRemovalSeenByOfferer,
                RequestedPropertiesRemovalSeenByOfferee = timelineTrade.RequestedPropertiesRemovalSeenByOfferee,
                OfferedCardsRemovalSeenByOfferer = timelineTrade.OfferedCardsRemovalSeenByOfferer,
                OfferedCardsRemovalSeenByOfferee = timelineTrade.OfferedCardsRemovalSeenByOfferee,
                RequestedCardsRemovalSeenByOfferer = timelineTrade.RequestedCardsRemovalSeenByOfferer,
                RequestedCardsRemovalSeenByOfferee = timelineTrade.RequestedCardsRemovalSeenByOfferee,
                OfferedMoneySeenByOfferer = timelineTrade.OfferedMoney.SeenByOfferer,
                OfferedMoneySeenByOfferee = timelineTrade.OfferedMoney.SeenByOfferee,
                RequestedMoneySeenByOfferer = timelineTrade.RequestedMoney.SeenByOfferer,
                RequestedMoneySeenByOfferee = timelineTrade.RequestedMoney.SeenByOfferee,
                OfferedProperties = [.. timelineTrade.OfferedProperties.Select(property => property.Value)],
                RequestedProperties = [.. timelineTrade.RequestedProperties.Select(property => property.Value)]
            };

            foreach (TradeObject<byte> property in timelineTrade.OfferedProperties)
            {
                snapshot.OfferedPropertyObjects.Add(SerializeTradePropertyObject(property));
            }

            foreach (TradeObject<byte> property in timelineTrade.RequestedProperties)
            {
                snapshot.RequestedPropertyObjects.Add(SerializeTradePropertyObject(property));
            }

            foreach (TradeObject<Card> card in timelineTrade.OfferedCards)
            {
                snapshot.OfferedCards.Add(SerializeCard(card.Value));
                snapshot.OfferedCardObjects.Add(SerializeTradeCardObject(card));
            }

            foreach (TradeObject<Card> card in timelineTrade.RequestedCards)
            {
                snapshot.RequestedCards.Add(SerializeCard(card.Value));
                snapshot.RequestedCardObjects.Add(SerializeTradeCardObject(card));
            }

            return snapshot;
        }

        private static TradePropertyObjectSnapshot SerializeTradePropertyObject(TradeObject<byte> property)
        {
            return new TradePropertyObjectSnapshot
            {
                Value = property.Value,
                SeenByOfferer = property.SeenByOfferer,
                SeenByOfferee = property.SeenByOfferee
            };
        }

        private static TradeCardObjectSnapshot SerializeTradeCardObject(TradeObject<Card> card)
        {
            return new TradeCardObjectSnapshot
            {
                Card = SerializeCard(card.Value),
                SeenByOfferer = card.SeenByOfferer,
                SeenByOfferee = card.SeenByOfferee
            };
        }

        private static void RestoreMarketplace(GameState state, MarketplaceSnapshot? snapshot, GameEngine engine)
        {
            foreach (TradeProposalSnapshot proposalSnapshot in snapshot?.Proposals ?? [])
            {
                TradeProposal proposal = RestoreTradeProposal(state, proposalSnapshot, engine);
                if (proposal.IsDraft)
                {
                    state.Marketplace.SaveDraft(proposal);
                }
                else
                {
                    state.Marketplace.AddProposal(proposal);
                }
            }

        }

        private static TradeProposal RestoreTradeProposal(GameState state, TradeProposalSnapshot proposalSnapshot, GameEngine engine)
        {
            if (!IsValidPlayerId(state, proposalSnapshot.OfferingPlayer)
                || !IsValidPlayerId(state, proposalSnapshot.ReceivingPlayer))
            {
                throw new InvalidDataException("Trade proposal contains an invalid player id.");
            }

            TradeProposal proposal = new(
                state,
                proposalSnapshot.Name ?? string.Empty,
                proposalSnapshot.OfferingPlayer,
                proposalSnapshot.ReceivingPlayer);
            if (Guid.TryParse(proposalSnapshot.TradeGroupId, out Guid tradeGroupId))
            {
                proposal.SetTradeGroupId(tradeGroupId);
            }

            proposal.SetDraft(proposalSnapshot.IsDraft);

            foreach (byte playerId in proposalSnapshot.AcceptedPlayers ?? [])
            {
                if (IsValidPlayerId(state, playerId))
                {
                    proposal.SetPlayerAccepted(playerId, true);
                }
            }

            foreach (TimelineTradeProposalSnapshot timelineTradeSnapshot in proposalSnapshot.TimelineTrades ?? [])
            {
                proposal.AddTimelineTrade(timelineTradeSnapshot.Dimension);

                TimelineTradeProposal? timelineTrade = proposal.TimelineTrades
                    .FirstOrDefault(t => t.Dimension == timelineTradeSnapshot.Dimension);
                if (timelineTrade == null)
                {
                    continue;
                }

                timelineTrade.SetOfferedMoney(timelineTradeSnapshot.OfferedMoney);
                timelineTrade.SetRequestedMoney(timelineTradeSnapshot.RequestedMoney);
                timelineTrade.OfferedMoney.UpdateSeenByOfferer(timelineTradeSnapshot.OfferedMoneySeenByOfferer);
                timelineTrade.OfferedMoney.UpdateSeenByOfferee(timelineTradeSnapshot.OfferedMoneySeenByOfferee);
                timelineTrade.RequestedMoney.UpdateSeenByOfferer(timelineTradeSnapshot.RequestedMoneySeenByOfferer);
                timelineTrade.RequestedMoney.UpdateSeenByOfferee(timelineTradeSnapshot.RequestedMoneySeenByOfferee);

                foreach (TradePropertyObjectSnapshot property in GetOfferedPropertySnapshots(timelineTradeSnapshot))
                {
                    timelineTrade.AddOfferedProperty(property.Value);
                    TradeObject<byte>? addedProperty = timelineTrade.OfferedProperties.LastOrDefault();
                    RestoreTradeObjectSeenState(addedProperty, property.SeenByOfferer, property.SeenByOfferee);
                }

                foreach (TradePropertyObjectSnapshot property in GetRequestedPropertySnapshots(timelineTradeSnapshot))
                {
                    timelineTrade.AddRequestedProperty(property.Value);
                    TradeObject<byte>? addedProperty = timelineTrade.RequestedProperties.LastOrDefault();
                    RestoreTradeObjectSeenState(addedProperty, property.SeenByOfferer, property.SeenByOfferee);
                }

                Board? board = GetCurrentBoard(state, timelineTradeSnapshot.Dimension);
                List<Card> availableOfferedCards = board == null ? [] : [.. board.Cards[proposal.OfferingPlayer]];
                List<Card> availableRequestedCards = board == null ? [] : [.. board.Cards[proposal.ReceivingPlayer]];

                foreach (TradeCardObjectSnapshot cardSnapshot in GetOfferedCardSnapshots(timelineTradeSnapshot))
                {
                    if (cardSnapshot.Card == null)
                    {
                        continue;
                    }

                    timelineTrade.AddOfferedCard(RestoreTradeCard(cardSnapshot.Card, availableOfferedCards, engine));
                    TradeObject<Card>? addedCard = timelineTrade.OfferedCards.LastOrDefault();
                    RestoreTradeObjectSeenState(addedCard, cardSnapshot.SeenByOfferer, cardSnapshot.SeenByOfferee);
                }

                foreach (TradeCardObjectSnapshot cardSnapshot in GetRequestedCardSnapshots(timelineTradeSnapshot))
                {
                    if (cardSnapshot.Card == null)
                    {
                        continue;
                    }

                    timelineTrade.AddRequestedCard(RestoreTradeCard(cardSnapshot.Card, availableRequestedCards, engine));
                    TradeObject<Card>? addedCard = timelineTrade.RequestedCards.LastOrDefault();
                    RestoreTradeObjectSeenState(addedCard, cardSnapshot.SeenByOfferer, cardSnapshot.SeenByOfferee);
                }

                timelineTrade.SetSeenState(
                    timelineTradeSnapshot.SeenByOfferer,
                    timelineTradeSnapshot.SeenByOfferee,
                    timelineTradeSnapshot.CapitalSeenByOfferer,
                    timelineTradeSnapshot.CapitalSeenByOfferee,
                    timelineTradeSnapshot.PropertiesSeenByOfferer,
                    timelineTradeSnapshot.PropertiesSeenByOfferee,
                    timelineTradeSnapshot.CardsSeenByOfferer,
                    timelineTradeSnapshot.CardsSeenByOfferee,
                    timelineTradeSnapshot.CapitalRemovalSeenByOfferer,
                    timelineTradeSnapshot.CapitalRemovalSeenByOfferee,
                    timelineTradeSnapshot.PropertiesRemovalSeenByOfferer,
                    timelineTradeSnapshot.PropertiesRemovalSeenByOfferee,
                    timelineTradeSnapshot.CardsRemovalSeenByOfferer,
                    timelineTradeSnapshot.CardsRemovalSeenByOfferee,
                    timelineTradeSnapshot.OfferedCapitalRemovalSeenByOfferer,
                    timelineTradeSnapshot.OfferedCapitalRemovalSeenByOfferee,
                    timelineTradeSnapshot.RequestedCapitalRemovalSeenByOfferer,
                    timelineTradeSnapshot.RequestedCapitalRemovalSeenByOfferee,
                    timelineTradeSnapshot.OfferedPropertiesRemovalSeenByOfferer,
                    timelineTradeSnapshot.OfferedPropertiesRemovalSeenByOfferee,
                    timelineTradeSnapshot.RequestedPropertiesRemovalSeenByOfferer,
                    timelineTradeSnapshot.RequestedPropertiesRemovalSeenByOfferee,
                    timelineTradeSnapshot.OfferedCardsRemovalSeenByOfferer,
                    timelineTradeSnapshot.OfferedCardsRemovalSeenByOfferee,
                    timelineTradeSnapshot.RequestedCardsRemovalSeenByOfferer,
                    timelineTradeSnapshot.RequestedCardsRemovalSeenByOfferee);
            }

            proposal.CheckValid();
            proposal.SetSeenState(proposalSnapshot.SeenByOfferer, proposalSnapshot.SeenByOfferee);
            return proposal;
        }

        private static IEnumerable<TradePropertyObjectSnapshot> GetOfferedPropertySnapshots(TimelineTradeProposalSnapshot snapshot)
        {
            return snapshot.OfferedPropertyObjects is { Count: > 0 } propertyObjects
                ? propertyObjects
                : (snapshot.OfferedProperties ?? []).Select(value => new TradePropertyObjectSnapshot { Value = value });
        }

        private static IEnumerable<TradePropertyObjectSnapshot> GetRequestedPropertySnapshots(TimelineTradeProposalSnapshot snapshot)
        {
            return snapshot.RequestedPropertyObjects is { Count: > 0 } propertyObjects
                ? propertyObjects
                : (snapshot.RequestedProperties ?? []).Select(value => new TradePropertyObjectSnapshot { Value = value });
        }

        private static IEnumerable<TradeCardObjectSnapshot> GetOfferedCardSnapshots(TimelineTradeProposalSnapshot snapshot)
        {
            return snapshot.OfferedCardObjects is { Count: > 0 } cardObjects
                ? cardObjects
                : (snapshot.OfferedCards ?? []).Select(card => new TradeCardObjectSnapshot { Card = card });
        }

        private static IEnumerable<TradeCardObjectSnapshot> GetRequestedCardSnapshots(TimelineTradeProposalSnapshot snapshot)
        {
            return snapshot.RequestedCardObjects is { Count: > 0 } cardObjects
                ? cardObjects
                : (snapshot.RequestedCards ?? []).Select(card => new TradeCardObjectSnapshot { Card = card });
        }

        private static void RestoreTradeObjectSeenState<T>(TradeObject<T>? tradeObject, bool? seenByOfferer, bool? seenByOfferee)
        {
            if (tradeObject == null)
            {
                return;
            }

            tradeObject.UpdateSeenByOfferer(seenByOfferer);
            tradeObject.UpdateSeenByOfferee(seenByOfferee);
        }

        private static Card RestoreTradeCard(CardSnapshot snapshot, List<Card> availableCards, GameEngine engine)
        {
            for (int i = 0; i < availableCards.Count; ++i)
            {
                if (!CardsMatchSnapshot(availableCards[i], snapshot))
                {
                    continue;
                }

                Card matchedCard = availableCards[i];
                availableCards.RemoveAt(i);
                return matchedCard;
            }

            return DeserializeCard(snapshot, engine);
        }

        private static bool CardsMatchSnapshot(Card card, CardSnapshot snapshot)
        {
            if (card.Title != (snapshot.Title ?? string.Empty)
                || card.Description != (snapshot.Description ?? string.Empty)
                || card.VisualKind != snapshot.VisualKind
                || (card.Effect?.Method.Name ?? string.Empty) != (snapshot.EffectName ?? string.Empty))
            {
                return false;
            }

            if (card.Values.Count != (snapshot.Values?.Length ?? 0))
            {
                return false;
            }

            for (int i = 0; i < card.Values.Count; ++i)
            {
                if (card.Values[i] != snapshot.Values![i])
                {
                    return false;
                }
            }

            return true;
        }

        private static CardSnapshot SerializeCard(Card card)
        {
            return new CardSnapshot
            {
                Title = card.Title,
                Description = card.Description,
                Values = [.. card.Values],
                VisualKind = card.VisualKind,
                EffectKind = card.EffectKind,
                EffectName = card.Effect?.Method.Name ?? string.Empty
            };
        }

        private static Card DeserializeCard(CardSnapshot snapshot, GameEngine engine)
        {
            CardEffectKind effectKind = ResolveCardEffectKind(snapshot);
            return new Card(
                snapshot.Title ?? string.Empty,
                snapshot.Description ?? string.Empty,
                snapshot.Values ?? [],
                ResolveCardEffect(snapshot, engine),
                snapshot.VisualKind,
                effectKind);
        }

        private static List<EventLogEntrySnapshot> SerializeEventLog(EventLog eventLog)
        {
            List<EventLogEntrySnapshot> snapshots = [];
            foreach (EventLogEntry entry in eventLog.Entries)
            {
                snapshots.Add(new EventLogEntrySnapshot
                {
                    Id = entry.Id,
                    CreatedUtc = entry.CreatedUtc,
                    Category = entry.Category,
                    Message = entry.Message,
                    Importance = entry.Importance,
                    Details = entry.Details,
                    Target = entry.Target == null ? null : SerializeEventLogTarget(entry.Target),
                    Trade = entry.TradeSnapshot == null ? null : SerializeEventLogTradeSnapshot(entry.TradeSnapshot)
                });
            }

            return snapshots;
        }

        private static EventLogTargetSnapshot SerializeEventLogTarget(EventLogTarget target)
        {
            return new EventLogTargetSnapshot
            {
                Dimension = target.Dimension,
                Month = target.Month,
                SpaceIndex = target.SpaceIndex,
                PlayerId = target.PlayerId,
                Card = target.Card == null ? null : SerializeCard(target.Card)
            };
        }

        private static List<EventLogEntry> DeserializeEventLog(List<EventLogEntrySnapshot>? snapshots, GameEngine engine)
        {
            List<EventLogEntry> entries = [];
            foreach (EventLogEntrySnapshot snapshot in snapshots ?? [])
            {
                entries.Add(new EventLogEntry(
                    snapshot.Id,
                    snapshot.CreatedUtc,
                    snapshot.Category,
                    snapshot.Message ?? string.Empty,
                    snapshot.Importance,
                    DeserializeEventLogTarget(snapshot.Target, engine),
                    snapshot.Details,
                    DeserializeEventLogTradeSnapshot(snapshot.Trade, engine)));
            }

            return entries;
        }

        private static EventLogTarget? DeserializeEventLogTarget(EventLogTargetSnapshot? snapshot, GameEngine engine)
        {
            if (snapshot == null)
            {
                return null;
            }

            Card? card = snapshot.Card == null ? null : DeserializeCard(snapshot.Card, engine);
            return new EventLogTarget(snapshot.Dimension, snapshot.Month, snapshot.SpaceIndex, snapshot.PlayerId, card);
        }

        private static EventLogTradeSnapshotData SerializeEventLogTradeSnapshot(EventLogTradeSnapshot trade)
        {
            EventLogTradeSnapshotData snapshot = new()
            {
                Name = trade.Name,
                OfferingPlayer = trade.OfferingPlayer,
                ReceivingPlayer = trade.ReceivingPlayer
            };

            foreach (EventLogTimelineTradeSnapshot timelineTrade in trade.TimelineTrades)
            {
                snapshot.TimelineTrades.Add(SerializeEventLogTimelineTradeSnapshot(timelineTrade));
            }

            return snapshot;
        }

        private static EventLogTimelineTradeSnapshotData SerializeEventLogTimelineTradeSnapshot(EventLogTimelineTradeSnapshot timelineTrade)
        {
            EventLogTimelineTradeSnapshotData snapshot = new()
            {
                Dimension = timelineTrade.Dimension,
                Month = timelineTrade.Month,
                TimelineValid = timelineTrade.TimelineValid,
                Owners = [.. timelineTrade.Owners],
                PropertyValues = [.. timelineTrade.PropertyValues],
                OfferedMoney = SerializeEventLogTradeMoneySnapshot(timelineTrade.OfferedMoney),
                RequestedMoney = SerializeEventLogTradeMoneySnapshot(timelineTrade.RequestedMoney)
            };

            foreach (EventLogTradePropertySnapshot property in timelineTrade.OfferedProperties)
            {
                snapshot.OfferedProperties.Add(SerializeEventLogTradePropertySnapshot(property));
            }

            foreach (EventLogTradePropertySnapshot property in timelineTrade.RequestedProperties)
            {
                snapshot.RequestedProperties.Add(SerializeEventLogTradePropertySnapshot(property));
            }

            foreach (EventLogTradeCardSnapshot card in timelineTrade.OfferedCards)
            {
                snapshot.OfferedCards.Add(SerializeEventLogTradeCardSnapshot(card));
            }

            foreach (EventLogTradeCardSnapshot card in timelineTrade.RequestedCards)
            {
                snapshot.RequestedCards.Add(SerializeEventLogTradeCardSnapshot(card));
            }

            return snapshot;
        }

        private static EventLogTradeMoneySnapshotData SerializeEventLogTradeMoneySnapshot(EventLogTradeMoneySnapshot money)
        {
            return new EventLogTradeMoneySnapshotData
            {
                Amount = money.Amount,
                IsValid = money.IsValid
            };
        }

        private static EventLogTradePropertySnapshotData SerializeEventLogTradePropertySnapshot(EventLogTradePropertySnapshot property)
        {
            return new EventLogTradePropertySnapshotData
            {
                SpaceIndex = property.SpaceIndex,
                IsValid = property.IsValid,
                Owner = property.Owner,
                PropertyValue = property.PropertyValue
            };
        }

        private static EventLogTradeCardSnapshotData SerializeEventLogTradeCardSnapshot(EventLogTradeCardSnapshot card)
        {
            return new EventLogTradeCardSnapshotData
            {
                Card = SerializeCard(card.Card),
                IsValid = card.IsValid
            };
        }

        private static EventLogTradeSnapshot? DeserializeEventLogTradeSnapshot(EventLogTradeSnapshotData? snapshot, GameEngine engine)
        {
            if (snapshot == null)
            {
                return null;
            }

            return new EventLogTradeSnapshot(
                snapshot.Name ?? string.Empty,
                snapshot.OfferingPlayer,
                snapshot.ReceivingPlayer,
                (snapshot.TimelineTrades ?? []).Select(timelineTrade => DeserializeEventLogTimelineTradeSnapshot(timelineTrade, engine)));
        }

        private static EventLogTimelineTradeSnapshot DeserializeEventLogTimelineTradeSnapshot(
            EventLogTimelineTradeSnapshotData snapshot,
            GameEngine engine)
        {
            return new EventLogTimelineTradeSnapshot(
                snapshot.Dimension,
                snapshot.Month,
                snapshot.TimelineValid,
                snapshot.Owners ?? [],
                snapshot.PropertyValues ?? [],
                DeserializeEventLogTradeMoneySnapshot(snapshot.OfferedMoney),
                DeserializeEventLogTradeMoneySnapshot(snapshot.RequestedMoney),
                (snapshot.OfferedProperties ?? []).Select(DeserializeEventLogTradePropertySnapshot),
                (snapshot.RequestedProperties ?? []).Select(DeserializeEventLogTradePropertySnapshot),
                (snapshot.OfferedCards ?? []).Select(card => DeserializeEventLogTradeCardSnapshot(card, engine)),
                (snapshot.RequestedCards ?? []).Select(card => DeserializeEventLogTradeCardSnapshot(card, engine)));
        }

        private static EventLogTradeMoneySnapshot DeserializeEventLogTradeMoneySnapshot(EventLogTradeMoneySnapshotData? snapshot)
        {
            return new EventLogTradeMoneySnapshot(
                snapshot?.Amount ?? 0,
                snapshot?.IsValid ?? true);
        }

        private static EventLogTradePropertySnapshot DeserializeEventLogTradePropertySnapshot(EventLogTradePropertySnapshotData snapshot)
        {
            return new EventLogTradePropertySnapshot(
                snapshot.SpaceIndex,
                snapshot.IsValid,
                snapshot.Owner,
                snapshot.PropertyValue);
        }

        private static EventLogTradeCardSnapshot DeserializeEventLogTradeCardSnapshot(
            EventLogTradeCardSnapshotData snapshot,
            GameEngine engine)
        {
            Card card = snapshot.Card == null
                ? new Card(string.Empty, string.Empty, [], NoCardEffect)
                : DeserializeCard(snapshot.Card, engine);
            return new EventLogTradeCardSnapshot(card, snapshot.IsValid);
        }

        private static Board? GetCurrentBoard(GameState state, int dimension)
        {
            if (dimension < 0 || dimension >= state.Timelines.Count || state.Timelines[dimension].Boards.Count == 0)
            {
                return null;
            }

            return state.Timelines[dimension].Boards[^1];
        }

        private static GameDefinitionSnapshot SerializeDefinition(GameDefinition definition)
        {
            return new GameDefinitionSnapshot
            {
                Name = definition.Name,
                StartingMoney = definition.StartingMoney,
                StartSpaceIndex = definition.StartSpaceIndex,
                Spaces = [.. definition.Spaces.Select(SerializeSpaceDefinition)],
                Blocks = [.. definition.Blocks.Select(block => block.ToArray())],
                ChanceDeck = [.. definition.ChanceDeck.Select(SerializeCardDefinition)],
                CommunityChestDeck = [.. definition.CommunityChestDeck.Select(SerializeCardDefinition)]
            };
        }

        private static GameDefinition DeserializeDefinition(GameDefinitionSnapshot snapshot)
        {
            return new GameDefinition(
                snapshot.Name ?? "Custom",
                snapshot.StartingMoney,
                snapshot.StartSpaceIndex,
                [.. (snapshot.Spaces ?? []).Select(DeserializeSpaceDefinition)],
                [.. (snapshot.Blocks ?? []).Select(block => (IReadOnlyList<byte>)(block ?? []))],
                [.. (snapshot.ChanceDeck ?? []).Select(DeserializeCardDefinition)],
                [.. (snapshot.CommunityChestDeck ?? []).Select(DeserializeCardDefinition)]);
        }

        private static SpaceDefinitionSnapshot SerializeSpaceDefinition(SpaceDefinition definition)
        {
            return new SpaceDefinitionSnapshot
            {
                Name = definition.Name,
                Category = definition.Category,
                Buildable = definition.Buildable,
                Values = [.. definition.Values],
                EffectKind = definition.EffectKind,
                Section = definition.Section,
                PositionIndex = definition.PositionIndex
            };
        }

        private static SpaceDefinition DeserializeSpaceDefinition(SpaceDefinitionSnapshot snapshot)
        {
            return new SpaceDefinition(
                snapshot.Name ?? string.Empty,
                snapshot.Category,
                snapshot.Buildable,
                snapshot.Values ?? [],
                snapshot.EffectKind,
                snapshot.Section ?? 0,
                snapshot.PositionIndex);
        }

        private static CardDefinitionSnapshot SerializeCardDefinition(CardDefinition definition)
        {
            return new CardDefinitionSnapshot
            {
                Title = definition.Title,
                Description = definition.Description,
                Values = [.. definition.Values],
                VisualKind = definition.VisualKind,
                EffectKind = definition.EffectKind,
                Weight = definition.Weight
            };
        }

        private static CardDefinition DeserializeCardDefinition(CardDefinitionSnapshot snapshot)
        {
            return new CardDefinition(
                snapshot.Title ?? string.Empty,
                snapshot.Description ?? string.Empty,
                snapshot.Values ?? [],
                snapshot.EffectKind,
                snapshot.VisualKind,
                snapshot.Weight);
        }

        private static CardEffectKind ResolveCardEffectKind(CardSnapshot snapshot)
        {
            if (snapshot.EffectKind.HasValue)
            {
                return snapshot.EffectKind.Value;
            }

            string? effectName = snapshot.EffectName;
            if (string.IsNullOrWhiteSpace(effectName))
            {
                return CardEffectKind.None;
            }

            string candidate = effectName.EndsWith("Card", StringComparison.Ordinal)
                ? effectName[..^4]
                : effectName;
            if (Enum.TryParse(candidate, out CardEffectKind exactEffectKind))
            {
                return exactEffectKind;
            }

            if (candidate.StartsWith("Draw", StringComparison.Ordinal)
                && Enum.TryParse(candidate[4..], out CardEffectKind drawnEffectKind))
            {
                return drawnEffectKind;
            }

            return CardEffectKind.None;
        }

        private static Action<Token, IReadOnlyList<int>> ResolveCardEffect(CardSnapshot snapshot, GameEngine engine)
        {
            if (snapshot.EffectKind.HasValue)
            {
                return ResolveCardEffect(snapshot.EffectKind.Value, engine);
            }

            return ResolveCardEffect(snapshot.EffectName, engine);
        }

        private static Action<Token, IReadOnlyList<int>> ResolveCardEffect(CardEffectKind effectKind, GameEngine engine)
        {
            return effectKind switch
            {
                CardEffectKind.None => NoCardEffect,
                CardEffectKind.Advance => engine.DrawAdvanceCard,
                CardEffectKind.Money => engine.DrawMoneyCard,
                CardEffectKind.AdvanceRailroadDoubleRent => engine.DrawAdvanceRailroadDoubleRentCard,
                CardEffectKind.AdvanceUtilityDiceRent => engine.DrawAdvanceUtilityDiceRentCard,
                CardEffectKind.StartOver => engine.DrawStartOverCard,
                CardEffectKind.BoardMoneyAll => engine.DrawBoardMoneyAllCard,
                CardEffectKind.AbsentTimelinePenalty => engine.DrawAbsentTimelinePenaltyCard,
                CardEffectKind.StarageWars => engine.DrawStarageWarsCard,
                CardEffectKind.Armageddon => engine.DrawArmageddonCard,
                CardEffectKind.DrawCommunityChestCards => engine.DrawCommunityChestCardsCard,
                CardEffectKind.GoToJail => engine.DrawGoToJailCard,
                CardEffectKind.FreeHouse => engine.DrawFreeHouseCard,
                CardEffectKind.CollectFromPresentPlayers => engine.DrawCollectFromPresentPlayersCard,
                CardEffectKind.PayPresentPlayers => engine.DrawPayPresentPlayersCard,
                CardEffectKind.SendMoneyToTimeline => engine.DrawSendMoneyToTimelineCard,
                CardEffectKind.PullMoneyFromTimeline => engine.DrawPullMoneyFromTimelineCard,
                CardEffectKind.DiceMoney => engine.DrawDiceMoneyCard,
                CardEffectKind.DiceTimeTravelPast => engine.DrawDiceTimeTravelPastCard,
                CardEffectKind.DiceTimeTravelFuture => engine.DrawDiceTimeTravelFutureCard,
                CardEffectKind.DiceTimelineShift => engine.DrawDiceTimelineShiftCard,
                CardEffectKind.SacrificeCard => engine.DrawSacrificeCardCard,
                CardEffectKind.MortgageAnyProperty => engine.DrawMortgageAnyPropertyCard,
                CardEffectKind.DiceFreezeThisTimeline => engine.DrawDiceFreezeThisTimelineCard,
                CardEffectKind.DiceFreezeOtherTimelines => engine.DrawDiceFreezeOtherTimelinesCard,
                CardEffectKind.FreezeThisTimeline => engine.DrawFreezeThisTimelineCard,
                CardEffectKind.FreezeOtherTimelines => engine.DrawFreezeOtherTimelinesCard,
                CardEffectKind.TimelineShift => engine.DrawTimelineShiftCard,
                CardEffectKind.DrawChanceCards => engine.DrawChanceCardsCard,
                CardEffectKind.SwapWithToken => engine.DrawSwapWithTokenCard,
                CardEffectKind.AddJailPass => engine.DrawAddJailPassCard,
                CardEffectKind.DestroyTokenGiftMoney => engine.DrawDestroyTokenGiftMoneyCard,
                CardEffectKind.StealAbsentCard => engine.DrawStealAbsentCardCard,
                CardEffectKind.GiveCardToPlayer => engine.DrawGiveCardToPlayerCard,
                CardEffectKind.DiceAdvance => engine.DrawDiceAdvanceCard,
                CardEffectKind.ForfeitProperty => engine.DrawForfeitPropertyCard,
                CardEffectKind.CapitalPercent => engine.DrawCapitalPercentCard,
                CardEffectKind.SendCardToTimeline => engine.DrawSendCardToTimelineCard,
                CardEffectKind.PullCardFromTimeline => engine.DrawPullCardFromTimelineCard,
                CardEffectKind.CreateOtherPlayerToken => engine.DrawCreateOtherPlayerTokenCard,
                CardEffectKind.BranchPreviousBoard => engine.DrawBranchPreviousBoardCard,
                CardEffectKind.MoneyOnPresentTimelines => engine.DrawMoneyOnPresentTimelinesCard,
                CardEffectKind.SendOtherTokenFuture => engine.DrawSendOtherTokenFutureCard,
                CardEffectKind.DiceSendOtherTokenPast => engine.DrawDiceSendOtherTokenPastCard,
                CardEffectKind.DiceSendOtherTokenFuture => engine.DrawDiceSendOtherTokenFutureCard,
                CardEffectKind.EvacuateTimeline => engine.DrawEvacuateTimelineCard,
                CardEffectKind.SendOtherTokenToJail => engine.DrawSendOtherTokenToJailCard,
                CardEffectKind.MoveSelfFuture => engine.DrawMoveSelfFutureCard,
                CardEffectKind.DiceMoveAllTokensFuture => engine.DrawDiceMoveAllTokensFutureCard,
                CardEffectKind.DiceMoveAllTokensPast => engine.DrawDiceMoveAllTokensPastCard,
                CardEffectKind.DiceTeleportAllTokens => engine.DrawDiceTeleportAllTokensCard,
                CardEffectKind.DuplicateCard => engine.DrawDuplicateCardCard,
                CardEffectKind.GiftMoneyToPlayer => engine.DrawGiftMoneyToPlayerCard,
                CardEffectKind.AdvanceNearestRailroadDoubleRent => engine.DrawAdvanceNearestRailroadDoubleRentCard,
                CardEffectKind.AdvanceNearestUtilityDiceRent => engine.DrawAdvanceNearestUtilityDiceRentCard,
                CardEffectKind.PropertyRepairFees => engine.DrawPropertyRepairFeesCard,
                CardEffectKind.PaidTokenFuture => engine.DrawPaidTokenFutureCard,
                CardEffectKind.PaidTokenPast => engine.DrawPaidTokenPastCard,
                CardEffectKind.PaidFreezeTimeline => engine.DrawPaidFreezeTimelineCard,
                CardEffectKind.DeedSuperposition => engine.DrawDeedSuperpositionCard,
                CardEffectKind.DestroyOneHouseOnBlock => engine.DrawDestroyOneHouseOnBlockCard,
                _ => NoCardEffect
            };
        }

        private static Action<Token, IReadOnlyList<int>> ResolveCardEffect(string? effectName, GameEngine engine)
        {
            return effectName switch
            {
                nameof(GameEngine.DrawAdvanceCard) => engine.DrawAdvanceCard,
                nameof(GameEngine.DrawMoneyCard) => engine.DrawMoneyCard,
                _ => NoCardEffect
            };
        }

        private static T[] NormalizeArray<T>(T[]? source, int expectedLength, T defaultValue)
        {
            T[] normalized = new T[expectedLength];
            for (int i = 0; i < expectedLength; ++i)
            {
                normalized[i] = source != null && i < source.Length ? source[i] : defaultValue;
            }
            return normalized;
        }

        private static byte[] NormalizeOwnerArray(byte[]? source, int expectedLength, byte playerCount)
        {
            byte[] owners = NormalizeArray(source, expectedLength, (byte)255);
            for (int i = 0; i < owners.Length; ++i)
            {
                if (owners[i] != 255 && owners[i] >= playerCount)
                {
                    throw new InvalidDataException($"Saved board contains an invalid owner id at space {i}.");
                }
            }

            return owners;
        }

        private static bool IsValidPlayerId(GameState state, byte playerId)
        {
            return playerId < state.NPlayers;
        }

        private sealed class GameSnapshot
        {
            public int Version { get; set; }
            public byte NPlayers { get; set; }
            public bool HardBankruptcy { get; set; }
            public bool JailPresent { get; set; } = true;
            public bool ForceAuctions { get; set; }
            public bool StrictPresence { get; set; } = true;
            public byte WinCondition { get; set; }
            public int TravelCarryMoneyLimit { get; set; } = 1000;
            public int TravelCarryCardLimit { get; set; } = 3;
            public byte PlayerTurn { get; set; }
            public bool IsGameEnded { get; set; }
            public List<byte> Winners { get; set; } = [];
            public GameDefinitionSnapshot? Definition { get; set; }
            public List<byte> BankruptPlayers { get; set; } = [];
            public List<CardSnapshot> ChanceDeck { get; set; } = [];
            public List<CardSnapshot> CommunityChestDeck { get; set; } = [];
            public MarketplaceSnapshot? Marketplace { get; set; }
            public SaveGameMetadata? Metadata { get; set; }
            public List<EventLogEntrySnapshot> EventLog { get; set; } = [];
            public List<TimelineSnapshot> Timelines { get; set; } = [];
        }

        private sealed class EventLogEntrySnapshot
        {
            public long Id { get; set; }
            public DateTime CreatedUtc { get; set; }
            public EventLogCategory Category { get; set; }
            public string? Message { get; set; }
            public int Importance { get; set; }
            public EventLogTargetSnapshot? Target { get; set; }
            public string? Details { get; set; }
            public EventLogTradeSnapshotData? Trade { get; set; }
        }

        private sealed class EventLogTargetSnapshot
        {
            public int? Dimension { get; set; }
            public int? Month { get; set; }
            public byte? SpaceIndex { get; set; }
            public byte? PlayerId { get; set; }
            public CardSnapshot? Card { get; set; }
        }

        private sealed class EventLogTradeSnapshotData
        {
            public string? Name { get; set; }
            public byte OfferingPlayer { get; set; }
            public byte ReceivingPlayer { get; set; }
            public List<EventLogTimelineTradeSnapshotData> TimelineTrades { get; set; } = [];
        }

        private sealed class EventLogTimelineTradeSnapshotData
        {
            public int Dimension { get; set; }
            public int Month { get; set; }
            public bool TimelineValid { get; set; }
            public byte[]? Owners { get; set; }
            public byte[]? PropertyValues { get; set; }
            public EventLogTradeMoneySnapshotData? OfferedMoney { get; set; }
            public EventLogTradeMoneySnapshotData? RequestedMoney { get; set; }
            public List<EventLogTradePropertySnapshotData> OfferedProperties { get; set; } = [];
            public List<EventLogTradePropertySnapshotData> RequestedProperties { get; set; } = [];
            public List<EventLogTradeCardSnapshotData> OfferedCards { get; set; } = [];
            public List<EventLogTradeCardSnapshotData> RequestedCards { get; set; } = [];
        }

        private sealed class EventLogTradeMoneySnapshotData
        {
            public int Amount { get; set; }
            public bool IsValid { get; set; } = true;
        }

        private sealed class EventLogTradePropertySnapshotData
        {
            public byte SpaceIndex { get; set; }
            public bool IsValid { get; set; } = true;
            public byte Owner { get; set; } = 255;
            public byte PropertyValue { get; set; } = 1;
        }

        private sealed class EventLogTradeCardSnapshotData
        {
            public CardSnapshot? Card { get; set; }
            public bool IsValid { get; set; } = true;
        }

        private sealed class MarketplaceSnapshot
        {
            public List<TradeProposalSnapshot> Proposals { get; set; } = [];
        }

        private sealed class TradeProposalSnapshot
        {
            public string? Name { get; set; }
            public byte OfferingPlayer { get; set; }
            public byte ReceivingPlayer { get; set; }
            public string? TradeGroupId { get; set; }
            public bool IsDraft { get; set; }
            public bool? SeenByOfferer { get; set; }
            public bool? SeenByOfferee { get; set; }
            public List<byte> AcceptedPlayers { get; set; } = [];
            public List<TimelineTradeProposalSnapshot> TimelineTrades { get; set; } = [];
        }

        private sealed class TimelineTradeProposalSnapshot
        {
            public int Dimension { get; set; }
            public int OfferedMoney { get; set; }
            public int RequestedMoney { get; set; }
            public bool? SeenByOfferer { get; set; }
            public bool? SeenByOfferee { get; set; }
            public bool? CapitalSeenByOfferer { get; set; }
            public bool? CapitalSeenByOfferee { get; set; }
            public bool? PropertiesSeenByOfferer { get; set; }
            public bool? PropertiesSeenByOfferee { get; set; }
            public bool? CardsSeenByOfferer { get; set; }
            public bool? CardsSeenByOfferee { get; set; }
            public bool? CapitalRemovalSeenByOfferer { get; set; }
            public bool? CapitalRemovalSeenByOfferee { get; set; }
            public bool? PropertiesRemovalSeenByOfferer { get; set; }
            public bool? PropertiesRemovalSeenByOfferee { get; set; }
            public bool? CardsRemovalSeenByOfferer { get; set; }
            public bool? CardsRemovalSeenByOfferee { get; set; }
            public bool? OfferedCapitalRemovalSeenByOfferer { get; set; }
            public bool? OfferedCapitalRemovalSeenByOfferee { get; set; }
            public bool? RequestedCapitalRemovalSeenByOfferer { get; set; }
            public bool? RequestedCapitalRemovalSeenByOfferee { get; set; }
            public bool? OfferedPropertiesRemovalSeenByOfferer { get; set; }
            public bool? OfferedPropertiesRemovalSeenByOfferee { get; set; }
            public bool? RequestedPropertiesRemovalSeenByOfferer { get; set; }
            public bool? RequestedPropertiesRemovalSeenByOfferee { get; set; }
            public bool? OfferedCardsRemovalSeenByOfferer { get; set; }
            public bool? OfferedCardsRemovalSeenByOfferee { get; set; }
            public bool? RequestedCardsRemovalSeenByOfferer { get; set; }
            public bool? RequestedCardsRemovalSeenByOfferee { get; set; }
            public bool? OfferedMoneySeenByOfferer { get; set; }
            public bool? OfferedMoneySeenByOfferee { get; set; }
            public bool? RequestedMoneySeenByOfferer { get; set; }
            public bool? RequestedMoneySeenByOfferee { get; set; }
            public List<byte> OfferedProperties { get; set; } = [];
            public List<byte> RequestedProperties { get; set; } = [];
            public List<TradePropertyObjectSnapshot> OfferedPropertyObjects { get; set; } = [];
            public List<TradePropertyObjectSnapshot> RequestedPropertyObjects { get; set; } = [];
            public List<CardSnapshot> OfferedCards { get; set; } = [];
            public List<CardSnapshot> RequestedCards { get; set; } = [];
            public List<TradeCardObjectSnapshot> OfferedCardObjects { get; set; } = [];
            public List<TradeCardObjectSnapshot> RequestedCardObjects { get; set; } = [];
        }

        private sealed class TradePropertyObjectSnapshot
        {
            public byte Value { get; set; }
            public bool? SeenByOfferer { get; set; }
            public bool? SeenByOfferee { get; set; }
        }

        private sealed class TradeCardObjectSnapshot
        {
            public CardSnapshot? Card { get; set; }
            public bool? SeenByOfferer { get; set; }
            public bool? SeenByOfferee { get; set; }
        }

        private sealed class GameDefinitionSnapshot
        {
            public string? Name { get; set; }
            public int StartingMoney { get; set; }
            public byte StartSpaceIndex { get; set; }
            public List<SpaceDefinitionSnapshot> Spaces { get; set; } = [];
            public List<byte[]> Blocks { get; set; } = [];
            public List<CardDefinitionSnapshot> ChanceDeck { get; set; } = [];
            public List<CardDefinitionSnapshot> CommunityChestDeck { get; set; } = [];
        }

        private sealed class SpaceDefinitionSnapshot
        {
            public string? Name { get; set; }
            public SpaceCategory Category { get; set; }
            public bool Buildable { get; set; }
            public int[]? Values { get; set; }
            public SpaceEffectKind EffectKind { get; set; }
            public int? Section { get; set; }
            public byte? PositionIndex { get; set; }
        }

        private sealed class CardDefinitionSnapshot
        {
            public string? Title { get; set; }
            public string? Description { get; set; }
            public int[]? Values { get; set; }
            public CardEffectKind EffectKind { get; set; }
            public CardVisualKind VisualKind { get; set; }
            public int Weight { get; set; } = 1;
        }
        private sealed class TimelineSnapshot
        {
            public int Dimension { get; set; }
            public byte StartingPlayer { get; set; }
            public ushort FrozenTimer { get; set; }
            public bool Ended { get; set; }
            public List<BoardSnapshot> Boards { get; set; } = [];
        }

        private sealed class BoardSnapshot
        {
            public int Dimension { get; set; }
            public int Month { get; set; }
            public int? ParentDimension { get; set; }
            public int? ParentMonth { get; set; }
            public bool[] Bankruptcies { get; set; } = [];
            public int[] Money { get; set; } = [];
            public List<CardSnapshot>[] Cards { get; set; } = [];
            public byte[] Owners { get; set; } = [];
            public byte[] PropertyValues { get; set; } = [];
            public List<TokenSnapshot> Tokens { get; set; } = [];
            public List<TokenSnapshot> FutureTokens { get; set; } = [];
        }

        private sealed class TokenSnapshot
        {
            public byte PlayerId { get; set; }
            public int? PositionSection { get; set; }
            public byte? PositionIndex { get; set; }
            public byte Position { get; set; }
            public int Month { get; set; }
            public int Dimension { get; set; }
            public bool CanRoll { get; set; }
            public byte JailTurns { get; set; }
            public byte DoublesRolled { get; set; }
            public byte JailPasses { get; set; }
            public bool DNASpliced { get; set; }
            public bool DnaSampledThisTurn { get; set; }
        }

        private sealed class CardSnapshot
        {
            public string? Title { get; set; }
            public string? Description { get; set; }
            public int[]? Values { get; set; }
            public CardVisualKind VisualKind { get; set; }
            public CardEffectKind? EffectKind { get; set; }
            public string? EffectName { get; set; }
        }
    }
}








