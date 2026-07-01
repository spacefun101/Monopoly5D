namespace Monopoly5D
{
    internal static class TravelCarryOverlayLayout
    {
        // Design Surface
        internal const double DesignWidth = 1920.0;
        internal const double DesignHeight = 1080.0;

        // Title
        internal const double TitleTop = 50.0;
        internal const double TitleFontSize = 44.0;
        internal const double TitleHorizontalMargin = 90.0;

        // Money Input
        internal const double MoneyBoxWidth = 390.0;
        internal const double MoneyBoxHeight = 118.0;
        internal const double MoneyBoxCornerRadius = 30.0;
        internal const double MoneyBoxBorderThickness = 4.0;
        internal const double MoneyFontSize = 64.0;

        // Selected Cards
        internal const double SelectedCardsWidth = 520.0;
        internal const double SelectedCardsHeight = 178.0;
        internal const double SelectedCardWidth = 128.0;
        internal const double SelectedCardHeight = 178.0;
        internal const double SelectedCardGap = 24.0;
        internal const double SelectedCardBorderThickness = 3.0;
        internal const double SelectedCardCornerRadius = 8.0;

        // Travel Button
        internal const double TravelButtonWidth = 420.0;
        internal const double TravelButtonHeight = 116.0;
        internal const double TravelButtonCornerRadius = 58.0;
        internal const double TravelButtonBorderThickness = 5.0;
        internal const double TravelButtonFontSize = 64.0;

        // Carry Stack
        internal const double CarryStackWidth = SelectedCardsWidth;
        internal const double CarryStackVerticalGap = 54.0;
        internal const double CarryStackHeight = MoneyBoxHeight + SelectedCardsHeight + TravelButtonHeight + 2.0 * CarryStackVerticalGap;

        // Card Rail
        internal const double CardRailBottom = -40.0;
        internal const double CardRailSideMargin = 88.0;
        internal const double CardRailMaxWidth = 900.0;
        internal const double CardRailHeight = 192.0;
        internal const double RailCardWidth = 110.0;
        internal const double RailCardHeight = 164.0;
        internal const double RailCardBaseTop = 40.0;
        internal const double RailCardPopupTop = 0.0;
        internal const double RailCardBorderThickness = 3.0;
        internal const double RailCardCornerRadius = 10.0;
        internal const double RailCardGap = 14.0;

        // Card Detail Button
        internal const double AddCardButtonWidth = 270.0;
        internal const double AddCardButtonHeight = 82.0;
        internal const double AddCardButtonCornerRadius = 36.0;
        internal const double AddCardButtonBorderThickness = 4.0;
        internal const double AddCardButtonFontSize = 34.0;
        internal const double AddCardButtonHorizontalMargin = 10.0;
    }
}
