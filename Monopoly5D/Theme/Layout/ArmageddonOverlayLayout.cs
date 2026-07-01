namespace Monopoly5D
{
    internal static class ArmageddonOverlayLayout
    {
        internal const double PanelWidth = 520.0;
        internal const double PanelMinHeight = 275.0;
        internal const double PanelOffsetX = 140.0;
        internal const double PanelCornerRadius = 0.0;
        internal const double PanelPadding = 24.0;

        internal const double TitleTop = 10.0;
        internal const double TitleHeight = 78.0;
        internal const double TitleFontSize = 55.0;

        internal const double PlayerRowsTop = 104.0;
        internal const double PlayerRowHeight = 35.0;
        internal const double PlayerRowGap = 7.0;
        internal const double PlayerDotLeft = 24.0;
        internal const double PlayerDotSize = 20.0;
        internal const double PlayerNameLeft = 58.0;
        internal const double PlayerNameWidth = 160.0;
        internal const double PlayerNameFontSize = 22.0;
        internal const double DonateButtonLeft = 294.0;
        internal const double DonateButtonSize = 27.0;
        internal const double DonateButtonFontSize = 28.0;
        internal const double DonateInputLeft = 332.0;
        internal const double DonateInputWidth = 83.0;
        internal const double DonateInputHeight = 29.0;
        internal const double DonateInputFontSize = 20.0;
        internal const double DonatedTotalLeft = 430.0;
        internal const double DonatedTotalWidth = 78.0;
        internal const double DonatedTotalFontSize = 22.0;

        internal const double RowsToTotalGap = 18.0;
        internal const double PanelBottomPadding = 34.0;
        internal const double TotalLeft = 20.0;
        internal const double TotalWidth = 360.0;
        internal const double TotalHeight = 62.0;
        internal const double TotalFontSize = 48.0;

        internal const double TimerSize = 58.0;
        internal const double TimerLeft = 382.0;
        internal const double TimerStrokeThickness = 3.0;
        internal const double TimerSecondsLeft = 448.0;
        internal const double TimerSecondsWidth = 62.0;
        internal const double TimerSecondsFontSize = 25.0;

        internal static double GetPanelHeight(int participantCount)
        {
            int rowCount = Math.Max(1, participantCount);
            double rowsHeight = rowCount * PlayerRowHeight + Math.Max(0, rowCount - 1) * PlayerRowGap;
            double bottomAreaHeight = Math.Max(TotalHeight, TimerSize);
            return Math.Max(PanelMinHeight, PlayerRowsTop + rowsHeight + RowsToTotalGap + bottomAreaHeight + PanelBottomPadding);
        }

        internal static double GetBottomAreaTop(double panelHeight)
        {
            return panelHeight - PanelBottomPadding - Math.Max(TotalHeight, TimerSize);
        }
    }
}
