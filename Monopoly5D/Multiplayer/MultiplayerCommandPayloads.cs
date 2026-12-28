using System;

namespace Monopoly5D
{
    internal static class MultiplayerCommandTypes
    {
        public const string AdvanceTurn = "AdvanceTurn";
        public const string RollToken = "RollToken";
        public const string BailToken = "BailToken";
        public const string GameEnded = "GameEnded";
        public const string TokenRollPreview = "TokenRollPreview";
        public const string TokenRollPreviewClear = "TokenRollPreviewClear";
        public const string TokenAdvancePreview = "TokenAdvancePreview";
        public const string DrawnCardPreview = "DrawnCardPreview";
        public const string DrawnCardPreviewClear = "DrawnCardPreviewClear";
        public const string BuyStreet = "BuyStreet";
        public const string BuySharedProperty = "BuySharedProperty";
        public const string LeaveProperty = "LeaveProperty";
        public const string BuyStreetHouse = "BuyStreetHouse";
        public const string UpgradeStreetBlock = "UpgradeStreetBlock";
        public const string PayStreetMortgage = "PayStreetMortgage";
        public const string MortgageStreet = "MortgageStreet";
        public const string SellStreetHouse = "SellStreetHouse";
        public const string PaySharedPropertyMortgage = "PaySharedPropertyMortgage";
        public const string MortgageSharedProperty = "MortgageSharedProperty";
        public const string StartArmageddon = "StartArmageddon";
        public const string DonateArmageddon = "DonateArmageddon";
        public const string PropertyLandingRequest = "PropertyLandingRequest";
        public const string StartAuction = "StartAuction";
        public const string OpenAuction = "OpenAuction";
        public const string AuctionAction = "AuctionAction";
        public const string ChoiceRequest = "ChoiceRequest";
        public const string ChoiceResponse = "ChoiceResponse";
        public const string ChoiceSequenceCompleted = "ChoiceSequenceCompleted";
        public const string TradeSaveDraft = "TradeSaveDraft";
        public const string TradeProposeDraft = "TradeProposeDraft";
        public const string TradeAccept = "TradeAccept";
        public const string TradeRevokeAcceptance = "TradeRevokeAcceptance";
        public const string TradeReject = "TradeReject";
        public const string TradeRemoveDraft = "TradeRemoveDraft";
        public const string PlayHeldCard = "PlayHeldCard";
        public const string ChatMessage = "ChatMessage";
        public const string PlayerKicked = "PlayerKicked";
        public const string PlayerJoined = "PlayerJoined";
    }

    internal enum MultiplayerChoiceKind
    {
        Board,
        Property,
        Token,
        Player,
        Card,
        CardPreview,
        Integer,
        DiceRoll,
        TravelCarry
    }

    internal sealed record PlayerCommandPayload(byte PlayerId);

    internal sealed record GameEndedCommandPayload(byte[] Winners);
    internal sealed record ChoiceSequenceCompletedPayload(byte PlayerId);

    internal sealed record BoardSpaceCommandPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        byte SpaceIndex);

    internal sealed record TokenRollCommandPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        BoardPosition Position,
        int TokenIndex,
        int[] Dice,
        bool PaidBail = false,
        int? Total = null,
        MultiplayerCardReference[]? PlayedCards = null);

    internal sealed record TokenAdvancePreviewCommandPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        BoardPosition Position,
        int TokenIndex,
        int Distance,
        double SpeedPixelsPerSecond);

    internal sealed record TokenReferenceCommandPayload(
        MultiplayerTokenReference Token);

    internal sealed record DrawnCardPreviewCommandPayload(
        MultiplayerTokenReference Token,
        MultiplayerCardReference Card);

    internal sealed record BoardPlayerAmountCommandPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        int Amount);

    internal sealed record MultiplayerArmageddonCommandPayload(
        int Dimension,
        int Month,
        int TargetAmount,
        int DurationSeconds,
        int InputMax);

    internal sealed record HeldCardCommandPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        int CardIndex,
        MultiplayerCardReference Card);

    internal sealed record MultiplayerPropertyLandingRequestPayload(
        int Dimension,
        int Month,
        byte PlayerId,
        byte SpaceIndex,
        int? PlayerMoney = null,
        bool? CanBuy = null,
        bool? CanAuction = null);

    internal sealed record MultiplayerAuctionActionPayload(
        int Dimension,
        int Month,
        byte SpaceIndex,
        byte HostPlayerId,
        byte ActorPlayerId,
        string Action,
        int Amount);

    internal sealed record MultiplayerTradeProposalCommandPayload(
        byte PlayerId,
        string ProposalJson);

    internal sealed record MultiplayerTradeGroupCommandPayload(
        byte PlayerId,
        string TradeGroupId);

    internal sealed record MultiplayerChatMessageCommandPayload(
        Guid MessageId,
        byte FromPlayer,
        byte? ToPlayer,
        string Text,
        DateTime SentUtc);

    internal sealed record MultiplayerPlayerManagementCommandPayload(
        byte PlayerId,
        string ClientId);

    internal sealed record MultiplayerTokenReference(
        int Dimension,
        int Month,
        byte PlayerId,
        BoardPosition Position,
        int TokenIndex);

    internal sealed record MultiplayerCardReference(
        string Title,
        string Description,
        int[] Values,
        CardVisualKind VisualKind,
        CardEffectKind EffectKind);

    internal sealed record MultiplayerChoiceRequestPayload(
        Guid RequestId,
        MultiplayerChoiceKind Kind,
        byte PlayerId,
        int ReferenceDimension,
        int ReferenceMonth,
        string Title,
        int[] BoardDimensions,
        int[] BoardMonths,
        byte[] SpaceIndices,
        MultiplayerTokenReference[] Tokens,
        byte[] PlayerIds,
        MultiplayerCardReference[] Cards,
        int Min,
        int Max,
        string? DetailText);

    internal sealed record MultiplayerChoiceResponsePayload(
        Guid RequestId,
        int SelectionIndex,
        int Value,
        int Money,
        int[] CardIndices,
        MultiplayerCardReference[]? Cards = null,
        byte PlayerId = byte.MaxValue,
        bool Succeeded = true);
}
