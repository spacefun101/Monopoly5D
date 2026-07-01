namespace Monopoly5D
{
    internal static class AuctionOverlayLayout
    {
        // Design Surface
        internal const double DesignWidth = 1536.0;
        internal const double DesignHeight = 864.0;

        // Property Card
        internal const double PropertyCardLeft = 52.0;
        internal const double PropertyCardScale = 1.0;
        internal const double PropertyCardTop = (DesignHeight - CardOverlayLayout.CardHeight * PropertyCardScale) / 2.0;

        // Auction Panel
        internal const double PanelLeft = 664.0;
        internal const double PanelTop = 0.0;
        internal const double PanelWidth = DesignWidth - PanelLeft;
        internal const double PanelHeight = DesignHeight;
        internal const double PanelCornerRadius = 0.0;
        internal const double PanelPadding = 0.0;

        // Header
        internal const double HeaderHorizontalMargin = 36.0;
        internal const double TitleTop = 30.0;
        internal const double TitleHeight = 62.0;
        internal const double TitleFontSize = 42.0;
        internal const double SubtitleTop = 98.0;
        internal const double SubtitleHeight = 38.0;
        internal const double SubtitleFontSize = 30.0;
        internal const double ResultTop = FirstButtonRowTop + 8.0;
        internal const double ResultFontSize = 24.0;

        // Participant Rows
        internal const double ParticipantTop = 150.0;
        internal const double ParticipantRowHeight = 58.0;
        internal const double ParticipantRowGap = 7.0;
        internal const double ParticipantBidLeft = 50.0;
        internal const double ParticipantBidWidth = 170.0;
        internal const double ParticipantDotLeft = 292.0;
        internal const double ParticipantDotSize = 54.0;
        internal const double ParticipantNameLeft = 360.0;
        internal const double ParticipantNameWidth = 310.0;
        internal const double ParticipantCapitalLeft = 628.0;
        internal const double ParticipantCapitalWidth = 150.0;
        internal const double ParticipantBidTextTopOffset = 8.0;
        internal const double ParticipantNameTextTopOffset = 13.0;
        internal const double ParticipantCapitalTextTopOffset = 14.0;
        internal const double ParticipantBidFontSize = 31.0;
        internal const double ParticipantNameFontSize = 24.0;
        internal const double ParticipantCapitalFontSize = 22.0;
        internal const double ParticipantOutlineLeft = 278.0;
        internal const double ParticipantOutlineWidth = 540.0;
        internal const double ParticipantOutlineHeight = 64.0;
        internal const double ParticipantOutlineThickness = 4.0;
        internal const double ParticipantOutlineRadius = 10.0;
        internal const double FoldStrikeThickness = 4.0;

        // Controls
        internal const double FirstButtonRowTop = 678.0;
        internal const double SecondButtonRowTop = 760.0;
        internal const double ButtonHeight = 58.0;
        internal const double ButtonRadius = 29.0;
        internal const double ButtonBorderThickness = 3.0;
        internal const double ButtonFontSize = 25.0;
        internal const double ButtonMinFontSize = 14.0;
        internal const double ButtonTextHorizontalPadding = 10.0;
        internal const double ButtonTextVerticalPadding = 6.0;
        internal const double LargeButtonWidth = 206.0;
        internal const double MediumButtonWidth = 132.0;
        internal const double SmallButtonWidth = 128.0;
        internal const double ButtonGap = 24.0;
        internal const double FirstButtonRowLeft = 20.0;
        internal const double SecondButtonRowLeft = 20.0;
        internal const double CustomMoneyBoxWidth = 156.0;
        internal const double SecondButtonGap = (3.0 * LargeButtonWidth + 2.0 * ButtonGap - SmallButtonWidth - CustomMoneyBoxWidth - 2.0 * MediumButtonWidth) / 3.0;
        internal const double CustomMoneyBoxHeight = 54.0;
        internal const double CustomMoneyFontSize = 28.0;
        internal const double OkButtonWidth = 230.0;

        // Timer
        internal const double DefaultTurnDurationSeconds = 20.0;
        internal const double TimerSize = 106.0;
        internal const double TimerLeft = 704.0;
        internal const double TimerTop = ((FirstButtonRowTop + ButtonHeight / 2.0) + (SecondButtonRowTop + ButtonHeight / 2.0)) / 2.0 - TimerSize / 2.0;
        internal const double TimerMarginRight = 38.0;
        internal const double TimerMarginBottom = 38.0;
        internal const double TimerStrokeThickness = 3.0;
        internal const double TimerTextFontSize = 24.0;
    }
}
