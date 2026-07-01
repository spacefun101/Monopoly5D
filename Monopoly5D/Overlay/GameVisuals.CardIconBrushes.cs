using System;
using System.Windows;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private Brush CreateCardFaceBrush(
            CardVisualKind visualKind,
            double width,
            double height,
            double borderThickness,
            double cornerRadius,
            byte shading)
        {
            DrawingGroup group = new();
            Rect bounds = new(0.0, 0.0, width, height);
            group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(bounds, cornerRadius, cornerRadius)));

            Rect innerBounds = new(
                borderThickness,
                borderThickness,
                Math.Max(0.0, width - 2.0 * borderThickness),
                Math.Max(0.0, height - 2.0 * borderThickness));
            group.Children.Add(new GeometryDrawing(
                CardWhite[shading],
                null,
                new RectangleGeometry(
                    innerBounds,
                    Math.Max(0.0, cornerRadius - borderThickness),
                    Math.Max(0.0, cornerRadius - borderThickness))));

            Rect iconBounds = Inset(innerBounds, innerBounds.Width * 0.13, innerBounds.Height * 0.16);
            AddCardIconArt(group, visualKind, iconBounds, shading);

            group.Freeze();
            DrawingBrush brush = new(group) { Stretch = Stretch.Fill };
            brush.Freeze();
            return brush;
        }

        private Brush CreatePlayableCardIconBrush(CardVisualKind visualKind, double width, double height, byte shading = 1)
        {
            DrawingGroup group = new();
            AddCardIconArt(group, visualKind, new Rect(0.0, 0.0, width, height), shading);
            group.Freeze();

            DrawingBrush brush = new(group) { Stretch = Stretch.Uniform };
            brush.Freeze();
            return brush;
        }

        private void AddCardIconArt(DrawingGroup group, CardVisualKind visualKind, Rect bounds, byte shading)
        {
            if (visualKind == CardVisualKind.EmptyTest)
            {
                return;
            }

            bounds = CenterSquare(bounds);
            if (TryAddChanceIconArt(group, visualKind, bounds, shading))
            {
                return;
            }

            switch (visualKind)
            {
                case CardVisualKind.ObjectVaporizer:
                    AddDieModifierIcon(group, bounds, "-", CardIconRed[shading], shading);
                    break;
                case CardVisualKind.RasBlessing:
                    AddDieModifierIcon(group, bounds, "+", CardIconGreen[shading], shading);
                    break;
                case CardVisualKind.QuantumRigging:
                    AddGlyphIcon(group, "7", bounds, CardIconGold[shading], LogoTypeface, 0.9);
                    break;
                case CardVisualKind.HyperspaceEngine:
                    AddGlyphIcon(group, "x2", bounds, CardIconCyan[shading], LogoTypeface, 0.74);
                    break;
                case CardVisualKind.ManyWorldsAdvantage:
                    AddGlyphIcon(group, "↻", bounds, CardIconPurple[shading], LightningTypeface, 0.84);
                    break;
                case CardVisualKind.RomanChariot:
                    AddGlyphIcon(group, "+3", bounds, CardIconGold[shading], LogoTypeface, 0.78);
                    break;
                case CardVisualKind.TarPit:
                    AddGlyphIcon(group, "-3", bounds, CardIconSlate[shading], LogoTypeface, 0.78);
                    break;
                case CardVisualKind.AntimatterDice:
                    AddGlyphIcon(group, "-", bounds, CardIconPurple[shading], LogoTypeface, 0.95);
                    break;
                case CardVisualKind.ReturnToMonkey:
                    AddGlyphIcon(group, "0", bounds, CardIconGreen[shading], LogoTypeface, 0.86);
                    break;
                case CardVisualKind.LaserRifle:
                    AddRayWeapon(group, bounds, CardIconBlue[shading], CardIconRed[shading], true);
                    break;
                case CardVisualKind.CopperSpear:
                    AddSpear(group, bounds, CardIconGold[shading]);
                    break;
                case CardVisualKind.PocketWormhole:
                    AddPortalIcon(group, bounds, CardIconPurple[shading], CardIconCyan[shading]);
                    break;
                case CardVisualKind.ArcheologicalEvidence:
                    AddTablet(group, bounds, CardIconGold[shading], shading);
                    break;
                case CardVisualKind.PortalGun:
                    AddRayWeapon(group, bounds, CardIconSlate[shading], CardIconPurple[shading], false);
                    AddPortalIcon(group, new Rect(bounds.Right - bounds.Width * 0.34, bounds.Y, bounds.Width * 0.32, bounds.Height * 0.32), CardIconPurple[shading], CardIconCyan[shading]);
                    break;
                case CardVisualKind.FluxCapacitor:
                    AddFluxIcon(group, bounds, shading);
                    break;
                case CardVisualKind.DnaSplicer:
                    AddTool(group, bounds, CardIconSlate[shading], CardIconCyan[shading]);
                    AddDnaHelix(group, new Rect(bounds.X, bounds.Y, bounds.Width * 0.45, bounds.Height), CardIconGreen[shading]);
                    break;
                case CardVisualKind.CloningVat:
                    AddVat(group, bounds, shading);
                    break;
                case CardVisualKind.DnaSample:
                case CardVisualKind.DnaSamplePlayer1:
                case CardVisualKind.DnaSamplePlayer2:
                case CardVisualKind.DnaSamplePlayer3:
                case CardVisualKind.DnaSamplePlayer4:
                case CardVisualKind.DnaSamplePlayer5:
                case CardVisualKind.DnaSamplePlayer6:
                case CardVisualKind.DnaSamplePlayer7:
                case CardVisualKind.DnaSamplePlayer8:
                    AddDnaHelix(group, bounds, GetDnaSampleBrush(visualKind, shading));
                    break;
                case CardVisualKind.AncientSundial:
                    AddSundial(group, bounds, CardIconGold[shading]);
                    AddGlyphIcon(group, "✦", new Rect(bounds.Right - bounds.Width * 0.26, bounds.Y, bounds.Width * 0.25, bounds.Height * 0.25), CardIconCyan[shading], LightningTypeface, 0.8, 0.0);
                    break;
                case CardVisualKind.GreekFire:
                    AddFlame(group, bounds, CardIconGreen[shading], CardIconGold[shading]);
                    break;
                case CardVisualKind.SuicidePod:
                    AddCapsule(group, bounds, CardIconSlate[shading], CardIconRed[shading]);
                    break;
                case CardVisualKind.IceAger:
                    AddClock(group, bounds, CardIconBlue[shading], shading);
                    AddGlyphIcon(group, "❄", Inset(bounds, bounds.Width * 0.22, bounds.Height * 0.22), CardIconCyan[shading], LightningTypeface, 0.75, 0.0);
                    break;
                case CardVisualKind.TimeDilator:
                    AddClock(group, bounds, CardIconCyan[shading], shading);
                    AddSpeedLines(group, bounds, CardIconGold[shading]);
                    break;
                case CardVisualKind.ForgottenSubscription:
                    AddEnvelopeStack(group, bounds, shading);
                    AddGlyphIcon(group, "+", new Rect(bounds.Right - bounds.Width * 0.33, bounds.Y, bounds.Width * 0.28, bounds.Height * 0.28), CardIconRed[shading], LogoTypeface, 0.7, 0.0);
                    break;
                case CardVisualKind.CompoundingInterest:
                    AddMoneyBill(group, bounds, CardIconGreen[shading], shading);
                    AddArrow(group, bounds, CardIconGreen[shading], up: true);
                    break;
                case CardVisualKind.SmartInvestments:
                    AddTrendIcon(group, bounds, CardIconGreen[shading], up: true);
                    break;
                case CardVisualKind.DivorceSettlement:
                    AddBrokenHeart(group, bounds, CardIconRed[shading]);
                    break;
                case CardVisualKind.BeautyContest:
                    AddMedal(group, bounds, CardIconPink[shading], CardIconGold[shading]);
                    break;
                case CardVisualKind.MultiverseMixup:
                    AddGlyphIcon(group, "⇄", bounds, CardIconPurple[shading], LightningTypeface, 0.82);
                    break;
                case CardVisualKind.MultipliedInflation:
                    AddTrendIcon(group, bounds, CardIconRed[shading], up: false);
                    break;
                case CardVisualKind.FourDPickpocketing:
                    AddWallet(group, bounds, shading);
                    AddPortalIcon(group, new Rect(bounds.Right - bounds.Width * 0.28, bounds.Y + bounds.Height * 0.25, bounds.Width * 0.24, bounds.Height * 0.42), CardIconPurple[shading], CardIconCyan[shading]);
                    break;
                case CardVisualKind.SpacetimeAnomaly:
                    AddPortalIcon(group, bounds, CardIconPurple[shading], CardIconCyan[shading]);
                    AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.48, bounds.Y + bounds.Height * 0.48, bounds.Width * 0.38, bounds.Height * 0.24), CardIconGreen[shading], shading);
                    break;
                case CardVisualKind.SpaceCommunists:
                    AddGlyphIcon(group, "☭", bounds, CardIconRed[shading], LightningTypeface, 0.82);
                    break;
                case CardVisualKind.AlienInvestors:
                    AddUfo(group, bounds, shading);
                    break;
                default:
                    AddGlyphIcon(group, "?", bounds, CardIconSlate[shading], LogoTypeface, 0.8);
                    break;
            }
        }

        private bool TryAddChanceIconArt(DrawingGroup group, CardVisualKind visualKind, Rect bounds, byte shading)
        {
            if (visualKind < CardVisualKind.ChanceTravel)
            {
                return false;
            }

            switch (visualKind)
            {
                case CardVisualKind.ChanceTravel:
                case CardVisualKind.ChanceTravelBrown:
                case CardVisualKind.ChanceTravelLightBlue:
                case CardVisualKind.ChanceTravelMagenta:
                case CardVisualKind.ChanceTravelOrange:
                case CardVisualKind.ChanceTravelRed:
                case CardVisualKind.ChanceTravelYellow:
                case CardVisualKind.ChanceTravelGreen:
                case CardVisualKind.ChanceTravelDarkBlue:
                    AddChanceTravelIcon(group, bounds, GetChanceTravelBrush(visualKind, shading), shading);
                    return true;
                case CardVisualKind.ChanceTrainRide:
                    AddChanceTrainIcon(group, bounds, shading, showSpeed: false);
                    return true;
                case CardVisualKind.ChanceHighSpeedExpress:
                    AddChanceTrainIcon(group, bounds, shading, showSpeed: true);
                    return true;
                case CardVisualKind.ChanceFriedFusebox:
                    AddFuseboxIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceLeakyPipes:
                    AddPipeLeakIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceStartOver:
                    AddStartOverIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceSeaPeople:
                    AddWavePeopleIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceInterdimensionalPirates:
                    AddPirateIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceStarageWars:
                    AddAuctionBattleIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceArmageddon:
                    AddMeteorIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceJackpot:
                    AddCardFanIcon(group, bounds, shading, 3);
                    AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.58, bounds.Width * 0.42, bounds.Height * 0.22), CardIconGreen[shading], shading);
                    return true;
                case CardVisualKind.ChanceDamnation:
                    AddJailBarsIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceTardisDeployment:
                    AddTardisHouseIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceHappyBirthday:
                    AddGiftIcon(group, bounds, shading, includeMoney: true);
                    return true;
                case CardVisualKind.ChanceCrossDimensionalBank:
                case CardVisualKind.ChanceInterrealityCheck:
                case CardVisualKind.ChanceParallelPayment:
                    AddMoneyTransferIcon(group, bounds, shading, sendAway: true);
                    return true;
                case CardVisualKind.ChanceTransdimensionalAtm:
                case CardVisualKind.ChanceStrangeExchange:
                case CardVisualKind.ChanceTimelineTransfer:
                    AddMoneyTransferIcon(group, bounds, shading, sendAway: false);
                    return true;
                case CardVisualKind.ChanceUnearthedRelic:
                    AddTablet(group, new Rect(bounds.X, bounds.Y + bounds.Height * 0.06, bounds.Width * 0.62, bounds.Height * 0.82), CardIconGold[shading], shading);
                    AddSmallDie(group, new Rect(bounds.Right - bounds.Width * 0.34, bounds.Bottom - bounds.Height * 0.34, bounds.Width * 0.28, bounds.Height * 0.28), 5);
                    return true;
                case CardVisualKind.ChanceTimeLoop:
                    AddClock(group, bounds, CardIconCyan[shading], shading);
                    AddGlyphIcon(group, "↻", Inset(bounds, bounds.Width * 0.21, bounds.Height * 0.21), CardIconPurple[shading], LightningTypeface, 0.72, 1.5);
                    return true;
                case CardVisualKind.ChanceDeloreanRide:
                    AddCarTimeIcon(group, bounds, shading, future: true);
                    return true;
                case CardVisualKind.ChanceSpiceMelange:
                case CardVisualKind.ChanceWorldTear:
                    AddPortalShiftIcon(group, bounds, shading, up: true);
                    return true;
                case CardVisualKind.ChanceInterdimensionalRift:
                case CardVisualKind.ChanceMagicalWardrobe:
                    AddPortalShiftIcon(group, bounds, shading, up: false);
                    return true;
                case CardVisualKind.ChanceSacrificialOffering:
                    AddMiniCard(group, new Rect(bounds.X + bounds.Width * 0.14, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.40, bounds.Height * 0.58), CardWhite[2], shading);
                    AddFlame(group, new Rect(bounds.X + bounds.Width * 0.43, bounds.Y + bounds.Height * 0.34, bounds.Width * 0.43, bounds.Height * 0.55), CardIconRed[shading], CardIconGold[shading]);
                    return true;
                case CardVisualKind.ChanceDeployableBlackHole:
                    group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), new EllipseGeometry(bounds)));
                    AddPortalIcon(group, Inset(bounds, bounds.Width * 0.12, bounds.Height * 0.12), CardIconPurple[shading], CardIconSlate[shading]);
                    return true;
                case CardVisualKind.ChanceTimeDilation:
                    AddFreezeIcon(group, bounds, shading, allTimelines: false);
                    AddClock(group, Inset(bounds, bounds.Width * 0.18, bounds.Height * 0.18), CardIconGold[shading], shading);
                    return true;
                case CardVisualKind.ChanceBionicBreakthrough:
                    AddBionicFreezeIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChancePharaohsCurse:
                    AddPyramidIcon(group, bounds, shading);
                    AddGlyphIcon(group, "7", new Rect(bounds.Right - bounds.Width * 0.34, bounds.Y, bounds.Width * 0.28, bounds.Height * 0.30), CardIconCyan[shading], LogoTypeface, 0.75, 1.2);
                    return true;
                case CardVisualKind.ChanceLeapYear:
                    AddCalendarIcon(group, bounds, shading, "4");
                    return true;
                case CardVisualKind.ChanceDaylightSaving:
                    AddSunClockIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceMisfortune:
                    AddDiceMoneyIcon(group, bounds, shading, gain: false);
                    return true;
                case CardVisualKind.ChanceChaosTheory:
                    AddCardFanIcon(group, bounds, shading, 3);
                    AddGlyphIcon(group, "?", new Rect(bounds.X + bounds.Width * 0.32, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.36, bounds.Height * 0.40), ChanceAmberGlow[shading], LogoTypeface, 0.78, 1.2);
                    return true;
                case CardVisualKind.ChanceQuantumSwitcheroo:
                    AddTokenSwapIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceManufacturedAlibi:
                    AddJailPassIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceTrojanAttack:
                    AddTrojanIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceTerracottaArmy:
                    AddArmyIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceMartianPolitics:
                    AddMartianGiftIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceZenosParadox:
                    AddDiceMoveIcon(group, bounds, shading, diceCount: 1, forward: false);
                    return true;
                case CardVisualKind.ChanceOverdrive:
                    AddDiceMoveIcon(group, bounds, shading, diceCount: 4, forward: true);
                    return true;
                case CardVisualKind.ChancePoorCopper:
                    AddDiceMoveIcon(group, bounds, shading, diceCount: 3, forward: false);
                    AddSpear(group, new Rect(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.08, bounds.Width * 0.40, bounds.Height * 0.40), CardIconGold[shading]);
                    return true;
                case CardVisualKind.ChanceCivilAssetForfeiture:
                    AddMiniPropertyCard(group, Inset(bounds, bounds.Width * 0.22, bounds.Height * 0.12), StreetColors[(int)SpaceCategory.RedStreet][shading], shading);
                    AddSlash(group, bounds, CardIconRed[shading]);
                    return true;
                case CardVisualKind.ChanceIncomeTax:
                    AddMoneyBill(group, bounds, CardIconGreen[shading], shading);
                    AddGlyphIcon(group, "%", new Rect(bounds.X + bounds.Width * 0.30, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.40, bounds.Height * 0.40), CardIconRed[shading], LogoTypeface, 0.82, 1.2);
                    AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.72, bounds.Y + bounds.Height * 0.24), new Point(bounds.X + bounds.Width * 0.72, bounds.Y + bounds.Height * 0.78), CardIconRed[shading], bounds.Width * 0.06);
                    return true;
                case CardVisualKind.ChanceTheRedPill:
                    AddPillIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChancePocketSizedWormhole:
                    AddCardPortalIcon(group, bounds, shading, sendAway: true);
                    return true;
                case CardVisualKind.ChanceSilkyWay:
                    AddCardPortalIcon(group, bounds, shading, sendAway: false);
                    AddGlyphIcon(group, "✦", new Rect(bounds.Right - bounds.Width * 0.28, bounds.Y, bounds.Width * 0.22, bounds.Height * 0.22), CardIconGold[shading], LightningTypeface, 0.75, 0.0);
                    return true;
                case CardVisualKind.ChanceArtificialLife:
                    AddArtificialLifeIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceMulligan:
                    AddTimelineBranchIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceForetoldSplendor:
                    AddCrystalMoneyIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceOffSeason:
                case CardVisualKind.ChanceChronologicalBanishment:
                case CardVisualKind.ChanceSickDay:
                    AddTokenTimeIcon(group, bounds, shading, future: true);
                    return true;
                case CardVisualKind.ChanceTimeTurner:
                    AddTokenTimeIcon(group, bounds, shading, future: false);
                    return true;
                case CardVisualKind.ChanceFalloutEvacuation:
                    AddEvacuationIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChancePrecognition:
                    AddEyeJailIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceBlip:
                    AddAllTokensTimeIcon(group, bounds, shading, future: true);
                    return true;
                case CardVisualKind.ChancePropheticRedo:
                    AddAllTokensTimeIcon(group, bounds, shading, future: false);
                    return true;
                case CardVisualKind.ChanceScrambling:
                    AddAllTokensMoveIcon(group, bounds, shading, forward: true);
                    return true;
                case CardVisualKind.ChanceButterflyEffect:
                    AddAllTokensMoveIcon(group, bounds, shading, forward: false);
                    AddGlyphIcon(group, "✦", new Rect(bounds.X + bounds.Width * 0.08, bounds.Y + bounds.Height * 0.04, bounds.Width * 0.20, bounds.Height * 0.20), CardIconPink[shading], LightningTypeface, 0.8, 0.0);
                    return true;
                case CardVisualKind.ChanceMatrixManipulation:
                    AddCardFanIcon(group, bounds, shading, 3);
                    AddGlyphIcon(group, "×3", new Rect(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.55, bounds.Width * 0.44, bounds.Height * 0.24), CardIconPurple[shading], LogoTypeface, 0.70, 1.0);
                    return true;
                case CardVisualKind.ChanceThePresent:
                    AddGiftIcon(group, bounds, shading, includeMoney: true);
                    return true;
                case CardVisualKind.ChanceSpaceshipRepairs:
                    AddSpaceshipRepairIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceChancellor:
                    AddChairmanIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceRenovations:
                    AddHouseRepairIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceGordianKnot:
                    AddKnotMoneyIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceCryogenicTreatment:
                    AddCryogenicIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceSandsOfTime:
                    AddHourglassIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceTimeIsntMoney:
                    AddClockMoneyIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceDeedSuperposition:
                    AddDeedSuperpositionIcon(group, bounds, shading);
                    return true;
                case CardVisualKind.ChanceKilldozer:
                    AddKilldozerIcon(group, bounds, shading);
                    return true;
                default:
                    AddGlyphIcon(group, "?", bounds, GetChanceBrush(visualKind, shading), LogoTypeface, 0.8);
                    return true;
            }
        }

        private Brush GetChanceBrush(CardVisualKind visualKind, byte shading)
        {
            return visualKind switch
            {
                CardVisualKind.ChanceTravel
                    or CardVisualKind.ChanceStartOver
                    or CardVisualKind.ChanceOverdrive
                    or CardVisualKind.ChanceZenosParadox
                    or CardVisualKind.ChancePoorCopper
                    or CardVisualKind.ChanceScrambling
                    or CardVisualKind.ChanceButterflyEffect => CardIconBlue[shading],
                CardVisualKind.ChanceTrainRide
                    or CardVisualKind.ChanceHighSpeedExpress => CardIconSlate[shading],
                CardVisualKind.ChanceFriedFusebox
                    or CardVisualKind.ChanceBionicBreakthrough
                    or CardVisualKind.ChanceTimeDilation
                    or CardVisualKind.ChanceTimeIsntMoney => CardIconGold[shading],
                CardVisualKind.ChanceLeakyPipes
                    or CardVisualKind.ChanceSeaPeople
                    or CardVisualKind.ChanceCryogenicTreatment => CardIconCyan[shading],
                CardVisualKind.ChanceJackpot
                    or CardVisualKind.ChanceUnearthedRelic
                    or CardVisualKind.ChanceCrossDimensionalBank
                    or CardVisualKind.ChanceTransdimensionalAtm
                    or CardVisualKind.ChanceInterrealityCheck
                    or CardVisualKind.ChanceStrangeExchange
                    or CardVisualKind.ChanceParallelPayment
                    or CardVisualKind.ChanceTimelineTransfer
                    or CardVisualKind.ChanceForetoldSplendor
                    or CardVisualKind.ChanceTheRedPill => CardIconGreen[shading],
                CardVisualKind.ChanceDamnation
                    or CardVisualKind.ChanceMisfortune
                    or CardVisualKind.ChanceIncomeTax
                    or CardVisualKind.ChanceTrojanAttack
                    or CardVisualKind.ChanceKilldozer
                    or CardVisualKind.ChanceArmageddon => CardIconRed[shading],
                CardVisualKind.ChanceStarageWars
                    or CardVisualKind.ChanceDeedSuperposition
                    or CardVisualKind.ChanceSpiceMelange
                    or CardVisualKind.ChanceInterdimensionalRift
                    or CardVisualKind.ChanceWorldTear
                    or CardVisualKind.ChanceMagicalWardrobe
                    or CardVisualKind.ChanceQuantumSwitcheroo
                    or CardVisualKind.ChanceFalloutEvacuation
                    or CardVisualKind.ChanceMatrixManipulation => CardIconPurple[shading],
                CardVisualKind.ChanceHappyBirthday
                    or CardVisualKind.ChanceThePresent => CardIconPink[shading],
                _ => CardIconGold[shading]
            };
        }

        private Brush GetChanceTravelBrush(CardVisualKind visualKind, byte shading)
        {
            int streetIndex = visualKind switch
            {
                CardVisualKind.ChanceTravelBrown => (int)SpaceCategory.BrownStreet,
                CardVisualKind.ChanceTravelLightBlue => (int)SpaceCategory.LightBlueStreet,
                CardVisualKind.ChanceTravelMagenta => (int)SpaceCategory.MagentaStreet,
                CardVisualKind.ChanceTravelOrange => (int)SpaceCategory.OrangeStreet,
                CardVisualKind.ChanceTravelRed => (int)SpaceCategory.RedStreet,
                CardVisualKind.ChanceTravelYellow => (int)SpaceCategory.YellowStreet,
                CardVisualKind.ChanceTravelGreen => (int)SpaceCategory.GreenStreet,
                CardVisualKind.ChanceTravelDarkBlue => (int)SpaceCategory.DarkBlueStreet,
                _ => (int)SpaceCategory.RedStreet
            };

            return StreetColors[streetIndex][shading];
        }

        private void AddChanceTravelIcon(DrawingGroup group, Rect bounds, Brush streetBrush, byte shading)
        {
            Rect property = new(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.16, bounds.Width * 0.40, bounds.Height * 0.62);
            AddMiniPropertyCard(group, property, streetBrush, shading);
            AddSimpleArrow(
                group,
                new Point(bounds.X + bounds.Width * 0.13, bounds.Y + bounds.Height * 0.54),
                new Point(property.X - bounds.Width * 0.04, bounds.Y + bounds.Height * 0.54),
                CardIconBlue[shading],
                bounds.Width * 0.08);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.24, bounds.Y + bounds.Height * 0.32), bounds.Width * 0.08, CardIconGold[shading]);
        }

        private void AddChanceTrainIcon(DrawingGroup group, Rect bounds, byte shading, bool showSpeed)
        {
            AddSpaceIconBrushIcon(group, bounds, SpaceCategory.Railroad, shading);

            if (showSpeed)
            {
                AddSpeedLines(group, new Rect(bounds.X - bounds.Width * 0.04, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.48, bounds.Height * 0.42), CardIconGold[shading]);
            }
        }

        private void AddFuseboxIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect box = Inset(bounds, bounds.Width * 0.22, bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), new RectangleGeometry(box, box.Width * 0.08, box.Width * 0.08)));
            AddGlyphIcon(group, "🗲", Inset(box, box.Width * 0.18, box.Height * 0.16), PowerGoldGlow[shading], LightningTypeface, 0.82, 1.4, -10.0);
            AddSlash(group, bounds, CardIconRed[shading]);
        }

        private void AddPipeLeakIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Pen pipePen = CreateIconPen(bounds.Width * 0.12, CardIconSlate[shading]);
            group.Children.Add(new GeometryDrawing(null, pipePen, new LineGeometry(
                new Point(bounds.X + bounds.Width * 0.20, bounds.Y + bounds.Height * 0.30),
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.30))));
            group.Children.Add(new GeometryDrawing(null, pipePen, new LineGeometry(
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.30),
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.55))));
            AddGlyphIcon(group, "🌢", new Rect(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.50, bounds.Width * 0.34, bounds.Height * 0.38), WaterBlueGlow[shading], WaterTypeface, 0.78, 1.3, 0.0, 0.9, 1.25);
        }

        private void AddStartOverIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddSpaceIconBrushIcon(group, bounds, SpaceCategory.Go, shading);
            AddGlyphIcon(group, "↺", new Rect(bounds.X + bounds.Width * 0.08, bounds.Y + bounds.Height * 0.08, bounds.Width * 0.24, bounds.Height * 0.24), CardIconCyan[shading], LightningTypeface, 0.74, 1.0);
        }

        private void AddWavePeopleIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Pen wavePen = CreateIconPen(bounds.Width * 0.055, WaterBlue[shading]);
            for (int i = 0; i < 2; ++i)
            {
                double y = bounds.Y + bounds.Height * (0.60 + 0.12 * i);
                StreamGeometry wave = new();
                using (StreamGeometryContext context = wave.Open())
                {
                    context.BeginFigure(new Point(bounds.X + bounds.Width * 0.12, y), false, false);
                    context.BezierTo(
                        new Point(bounds.X + bounds.Width * 0.28, y - bounds.Height * 0.10),
                        new Point(bounds.X + bounds.Width * 0.42, y + bounds.Height * 0.10),
                        new Point(bounds.X + bounds.Width * 0.58, y),
                        true,
                        false);
                    context.BezierTo(
                        new Point(bounds.X + bounds.Width * 0.72, y - bounds.Height * 0.10),
                        new Point(bounds.X + bounds.Width * 0.84, y + bounds.Height * 0.10),
                        new Point(bounds.X + bounds.Width * 0.94, y),
                        true,
                        false);
                }

                wave.Freeze();
                group.Children.Add(new GeometryDrawing(null, wavePen, wave));
            }

            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.36, bounds.Y + bounds.Height * 0.32), bounds.Width * 0.09, CardIconCyan[shading]);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.28), bounds.Width * 0.09, CardIconCyan[shading]);
        }

        private void AddPirateIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddPortalIcon(group, new Rect(bounds.X + bounds.Width * 0.05, bounds.Y + bounds.Height * 0.16, bounds.Width * 0.38, bounds.Height * 0.38), CardIconPurple[shading], CardIconCyan[shading]);
            AddGlyphIcon(group, "☠", new Rect(bounds.X + bounds.Width * 0.36, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.48, bounds.Height * 0.48), CardIconSlate[shading], LightningTypeface, 0.78, 1.2);
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.66, bounds.Width * 0.38, bounds.Height * 0.18), CardIconGreen[shading], shading);
        }

        private void AddAuctionBattleIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddMiniPropertyCard(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.34, bounds.Height * 0.48), StreetColors[(int)SpaceCategory.OrangeStreet][shading], shading);
            AddGavelIcon(group, new Rect(bounds.X + bounds.Width * 0.46, bounds.Y + bounds.Height * 0.22, bounds.Width * 0.40, bounds.Height * 0.46), shading);
            AddGlyphIcon(group, "✦", new Rect(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.02, bounds.Width * 0.22, bounds.Height * 0.22), CardIconPurple[shading], LightningTypeface, 0.75, 0.0);
        }

        private void AddMeteorIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.15, bounds.Y + bounds.Height * 0.18), new Point(bounds.X + bounds.Width * 0.66, bounds.Y + bounds.Height * 0.66), CardIconRed[shading], bounds.Width * 0.10);
            AddFlame(group, new Rect(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.46, bounds.Width * 0.40, bounds.Height * 0.40), CardIconRed[shading], CardIconGold[shading]);
        }

        private void AddTardisHouseIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect box = new(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.16, bounds.Width * 0.34, bounds.Height * 0.58);
            group.Children.Add(new GeometryDrawing(CardIconBlue[shading], CreateIconPen(2.0), new RectangleGeometry(box, box.Width * 0.05, box.Width * 0.05)));
            group.Children.Add(new GeometryDrawing(CardIconCyan[shading], null, new RectangleGeometry(new Rect(box.X + box.Width * 0.18, box.Y + box.Height * 0.16, box.Width * 0.24, box.Height * 0.22))));
            group.Children.Add(new GeometryDrawing(CardIconCyan[shading], null, new RectangleGeometry(new Rect(box.X + box.Width * 0.58, box.Y + box.Height * 0.16, box.Width * 0.24, box.Height * 0.22))));
            AddHouseIcon(group, new Rect(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.42, bounds.Width * 0.34, bounds.Height * 0.34), shading);
        }

        private void AddGiftIcon(DrawingGroup group, Rect bounds, byte shading, bool includeMoney)
        {
            Rect gift = new(bounds.X + bounds.Width * 0.20, bounds.Y + bounds.Height * 0.30, bounds.Width * 0.52, bounds.Height * 0.44);
            group.Children.Add(new GeometryDrawing(CardIconPink[shading], CreateIconPen(2.0), new RectangleGeometry(gift, gift.Width * 0.08, gift.Width * 0.08)));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], null, new RectangleGeometry(new Rect(gift.X + gift.Width * 0.44, gift.Y, gift.Width * 0.12, gift.Height))));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], null, new RectangleGeometry(new Rect(gift.X, gift.Y + gift.Height * 0.36, gift.Width, gift.Height * 0.13))));
            if (includeMoney)
            {
                AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.55, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.32, bounds.Height * 0.20), CardIconGreen[shading], shading);
            }
        }

        private void AddMoneyTransferIcon(DrawingGroup group, Rect bounds, byte shading, bool sendAway)
        {
            Rect bill = new(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.36, bounds.Width * 0.34, bounds.Height * 0.22);
            Rect portal = new(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.25, bounds.Width * 0.30, bounds.Height * 0.44);
            if (!sendAway)
            {
                (bill, portal) = (portal, bill);
            }

            AddMoneyBill(group, bill, CardIconGreen[shading], shading);
            AddPortalIcon(group, portal, CardIconPurple[shading], CardIconCyan[shading]);
            AddSimpleArrow(group, sendAway ? new Point(bill.Right, bill.Y + bill.Height / 2.0) : new Point(portal.Right, portal.Y + portal.Height / 2.0),
                sendAway ? new Point(portal.X, portal.Y + portal.Height / 2.0) : new Point(bill.X, bill.Y + bill.Height / 2.0),
                CardIconGold[shading],
                bounds.Width * 0.055);
        }

        private void AddPortalShiftIcon(DrawingGroup group, Rect bounds, byte shading, bool up)
        {
            AddPortalIcon(group, Inset(bounds, bounds.Width * 0.16, bounds.Height * 0.16), CardIconPurple[shading], CardIconCyan[shading]);
            double x = bounds.Right - bounds.Width * 0.18;
            AddSimpleArrow(
                group,
                new Point(x, bounds.Y + bounds.Height * (up ? 0.72 : 0.28)),
                new Point(x, bounds.Y + bounds.Height * (up ? 0.28 : 0.72)),
                CardIconGold[shading],
                bounds.Width * 0.06);
        }

        private void AddFreezeIcon(DrawingGroup group, Rect bounds, byte shading, bool allTimelines)
        {
            AddGlyphIcon(group, "❄", bounds, CardIconCyan[shading], LightningTypeface, 0.82, 1.4);
            if (allTimelines)
            {
                AddTimelineStackIcon(group, new Rect(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.58, bounds.Width * 0.28, bounds.Height * 0.20), shading);
            }
        }

        private void AddBionicFreezeIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddGlyphIcon(group, "🗲", new Rect(bounds.X + bounds.Width * 0.10, bounds.Y + bounds.Height * 0.10, bounds.Width * 0.36, bounds.Height * 0.50), CardIconGold[shading], LightningTypeface, 0.78, 1.2, -10.0);
            AddFreezeIcon(group, new Rect(bounds.X + bounds.Width * 0.36, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.54, bounds.Height * 0.54), shading, allTimelines: true);
        }

        private void AddDiceMoneyIcon(DrawingGroup group, Rect bounds, byte shading, bool gain)
        {
            AddSmallDie(group, new Rect(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.30, bounds.Height * 0.30), 5);
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.48, bounds.Width * 0.38, bounds.Height * 0.22), CardIconGreen[shading], shading);
            AddSimpleArrow(group,
                new Point(bounds.X + bounds.Width * 0.72, bounds.Y + bounds.Height * (gain ? 0.72 : 0.25)),
                new Point(bounds.X + bounds.Width * 0.72, bounds.Y + bounds.Height * (gain ? 0.25 : 0.72)),
                gain ? CardIconGreen[shading] : CardIconRed[shading],
                bounds.Width * 0.055);
        }

        private void AddTokenSwapIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Point left = new(bounds.X + bounds.Width * 0.28, bounds.Y + bounds.Height * 0.46);
            Point right = new(bounds.X + bounds.Width * 0.72, bounds.Y + bounds.Height * 0.46);
            AddSmallToken(group, left, bounds.Width * 0.10, CardIconBlue[shading]);
            AddSmallToken(group, right, bounds.Width * 0.10, CardIconPink[shading]);
            AddSimpleArrow(group, new Point(left.X + bounds.Width * 0.12, left.Y - bounds.Height * 0.12), new Point(right.X - bounds.Width * 0.12, right.Y - bounds.Height * 0.12), CardIconPurple[shading], bounds.Width * 0.045);
            AddSimpleArrow(group, new Point(right.X - bounds.Width * 0.12, right.Y + bounds.Height * 0.12), new Point(left.X + bounds.Width * 0.12, left.Y + bounds.Height * 0.12), CardIconPurple[shading], bounds.Width * 0.045);
        }

        private void AddJailPassIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddMiniCard(group, Inset(bounds, bounds.Width * 0.24, bounds.Height * 0.16), CardWhite[2], shading);
            AddJailBarsIcon(group, new Rect(bounds.X + bounds.Width * 0.30, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.40, bounds.Height * 0.40), shading);
            AddGlyphIcon(group, "✓", new Rect(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.54, bounds.Width * 0.26, bounds.Height * 0.24), CardIconGreen[shading], LogoTypeface, 0.72, 1.0);
        }

        private void AddTrojanIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddGlyphIcon(group, "♞", new Rect(bounds.X + bounds.Width * 0.10, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.56, bounds.Height * 0.64), CardIconSlate[shading], LightningTypeface, 0.88, 1.4);
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.60, bounds.Y + bounds.Height * 0.40), new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.40), CardIconRed[shading], bounds.Width * 0.055);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.78, bounds.Y + bounds.Height * 0.66), bounds.Width * 0.08, CardIconRed[shading]);
        }

        private void AddArmyIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            for (int row = 0; row < 2; ++row)
            {
                for (int column = 0; column < 3; ++column)
                {
                    AddSmallToken(
                        group,
                        new Point(bounds.X + bounds.Width * (0.28 + 0.22 * column), bounds.Y + bounds.Height * (0.36 + 0.24 * row)),
                        bounds.Width * 0.07,
                        CardIconGold[shading]);
                }
            }
        }

        private void AddMartianGiftIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddUfo(group, new Rect(bounds.X + bounds.Width * 0.05, bounds.Y + bounds.Height * 0.10, bounds.Width * 0.50, bounds.Height * 0.54), shading);
            AddGiftIcon(group, new Rect(bounds.X + bounds.Width * 0.45, bounds.Y + bounds.Height * 0.38, bounds.Width * 0.48, bounds.Height * 0.48), shading, includeMoney: false);
        }

        private void AddDiceMoveIcon(DrawingGroup group, Rect bounds, byte shading, int diceCount, bool forward)
        {
            int visibleDice = Math.Min(3, diceCount);
            double dieSize = bounds.Width * 0.20;
            for (int i = 0; i < visibleDice; ++i)
            {
                AddSmallDie(group, new Rect(bounds.X + bounds.Width * (0.16 + 0.12 * i), bounds.Y + bounds.Height * (0.24 + 0.08 * i), dieSize, dieSize), Math.Min(6, i + 1));
            }

            if (diceCount > 3)
            {
                AddGlyphIcon(group, "4", new Rect(bounds.X + bounds.Width * 0.43, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.22, bounds.Height * 0.22), CardIconBlue[shading], LogoTypeface, 0.72, 1.0);
            }

            AddSimpleArrow(
                group,
                new Point(bounds.X + bounds.Width * (forward ? 0.22 : 0.78), bounds.Y + bounds.Height * 0.70),
                new Point(bounds.X + bounds.Width * (forward ? 0.82 : 0.18), bounds.Y + bounds.Height * 0.70),
                CardIconBlue[shading],
                bounds.Width * 0.07);
        }

        private void AddPyramidIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            StreamGeometry pyramid = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.76),
                new Point(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.18),
                new Point(bounds.X + bounds.Width * 0.82, bounds.Y + bounds.Height * 0.76));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], CreateIconPen(2.0), pyramid));
            group.Children.Add(new GeometryDrawing(null, CreateIconPen(1.4), new LineGeometry(new Point(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.18), new Point(bounds.X + bounds.Width * 0.60, bounds.Y + bounds.Height * 0.76))));
        }

        private void AddCalendarIcon(DrawingGroup group, Rect bounds, byte shading, string value)
        {
            Rect calendar = Inset(bounds, bounds.Width * 0.22, bounds.Height * 0.16);
            group.Children.Add(new GeometryDrawing(CardWhite[2], CreateIconPen(2.0), new RectangleGeometry(calendar, calendar.Width * 0.08, calendar.Width * 0.08)));
            group.Children.Add(new GeometryDrawing(CardIconRed[shading], null, new RectangleGeometry(new Rect(calendar.X, calendar.Y, calendar.Width, calendar.Height * 0.24), calendar.Width * 0.08, calendar.Width * 0.08)));
            AddGlyphIcon(group, value, new Rect(calendar.X + calendar.Width * 0.24, calendar.Y + calendar.Height * 0.32, calendar.Width * 0.52, calendar.Height * 0.44), BorderBlack, LogoTypeface, 0.92, 0.0);
        }

        private void AddSunClockIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddGlyphIcon(group, "☀", new Rect(bounds.X + bounds.Width * 0.08, bounds.Y + bounds.Height * 0.10, bounds.Width * 0.38, bounds.Height * 0.38), CardIconGold[shading], LightningTypeface, 0.86, 1.0);
            AddClock(group, new Rect(bounds.X + bounds.Width * 0.36, bounds.Y + bounds.Height * 0.32, bounds.Width * 0.50, bounds.Height * 0.50), CardIconCyan[shading], shading);
        }

        private void AddPillIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect pill = new(bounds.X + bounds.Width * 0.20, bounds.Y + bounds.Height * 0.38, bounds.Width * 0.60, bounds.Height * 0.24);
            Geometry geometry = new RectangleGeometry(pill, pill.Height / 2.0, pill.Height / 2.0)
            {
                Transform = new RotateTransform(-20.0, bounds.X + bounds.Width / 2.0, bounds.Y + bounds.Height / 2.0)
            };
            group.Children.Add(new GeometryDrawing(CardIconRed[shading], CreateIconPen(2.0), geometry));
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.68, bounds.Y + bounds.Height * 0.66), new Point(bounds.X + bounds.Width * 0.68, bounds.Y + bounds.Height * 0.28), CardIconGreen[shading], bounds.Width * 0.055);
        }

        private void AddCardPortalIcon(DrawingGroup group, Rect bounds, byte shading, bool sendAway)
        {
            Rect card = new(bounds.X + bounds.Width * 0.16, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.32, bounds.Height * 0.48);
            Rect portal = new(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.28, bounds.Width * 0.28, bounds.Height * 0.40);
            if (!sendAway)
            {
                (card, portal) = (portal, card);
            }

            AddMiniCard(group, card, CardWhite[2], shading);
            AddPortalIcon(group, portal, CardIconPurple[shading], CardIconCyan[shading]);
            AddSimpleArrow(group, new Point(sendAway ? card.Right : portal.Right, bounds.Y + bounds.Height * 0.50), new Point(sendAway ? portal.X : card.X, bounds.Y + bounds.Height * 0.50), CardIconGold[shading], bounds.Width * 0.05);
        }

        private void AddArtificialLifeIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddVat(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.46, bounds.Height * 0.62), shading);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.68, bounds.Y + bounds.Height * 0.54), bounds.Width * 0.12, CardIconGreen[shading]);
            AddGlyphIcon(group, "+", new Rect(bounds.X + bounds.Width * 0.54, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.24, bounds.Height * 0.24), CardIconGreen[shading], LogoTypeface, 0.8, 1.0);
        }

        private void AddTimelineBranchIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Pen pen = CreateIconPen(bounds.Width * 0.055, CardIconBlue[shading]);
            Point start = new(bounds.X + bounds.Width * 0.16, bounds.Y + bounds.Height * 0.68);
            Point fork = new(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.68);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(start, fork)));
            AddSimpleArrow(group, fork, new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.40), CardIconBlue[shading], bounds.Width * 0.055);
            AddSimpleArrow(group, fork, new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.78), CardIconPurple[shading], bounds.Width * 0.055);
        }

        private void AddCrystalMoneyIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            StreamGeometry crystal = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.28, bounds.Y + bounds.Height * 0.22),
                new Point(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.10),
                new Point(bounds.X + bounds.Width * 0.78, bounds.Y + bounds.Height * 0.38),
                new Point(bounds.X + bounds.Width * 0.48, bounds.Y + bounds.Height * 0.74),
                new Point(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.42));
            group.Children.Add(new GeometryDrawing(CardIconCyan[shading], CreateIconPen(2.0), crystal));
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.60, bounds.Width * 0.34, bounds.Height * 0.20), CardIconGreen[shading], shading);
        }

        private void AddCarTimeIcon(DrawingGroup group, Rect bounds, byte shading, bool future)
        {
            AddGlyphIcon(group, "▰", new Rect(bounds.X + bounds.Width * 0.22, bounds.Y + bounds.Height * 0.40, bounds.Width * 0.42, bounds.Height * 0.24), CardIconSlate[shading], LogoTypeface, 1.0, 1.4);
            AddWheel(group, new Point(bounds.X + bounds.Width * 0.32, bounds.Y + bounds.Height * 0.66), bounds.Width * 0.06, shading);
            AddWheel(group, new Point(bounds.X + bounds.Width * 0.56, bounds.Y + bounds.Height * 0.66), bounds.Width * 0.06, shading);
            AddTimeArrowGlyph(group, bounds, shading, future);
        }

        private void AddTokenTimeIcon(DrawingGroup group, Rect bounds, byte shading, bool future)
        {
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.30, bounds.Y + bounds.Height * 0.55), bounds.Width * 0.12, CardIconPink[shading]);
            AddTimeArrowGlyph(group, bounds, shading, future);
        }

        private void AddAllTokensTimeIcon(DrawingGroup group, Rect bounds, byte shading, bool future)
        {
            AddTokenCluster(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.32, bounds.Width * 0.42, bounds.Height * 0.40), shading);
            AddTimeArrowGlyph(group, bounds, shading, future);
        }

        private void AddAllTokensMoveIcon(DrawingGroup group, Rect bounds, byte shading, bool forward)
        {
            AddTokenCluster(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.28, bounds.Width * 0.42, bounds.Height * 0.42), shading);
            AddSmallDie(group, new Rect(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.22, bounds.Height * 0.22), 1);
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * (forward ? 0.28 : 0.80), bounds.Y + bounds.Height * 0.74), new Point(bounds.X + bounds.Width * (forward ? 0.82 : 0.26), bounds.Y + bounds.Height * 0.74), CardIconBlue[shading], bounds.Width * 0.055);
        }

        private void AddEvacuationIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddTokenCluster(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.38, bounds.Width * 0.34, bounds.Height * 0.34), shading);
            AddPortalIcon(group, new Rect(bounds.X + bounds.Width * 0.60, bounds.Y + bounds.Height * 0.28, bounds.Width * 0.30, bounds.Height * 0.44), CardIconPurple[shading], CardIconCyan[shading]);
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.55), new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.55), CardIconGold[shading], bounds.Width * 0.05);
        }

        private void AddEyeJailIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            StreamGeometry eye = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.14, bounds.Y + bounds.Height * 0.34),
                new Point(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.18),
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.34),
                new Point(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.50));
            group.Children.Add(new GeometryDrawing(CardWhite[2], CreateIconPen(2.0, CardIconCyan[shading]), eye));
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.34), bounds.Width * 0.055, CardIconPurple[shading]);
            AddJailBarsIcon(group, new Rect(bounds.X + bounds.Width * 0.48, bounds.Y + bounds.Height * 0.42, bounds.Width * 0.38, bounds.Height * 0.38), shading);
        }

        private void AddSpaceshipRepairIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddRocketIcon(group, new Rect(bounds.X + bounds.Width * 0.16, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.42, bounds.Height * 0.42), shading);
            AddGlyphIcon(group, "🗲", new Rect(bounds.X + bounds.Width * 0.54, bounds.Y + bounds.Height * 0.14, bounds.Width * 0.30, bounds.Height * 0.34), PowerGoldGlow[shading], LightningTypeface, 0.80, 1.2, -10.0);
            AddSmallDie(group, new Rect(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.58, bounds.Width * 0.22, bounds.Height * 0.22), 3);
        }

        private void AddChairmanIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.28, bounds.Y + bounds.Height * 0.36), bounds.Width * 0.09, CardIconBlue[shading]);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.48, bounds.Y + bounds.Height * 0.36), bounds.Width * 0.09, CardIconGreen[shading]);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.68, bounds.Y + bounds.Height * 0.36), bounds.Width * 0.09, CardIconPink[shading]);
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.28, bounds.Y + bounds.Height * 0.62, bounds.Width * 0.44, bounds.Height * 0.20), CardIconGreen[shading], shading);
            AddSimpleArrow(group, new Point(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.58), new Point(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.42), CardIconRed[shading], bounds.Width * 0.045);
        }

        private void AddHouseRepairIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddHouseIcon(group, new Rect(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.32, bounds.Width * 0.36, bounds.Height * 0.34), shading);
            AddGlyphIcon(group, "⚒", new Rect(bounds.X + bounds.Width * 0.48, bounds.Y + bounds.Height * 0.26, bounds.Width * 0.36, bounds.Height * 0.40), CardIconSlate[shading], LightningTypeface, 0.78, 1.2);
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.66, bounds.Width * 0.34, bounds.Height * 0.18), CardIconGreen[shading], shading);
        }

        private void AddKnotMoneyIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Pen knotPen = CreateIconPen(bounds.Width * 0.065, CardIconGold[shading]);
            group.Children.Add(new GeometryDrawing(null, knotPen, CreateBezierGeometry(
                new Point(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.48),
                new Point(bounds.X + bounds.Width * 0.40, bounds.Y + bounds.Height * 0.16),
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.78),
                new Point(bounds.X + bounds.Width * 0.82, bounds.Y + bounds.Height * 0.44))));
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.60, bounds.Width * 0.34, bounds.Height * 0.20), CardIconGreen[shading], shading);
        }

        private void AddCryogenicIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddCapsule(group, new Rect(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.28, bounds.Width * 0.52, bounds.Height * 0.44), CardIconCyan[shading], CardIconBlue[shading]);
            AddTimeArrowGlyph(group, bounds, shading, future: true);
        }

        private void AddHourglassIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddGlyphIcon(group, "⌛", bounds, CardIconGold[shading], LightningTypeface, 0.82, 1.4);
        }

        private void AddClockMoneyIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddClock(group, new Rect(bounds.X + bounds.Width * 0.10, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.44, bounds.Height * 0.44), CardIconCyan[shading], shading);
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.46, bounds.Y + bounds.Height * 0.50, bounds.Width * 0.36, bounds.Height * 0.22), CardIconGreen[shading], shading);
            AddFreezeIcon(group, new Rect(bounds.X + bounds.Width * 0.54, bounds.Y + bounds.Height * 0.10, bounds.Width * 0.30, bounds.Height * 0.30), shading, allTimelines: false);
        }

        private void AddKilldozerIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect body = new(bounds.X + bounds.Width * 0.20, bounds.Y + bounds.Height * 0.48, bounds.Width * 0.44, bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], CreateIconPen(2.0), new RectangleGeometry(body, body.Height * 0.12, body.Height * 0.12)));
            StreamGeometry blade = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(body.Right, body.Y),
                new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.38),
                new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.72),
                new Point(body.Right, body.Bottom));
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), blade));
            AddWheel(group, new Point(body.X + body.Width * 0.20, body.Bottom + bounds.Height * 0.08), bounds.Width * 0.07, shading);
            AddWheel(group, new Point(body.X + body.Width * 0.72, body.Bottom + bounds.Height * 0.08), bounds.Width * 0.07, shading);
            AddHouseIcon(group, new Rect(bounds.X + bounds.Width * 0.14, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.24, bounds.Height * 0.22), shading);
            AddSlash(group, new Rect(bounds.X + bounds.Width * 0.10, bounds.Y + bounds.Height * 0.12, bounds.Width * 0.34, bounds.Height * 0.34), CardIconRed[shading]);
        }

        private void AddMiniPropertyCard(DrawingGroup group, Rect rect, Brush topBrush, byte shading)
        {
            double radius = Math.Min(rect.Width, rect.Height) * 0.10;
            group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(rect, radius, radius)));
            Rect inner = Inset(rect, rect.Width * 0.05, rect.Width * 0.05);
            group.Children.Add(new GeometryDrawing(CardWhite[2], null, new RectangleGeometry(inner, Math.Max(0.0, radius - rect.Width * 0.05), Math.Max(0.0, radius - rect.Width * 0.05))));
            Rect header = new(inner.X, inner.Y, inner.Width, inner.Height * 0.32);
            group.Children.Add(new GeometryDrawing(topBrush, null, new RectangleGeometry(header, radius * 0.55, radius * 0.55)));
            group.Children.Add(new GeometryDrawing(null, CreateIconPen(1.2), new LineGeometry(new Point(inner.X, header.Bottom), new Point(inner.Right, header.Bottom))));
        }

        private void AddDeedSuperpositionIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect leftCard = new(bounds.X + bounds.Width * 0.10, bounds.Y + bounds.Height * 0.22, bounds.Width * 0.32, bounds.Height * 0.52);
            Rect rightCard = new(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.22, bounds.Width * 0.32, bounds.Height * 0.52);
            AddPortalIcon(group, new Rect(bounds.X + bounds.Width * 0.31, bounds.Y + bounds.Height * 0.18, bounds.Width * 0.38, bounds.Height * 0.62), CardIconPurple[shading], CardIconSlate[shading]);
            AddMiniPropertyCard(group, leftCard, StreetColors[(int)SpaceCategory.YellowStreet][shading], shading);
            AddMiniPropertyCard(group, rightCard, StreetColors[(int)SpaceCategory.DarkBlueStreet][shading], shading);
            AddSimpleArrow(group, new Point(leftCard.Right + bounds.Width * 0.02, bounds.Y + bounds.Height * 0.38), new Point(rightCard.X - bounds.Width * 0.02, bounds.Y + bounds.Height * 0.38), CardIconGold[shading], bounds.Width * 0.035);
            AddSimpleArrow(group, new Point(rightCard.X - bounds.Width * 0.02, bounds.Y + bounds.Height * 0.60), new Point(leftCard.Right + bounds.Width * 0.02, bounds.Y + bounds.Height * 0.60), CardIconCyan[shading], bounds.Width * 0.035);
        }

        private void AddMiniCard(DrawingGroup group, Rect rect, Brush fill, byte shading)
        {
            double radius = Math.Min(rect.Width, rect.Height) * 0.10;
            group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(rect, radius, radius)));
            group.Children.Add(new GeometryDrawing(fill, null, new RectangleGeometry(Inset(rect, rect.Width * 0.05, rect.Width * 0.05), radius * 0.65, radius * 0.65)));
        }

        private void AddCardFanIcon(DrawingGroup group, Rect bounds, byte shading, int visibleCards)
        {
            int count = Math.Clamp(visibleCards, 1, 3);
            for (int i = 0; i < count; ++i)
            {
                Rect card = new(bounds.X + bounds.Width * (0.20 + i * 0.14), bounds.Y + bounds.Height * (0.26 - i * 0.03), bounds.Width * 0.30, bounds.Height * 0.48);
                AddMiniCard(group, card, CardWhite[2], shading);
            }
        }

        private void AddSmallDie(DrawingGroup group, Rect rect, int face)
        {
            group.Children.Add(GameVisualDrawingHelpers.CreateDieDrawing(face, rect, CardWhite[2], BorderBlack, BorderBlack));
        }

        private void AddSmallToken(DrawingGroup group, Point center, double radius, Brush fill)
        {
            group.Children.Add(new GeometryDrawing(fill, CreateIconPen(1.4), new EllipseGeometry(center, radius, radius)));
        }

        private void AddTokenCluster(DrawingGroup group, Rect bounds, byte shading)
        {
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.30, bounds.Y + bounds.Height * 0.32), bounds.Width * 0.16, CardIconBlue[shading]);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.44), bounds.Width * 0.16, CardIconGreen[shading]);
            AddSmallToken(group, new Point(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.72), bounds.Width * 0.16, CardIconPink[shading]);
        }

        private void AddJailBarsIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect frame = Inset(bounds, bounds.Width * 0.20, bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(JailFrameOrange[shading], CreateIconPen(2.0), new RectangleGeometry(frame, frame.Width * 0.18, frame.Width * 0.18)));
            double barWidth = frame.Width * 0.10;
            for (int i = 0; i < 3; ++i)
            {
                double x = frame.X + frame.Width * (0.25 + i * 0.22);
                group.Children.Add(new GeometryDrawing(JailBarCream[shading], CreateIconPen(1.0), new RectangleGeometry(new Rect(x, frame.Y + frame.Height * 0.12, barWidth, frame.Height * 0.76))));
            }
        }

        private void AddHouseIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            StreamGeometry roof = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.12, bounds.Y + bounds.Height * 0.46),
                new Point(bounds.X + bounds.Width * 0.50, bounds.Y + bounds.Height * 0.12),
                new Point(bounds.X + bounds.Width * 0.88, bounds.Y + bounds.Height * 0.46));
            group.Children.Add(new GeometryDrawing(HouseGreen[shading], CreateIconPen(1.4), roof));
            group.Children.Add(new GeometryDrawing(HouseGreen[shading], CreateIconPen(1.4), new RectangleGeometry(new Rect(bounds.X + bounds.Width * 0.22, bounds.Y + bounds.Height * 0.44, bounds.Width * 0.56, bounds.Height * 0.40))));
        }

        private void AddRocketIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            AddSpaceIconBrushIcon(group, bounds, SpaceCategory.Go, shading);
        }

        private void AddSpaceIconBrushIcon(DrawingGroup group, Rect bounds, SpaceCategory category, byte shading)
        {
            Brush brush = _spaceBrushFactory.DrawSpaceIcon(category, shading, CardWhite[2]);
            group.Children.Add(new GeometryDrawing(brush, null, new RectangleGeometry(bounds)));
        }

        private void AddGavelIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect head = new(bounds.X + bounds.Width * 0.28, bounds.Y + bounds.Height * 0.20, bounds.Width * 0.34, bounds.Height * 0.16);
            Geometry headGeometry = new RectangleGeometry(head, head.Height * 0.15, head.Height * 0.15)
            {
                Transform = new RotateTransform(-24.0, bounds.X + bounds.Width / 2.0, bounds.Y + bounds.Height / 2.0)
            };
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], CreateIconPen(1.5), headGeometry));
            Pen handle = CreateIconPen(bounds.Width * 0.06, CardIconSlate[shading]);
            group.Children.Add(new GeometryDrawing(null, handle, new LineGeometry(new Point(bounds.X + bounds.Width * 0.42, bounds.Y + bounds.Height * 0.36), new Point(bounds.X + bounds.Width * 0.76, bounds.Y + bounds.Height * 0.72))));
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(1.2), new RectangleGeometry(new Rect(bounds.X + bounds.Width * 0.22, bounds.Y + bounds.Height * 0.70, bounds.Width * 0.56, bounds.Height * 0.08), bounds.Width * 0.02, bounds.Width * 0.02)));
        }

        private void AddTimelineStackIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            for (int i = 0; i < 3; ++i)
            {
                double y = bounds.Y + i * bounds.Height * 0.28;
                AddSimpleArrow(group, new Point(bounds.X, y), new Point(bounds.Right, y), CardIconBlue[shading], bounds.Height * 0.16);
            }
        }

        private void AddTimeArrowGlyph(DrawingGroup group, Rect bounds, byte shading, bool future)
        {
            AddClock(group, new Rect(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.16, bounds.Width * 0.34, bounds.Height * 0.34), CardIconCyan[shading], shading);
            AddSimpleArrow(
                group,
                new Point(bounds.X + bounds.Width * (future ? 0.38 : 0.82), bounds.Y + bounds.Height * 0.76),
                new Point(bounds.X + bounds.Width * (future ? 0.84 : 0.36), bounds.Y + bounds.Height * 0.76),
                CardIconGold[shading],
                bounds.Width * 0.055);
        }

        private void AddSlash(DrawingGroup group, Rect bounds, Brush brush)
        {
            group.Children.Add(new GeometryDrawing(null, CreateIconPen(Math.Max(2.0, bounds.Width * 0.075), brush), new LineGeometry(
                new Point(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.82),
                new Point(bounds.X + bounds.Width * 0.82, bounds.Y + bounds.Height * 0.18))));
        }

        private void AddSimpleArrow(DrawingGroup group, Point start, Point end, Brush brush, double thickness)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length < 0.001)
            {
                return;
            }

            double ux = dx / length;
            double uy = dy / length;
            double headLength = Math.Max(thickness * 2.4, length * 0.18);
            double baseX = end.X - ux * headLength;
            double baseY = end.Y - uy * headLength;
            group.Children.Add(new GeometryDrawing(null, CreateIconPen(thickness, brush), new LineGeometry(start, new Point(baseX, baseY))));

            double wing = headLength * 0.62;
            StreamGeometry head = GameVisualDrawingHelpers.CreateClosedGeometry(
                end,
                new Point(baseX - uy * wing, baseY + ux * wing),
                new Point(baseX + uy * wing, baseY - ux * wing));
            group.Children.Add(new GeometryDrawing(brush, null, head));
        }

        private static StreamGeometry CreateBezierGeometry(Point start, Point p1, Point p2, Point end)
        {
            StreamGeometry geometry = new();
            using (StreamGeometryContext context = geometry.Open())
            {
                context.BeginFigure(start, false, false);
                context.BezierTo(p1, p2, end, true, false);
            }

            geometry.Freeze();
            return geometry;
        }

        private void AddDieModifierIcon(DrawingGroup group, Rect bounds, string symbol, Brush brush, byte shading)
        {
            double dieSize = Math.Min(bounds.Width, bounds.Height) * 0.44;
            double signWidth = dieSize * 0.8;
            double gap = Math.Min(bounds.Width, bounds.Height) * 0.08;
            double totalWidth = signWidth + gap + dieSize;
            double left = bounds.X + (bounds.Width - totalWidth) / 2.0;
            double centerY = bounds.Y + bounds.Height / 2.0;

            Rect signBounds = new(
                left,
                centerY - dieSize * 0.56,
                signWidth,
                dieSize * 1.12);
            Rect dieBounds = new(
                left + signWidth + gap,
                centerY - dieSize / 2.0,
                dieSize,
                dieSize);
            group.Children.Add(GameVisualDrawingHelpers.CreateDieDrawing(3, dieBounds, CardWhite[2], BorderBlack, BorderBlack));
            AddGlyphIcon(group, symbol, signBounds, brush, LogoTypeface, 0.92);
        }

        private void AddGlyphIcon(DrawingGroup group, string glyph, Rect bounds, Brush fill, Typeface typeface, double fontRatio, double outlineThickness = 2.0, double rotation = 0.0, double scaleX = 1.0, double scaleY = 1.0)
        {
            double fontSize = Math.Min(bounds.Width, bounds.Height) * fontRatio;
            Geometry geometry = GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(
                glyph,
                typeface,
                fontSize,
                bounds,
                fill,
                PixelsPerDip,
                scaleX,
                scaleY,
                rotation);
            group.Children.Add(new GeometryDrawing(fill, outlineThickness > 0.0 ? CreateIconPen(outlineThickness) : null, geometry));
        }

        private void AddOrbit(DrawingGroup group, Rect bounds, Brush brush, double thicknessRatio)
        {
            Rect orbitBounds = Inset(bounds, bounds.Width * 0.08, bounds.Height * 0.32);
            Pen pen = CreateIconPen(Math.Max(1.0, Math.Min(bounds.Width, bounds.Height) * thicknessRatio), brush);
            group.Children.Add(new GeometryDrawing(null, pen, new EllipseGeometry(orbitBounds)));
        }

        private void AddWheel(DrawingGroup group, Point center, double radius, byte shading)
        {
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(1.8), new EllipseGeometry(center, radius, radius)));
        }

        private void AddBlob(DrawingGroup group, Rect bounds, Brush brush)
        {
            StreamGeometry blob = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.13, bounds.Y + bounds.Height * 0.64),
                new Point(bounds.X + bounds.Width * 0.29, bounds.Y + bounds.Height * 0.38),
                new Point(bounds.X + bounds.Width * 0.57, bounds.Y + bounds.Height * 0.32),
                new Point(bounds.X + bounds.Width * 0.84, bounds.Y + bounds.Height * 0.52),
                new Point(bounds.X + bounds.Width * 0.78, bounds.Y + bounds.Height * 0.82),
                new Point(bounds.X + bounds.Width * 0.32, bounds.Y + bounds.Height * 0.88));
            group.Children.Add(new GeometryDrawing(brush, CreateIconPen(2.0), blob));
        }

        private void AddRayWeapon(DrawingGroup group, Rect bounds, Brush bodyBrush, Brush accentBrush, bool showBeam)
        {
            Rect body = new(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.46, bounds.Width * 0.48, bounds.Height * 0.17);
            group.Children.Add(new GeometryDrawing(bodyBrush, CreateIconPen(2.0), new RectangleGeometry(body, body.Height * 0.25, body.Height * 0.25)));
            StreamGeometry grip = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(body.X + body.Width * 0.2, body.Bottom),
                new Point(body.X + body.Width * 0.38, body.Bottom),
                new Point(body.X + body.Width * 0.3, bounds.Bottom - bounds.Height * 0.1),
                new Point(body.X + body.Width * 0.08, bounds.Bottom - bounds.Height * 0.1));
            group.Children.Add(new GeometryDrawing(bodyBrush, CreateIconPen(2.0), grip));
            group.Children.Add(new GeometryDrawing(accentBrush, CreateIconPen(1.4), new EllipseGeometry(new Point(body.Right, body.Y + body.Height / 2.0), body.Height * 0.38, body.Height * 0.38)));

            if (showBeam)
            {
                Pen beam = CreateIconPen(Math.Max(2.0, body.Height * 0.24), accentBrush);
                group.Children.Add(new GeometryDrawing(null, beam, new LineGeometry(new Point(body.Right, body.Y + body.Height / 2.0), new Point(bounds.Right - bounds.Width * 0.08, bounds.Y + bounds.Height * 0.28))));
            }
        }

        private void AddSpear(DrawingGroup group, Rect bounds, Brush tipBrush)
        {
            Pen shaft = CreateIconPen(Math.Max(3.0, bounds.Width * 0.08), CardIconSlate[1]);
            Point start = new(bounds.X + bounds.Width * 0.18, bounds.Bottom - bounds.Height * 0.16);
            Point end = new(bounds.Right - bounds.Width * 0.2, bounds.Y + bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(null, shaft, new LineGeometry(start, end)));
            StreamGeometry tip = GameVisualDrawingHelpers.CreateClosedGeometry(
                end,
                new Point(end.X - bounds.Width * 0.02, end.Y + bounds.Height * 0.22),
                new Point(end.X - bounds.Width * 0.18, end.Y + bounds.Height * 0.08));
            group.Children.Add(new GeometryDrawing(tipBrush, CreateIconPen(2.0), tip));
        }

        private void AddPortalIcon(DrawingGroup group, Rect bounds, Brush outerBrush, Brush innerBrush)
        {
            Point center = new(bounds.X + bounds.Width / 2.0, bounds.Y + bounds.Height / 2.0);
            double radius = Math.Min(bounds.Width, bounds.Height) * 0.42;
            group.Children.Add(new GeometryDrawing(outerBrush, CreateIconPen(2.0), new EllipseGeometry(center, radius, radius)));
            group.Children.Add(new GeometryDrawing(innerBrush, null, new EllipseGeometry(center, radius * 0.62, radius * 0.62)));
            group.Children.Add(new GeometryDrawing(CardWhite[2], null, new EllipseGeometry(center, radius * 0.24, radius * 0.24)));
        }

        private void AddTablet(DrawingGroup group, Rect bounds, Brush brush, byte shading)
        {
            Rect tablet = Inset(bounds, bounds.Width * 0.17, bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(brush, CreateIconPen(2.0), new RectangleGeometry(tablet, tablet.Width * 0.08, tablet.Width * 0.08)));
            Pen linePen = CreateIconPen(Math.Max(1.2, tablet.Height * 0.04), CardIconSlate[shading]);
            for (int i = 0; i < 3; ++i)
            {
                double y = tablet.Y + tablet.Height * (0.3 + i * 0.18);
                group.Children.Add(new GeometryDrawing(null, linePen, new LineGeometry(new Point(tablet.X + tablet.Width * 0.18, y), new Point(tablet.Right - tablet.Width * 0.18, y))));
            }
        }

        private void AddFluxIcon(DrawingGroup group, Rect bounds, byte shading)
        {
            Point top = new(bounds.X + bounds.Width * 0.5, bounds.Y + bounds.Height * 0.16);
            Point left = new(bounds.X + bounds.Width * 0.2, bounds.Y + bounds.Height * 0.74);
            Point right = new(bounds.X + bounds.Width * 0.8, bounds.Y + bounds.Height * 0.74);
            Pen pen = CreateIconPen(Math.Max(2.0, bounds.Width * 0.07), CardIconCyan[shading]);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(top, left)));
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(top, right)));
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(left, right)));
            AddNode(group, top, bounds.Width * 0.09, CardIconGold[shading]);
            AddNode(group, left, bounds.Width * 0.09, CardIconPurple[shading]);
            AddNode(group, right, bounds.Width * 0.09, CardIconPurple[shading]);
        }

        private void AddTool(DrawingGroup group, Rect bounds, Brush bodyBrush, Brush accentBrush)
        {
            Pen pen = CreateIconPen(Math.Max(3.0, bounds.Width * 0.08), bodyBrush);
            Point start = new(bounds.X + bounds.Width * 0.25, bounds.Bottom - bounds.Height * 0.12);
            Point end = new(bounds.Right - bounds.Width * 0.16, bounds.Y + bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(start, end)));
            group.Children.Add(new GeometryDrawing(accentBrush, CreateIconPen(1.5), new EllipseGeometry(end, bounds.Width * 0.08, bounds.Width * 0.08)));
        }

        private void AddDnaHelix(DrawingGroup group, Rect bounds, Brush brush)
        {
            Pen pen = CreateIconPen(Math.Max(1.6, bounds.Width * 0.035), brush);
            int segments = 7;
            Point? previousA = null;
            Point? previousB = null;
            for (int i = 0; i <= segments; ++i)
            {
                double t = i / (double)segments;
                double y = bounds.Y + bounds.Height * (0.12 + 0.76 * t);
                double wave = Math.Sin(t * Math.PI * 2.0);
                Point a = new(bounds.X + bounds.Width * (0.5 + wave * 0.26), y);
                Point b = new(bounds.X + bounds.Width * (0.5 - wave * 0.26), y);
                if (previousA.HasValue && previousB.HasValue)
                {
                    group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(previousA.Value, a)));
                    group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(previousB.Value, b)));
                }

                group.Children.Add(new GeometryDrawing(null, CreateIconPen(Math.Max(1.0, bounds.Width * 0.02), BorderBlack), new LineGeometry(a, b)));
                previousA = a;
                previousB = b;
            }
        }

        private void AddVat(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect vat = Inset(bounds, bounds.Width * 0.2, bounds.Height * 0.12);
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), new RectangleGeometry(vat, vat.Width * 0.18, vat.Width * 0.18)));
            group.Children.Add(new GeometryDrawing(CardIconCyan[shading], null, new RectangleGeometry(Inset(vat, vat.Width * 0.16, vat.Height * 0.18), vat.Width * 0.08, vat.Width * 0.08)));
            group.Children.Add(new GeometryDrawing(CardIconSlate[0], CreateIconPen(1.4), new EllipseGeometry(new Point(vat.X + vat.Width / 2.0, vat.Y + vat.Height * 0.12), vat.Width * 0.38, vat.Height * 0.08)));
            group.Children.Add(new GeometryDrawing(CardIconSlate[0], CreateIconPen(1.4), new EllipseGeometry(new Point(vat.X + vat.Width / 2.0, vat.Bottom - vat.Height * 0.12), vat.Width * 0.38, vat.Height * 0.08)));
        }

        private void AddSundial(DrawingGroup group, Rect bounds, Brush brush)
        {
            Point center = new(bounds.X + bounds.Width * 0.5, bounds.Y + bounds.Height * 0.68);
            group.Children.Add(new GeometryDrawing(brush, CreateIconPen(2.0), new EllipseGeometry(center, bounds.Width * 0.34, bounds.Height * 0.16)));
            StreamGeometry gnomon = GameVisualDrawingHelpers.CreateClosedGeometry(
                center,
                new Point(center.X + bounds.Width * 0.05, bounds.Y + bounds.Height * 0.23),
                new Point(center.X + bounds.Width * 0.22, center.Y));
            group.Children.Add(new GeometryDrawing(CardIconSlate[1], CreateIconPen(1.5), gnomon));
        }

        private void AddFlame(DrawingGroup group, Rect bounds, Brush outerBrush, Brush innerBrush)
        {
            StreamGeometry flame = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.08),
                new Point(bounds.X + bounds.Width * 0.82, bounds.Y + bounds.Height * 0.5),
                new Point(bounds.X + bounds.Width * 0.62, bounds.Y + bounds.Height * 0.92),
                new Point(bounds.X + bounds.Width * 0.24, bounds.Y + bounds.Height * 0.72),
                new Point(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.44));
            group.Children.Add(new GeometryDrawing(outerBrush, CreateIconPen(2.0), flame));
            group.Children.Add(new GeometryDrawing(innerBrush, null, new EllipseGeometry(new Point(bounds.X + bounds.Width * 0.54, bounds.Y + bounds.Height * 0.64), bounds.Width * 0.16, bounds.Height * 0.22)));
        }

        private void AddCapsule(DrawingGroup group, Rect bounds, Brush bodyBrush, Brush accentBrush)
        {
            Rect capsule = new(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.28, bounds.Width * 0.64, bounds.Height * 0.32);
            Geometry capsuleGeometry = new RectangleGeometry(capsule, capsule.Height / 2.0, capsule.Height / 2.0);
            capsuleGeometry.Transform = new RotateTransform(-22.0, bounds.X + bounds.Width / 2.0, bounds.Y + bounds.Height / 2.0);
            group.Children.Add(new GeometryDrawing(bodyBrush, CreateIconPen(2.0), capsuleGeometry));
            group.Children.Add(new GeometryDrawing(accentBrush, null, new EllipseGeometry(new Point(bounds.X + bounds.Width * 0.66, bounds.Y + bounds.Height * 0.35), bounds.Width * 0.08, bounds.Width * 0.08)));
            group.Children.Add(new GeometryDrawing(null, CreateIconPen(2.0), new LineGeometry(new Point(bounds.X + bounds.Width * 0.28, bounds.Bottom - bounds.Height * 0.15), new Point(bounds.X + bounds.Width * 0.75, bounds.Bottom - bounds.Height * 0.15))));
        }

        private void AddClock(DrawingGroup group, Rect bounds, Brush brush, byte shading)
        {
            Point center = new(bounds.X + bounds.Width * 0.5, bounds.Y + bounds.Height * 0.5);
            double radius = Math.Min(bounds.Width, bounds.Height) * 0.34;
            group.Children.Add(new GeometryDrawing(CardWhite[2], CreateIconPen(2.0, brush), new EllipseGeometry(center, radius, radius)));
            Pen handPen = CreateIconPen(Math.Max(1.5, radius * 0.13), BorderBlack);
            group.Children.Add(new GeometryDrawing(null, handPen, new LineGeometry(center, new Point(center.X, center.Y - radius * 0.55))));
            group.Children.Add(new GeometryDrawing(null, handPen, new LineGeometry(center, new Point(center.X + radius * 0.5, center.Y + radius * 0.25))));
            AddNode(group, center, radius * 0.12, CardIconGold[shading]);
        }

        private void AddSpeedLines(DrawingGroup group, Rect bounds, Brush brush)
        {
            Pen pen = CreateIconPen(Math.Max(1.2, bounds.Width * 0.035), brush);
            for (int i = 0; i < 3; ++i)
            {
                double y = bounds.Y + bounds.Height * (0.28 + 0.18 * i);
                group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(bounds.X + bounds.Width * 0.08, y), new Point(bounds.X + bounds.Width * 0.25, y - bounds.Height * 0.06))));
            }
        }

        private void AddEnvelopeStack(DrawingGroup group, Rect bounds, byte shading)
        {
            AddEnvelope(group, new Rect(bounds.X + bounds.Width * 0.18, bounds.Y + bounds.Height * 0.32, bounds.Width * 0.58, bounds.Height * 0.34), CardIconSlate[0]);
            AddEnvelope(group, new Rect(bounds.X + bounds.Width * 0.25, bounds.Y + bounds.Height * 0.24, bounds.Width * 0.58, bounds.Height * 0.34), CardWhite[2]);
        }

        private void AddEnvelope(DrawingGroup group, Rect rect, Brush fill)
        {
            group.Children.Add(new GeometryDrawing(fill, CreateIconPen(1.8), new RectangleGeometry(rect, rect.Height * 0.08, rect.Height * 0.08)));
            Pen pen = CreateIconPen(1.4);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(rect.X, rect.Y), new Point(rect.X + rect.Width / 2.0, rect.Y + rect.Height * 0.55))));
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(new Point(rect.Right, rect.Y), new Point(rect.X + rect.Width / 2.0, rect.Y + rect.Height * 0.55))));
        }

        private void AddMoneyBill(DrawingGroup group, Rect bounds, Brush brush, byte shading)
        {
            Rect bill = Inset(bounds, bounds.Width * 0.14, bounds.Height * 0.32);
            group.Children.Add(new GeometryDrawing(brush, CreateIconPen(1.8), new RectangleGeometry(bill, bill.Height * 0.2, bill.Height * 0.2)));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], CreateIconPen(1.2), new EllipseGeometry(new Point(bill.X + bill.Width / 2.0, bill.Y + bill.Height / 2.0), bill.Height * 0.24, bill.Height * 0.24)));
        }

        private void AddArrow(DrawingGroup group, Rect bounds, Brush brush, bool up)
        {
            Point p1 = up
                ? new Point(bounds.X + bounds.Width * 0.25, bounds.Y + bounds.Height * 0.73)
                : new Point(bounds.X + bounds.Width * 0.25, bounds.Y + bounds.Height * 0.27);
            Point p2 = up
                ? new Point(bounds.X + bounds.Width * 0.75, bounds.Y + bounds.Height * 0.25)
                : new Point(bounds.X + bounds.Width * 0.75, bounds.Y + bounds.Height * 0.75);
            Pen pen = CreateIconPen(Math.Max(2.0, bounds.Width * 0.06), brush);
            group.Children.Add(new GeometryDrawing(null, pen, new LineGeometry(p1, p2)));
            double sign = up ? -1.0 : 1.0;
            StreamGeometry head = GameVisualDrawingHelpers.CreateClosedGeometry(
                p2,
                new Point(p2.X - bounds.Width * 0.17, p2.Y - sign * bounds.Height * 0.02),
                new Point(p2.X - bounds.Width * 0.04, p2.Y - sign * bounds.Height * 0.17));
            group.Children.Add(new GeometryDrawing(brush, null, head));
        }

        private void AddTrendIcon(DrawingGroup group, Rect bounds, Brush brush, bool up)
        {
            Pen axisPen = CreateIconPen(Math.Max(1.5, bounds.Width * 0.035), BorderBlack);
            Point origin = new(bounds.X + bounds.Width * 0.15, bounds.Bottom - bounds.Height * 0.18);
            group.Children.Add(new GeometryDrawing(null, axisPen, new LineGeometry(origin, new Point(origin.X, bounds.Y + bounds.Height * 0.18))));
            group.Children.Add(new GeometryDrawing(null, axisPen, new LineGeometry(origin, new Point(bounds.Right - bounds.Width * 0.1, origin.Y))));

            Point[] points = up
                ? [
                    new Point(bounds.X + bounds.Width * 0.2, bounds.Y + bounds.Height * 0.7),
                    new Point(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.55),
                    new Point(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.6),
                    new Point(bounds.X + bounds.Width * 0.78, bounds.Y + bounds.Height * 0.26)
                ]
                : [
                    new Point(bounds.X + bounds.Width * 0.2, bounds.Y + bounds.Height * 0.32),
                    new Point(bounds.X + bounds.Width * 0.4, bounds.Y + bounds.Height * 0.48),
                    new Point(bounds.X + bounds.Width * 0.58, bounds.Y + bounds.Height * 0.42),
                    new Point(bounds.X + bounds.Width * 0.8, bounds.Y + bounds.Height * 0.76)
                ];
            Pen trendPen = CreateIconPen(Math.Max(2.0, bounds.Width * 0.055), brush);
            for (int i = 0; i < points.Length - 1; ++i)
            {
                group.Children.Add(new GeometryDrawing(null, trendPen, new LineGeometry(points[i], points[i + 1])));
            }
        }

        private void AddBrokenHeart(DrawingGroup group, Rect bounds, Brush brush)
        {
            AddGlyphIcon(group, "♡", bounds, brush, LightningTypeface, 0.88);
            Pen crack = CreateIconPen(Math.Max(1.5, bounds.Width * 0.04), BorderBlack);
            group.Children.Add(new GeometryDrawing(null, crack, new LineGeometry(new Point(bounds.X + bounds.Width * 0.52, bounds.Y + bounds.Height * 0.22), new Point(bounds.X + bounds.Width * 0.43, bounds.Y + bounds.Height * 0.45))));
            group.Children.Add(new GeometryDrawing(null, crack, new LineGeometry(new Point(bounds.X + bounds.Width * 0.43, bounds.Y + bounds.Height * 0.45), new Point(bounds.X + bounds.Width * 0.56, bounds.Y + bounds.Height * 0.68))));
        }

        private void AddMedal(DrawingGroup group, Rect bounds, Brush ribbonBrush, Brush medalBrush)
        {
            StreamGeometry ribbon = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.35, bounds.Y + bounds.Height * 0.1),
                new Point(bounds.X + bounds.Width * 0.65, bounds.Y + bounds.Height * 0.1),
                new Point(bounds.X + bounds.Width * 0.56, bounds.Y + bounds.Height * 0.5),
                new Point(bounds.X + bounds.Width * 0.44, bounds.Y + bounds.Height * 0.5));
            group.Children.Add(new GeometryDrawing(ribbonBrush, CreateIconPen(1.7), ribbon));
            group.Children.Add(new GeometryDrawing(medalBrush, CreateIconPen(2.0), new EllipseGeometry(new Point(bounds.X + bounds.Width * 0.5, bounds.Y + bounds.Height * 0.68), bounds.Width * 0.22, bounds.Width * 0.22)));
            AddGlyphIcon(group, "2", new Rect(bounds.X + bounds.Width * 0.38, bounds.Y + bounds.Height * 0.55, bounds.Width * 0.24, bounds.Height * 0.24), BorderBlack, LogoTypeface, 0.75, 0.0);
        }

        private void AddWallet(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect wallet = new(bounds.X + bounds.Width * 0.16, bounds.Y + bounds.Height * 0.35, bounds.Width * 0.58, bounds.Height * 0.34);
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), new RectangleGeometry(wallet, wallet.Height * 0.18, wallet.Height * 0.18)));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], CreateIconPen(1.2), new EllipseGeometry(new Point(wallet.Right - wallet.Width * 0.18, wallet.Y + wallet.Height * 0.5), wallet.Height * 0.12, wallet.Height * 0.12)));
        }

        private void AddUfo(DrawingGroup group, Rect bounds, byte shading)
        {
            Rect saucer = new(bounds.X + bounds.Width * 0.17, bounds.Y + bounds.Height * 0.32, bounds.Width * 0.66, bounds.Height * 0.22);
            group.Children.Add(new GeometryDrawing(CardIconSlate[shading], CreateIconPen(2.0), new EllipseGeometry(saucer)));
            group.Children.Add(new GeometryDrawing(CardIconCyan[shading], CreateIconPen(1.2), new EllipseGeometry(new Point(bounds.X + bounds.Width * 0.5, saucer.Y), saucer.Width * 0.22, saucer.Height * 0.75)));
            StreamGeometry beam = GameVisualDrawingHelpers.CreateClosedGeometry(
                new Point(bounds.X + bounds.Width * 0.38, saucer.Bottom),
                new Point(bounds.X + bounds.Width * 0.62, saucer.Bottom),
                new Point(bounds.X + bounds.Width * 0.76, bounds.Bottom - bounds.Height * 0.1),
                new Point(bounds.X + bounds.Width * 0.24, bounds.Bottom - bounds.Height * 0.1));
            group.Children.Add(new GeometryDrawing(CardIconGold[shading], null, beam));
            AddMoneyBill(group, new Rect(bounds.X + bounds.Width * 0.34, bounds.Y + bounds.Height * 0.62, bounds.Width * 0.32, bounds.Height * 0.18), CardIconGreen[shading], shading);
        }

        private void AddNode(DrawingGroup group, Point center, double radius, Brush brush)
        {
            group.Children.Add(new GeometryDrawing(brush, CreateIconPen(1.4), new EllipseGeometry(center, radius, radius)));
        }

        private Pen CreateIconPen(double thickness)
        {
            return CreateIconPen(thickness, BorderBlack);
        }

        private static Pen CreateIconPen(double thickness, Brush brush)
        {
            Pen pen = new(brush, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            return pen;
        }

        private static Rect Inset(Rect bounds, double x, double y)
        {
            return new Rect(
                bounds.X + x,
                bounds.Y + y,
                Math.Max(0.0, bounds.Width - 2.0 * x),
                Math.Max(0.0, bounds.Height - 2.0 * y));
        }

        private static Rect CenterSquare(Rect bounds)
        {
            double size = Math.Min(bounds.Width, bounds.Height);
            return new Rect(
                bounds.X + (bounds.Width - size) / 2.0,
                bounds.Y + (bounds.Height - size) / 2.0,
                size,
                size);
        }

        private Brush GetDnaSampleBrush(CardVisualKind visualKind, byte shading)
        {
            int playerIndex = visualKind switch
            {
                CardVisualKind.DnaSamplePlayer1 => 0,
                CardVisualKind.DnaSamplePlayer2 => 1,
                CardVisualKind.DnaSamplePlayer3 => 2,
                CardVisualKind.DnaSamplePlayer4 => 3,
                CardVisualKind.DnaSamplePlayer5 => 4,
                CardVisualKind.DnaSamplePlayer6 => 5,
                CardVisualKind.DnaSamplePlayer7 => 6,
                CardVisualKind.DnaSamplePlayer8 => 7,
                _ => -1
            };

            return playerIndex >= 0 && playerIndex < PlayerColors.Length
                ? PlayerColors[playerIndex][shading]
                : CardIconCyan[shading];
        }
    }
}
