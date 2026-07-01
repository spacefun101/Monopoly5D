namespace Monopoly5D
{
    internal static class ScreenHudLayout
    {
        // Root Layout
        internal const double HudBottomMargin = 28.0;
        internal const double HudLeftMargin = 15.0;
        internal const double HudRightMargin = 20.0;

        // Left Cluster
        internal const double LeftClusterWidth = 760.0;
        internal const double LeftClusterHeight = 120.0;

        // Card Rail
        internal const double CardRailWidth = 500.0;
        internal const double CardRailHeight = 50.0;
        internal const double CardWidth = 100.0;
        internal const double CardHeight = 150.0;
        internal const double CardBaseTop = 70.0;
        internal const double CardPopupTop = 25.0;
        internal const double CardBorderThickness = 3.0;
        internal const double CardCornerRadius = 10.0;
        internal const double CardHoverScale = 1.0;
        internal const double CardStepGap = 12.0;

        // Timeline Navigation
        internal const double ArrowButtonSize = 80.0;
        internal const double ArrowButtonTop = 40.0;
        internal const double ArrowGap = 12.0;
        internal const double ArrowGlyphFontSize = 50.0;
        internal const double TimelineLabelTopWithCards = 10.0;
        internal const double TimelineLabelTopWithoutCards = 55.0;
        internal const double TimelineLabelFontSize = 40.0;
        internal const double TimelineLabelPillHorizontalPadding = 18.0;
        internal const double TimelineLabelPillVerticalPadding = 1.0;
        internal const double TimelineLabelPillCornerRadius = 30.0;

        // Action Buttons
        internal const double ActionButtonHeight = 80.0;
        internal const double ActionCircleSize = 80.0;
        internal const double ActionSpacing = 10.0;
        internal const double ButtonBorderThickness = 4.0;
        internal const double ActionButtonWidth = 150.0;
        internal const double ActionButtonFontSize = 32.0;
        internal const double HelpButtonFontSize = 50.0;
        internal const double SettingsButtonFontSize = 50.0;
        internal const double ActionRowWidth = 4.0 * ActionButtonWidth + 2.0 * ActionCircleSize + 5.0 * ActionSpacing;
        internal const double HudCenterMinimumGap = 24.0;
        internal const double HudMinimumScale = 0.35;

        // Notification Badges
        internal const double NotificationBadgeSize = 28.0;
        internal const double NotificationBadgeBorderThickness = 2.2;
        internal const double NotificationBadgeFontSize = 16.0;
        internal const double NotificationBadgeTopOverhang = 8.0;
        internal const double NotificationBadgeLeftOverhang = 8.0;
        internal const double TradeNotificationBadgeRightOverhang = 3.0;
        internal const double TradeNotificationBadgeTopOverhang = 7.0;

        // Multiplayer Chat
        internal const double ChatLayerHeight = 625.0;
        internal const double ChatTopMargin = 16.0;
        internal const double ChatPanelWidth = 395.0;
        internal const double ChatPanelToButtonGap = 18.0;
        internal const double ChatMainButtonSize = 84.0;
        internal const int ChatMaxVisibleChannelButtons = 8;
        internal const double ChatChannelButtonWidth = 74.0;
        internal const double ChatChannelButtonHeight = 42.0;
        internal const double ChatChannelButtonGap = 10.0;
        internal const double ChatPanelHeight = ChatMainButtonSize + ChatChannelButtonGap
            + ChatMaxVisibleChannelButtons * ChatChannelButtonHeight
            + (ChatMaxVisibleChannelButtons - 1) * ChatChannelButtonGap;
        internal const double ChatLayerWidth = ChatPanelWidth + ChatPanelToButtonGap + ChatMainButtonSize;
        internal const double ChatRightMargin = ChatTopMargin;
        internal const double ChatHeaderHeight = 60.0;
        internal const double ChatInputMinHeight = 70.0;
        internal const double ChatInputMaxHeight = 128.0;
        internal const double ChatInputPadding = 10.0;
        internal const double ChatSendButtonSize = 56.0;
        internal const double ChatPanelBorderThickness = 5.0;
        internal const double ChatInputOuterMargin = ChatPanelBorderThickness + 8.0;
        internal const double ChatDividerToInputGap = ChatInputOuterMargin - ChatPanelBorderThickness;
        internal const double ChatDividerHorizontalExtension = 2.0;
        internal const double ChatPanelCornerRadius = 42.0;
        internal const double ChatTitleFontSize = 18.0;
        internal const double ChatMessageFontSize = 14.0;
        internal const double ChatMessageLineHeight = 17.0;
        internal const double ChatMessageSpacing = 10.0;
        internal const double ChatMessageHorizontalPadding = 10.0;
        internal const double ChatMessageVerticalPadding = 7.0;
        internal const double ChatMessageMaxWidth = 260.0;
        internal const double ChatSenderDotSize = 38.0;
        internal const double ChatHistoryHorizontalInset = 13.0;
        internal const double ChatHistoryContentRightGap = 2.0;
        internal const double ChatLocalMessageScrollbarGap = 23.0;
        internal const double ChatHistoryTopPadding = 8.0;
        internal const double ChatHistoryBottomPadding = 8.0;
        internal const double ChatScrollThumbVerticalInset = 7.0;
        internal const double ChatScrollThumbBottomInset = ChatScrollThumbVerticalInset + ChatPanelBorderThickness;
        internal const double ChatScrollStep = 55.0;
        internal const double ChatFastScrollMultiplier = 4.0;
        internal const double ChatNotificationBadgeRightOverhang = 8.0;

        // Event Log
        internal const int EventLogHudMaxEntries = 8;
        internal const double EventLogWidth = 410.0;
        internal const double EventLogBottomGap = 18.0;
        internal const double EventLogEntrySpacing = 8.0;
        internal const double EventLogEntryHorizontalPadding = 5.0;
        internal const double EventLogEntryVerticalPadding = 3.0;
        internal const double EventLogEntryCornerRadius = 3.0;
        internal const double EventLogLabelFontSize = 14.0;
        internal const double EventLogLabelHorizontalPadding = 4.0;
        internal const double EventLogLabelTopPadding = 1.0;
        internal const double EventLogLabelBottomPadding = 4.0;
        internal const double EventLogMessageFontSize = 15.0;
        internal const double EventLogMessageLineHeight = 18.0;
        internal const double EventLogLabelToMessageGap = 4.0;
        internal const double EventLogSelectionBorderThickness = 2.0;
        internal const double EventLogFullPanelWidthRatio = 0.84;
        internal const double EventLogFullEntryMinHeight = 42.0;
        internal const double EventLogFullEntryFontSize = 20.0;
        internal const double EventLogFullEntryLineHeight = 25.0;
        internal const double EventLogFullEntryLabelFontSize = 18.0;

        // Turn Indicator
        internal const double TurnIndicatorHeight = 100.0;
        internal const byte TurnIndicatorBottomAlpha = 160;
        internal const byte TurnIndicatorMidAlpha = 80;

        // Labels & Glyphs
        internal const string SubmitButtonText = "Submit";
        internal const string TradeButtonText = "Trade";
        internal const string PortfolioButtonText = "Portfolio";
        internal const string AutorollButtonText = "Autoroll";
        internal const string HelpButtonText = "?";
        internal const string SettingsButtonText = "\u2699";
    }
}
