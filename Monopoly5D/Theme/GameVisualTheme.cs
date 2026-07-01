using System;
using System.Windows;
using System.Windows.Media;

namespace Monopoly5D
{
internal sealed class GameVisualTheme
{
    private readonly GameVisualLayout _layout;
    private readonly double _pixelsPerDip;
    private const double ShadeDarkenAmount = 0.28;
    private const double ShadeLightenAmount = 0.45;
    private static byte TimelineFillAlpha => 210;
    private static Color TimelineBlueStartColor => Color.FromArgb(TimelineFillAlpha, 44, 143, 235);
    private static Color TimelineBlueEndColor => Color.FromArgb(TimelineFillAlpha, 100, 149, 237);
    private static Color TimelineLabelColor => Color.FromRgb(215, 234, 255);
    private static Color FrozenTimelineBorderColor => Color.FromRgb(255, 30, 30); //Color.FromRgb(70, 230, 255);

    public DrawingGroup[] BoardGroup { get; private set; } = null!;
    public Brush[][] PlayerColors { get; private set; } = null!;
    public Brush[][] OwnerColors { get; private set; } = null!;
    public Brush[][] ActiveTokenBrushes { get; private set; } = null!;
    public Brush[][] InactiveTokenBrushes { get; private set; } = null!;
    public Brush[][] BankBrushes { get; private set; } = null!;
    public Brush[][] BankruptcyBankBrushes { get; private set; } = null!;
    public Brush[][] StreetColors { get; }

    public Brush[] BoardLightGreen { get; } = CreateShadeSet(205, 230, 208);
    public Brush[] LogoWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] UiForeground { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] CardWhite { get; } = CreateShadeSet(246, 241, 236);
    public Brush[] SubmitCyan { get; } = CreateShadeSet(31, 222, 230);
    public Brush[] TradeGreen { get; } = CreateShadeSet(44, 255, 0);
    public Brush[] TradeAcceptGreen { get; } = CreateShadeSet(37, 223, 20);
    public Brush[] TradeCounterYellow { get; } = CreateShadeSet(255, 235, 0);
    public Brush[] TradeRejectRed { get; } = CreateShadeSet(255, 67, 73);
    public Brush[] PortfolioYellow { get; } = CreateShadeSet(255, 241, 0);
    public Brush[] AutorollOrange { get; } = CreateShadeSet(255, 149, 22);
    public Brush[] StreetLeaveGray { get; } = CreateShadeSet(150, 158, 168);
    public Brush[] StreetBuyOrange { get; } = CreateShadeSet(241, 139, 28);
    public Brush[] StreetAuctionBlue { get; } = CreateShadeSet(100, 149, 237);
    public Brush[] StreetBlockGold { get; } = CreateShadeSet(218, 184, 35);
    public Brush[] StreetMortgageIndigo { get; } = CreateShadeSet(102, 108, 214);
    public Brush[] StreetSellBlue { get; } = CreateShadeSet(48, 139, 224);
    public Brush[] HelpMagenta { get; } = CreateShadeSet(239, 20, 255);
    public Brush[] SettingsSilver { get; } = CreateShadeSet(210, 210, 210);
    public Brush[] ChanceAmber { get; } = CreateShadeSet(230, 144, 38);
    public Brush[] ChanceAmberGlow { get; } = CreateShadeSet(255, 201, 113);
    public Brush[] SupplyTeal { get; } = CreateShadeSet(62, 171, 178);
    public Brush[] SupplyTealGlow { get; } = CreateShadeSet(132, 217, 223);
    public Brush[] RailSteel { get; } = CreateShadeSet(89, 118, 132);
    public Brush[] RailSteelGlow { get; } = CreateShadeSet(164, 190, 202);
    public Brush[] PowerGold { get; } = CreateShadeSet(214, 170, 20);
    public Brush[] PowerGoldGlow { get; } = CreateShadeSet(241, 214, 88);
    public Brush[] WaterBlue { get; } = CreateShadeSet(43, 149, 209);
    public Brush[] WaterBlueGlow { get; } = CreateShadeSet(132, 198, 232);
    public Brush[] CrimeIndigo { get; } = CreateShadeSet(92, 69, 156);
    public Brush[] CrimeIndigoGlow { get; } = CreateShadeSet(159, 139, 220);
    public Brush[] FutureCyan { get; } = CreateShadeSet(32, 187, 213);
    public Brush[] FutureCyanGlow { get; } = CreateShadeSet(118, 228, 241);
    public Brush[] CommunityChestTeal { get; } = CreateShadeSet(62, 171, 178);
    public Brush[] CommunityChestTealGlow { get; } = CreateShadeSet(132, 217, 223);
    public Brush[] CommunityChestGlyphWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] FutureTicketCyan { get; } = CreateShadeSet(32, 187, 213);
    public Brush[] FutureTicketCyanGlow { get; } = CreateShadeSet(118, 228, 241);
    public Brush[] FutureTicketCoreWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] GoRocketGreen { get; } = CreateShadeSet(25, 158, 70);
    public Brush[] GoRocketTrimGreen { get; } = CreateShadeSet(172, 238, 127);
    public Brush[] GoRocketWindowWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] GoRocketFlameYellow { get; } = CreateShadeSet(254, 242, 0);
    public Brush[] GoArrowRed { get; } = CreateShadeSet(237, 27, 36);
    public Brush[] JailFrameOrange { get; } = CreateShadeSet(233, 96, 5);
    public Brush[] JailBarCream { get; } = CreateShadeSet(240, 226, 148);
    public Brush[] TimeMachineCyan { get; } = CreateShadeSet(0, 222, 157);
    public Brush[] TimeMachineCyanGlow { get; } = CreateShadeSet(180, 255, 230);
    public Brush[] TimeMachineCoreWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] PortalIndigo { get; } = CreateShadeSet(124, 30, 255);
    public Brush[] PortalIndigoGlow { get; } = CreateShadeSet(192, 177, 255);
    public Brush[] PortalCoreWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] PropertyBrown { get; } = CreateShadeSet(149, 84, 54);
    public Brush[] PropertyLightBlue { get; } = CreateShadeSet(170, 224, 250);
    public Brush[] PropertyMagenta { get; } = CreateShadeSet(217, 58, 150);
    public Brush[] PropertyOrange { get; } = CreateShadeSet(247, 148, 29);
    public Brush[] PropertyRed { get; } = CreateShadeSet(237, 27, 36);
    public Brush[] PropertyYellow { get; } = CreateShadeSet(254, 242, 0);
    public Brush[] PropertyGreen { get; } = CreateShadeSet(31, 178, 90);
    public Brush[] PropertyBlue { get; } = CreateShadeSet(0, 114, 187);
    public Brush[] HouseGreen { get; } = CreateShadeSet(16, 191, 16);
    public Brush[] HotelRed { get; } = CreateShadeSet(228, 55, 11);
    public Brush[] OwnerRed { get; } = CreateShadeSet(249, 187, 187);
    public Brush[] OwnerOrange { get; } = CreateShadeSet(240, 216, 154);
    public Brush[] OwnerYellow { get; } = CreateShadeSet(245, 245, 155);
    public Brush[] OwnerGreen { get; } = CreateShadeSet(202, 248, 163);
    public Brush[] OwnerCyan { get; } = CreateShadeSet(187, 247, 238);
    public Brush[] OwnerBlue { get; } = CreateShadeSet(184, 214, 245);
    public Brush[] OwnerPurple { get; } = CreateShadeSet(212, 177, 249);
    public Brush[] OwnerMagenta { get; } = CreateShadeSet(245, 177, 224);
    public Brush[] PlayerRed { get; } = CreateShadeSet(230, 25, 50);
    public Brush[] PlayerOrange { get; } = CreateShadeSet(240, 118, 0);
    public Brush[] PlayerYellow { get; } = CreateShadeSet(248, 208, 0);
    public Brush[] PlayerGreen { get; } = CreateShadeSet(43, 228, 24);
    public Brush[] PlayerCyan { get; } = CreateShadeSet(0, 208, 178);
    public Brush[] PlayerBlue { get; } = CreateShadeSet(24, 137, 248);
    public Brush[] PlayerPurple { get; } = CreateShadeSet(158, 30, 255);
    public Brush[] PlayerMagenta { get; } = CreateShadeSet(248, 20, 218);
    public Brush[] BankruptcyGray { get; } = CreateShadeSet(160, 167, 175);
    public Brush[] CardIconBlue { get; } = CreateShadeSet(43, 149, 209);
    public Brush[] CardIconCyan { get; } = CreateShadeSet(0, 208, 178);
    public Brush[] CardIconGold { get; } = CreateShadeSet(248, 208, 0);
    public Brush[] CardIconGreen { get; } = CreateShadeSet(43, 228, 24);
    public Brush[] CardIconRed { get; } = CreateShadeSet(230, 25, 50);
    public Brush[] CardIconPurple { get; } = CreateShadeSet(158, 30, 255);
    public Brush[] CardIconPink { get; } = CreateShadeSet(248, 20, 218);
    public Brush[] CardIconSlate { get; } = CreateShadeSet(89, 118, 132);
    public Brush[] ArmageddonDonateGreen { get; } = CreateShadeSet(18, 238, 28);
    public Brush[] EventTurnCyan { get; } = CreateShadeSet(24, 217, 225);
    public Brush[] EventTradeGreen { get; } = CreateShadeSet(35, 225, 43);
    public Brush[] EventCardOrange { get; } = CreateShadeSet(255, 152, 26);
    public Brush[] EventBankruptGray { get; } = CreateShadeSet(220, 224, 228);
    public Brush[] EventPropertyYellow { get; } = CreateShadeSet(255, 246, 0);
    public Brush[] EventMoneyRed { get; } = CreateShadeSet(255, 76, 69);
    public Brush[] EventTimeBlue { get; } = CreateShadeSet(83, 159, 244);
    public Brush[] EventMultiversePurple { get; } = CreateShadeSet(232, 28, 255);
    public Brush[] EventTokenWhite { get; } = CreateShadeSet(250, 252, 252);
    public Brush[] WinnerGold { get; } = CreateShadeSet(255, 238, 0);
    public Brush[] WinnerSilver { get; } = CreateShadeSet(210, 214, 218);
    public Brush[] WinnerBronze { get; } = CreateShadeSet(143, 35, 18);

    public Brush BorderBlack { get; } = new SolidColorBrush(Color.FromRgb(7, 11, 11));
    public Brush TimelineLineFillBrush { get; } = CreateTimelineLineFillBrush();
    public Brush TimelineLabelFillBrush { get; } = CreateTimelineLabelFillBrush();
    public Brush FrozenTimelineBorderBrush { get; } = CreateFrozenTimelineBorderBrush();
    public Brush MoneyGainGreen { get; } = new SolidColorBrush(Color.FromRgb(54, 225, 76));
    public Brush MoneyLossRed { get; } = new SolidColorBrush(Color.FromRgb(242, 72, 60));
    public Brush InformationPanelBackground { get; } = new SolidColorBrush(Color.FromArgb(224, 0, 0, 0));
    public Brush InformationSectionDefaultBorder { get; } = new SolidColorBrush(Color.FromRgb(44, 255, 0));
    public Brush InformationSectionAlternateBorder { get; } = new SolidColorBrush(Color.FromRgb(255, 149, 22));
    public Brush InformationFigurePlaceholderFill { get; } = new SolidColorBrush(Color.FromRgb(239, 20, 255));
    public Brush InformationFigurePlaceholderBorder { get; } = new SolidColorBrush(Color.FromRgb(158, 30, 255));
    public Brush InformationScrollThumb { get; } = new SolidColorBrush(Color.FromArgb(220, 82, 82, 82));
    public Brush InformationSectionGuide { get; } = new SolidColorBrush(Color.FromArgb(155, 125, 125, 125));
    public Brush WorldChoiceBackdrop { get; } = new SolidColorBrush(Color.FromArgb(185, 0, 0, 0));
    public Brush AuctionPanelBackground { get; } = new SolidColorBrush(Color.FromArgb(226, 0, 0, 0));
    public Brush AuctionTimerConsumed { get; } = new SolidColorBrush(Color.FromArgb(224, 0, 0, 0));
    public Brush ArmageddonPanelBackground { get; } = new SolidColorBrush(Color.FromArgb(226, 0, 0, 0));
    public Brush ArmageddonTimerConsumed { get; } = new SolidColorBrush(Color.FromArgb(224, 0, 0, 0));
    public Brush EventLogBackdrop { get; } = new SolidColorBrush(Color.FromArgb(165, 0, 0, 0));
    public Brush EventLogSelectedBorder { get; } = new SolidColorBrush(Color.FromRgb(255, 255, 255));
    public bool UsesLightBackgrounds { get; private set; }

    public Typeface LogoTypeface { get; } = new(new FontFamily("Segoe"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    public Typeface LightningTypeface { get; } = new(new FontFamily("Segoe UI Symbol"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    public Typeface WaterTypeface { get; } = new(new FontFamily("Segoe UI Emoji"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    public Typeface BankTypeface { get; } = new(new FontFamily("Segoe"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public GameVisualTheme(GameVisualLayout layout, byte[] colors, string[] names, GameVisualThemeKind themeKind, double pixelsPerDip)
    {
        _layout = layout;
        _pixelsPerDip = pixelsPerDip;

        ApplyThemeOverrides(themeKind);
        StreetColors = [PropertyBrown, PropertyLightBlue, PropertyMagenta, PropertyOrange,
            PropertyRed, PropertyYellow, PropertyGreen, PropertyBlue];

        FreezeBaseBrushes();
        InitializePlayerColors(colors);
        InitializeTokenBrushes();
        InitializeBoardGroup();
        InitializeBankBrushes(names);
    }

    private void ApplyThemeOverrides(GameVisualThemeKind themeKind)
    {
        switch (themeKind)
        {
            case GameVisualThemeKind.Classic:
                return;
            case GameVisualThemeKind.RedGreenColorblind:
                ApplyRedGreenColorblindPalette();
                return;
            case GameVisualThemeKind.Light:
                ApplyLightPalette();
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(themeKind), themeKind, "Unsupported game visual theme preset.");
        }
    }

    private void ApplyLightPalette()
    {
        UsesLightBackgrounds = true;
        ReplaceUniformShadeSet(UiForeground, Colors.Black);
        ReplaceSolidBrush(BorderBlack, Colors.Black);
        ReplaceSolidBrush(InformationPanelBackground, Color.FromArgb(238, 255, 255, 255));
        ReplaceSolidBrush(InformationSectionDefaultBorder, Color.FromRgb(31, 178, 90));
        ReplaceSolidBrush(InformationSectionAlternateBorder, Color.FromRgb(247, 148, 29));
        ReplaceSolidBrush(InformationFigurePlaceholderFill, Color.FromRgb(239, 20, 255));
        ReplaceSolidBrush(InformationFigurePlaceholderBorder, Color.FromRgb(158, 30, 255));
        ReplaceSolidBrush(InformationScrollThumb, Color.FromArgb(220, 105, 105, 105));
        ReplaceSolidBrush(InformationSectionGuide, Color.FromArgb(155, 90, 90, 90));
        ReplaceSolidBrush(WorldChoiceBackdrop, Color.FromArgb(185, 255, 255, 255));
        ReplaceSolidBrush(AuctionPanelBackground, Color.FromArgb(236, 255, 255, 255));
        ReplaceSolidBrush(AuctionTimerConsumed, Color.FromArgb(224, 210, 210, 210));
        ReplaceSolidBrush(ArmageddonPanelBackground, Color.FromArgb(236, 255, 255, 255));
        ReplaceSolidBrush(ArmageddonTimerConsumed, Color.FromArgb(224, 210, 210, 210));
        ReplaceSolidBrush(EventLogBackdrop, Color.FromArgb(190, 255, 255, 255));
        ReplaceSolidBrush(EventLogSelectedBorder, Color.FromRgb(7, 11, 11));
    }

    private void ApplyRedGreenColorblindPalette()
    {
        Color vermillion = Color.FromRgb(213, 94, 0);
        Color orange = Color.FromRgb(230, 159, 0);
        Color yellow = Color.FromRgb(240, 228, 66);
        Color blueGreen = Color.FromRgb(0, 158, 115);
        Color skyBlue = Color.FromRgb(86, 180, 233);
        Color blue = Color.FromRgb(0, 114, 178);
        Color purple = Color.FromRgb(126, 73, 190);
        Color reddishPurple = Color.FromRgb(204, 121, 167);

        ReplaceShadeSet(SubmitCyan, skyBlue);
        ReplaceShadeSet(TradeGreen, blueGreen);
        ReplaceShadeSet(TradeAcceptGreen, blueGreen);
        ReplaceShadeSet(TradeCounterYellow, yellow);
        ReplaceShadeSet(TradeRejectRed, vermillion);
        ReplaceShadeSet(PortfolioYellow, yellow);
        ReplaceShadeSet(AutorollOrange, orange);
        ReplaceShadeSet(StreetBuyOrange, orange);
        ReplaceShadeSet(StreetBlockGold, yellow);
        ReplaceShadeSet(HelpMagenta, reddishPurple);
        ReplaceShadeSet(ChanceAmber, orange);
        ReplaceShadeSet(ChanceAmberGlow, Color.FromRgb(246, 202, 118));
        ReplaceShadeSet(PowerGold, yellow);
        ReplaceShadeSet(PowerGoldGlow, Color.FromRgb(249, 240, 138));
        ReplaceShadeSet(FutureCyan, skyBlue);
        ReplaceShadeSet(FutureCyanGlow, Color.FromRgb(173, 224, 247));
        ReplaceShadeSet(FutureTicketCyan, skyBlue);
        ReplaceShadeSet(FutureTicketCyanGlow, Color.FromRgb(173, 224, 247));
        ReplaceShadeSet(GoRocketGreen, blueGreen);
        ReplaceShadeSet(GoRocketTrimGreen, Color.FromRgb(179, 225, 212));
        ReplaceShadeSet(GoRocketFlameYellow, yellow);
        ReplaceShadeSet(GoArrowRed, vermillion);
        ReplaceShadeSet(JailFrameOrange, vermillion);
        ReplaceShadeSet(TimeMachineCyan, blueGreen);
        ReplaceShadeSet(TimeMachineCyanGlow, Color.FromRgb(179, 225, 212));

        ReplaceShadeSet(PropertyOrange, orange);
        ReplaceShadeSet(PropertyRed, vermillion);
        ReplaceShadeSet(PropertyYellow, yellow);
        ReplaceShadeSet(PropertyGreen, blueGreen);
        ReplaceShadeSet(PropertyBlue, blue);
        ReplaceShadeSet(HouseGreen, blueGreen);
        ReplaceShadeSet(HotelRed, vermillion);

        ReplaceShadeSet(OwnerRed, Color.FromRgb(239, 198, 171));
        ReplaceShadeSet(OwnerOrange, Color.FromRgb(241, 218, 164));
        ReplaceShadeSet(OwnerYellow, Color.FromRgb(247, 243, 178));
        ReplaceShadeSet(OwnerGreen, Color.FromRgb(184, 231, 218));
        ReplaceShadeSet(OwnerCyan, Color.FromRgb(190, 225, 244));
        ReplaceShadeSet(OwnerBlue, Color.FromRgb(178, 209, 232));
        ReplaceShadeSet(OwnerPurple, Color.FromRgb(211, 194, 236));
        ReplaceShadeSet(OwnerMagenta, Color.FromRgb(235, 199, 220));

        ReplaceShadeSet(PlayerRed, vermillion);
        ReplaceShadeSet(PlayerOrange, orange);
        ReplaceShadeSet(PlayerYellow, yellow);
        ReplaceShadeSet(PlayerGreen, blueGreen);
        ReplaceShadeSet(PlayerCyan, skyBlue);
        ReplaceShadeSet(PlayerBlue, blue);
        ReplaceShadeSet(PlayerPurple, purple);
        ReplaceShadeSet(PlayerMagenta, reddishPurple);

        ReplaceShadeSet(CardIconCyan, skyBlue);
        ReplaceShadeSet(CardIconGold, yellow);
        ReplaceShadeSet(CardIconGreen, blueGreen);
        ReplaceShadeSet(CardIconRed, vermillion);
        ReplaceShadeSet(CardIconPurple, purple);
        ReplaceShadeSet(CardIconPink, reddishPurple);
        ReplaceShadeSet(ArmageddonDonateGreen, blueGreen);

        ReplaceShadeSet(EventTurnCyan, skyBlue);
        ReplaceShadeSet(EventTradeGreen, blueGreen);
        ReplaceShadeSet(EventCardOrange, orange);
        ReplaceShadeSet(EventPropertyYellow, yellow);
        ReplaceShadeSet(EventMoneyRed, vermillion);
        ReplaceShadeSet(EventTimeBlue, blue);
        ReplaceShadeSet(EventMultiversePurple, reddishPurple);
        ReplaceShadeSet(WinnerGold, yellow);
        ReplaceShadeSet(WinnerBronze, Color.FromRgb(164, 92, 62));

        ReplaceSolidBrush(MoneyGainGreen, blueGreen);
        ReplaceSolidBrush(MoneyLossRed, vermillion);
        ReplaceSolidBrush(InformationSectionDefaultBorder, blueGreen);
        ReplaceSolidBrush(InformationSectionAlternateBorder, orange);
        ReplaceSolidBrush(InformationFigurePlaceholderFill, reddishPurple);
        ReplaceSolidBrush(InformationFigurePlaceholderBorder, purple);
    }

    private static void ReplaceShadeSet(Brush[] target, Color baseColor)
    {
        Brush[] replacement = CreateShadeSet(baseColor);
        int count = Math.Min(target.Length, replacement.Length);
        for (int i = 0; i < count; ++i)
        {
            target[i] = replacement[i];
        }
    }

    private static void ReplaceUniformShadeSet(Brush[] target, Color color)
    {
        for (int i = 0; i < target.Length; ++i)
        {
            target[i] = new SolidColorBrush(color);
        }
    }

    private static void ReplaceSolidBrush(Brush target, Color color)
    {
        if (target is SolidColorBrush solidBrush && !solidBrush.IsFrozen)
        {
            solidBrush.Color = color;
        }
    }

    private void InitializeBoardGroup()
    {
        BoardGroup = new DrawingGroup[3];
        for (byte i = 0; i < 3; ++i)
        {
            DrawingGroup group = new();

            RectangleGeometry border = new(new Rect(0, 0, _layout.BoardSize, _layout.BoardSize));
            RectangleGeometry background = new(new Rect(_layout.BoardSpaceHeight + _layout.BigBorderWidth, _layout.BoardSpaceHeight + _layout.BigBorderWidth,
                _layout.BoardSize - 2 * (_layout.BoardSpaceHeight + _layout.BigBorderWidth), _layout.BoardSize - 2 * (_layout.BoardSpaceHeight + _layout.BigBorderWidth)));

            RectangleGeometry logoBorder = new(new Rect(_layout.BoardSpaceHeight + _layout.BoardSpaceWidth - 3 * _layout.BigBorderWidth,
                _layout.BoardSpaceHeight + _layout.BoardSpaceWidth - 3 * _layout.BigBorderWidth,
                _layout.BoardSize - 2 * (_layout.BoardSpaceHeight + _layout.BoardSpaceWidth - 3 * _layout.BigBorderWidth),
                2 * (_layout.BoardSpaceWidth + 3 * _layout.BigBorderWidth)));
            RectangleGeometry logoBackground = new(new Rect(_layout.BoardSpaceHeight + _layout.BoardSpaceWidth + 3 * _layout.BigBorderWidth,
                _layout.BoardSpaceHeight + _layout.BoardSpaceWidth + 3 * _layout.BigBorderWidth,
                _layout.BoardSize - 2 * (_layout.BoardSpaceHeight + _layout.BoardSpaceWidth + 3 * _layout.BigBorderWidth),
                2 * (_layout.BoardSpaceWidth - 3 * _layout.BigBorderWidth)));

            group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
            group.Children.Add(new GeometryDrawing(BoardLightGreen[i], null, background));
            group.Children.Add(new GeometryDrawing(LogoWhite[i], null, logoBorder));
            group.Children.Add(new GeometryDrawing(PropertyRed[i], null, logoBackground));

            GameVisualDrawingHelpers.AddCenteredText(group, "5D MONOPOLY", LogoTypeface, 35, LogoWhite[i], _layout.BoardSize, 165, _pixelsPerDip);
            GameVisualDrawingHelpers.AddCenteredText(group, "with Multiverse Time Travel", LogoTypeface, 19, LogoWhite[i], _layout.BoardSize, 200, _pixelsPerDip);

            group.Freeze();
            BoardGroup[i] = group;
        }
    }

    private void InitializePlayerColors(byte[] colors)
    {
        Brush[][] basePlayerColors = [PlayerRed, PlayerOrange, PlayerYellow, PlayerGreen, PlayerCyan, PlayerBlue, PlayerPurple, PlayerMagenta];
        Brush[][] baseOwnerColors = [OwnerRed, OwnerOrange, OwnerYellow, OwnerGreen, OwnerCyan, OwnerBlue, OwnerPurple, OwnerMagenta];

        Brush[][] selectedPlayerColors = new Brush[colors.Length][];
        Brush[][] selectedOwnerColors = new Brush[colors.Length][];

        for (byte i = 0; i < colors.Length; ++i)
        {
            selectedPlayerColors[i] = basePlayerColors[colors[i]];
            selectedOwnerColors[i] = baseOwnerColors[colors[i]];
        }

        PlayerColors = selectedPlayerColors;
        OwnerColors = selectedOwnerColors;
    }

    private void InitializeTokenBrushes()
    {
        ActiveTokenBrushes = new Brush[PlayerColors.Length][];
        InactiveTokenBrushes = new Brush[PlayerColors.Length][];

        for (byte i = 0; i < PlayerColors.Length; ++i)
        {
            ActiveTokenBrushes[i] = new Brush[3];
            InactiveTokenBrushes[i] = new Brush[3];
            for (byte j = 0; j < 3; ++j)
            {
                DrawingGroup activeGroup = new();
                DrawingGroup inactiveGroup = new();

                EllipseGeometry activeBorder = new(new Point(_layout.ActiveTokenSize / 2.0, _layout.ActiveTokenSize / 2.0),
                    _layout.ActiveTokenSize / 2.0, _layout.ActiveTokenSize / 2.0);
                EllipseGeometry activeBackground = new(new Point(_layout.ActiveTokenSize / 2.0, _layout.ActiveTokenSize / 2.0),
                    (_layout.ActiveTokenSize - 2.0 * _layout.BigBorderWidth) / 2.0, (_layout.ActiveTokenSize - 2.0 * _layout.BigBorderWidth) / 2.0);

                EllipseGeometry inactiveBorder = new(new Point(_layout.InactiveTokenSize / 2.0, _layout.InactiveTokenSize / 2.0),
                    _layout.InactiveTokenSize / 2.0, _layout.InactiveTokenSize / 2.0);
                EllipseGeometry inactiveBackground = new(new Point(_layout.InactiveTokenSize / 2.0, _layout.InactiveTokenSize / 2.0),
                    (_layout.InactiveTokenSize - 2.0 * _layout.SmallBorderWidth) / 2.0, (_layout.InactiveTokenSize - 2.0 * _layout.SmallBorderWidth) / 2.0);

                activeGroup.Children.Add(new GeometryDrawing(BorderBlack, null, activeBorder));
                activeGroup.Children.Add(new GeometryDrawing(PlayerColors[i][j], null, activeBackground));
                inactiveGroup.Children.Add(new GeometryDrawing(BorderBlack, null, inactiveBorder));
                inactiveGroup.Children.Add(new GeometryDrawing(PlayerColors[i][j], null, inactiveBackground));

                activeGroup.Freeze();
                inactiveGroup.Freeze();
                ActiveTokenBrushes[i][j] = new DrawingBrush(activeGroup) { Stretch = Stretch.Uniform };
                InactiveTokenBrushes[i][j] = new DrawingBrush(inactiveGroup) { Stretch = Stretch.Uniform };
                ActiveTokenBrushes[i][j].Freeze();
                InactiveTokenBrushes[i][j].Freeze();
            }
        }
    }

    private void InitializeBankBrushes(string[] names)
    {
        byte nPlayers = (byte)PlayerColors.Length;
        BankBrushes = new Brush[nPlayers][];
        BankruptcyBankBrushes = new Brush[nPlayers][];

        for (byte i = 0; i < nPlayers; ++i)
        {
            BankBrushes[i] = new Brush[3];
            BankruptcyBankBrushes[i] = new Brush[3];

            for (byte j = 0; j < 3; ++j)
            {
                BankBrushes[i][j] = CreateBankBrush(names[i], OwnerColors[i], j);
                BankruptcyBankBrushes[i][j] = CreateBankBrush(names[i], BankruptcyGray, j);
            }
        }
    }

    private Brush CreateBankBrush(string name, Brush[] backgroundBrush, byte shading)
    {
        DrawingGroup group = new();

        RectangleGeometry border = new(new Rect(-_layout.BigBorderWidth, -_layout.BigBorderWidth,
            _layout.BankCardWidth + _layout.BankMoneyWidth + 2 * _layout.BigBorderWidth, _layout.BankHeight + 2 * _layout.BigBorderWidth));
        RectangleGeometry cardBackground = new(new Rect(_layout.BigBorderWidth, _layout.BigBorderWidth,
            _layout.BankCardWidth - 2 * _layout.BigBorderWidth, _layout.BankHeight - 2 * _layout.BigBorderWidth));
        RectangleGeometry moneyBackground = new(new Rect(_layout.BankCardWidth + _layout.BigBorderWidth, _layout.BigBorderWidth,
            _layout.BankMoneyWidth - 2 * _layout.BigBorderWidth, _layout.BankHeight - 2 * _layout.BigBorderWidth));

        RectangleGeometry cardIcon1Border = new(
            new Rect(0.20 * _layout.BankCardWidth - _layout.SmallBorderWidth, 0.15 * _layout.BankHeight - _layout.SmallBorderWidth,
            0.34 * _layout.BankCardWidth + 2 * _layout.SmallBorderWidth, 0.54 * _layout.BankHeight + 2 * _layout.SmallBorderWidth));
        RectangleGeometry cardIcon1Fill = new(
            new Rect(0.20 * _layout.BankCardWidth + _layout.SmallBorderWidth, 0.15 * _layout.BankHeight + _layout.SmallBorderWidth,
            0.34 * _layout.BankCardWidth - 2 * _layout.SmallBorderWidth, 0.54 * _layout.BankHeight - 2 * _layout.SmallBorderWidth));
        RectangleGeometry cardIcon2Border = new(
            new Rect(0.46 * _layout.BankCardWidth - _layout.SmallBorderWidth, 0.35 * _layout.BankHeight - _layout.SmallBorderWidth,
            0.34 * _layout.BankCardWidth + 2 * _layout.SmallBorderWidth, 0.54 * _layout.BankHeight + 2 * _layout.SmallBorderWidth));
        RectangleGeometry cardIcon2Fill = new(
            new Rect(0.46 * _layout.BankCardWidth + _layout.SmallBorderWidth, 0.35 * _layout.BankHeight + _layout.SmallBorderWidth,
            0.34 * _layout.BankCardWidth - 2 * _layout.SmallBorderWidth, 0.54 * _layout.BankHeight - 2 * _layout.SmallBorderWidth));
        RectangleGeometry cardIcon3Border = new(
            new Rect(0.30 * _layout.BankCardWidth - _layout.SmallBorderWidth, 0.22 * _layout.BankHeight - _layout.SmallBorderWidth,
            0.40 * _layout.BankCardWidth + 2 * _layout.SmallBorderWidth, 0.60 * _layout.BankHeight + 2 * _layout.SmallBorderWidth));
        RectangleGeometry cardIcon3Fill = new(
            new Rect(0.30 * _layout.BankCardWidth + _layout.SmallBorderWidth, 0.22 * _layout.BankHeight + _layout.SmallBorderWidth,
            0.40 * _layout.BankCardWidth - 2 * _layout.SmallBorderWidth, 0.60 * _layout.BankHeight - 2 * _layout.SmallBorderWidth));

            FormattedText nameText = GameVisualDrawingHelpers.BuildFormattedText(name, BankTypeface, 11, BorderBlack, _pixelsPerDip);
        Point nameOrigin = new(_layout.BankCardWidth + 2 * _layout.BigBorderWidth, _layout.BigBorderWidth);
        double nameAvailableWidth = Math.Max(1.0, _layout.BankMoneyWidth - 4.0 * _layout.BigBorderWidth);

        DrawingGroup nameGroup = new()
        {
            ClipGeometry = new RectangleGeometry(new Rect(
                nameOrigin.X,
                _layout.BigBorderWidth,
                nameAvailableWidth,
                _layout.BankHeight - 2.0 * _layout.BigBorderWidth))
        };
        nameGroup.Children.Add(new GeometryDrawing(BorderBlack, null, nameText.BuildGeometry(nameOrigin)));

        group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
        group.Children.Add(new GeometryDrawing(backgroundBrush[shading], null, cardBackground));
        group.Children.Add(new GeometryDrawing(backgroundBrush[shading], null, moneyBackground));
        group.Children.Add(new GeometryDrawing(BorderBlack, null, cardIcon1Border));
        group.Children.Add(new GeometryDrawing(CardWhite[shading], null, cardIcon1Fill));
        group.Children.Add(new GeometryDrawing(BorderBlack, null, cardIcon2Border));
        group.Children.Add(new GeometryDrawing(CardWhite[shading], null, cardIcon2Fill));
        group.Children.Add(new GeometryDrawing(BorderBlack, null, cardIcon3Border));
        group.Children.Add(new GeometryDrawing(CardWhite[shading], null, cardIcon3Fill));
        group.Children.Add(nameGroup);

        group.Freeze();

        DrawingBrush brush = new(group) { Stretch = Stretch.Fill };
        brush.Freeze();
        return brush;
    }

    private void FreezeBaseBrushes()
    {
        foreach (Brush[] colors in new[] { BoardLightGreen, LogoWhite, UiForeground, CardWhite, SubmitCyan, TradeGreen, TradeAcceptGreen, TradeCounterYellow, TradeRejectRed, PortfolioYellow, AutorollOrange, StreetLeaveGray, StreetBuyOrange, StreetAuctionBlue, StreetBlockGold, StreetMortgageIndigo, StreetSellBlue, HelpMagenta, SettingsSilver, PropertyBrown, PropertyLightBlue, PropertyMagenta,
            PropertyOrange, PropertyRed, PropertyYellow, PropertyGreen, PropertyBlue, HouseGreen, HotelRed,
            PlayerRed, PlayerOrange, PlayerYellow, PlayerGreen, PlayerCyan, PlayerBlue, PlayerPurple, PlayerMagenta,
            BankruptcyGray, OwnerRed, OwnerOrange, OwnerYellow, OwnerGreen, OwnerCyan, OwnerBlue, OwnerPurple,
            OwnerMagenta, ChanceAmber, ChanceAmberGlow, SupplyTeal, SupplyTealGlow, RailSteel, RailSteelGlow,
            PowerGold, PowerGoldGlow, WaterBlue, WaterBlueGlow, CrimeIndigo, CrimeIndigoGlow, FutureCyan, FutureCyanGlow,
            CommunityChestTeal, CommunityChestTealGlow, CommunityChestGlyphWhite, FutureTicketCyan, FutureTicketCyanGlow,
            FutureTicketCoreWhite, GoRocketGreen, GoRocketTrimGreen, GoRocketWindowWhite, GoRocketFlameYellow,
            GoArrowRed, JailFrameOrange, JailBarCream, TimeMachineCyan, TimeMachineCyanGlow, TimeMachineCoreWhite,
            PortalIndigo, PortalIndigoGlow, PortalCoreWhite, CardIconBlue, CardIconCyan, CardIconGold, CardIconGreen,
            CardIconRed, CardIconPurple, CardIconPink, CardIconSlate, ArmageddonDonateGreen,
            EventTurnCyan, EventTradeGreen, EventCardOrange, EventBankruptGray, EventPropertyYellow, EventMoneyRed,
            EventTimeBlue, EventMultiversePurple, EventTokenWhite })
        {
            for (int i = 0; i < colors.Length; ++i)
            {
                colors[i].Freeze();
            }
        }

        BorderBlack.Freeze();
        FrozenTimelineBorderBrush.Freeze();
        MoneyGainGreen.Freeze();
        MoneyLossRed.Freeze();
        InformationPanelBackground.Freeze();
        InformationSectionDefaultBorder.Freeze();
        InformationSectionAlternateBorder.Freeze();
        InformationFigurePlaceholderFill.Freeze();
        InformationFigurePlaceholderBorder.Freeze();
        InformationScrollThumb.Freeze();
        InformationSectionGuide.Freeze();
        WorldChoiceBackdrop.Freeze();
        AuctionPanelBackground.Freeze();
        AuctionTimerConsumed.Freeze();
        ArmageddonPanelBackground.Freeze();
        ArmageddonTimerConsumed.Freeze();
        EventLogBackdrop.Freeze();
        EventLogSelectedBorder.Freeze();
    }

    internal static Brush[] CreateFrozenShadeSet(Color baseColor)
    {
        Brush[] brushes = CreateShadeSet(baseColor);
        foreach (Brush brush in brushes)
        {
            brush.Freeze();
        }

        return brushes;
    }

    internal static Brush CreateThemedPlayerBrush(byte colorIndex, GameVisualThemeKind themeKind, int shadeIndex = 1)
    {
        Brush[] brushes = CreateFrozenShadeSet(GetThemedPlayerBaseColor(colorIndex, themeKind));
        return brushes[Math.Clamp(shadeIndex, 0, brushes.Length - 1)];
    }

    private static Color GetThemedPlayerBaseColor(byte colorIndex, GameVisualThemeKind themeKind)
    {
        Color[] colors = themeKind == GameVisualThemeKind.RedGreenColorblind
            ? GetRedGreenColorblindPlayerBaseColors()
            : GetClassicPlayerBaseColors();

        return colors[colorIndex % colors.Length];
    }

    private static Color[] GetClassicPlayerBaseColors()
    {
        return
        [
            Color.FromRgb(230, 25, 50),
            Color.FromRgb(240, 118, 0),
            Color.FromRgb(248, 208, 0),
            Color.FromRgb(43, 228, 24),
            Color.FromRgb(0, 208, 178),
            Color.FromRgb(24, 137, 248),
            Color.FromRgb(158, 30, 255),
            Color.FromRgb(248, 20, 218)
        ];
    }

    private static Color[] GetRedGreenColorblindPlayerBaseColors()
    {
        return
        [
            Color.FromRgb(213, 94, 0),
            Color.FromRgb(230, 159, 0),
            Color.FromRgb(240, 228, 66),
            Color.FromRgb(0, 158, 115),
            Color.FromRgb(86, 180, 233),
            Color.FromRgb(0, 114, 178),
            Color.FromRgb(126, 73, 190),
            Color.FromRgb(204, 121, 167)
        ];
    }

    internal static Brush[] CreateShadeSet(Color baseColor)
    {
        return
        [
            new SolidColorBrush(Darken(baseColor)),
            new SolidColorBrush(baseColor),
            new SolidColorBrush(Lighten(baseColor))
        ];
    }

    internal static Color Lighten(Color color, double amount = ShadeLightenAmount)
    {
        return Blend(color, Colors.White, amount);
    }

    internal static Color Darken(Color color, double amount = ShadeDarkenAmount)
    {
        return Blend(color, Colors.Black, amount);
    }

    private static Brush[] CreateShadeSet(byte red, byte green, byte blue)
    {
        return CreateShadeSet(Color.FromRgb(red, green, blue));
    }

    private static Color Blend(Color start, Color end, double amount)
    {
        double clampedAmount = Math.Clamp(amount, 0.0, 1.0);
        return Color.FromArgb(
            start.A,
            BlendChannel(start.R, end.R, clampedAmount),
            BlendChannel(start.G, end.G, clampedAmount),
            BlendChannel(start.B, end.B, clampedAmount));
    }

    private static byte BlendChannel(byte start, byte end, double amount)
    {
        return (byte)Math.Round(start + (end - start) * amount);
    }

    private static Brush CreateTimelineLineFillBrush()
    {
        LinearGradientBrush brush = new()
        {
            StartPoint = new Point(0.0, 0.0),
            EndPoint = new Point(1.0, 1.0),
            MappingMode = BrushMappingMode.RelativeToBoundingBox
        };
        brush.GradientStops.Add(new GradientStop(TimelineBlueStartColor, 0.0));
        brush.GradientStops.Add(new GradientStop(TimelineBlueEndColor, 1.0));
        brush.Freeze();
        return brush;
    }

    private static Brush CreateTimelineLabelFillBrush()
    {
        SolidColorBrush brush = new(TimelineLabelColor);
        brush.Freeze();
        return brush;
    }

    private static Brush CreateFrozenTimelineBorderBrush()
    {
        SolidColorBrush brush = new(FrozenTimelineBorderColor);
        brush.Freeze();
        return brush;
    }
}
}
