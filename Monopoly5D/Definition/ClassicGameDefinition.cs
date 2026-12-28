using System;
using System.Collections.Generic;

namespace Monopoly5D
{
    public static class ClassicGameDefinition
    {
        public static GameDefinition CreateClassic()
        {
            SpaceDefinition[] spaces =
            [
                new("Go", SpaceCategory.Go, false, [200, 100], SpaceEffectKind.Go),
                new("Mediterranean Avenue", SpaceCategory.BrownStreet, true, StreetValues(60, 30, 2, 4, 10, 30, 90, 160, 250, 50), SpaceEffectKind.Property),
                new("Community Chest", SpaceCategory.CommunityChest, false, [], SpaceEffectKind.CommunityChest),
                new("Baltic Avenue", SpaceCategory.BrownStreet, true, StreetValues(60, 30, 4, 8, 20, 60, 180, 320, 450, 50), SpaceEffectKind.Property),
                new("Crime", SpaceCategory.Crime, false, [200, 150], SpaceEffectKind.Crime),
                new("Reading Railroad", SpaceCategory.Railroad, false, [200, 100, 25, 50, 100, 200], SpaceEffectKind.Property),
                new("Oriental Avenue", SpaceCategory.LightBlueStreet, true, StreetValues(100, 50, 6, 12, 30, 90, 250, 400, 550, 50), SpaceEffectKind.Property),
                new("Chance", SpaceCategory.Chance, false, [], SpaceEffectKind.Chance),
                new("Vermont Avenue", SpaceCategory.LightBlueStreet, true, StreetValues(100, 50, 6, 12, 30, 90, 250, 400, 550, 50), SpaceEffectKind.Property),
                new("Connecticut Avenue", SpaceCategory.LightBlueStreet, true, StreetValues(120, 60, 8, 16, 40, 100, 300, 450, 600, 50), SpaceEffectKind.Property),
                new("Jail", SpaceCategory.Jail, false, [3, 50, 100], SpaceEffectKind.Jail),
                new("St. Charles Place", SpaceCategory.MagentaStreet, true, StreetValues(140, 70, 10, 20, 50, 150, 450, 625, 750, 100), SpaceEffectKind.Property),
                new("Electric Company", SpaceCategory.ElectricCompany, false, [150, 75, 4, 10], SpaceEffectKind.Utility),
                new("States Avenue", SpaceCategory.MagentaStreet, true, StreetValues(140, 70, 10, 20, 50, 150, 450, 625, 750, 100), SpaceEffectKind.Property),
                new("Virginia Avenue", SpaceCategory.MagentaStreet, true, StreetValues(160, 80, 12, 24, 60, 180, 500, 700, 900, 100), SpaceEffectKind.Property),
                new("Pennsylvania Railroad", SpaceCategory.Railroad, false, [200, 100, 25, 50, 100, 200], SpaceEffectKind.Property),
                new("St. James Place", SpaceCategory.OrangeStreet, true, StreetValues(180, 90, 14, 28, 70, 200, 550, 750, 950, 100), SpaceEffectKind.Property),
                new("Community Chest", SpaceCategory.CommunityChest, false, [], SpaceEffectKind.CommunityChest),
                new("Tennessee Avenue", SpaceCategory.OrangeStreet, true, StreetValues(180, 90, 14, 28, 70, 200, 550, 750, 950, 100), SpaceEffectKind.Property),
                new("New York Avenue", SpaceCategory.OrangeStreet, true, StreetValues(200, 100, 16, 32, 80, 220, 600, 800, 1000, 100), SpaceEffectKind.Property),
                new("Time Machine", SpaceCategory.TimeMachine, false, [1], SpaceEffectKind.TimeMachine),
                new("Kentucky Avenue", SpaceCategory.RedStreet, true, StreetValues(220, 110, 18, 36, 90, 250, 700, 875, 1050, 150), SpaceEffectKind.Property),
                new("Chance", SpaceCategory.Chance, false, [], SpaceEffectKind.Chance),
                new("Indiana Avenue", SpaceCategory.RedStreet, true, StreetValues(220, 110, 18, 36, 90, 250, 700, 875, 1050, 150), SpaceEffectKind.Property),
                new("Illinois Avenue", SpaceCategory.RedStreet, true, StreetValues(240, 120, 20, 40, 100, 300, 750, 925, 1100, 150), SpaceEffectKind.Property),
                new("B&O Railroad", SpaceCategory.Railroad, false, [200, 100, 25, 50, 100, 200], SpaceEffectKind.Property),
                new("Atlantic Avenue", SpaceCategory.YellowStreet, true, StreetValues(260, 130, 22, 44, 110, 330, 800, 975, 1150, 150), SpaceEffectKind.Property),
                new("Ventnor Avenue", SpaceCategory.YellowStreet, true, StreetValues(260, 130, 22, 44, 110, 330, 800, 975, 1150, 150), SpaceEffectKind.Property),
                new("Water Works", SpaceCategory.WaterWorks, false, [150, 75, 4, 10], SpaceEffectKind.Utility),
                new("Marvin Gardens", SpaceCategory.YellowStreet, true, StreetValues(280, 140, 24, 48, 120, 360, 850, 1025, 1200, 150), SpaceEffectKind.Property),
                new("Multiverse Portal", SpaceCategory.MultiversePortal, false, [], SpaceEffectKind.MultiversePortal),
                new("Pacific Avenue", SpaceCategory.GreenStreet, true, StreetValues(300, 150, 26, 52, 130, 390, 900, 1100, 1275, 200), SpaceEffectKind.Property),
                new("North Carolina Avenue", SpaceCategory.GreenStreet, true, StreetValues(300, 150, 26, 52, 130, 390, 900, 1100, 1275, 200), SpaceEffectKind.Property),
                new("Community Chest", SpaceCategory.CommunityChest, false, [], SpaceEffectKind.CommunityChest),
                new("Pennsylvania Avenue", SpaceCategory.GreenStreet, true, StreetValues(320, 160, 28, 56, 150, 450, 1000, 1200, 1400, 200), SpaceEffectKind.Property),
                new("Short Line Railroad", SpaceCategory.Railroad, false, [200, 100, 25, 50, 100, 200], SpaceEffectKind.Property),
                new("Chance", SpaceCategory.Chance, false, [], SpaceEffectKind.Chance),
                new("Park Place", SpaceCategory.DarkBlueStreet, true, StreetValues(350, 175, 35, 70, 175, 500, 1100, 1300, 1500, 200), SpaceEffectKind.Property),
                new("Travel To The Future", SpaceCategory.TravelToTheFuture, false, [1, 20], SpaceEffectKind.TravelToFuture),
                new("Boardwalk", SpaceCategory.DarkBlueStreet, true, StreetValues(400, 200, 50, 100, 200, 600, 1400, 1700, 2000, 200), SpaceEffectKind.Property)
            ];

            byte[][] blocks =
            [
                [1, 3],
                [6, 8, 9],
                [11, 13, 14],
                [16, 18, 19],
                [21, 23, 24],
                [26, 27, 29],
                [31, 32, 34],
                [37, 39],
                [5, 15, 25, 35],
                [12, 28]
            ];

            CardDefinition[] chanceDeck = BuildChanceDeck(spaces);

            CardDefinition[] communityChestDeck = BuildCommunityChestDeck(spaces);

            return new GameDefinition(
                "Classic",
                startingMoney: 1500,
                startSpaceIndex: 0,
                spaces,
                blocks,
                chanceDeck,
                communityChestDeck);
        }

        [Obsolete("Use CreateClassic() to make the classic ruleset explicit.", false)]
        public static GameDefinition Create()
        {
            return CreateClassic();
        }

        private static CardDefinition[] BuildChanceDeck(SpaceDefinition[] spaces)
        {
            List<CardDefinition> deck = [];
            int goIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.Go);
            int jailIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.Jail);
            int chanceIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.Chance);
            int communityChestIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.CommunityChest);
            int electricCompanyIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.ElectricCompany);
            int waterWorksIndex = GetRequiredSpaceIndex(spaces, SpaceCategory.WaterWorks);
            SpaceDefinition go = spaces[goIndex];
            SpaceDefinition jail = spaces[jailIndex];
            SpaceDefinition chance = spaces[chanceIndex];
            SpaceDefinition communityChest = spaces[communityChestIndex];
            SpaceDefinition electricCompany = spaces[electricCompanyIndex];
            SpaceDefinition waterWorks = spaces[waterWorksIndex];
            string goSalary = FormatMoney(GetSpaceValue(go, 0));

            for (int i = 0; i < spaces.Length; ++i)
            {
                if (IsStreetCategory(spaces[i].Category))
                {
                    deck.Add(ChanceCard(
                        "Travel",
                        $"Advance to {spaces[i].Name}.",
                        [i],
                        CardEffectKind.Advance,
                        GetStreetTravelVisualKind(spaces[i].Category)));
                }
            }

            for (int i = 0; i < spaces.Length; ++i)
            {
                if (spaces[i].Category == SpaceCategory.Railroad)
                {
                    deck.Add(ChanceCard(
                        "Train Ride",
                        $"Advance to {spaces[i].Name}. If it is owned, pay the owner twice the fare you otherwise would.",
                        [i],
                        CardEffectKind.AdvanceRailroadDoubleRent,
                        CardVisualKind.ChanceTrainRide));
                }
            }

            deck.AddRange([
                ChanceCard("Fried Fusebox", $"Advance to {electricCompany.Name}. If it is owned, roll two dice and pay the owner 20 times the amount rolled.", [electricCompanyIndex, 2, 20], CardEffectKind.AdvanceUtilityDiceRent, CardVisualKind.ChanceFriedFusebox),
                ChanceCard("Leaky Pipes", $"Advance to {waterWorks.Name}. If it is owned, roll two dice and pay the owner 20 times the amount rolled.", [waterWorksIndex, 2, 20], CardEffectKind.AdvanceUtilityDiceRent, CardVisualKind.ChanceLeakyPipes),
                ChanceCard("Start Over", $"Travel back in time to {go.Name} on the very first turn. You may roll again, and your doubles streak is reset.", [], CardEffectKind.StartOver, CardVisualKind.ChanceStartOver),
                ChanceCard("Sea People", "Everyone loses $150 on this board.", [-150], CardEffectKind.BoardMoneyAll, CardVisualKind.ChanceSeaPeople),
                ChanceCard("Interdimensional Pirates", "Lose $100 on every board where you are absent.", [100], CardEffectKind.AbsentTimelinePenalty, CardVisualKind.ChanceInterdimensionalPirates),
                ChanceCard("Starage Wars", "Choose a property on the board owned by someone absent on the current timeline to immediately auction off. They become the host of the auction.", [], CardEffectKind.StarageWars, CardVisualKind.ChanceStarageWars),
                ChanceCard("Armageddon", "Choose a timeline you are present on to unleash Armageddon upon. Unless players on that timeline can pool together $2000 in one minute to save the timeline, it will be permanently lost.", [2000, 60, 2000], CardEffectKind.Armageddon, CardVisualKind.ChanceArmageddon),
                ChanceCard("Jackpot", $"Immediately draw 3 {communityChest.Name} cards.", [3], CardEffectKind.DrawCommunityChestCards, CardVisualKind.ChanceJackpot),
                ChanceCard("Damnation", $"Immediately go to {jail.Name}. Do not pass {go.Name} and do not collect {goSalary}.", [], CardEffectKind.GoToJail, CardVisualKind.ChanceDamnation, 2),
                ChanceCard("TARDIS Deployment", "You commandeer a TARDIS for easy property development. Build a house on any street on this board with no restrictions for free.", [], CardEffectKind.FreeHouse, CardVisualKind.ChanceTardisDeployment),
                ChanceCard("Happy Birthday", "It's your birthday! Take $10 from every player present on the board.", [10], CardEffectKind.CollectFromPresentPlayers, CardVisualKind.ChanceHappyBirthday),
                ChanceCard("Cross-Dimensional Bank", "Send $250 from this timeline to any other timeline of your choice.", [250], CardEffectKind.SendMoneyToTimeline, CardVisualKind.ChanceCrossDimensionalBank),
                ChanceCard("Transdimensional ATM", "Transfer $250 to this timeline from any other timeline of your choice.", [250], CardEffectKind.PullMoneyFromTimeline, CardVisualKind.ChanceTransdimensionalAtm),
                ChanceCard("Unearthed Relic", "You dig up a valuable relic you buried in ancient times to cash in. Roll 4 dice. Earn $10 times the total amount rolled.", [4, 10], CardEffectKind.DiceMoney, CardVisualKind.ChanceUnearthedRelic),
                ChanceCard("Time Loop", "You are stuck in a time loop. Roll 2 dice. Travel that amount into the past. You may not bring capital or cards along.", [2], CardEffectKind.DiceTimeTravelPast, CardVisualKind.ChanceTimeLoop),
                ChanceCard("DeLorean Ride", "You accelerate to 88 miles per hour in your DeLorean. Roll 2 dice. Travel that amount into the future. You may not bring capital or cards along.", [2], CardEffectKind.DiceTimeTravelFuture, CardVisualKind.ChanceDeloreanRide),
                ChanceCard("Spice Melange", "You sense an imminent danger and must flee. Roll 2 dice. Travel to the present that many timelines up, looping if necessary. You may not bring capital or cards along.", [-1, 2], CardEffectKind.DiceTimelineShift, CardVisualKind.ChanceSpiceMelange),
                ChanceCard("Interdimensional Rift", "You fell into a rift. Roll 2 dice. Travel to the present that many timelines down, looping if necessary. You may not bring capital or cards along.", [1, 2], CardEffectKind.DiceTimelineShift, CardVisualKind.ChanceInterdimensionalRift),
                ChanceCard("Sacrificial Offering", "Choose a card to sacrifice to escape the wrath of the gods. If you have none, lose $100 instead.", [100], CardEffectKind.SacrificeCard, CardVisualKind.ChanceSacrificialOffering),
                ChanceCard("Deployable Black Hole", "Choose any property to mortgage. If it is owned, that owner receives no compensation.", [], CardEffectKind.MortgageAnyProperty, CardVisualKind.ChanceDeployableBlackHole),
                ChanceCard("Time Dilation", "Roll 2 dice. Freeze this timeline for that many months.", [2], CardEffectKind.DiceFreezeThisTimeline, CardVisualKind.ChanceTimeDilation),
                ChanceCard("Bionic Breakthrough", "A recent breakthrough in biotechnology has sped up the rate of thinking, making time seem slower. Roll 1 die. Freeze every other timeline that many months.", [1], CardEffectKind.DiceFreezeOtherTimelines, CardVisualKind.ChanceBionicBreakthrough),
                ChanceCard("Pharaoh's Curse", "An ancient pharaoh has released a swarm of locusts, stalling the economy. Freeze this timeline for 7 months.", [7], CardEffectKind.FreezeThisTimeline, CardVisualKind.ChancePharaohsCurse),
                ChanceCard("Leap Year", "The calendar is ahead. Freeze this timeline for 4 months.", [4], CardEffectKind.FreezeThisTimeline, CardVisualKind.ChanceLeapYear),
                ChanceCard("Daylight Savings", "The clocks are behind. Freeze every other timeline for 1 month.", [1], CardEffectKind.FreezeOtherTimelines, CardVisualKind.ChanceDaylightSaving),
                ChanceCard("World Tear", "You found a tear between worlds. Travel to the present 3 timelines up, looping if needed.", [-3], CardEffectKind.TimelineShift, CardVisualKind.ChanceWorldTear),
                ChanceCard("Magical Wardrobe", "You found a wardrobe to another dimension. Travel to the present 3 timelines down, looping if needed.", [3], CardEffectKind.TimelineShift, CardVisualKind.ChanceMagicalWardrobe),
                ChanceCard("Misfortune", "Roll 4 dice. Lose $5 times the total amount rolled.", [4, -5], CardEffectKind.DiceMoney, CardVisualKind.ChanceMisfortune),
                ChanceCard("Chaos Theory", $"Immediately draw 3 {chance.Name} cards.", [3], CardEffectKind.DrawChanceCards, CardVisualKind.ChanceChaosTheory),
                ChanceCard("Quantum Switcheroo", "Choose any token on any present board. Swap places with that token. You may bring capital and cards.", [], CardEffectKind.SwapWithToken, CardVisualKind.ChanceQuantumSwitcheroo),
                ChanceCard("Manufactured Alibi", "You time travel to have an alibi the next time you commit a crime. Add one jail pass to this token.", [1], CardEffectKind.AddJailPass, CardVisualKind.ChanceManufacturedAlibi),
                ChanceCard("Interreality Check", "Send $350 from this timeline to any other timeline of your choice.", [350], CardEffectKind.SendMoneyToTimeline, CardVisualKind.ChanceInterrealityCheck),
                ChanceCard("Strange Exchange", "Transfer $350 to this timeline from any other timeline of your choice.", [350], CardEffectKind.PullMoneyFromTimeline, CardVisualKind.ChanceStrangeExchange),
                ChanceCard("Trojan Attack", "Choose a token on this board belonging to a player with at least 5 tokens across all present boards. Gift that player $100, but destroy their token with a lethal surprise.", [100, 5], CardEffectKind.DestroyTokenGiftMoney, CardVisualKind.ChanceTrojanAttack),
                ChanceCard("Terracotta Army", "You use an army of clay soldiers to attack another player, but it's not super effective. Steal a card of your choice from any player absent on this board if possible.", [], CardEffectKind.StealAbsentCard, CardVisualKind.ChanceTerracottaArmy),
                ChanceCard("Martian Politics", "You visit the red planet, but find out the moniker isn't only about color. Give a card of your choice to any other player if possible.", [], CardEffectKind.GiveCardToPlayer, CardVisualKind.ChanceMartianPolitics),
                ChanceCard("Zeno's Paradox", "You found out that movement is impossible, and decide to backtrack to correct the universe. Immediately roll 1 die. Move backward that many spaces.", [1, -1], CardEffectKind.DiceAdvance, CardVisualKind.ChanceZenosParadox),
                ChanceCard("Overdrive", "Immediately roll 4 dice. Advance that many spaces.", [4, 1], CardEffectKind.DiceAdvance, CardVisualKind.ChanceOverdrive),
                ChanceCard("Poor Copper", "Ea-Nasir sold you some bad copper, and you must go back to deliver your bad review. Immediately roll 3 dice. Move backward that many spaces.", [3, -1], CardEffectKind.DiceAdvance, CardVisualKind.ChancePoorCopper),
                ChanceCard("Civil Asset Forfeiture", "You suspect criminal activity. Select any owned property on the board. That property becomes unowned but any development on it stays.", [], CardEffectKind.ForfeitProperty, CardVisualKind.ChanceCivilAssetForfeiture),
                ChanceCard("Deed Superposition", "Choose any property on this board, then choose another timeline if possible. Swap the ownership of that property between the timelines.", [], CardEffectKind.DeedSuperposition, CardVisualKind.ChanceDeedSuperposition),
                ChanceCard("Income Tax", "Yes, you still have to pay taxes. Lose 15% of your current capital, rounded down.", [-15], CardEffectKind.CapitalPercent, CardVisualKind.ChanceIncomeTax),
                ChanceCard("The Red Pill", "You have realized this is a simulation. Increase your current capital by 20%, rounded down.", [20], CardEffectKind.CapitalPercent, CardVisualKind.ChanceTheRedPill),
                ChanceCard("Pocket-Sized Wormhole", "You found a wormhole just large enough to fit a card. Send a card on this timeline to any other timeline of your choice, if you have any.", [], CardEffectKind.SendCardToTimeline, CardVisualKind.ChancePocketSizedWormhole),
                ChanceCard("Silky Way", "You found a transdimensional trade route. Bring a card you own on any other timeline to this timeline, if possible.", [], CardEffectKind.PullCardFromTimeline, CardVisualKind.ChanceSilkyWay),
                ChanceCard("Artificial Life", "Choose another player. Create a token of that player at your current position.", [], CardEffectKind.CreateOtherPlayerToken, CardVisualKind.ChanceArtificialLife),
                ChanceCard("Mulligan", "Sometimes, you need a second chance. Split off a timeline from last month's board.", [], CardEffectKind.BranchPreviousBoard, CardVisualKind.ChanceMulligan),
                ChanceCard("Foretold Splendor", "The showering of wealth promised in the scriptures has arrived. Gain $50 on every timeline you are present on.", [50], CardEffectKind.MoneyOnPresentTimelines, CardVisualKind.ChanceForetoldSplendor),
                ChanceCard("Off Season", "Send another player's token of your choice 3 months into the future.", [3], CardEffectKind.SendOtherTokenFuture, CardVisualKind.ChanceOffSeason),
                ChanceCard("Time Turner", "Roll 1 die. Send another player's token of your choice that many months into the past.", [1], CardEffectKind.DiceSendOtherTokenPast, CardVisualKind.ChanceTimeTurner),
                ChanceCard("Chronological Banishment", "Roll 1 die. Send another player's token of your choice that many months into the future.", [1], CardEffectKind.DiceSendOtherTokenFuture, CardVisualKind.ChanceChronologicalBanishment),
                ChanceCard("Fallout Evacuation", "Radioactive fallout is forcing an evacuation of the timeline. Choose another timeline if possible. Send each token that can exist there from this timeline to that one.", [], CardEffectKind.EvacuateTimeline, CardVisualKind.ChanceFalloutEvacuation),
                ChanceCard("Precognition", $"You sense an imminent crime, and preemptively act. Choose another token on this board and immediately send it to {jail.Name}.", [], CardEffectKind.SendOtherTokenToJail, CardVisualKind.ChancePrecognition),
                ChanceCard("Sick Day", "You aren't feeling well. Go 1 month into the future to skip your illness.", [1], CardEffectKind.MoveSelfFuture, CardVisualKind.ChanceSickDay),
                ChanceCard("Blip", "Roll 1 die. Send all tokens on this board that many months into the future.", [1], CardEffectKind.DiceMoveAllTokensFuture, CardVisualKind.ChanceBlip),
                ChanceCard("Prophetic Redo", "The prophecy has failed to pass, but everyone is certain it was a fluke. Roll 1 die. Send all tokens on this board that many months into the past to try again.", [1], CardEffectKind.DiceMoveAllTokensPast, CardVisualKind.ChancePropheticRedo),
                ChanceCard("Scrambling", "Roll 1 die. Teleport every token on this board that many tiles forward. Ignore tile effects.", [1, 1], CardEffectKind.DiceTeleportAllTokens, CardVisualKind.ChanceScrambling),
                ChanceCard("Butterfly Effect", "Roll 1 die. Teleport every token on this board that many tiles backward. Ignore tile effects.", [1, -1], CardEffectKind.DiceTeleportAllTokens, CardVisualKind.ChanceButterflyEffect),
                ChanceCard("Matrix Manipulation", "You have learned to bend this simulation to your will. Choose one of your cards to duplicate into three copies of itself, if possible.", [3], CardEffectKind.DuplicateCard, CardVisualKind.ChanceMatrixManipulation),
                ChanceCard("The Present", "Choose one player. Gift $200 to them.", [200], CardEffectKind.GiftMoneyToPlayer, CardVisualKind.ChanceThePresent),
                ChanceCard("Parallel Payment", "Send $150 from this timeline to any other timeline of your choice.", [150], CardEffectKind.SendMoneyToTimeline, CardVisualKind.ChanceParallelPayment),
                ChanceCard("Timeline Transfer", "Transfer $150 to this timeline from any other timeline of your choice.", [150], CardEffectKind.PullMoneyFromTimeline, CardVisualKind.ChanceTimelineTransfer),
                ChanceCard("High-Speed Express", "Advance to the nearest railroad. If owned, pay the owner double.", [], CardEffectKind.AdvanceNearestRailroadDoubleRent, CardVisualKind.ChanceHighSpeedExpress, 2),
                ChanceCard("Spaceship Repairs", "Advance to the nearest utility. If owned, roll 3 dice and pay the owner 10 times the amount rolled.", [3, 10], CardEffectKind.AdvanceNearestUtilityDiceRent, CardVisualKind.ChanceSpaceshipRepairs, 2),
                ChanceCard("Chancellor", "You were elected chancellor of the galaxy. Pay each player present on the board $50.", [50], CardEffectKind.PayPresentPlayers, CardVisualKind.ChanceChancellor),
                ChanceCard("Renovations", "Make general repairs on your property. Pay $30 per house and $100 per hotel you own.", [30, 100], CardEffectKind.PropertyRepairFees, CardVisualKind.ChanceRenovations),
                ChanceCard("Gordian Knot", "You untied the untyable knot by slicing through it and won the wager. Collect $50 from every player present on this board.", [50], CardEffectKind.CollectFromPresentPlayers, CardVisualKind.ChanceGordianKnot),
                ChanceCard("Cryogenic Treatment", "Choose any token on the board. Choose a number of months to send that token into the future, paying $40 per month. It must be at least 1 month.", [40], CardEffectKind.PaidTokenFuture, CardVisualKind.ChanceCryogenicTreatment),
                ChanceCard("Sands of Time", "Choose any token on the board. Choose a number of months to send that token into the past, paying $40 per month. It must be at least 1 month. You may not bring capital or cards.", [40], CardEffectKind.PaidTokenPast, CardVisualKind.ChanceSandsOfTime),
                ChanceCard("Time Isn't Money", "Choose any timeline. Choose a number of months to freeze that timeline, paying $40 per month. It must be at least 1 month.", [40], CardEffectKind.PaidFreezeTimeline, CardVisualKind.ChanceTimeIsntMoney),
                ChanceCard("Killdozer", "Other players have not been kind to you, and it's time to return the favor. Choose any street. Destroy 1 house on every street on the block, if possible.", [], CardEffectKind.DestroyOneHouseOnBlock, CardVisualKind.ChanceKilldozer)
            ]);

            return [.. deck];
        }

        private static CardDefinition ChanceCard(
            string title,
            string description,
            IReadOnlyList<int> values,
            CardEffectKind effectKind,
            CardVisualKind visualKind,
            int weight = 1)
        {
            return new CardDefinition(title, description, values, effectKind, visualKind, weight);
        }

        private static bool IsStreetCategory(SpaceCategory category)
        {
            return category <= SpaceCategory.DarkBlueStreet;
        }

        private static CardVisualKind GetStreetTravelVisualKind(SpaceCategory category)
        {
            return category switch
            {
                SpaceCategory.BrownStreet => CardVisualKind.ChanceTravelBrown,
                SpaceCategory.LightBlueStreet => CardVisualKind.ChanceTravelLightBlue,
                SpaceCategory.MagentaStreet => CardVisualKind.ChanceTravelMagenta,
                SpaceCategory.OrangeStreet => CardVisualKind.ChanceTravelOrange,
                SpaceCategory.RedStreet => CardVisualKind.ChanceTravelRed,
                SpaceCategory.YellowStreet => CardVisualKind.ChanceTravelYellow,
                SpaceCategory.GreenStreet => CardVisualKind.ChanceTravelGreen,
                SpaceCategory.DarkBlueStreet => CardVisualKind.ChanceTravelDarkBlue,
                _ => CardVisualKind.ChanceTravel
            };
        }

        private static CardDefinition[] BuildCommunityChestDeck(SpaceDefinition[] spaces)
        {
            SpaceDefinition jail = spaces[GetRequiredSpaceIndex(spaces, SpaceCategory.Jail)];
            return
            [
                CommunityHandCard("Object Vaporizor", "Keep this card. Play before rolling to roll one fewer die.", [-1], CardVisualKind.ObjectVaporizer, 2),
                CommunityHandCard("Ra's Blessing", "Keep this card. Play before rolling to roll one extra die.", [1], CardVisualKind.RasBlessing, 3),
                CommunityHandCard("Quantum Rigging", "Keep this card. Play before rolling to roll a 7.", [7], CardVisualKind.QuantumRigging, 1),
                CommunityHandCard("Hyperspace Engine", "Keep this card. Play before rolling to double your roll.", [2], CardVisualKind.HyperspaceEngine, 2),
                CommunityHandCard("Many Worlds Advantage", "Keep this card. Play before rolling to get a chance to reroll.", [], CardVisualKind.ManyWorldsAdvantage, 2),
                CommunityHandCard("Roman Chariot", "Keep this card. Play before rolling to add 3 to your roll.", [3], CardVisualKind.RomanChariot, 3),
                CommunityHandCard("Tar Pit", "Keep this card. Play before rolling to subtract 3 from your roll.", [-3], CardVisualKind.TarPit, 2),
                CommunityHandCard("Antimatter Dice", "Keep this card. Play before rolling to negate your roll.", [0], CardVisualKind.AntimatterDice, 2),
                CommunityHandCard("Return to Monkey", "Keep this card. Play before rolling to roll a 0.", [0], CardVisualKind.ReturnToMonkey, 1),
                CommunityHandCard("Laser Rifle", $"Keep this card. Play to eliminate another player's token on this board with at least 5 tokens. Then roll 1 die; on even, go to {jail.Name}.", [], CardVisualKind.LaserRifle, 1),
                CommunityHandCard("Copper Spear", $"Keep this card. Play to eliminate another player's token on your space with at least 5 tokens. Take $300 from them, then go to {jail.Name}.", [300], CardVisualKind.CopperSpear, 1),
                CommunityHandCard("Pocket Wormhole", "Keep this card. Play to free one of your jailed tokens.", [], CardVisualKind.PocketWormhole, 2),
                CommunityHandCard("Archeological Evidence", $"Keep this card. Play to send another token on this board to {jail.Name}.", [], CardVisualKind.ArcheologicalEvidence, 1),
                CommunityHandCard("Portal Gun", "Keep this card. Play to send a token on this board to another timeline. It may not bring money or cards.", [], CardVisualKind.PortalGun, 1),
                CommunityHandCard("Flux Capacitor", "Keep this card. Play to time travel 4 months into the past. Pay $200 on both source and destination timelines.", [-4, 200], CardVisualKind.FluxCapacitor, 1),
                CommunityHandCard("DNA Splicer", "Keep this card. Play to sample another player's unspliced DNA on the same space. Each token can only be spliced once.", [], CardVisualKind.DnaSplicer, 1),
                CommunityHandCard("Cloning Vat", "Keep this card. Play and spend $50 and a DNA sample to create that player's token at one of your tokens. Clones cannot be spliced.", [50], CardVisualKind.CloningVat, 1),
                CommunityHandCard("DNA Sample", "A player's DNA sample.", [], CardVisualKind.DnaSample, 0),
                CommunityHandCard("Ancient Sundial", "Keep this card. Play to send a token on this board 4 months into the future.", [4], CardVisualKind.AncientSundial, 1),
                CommunityHandCard("Greek Fire", "Keep this card. Play to destroy all houses on one street. Cannot be played immediately after rolling.", [], CardVisualKind.GreekFire, 1),
                CommunityHandCard("Suicide Pod 5000", "Keep this card. Play to delete one of your tokens, then pay another player $250 inheritance.", [250], CardVisualKind.SuicidePod, 1),
                CommunityHandCard("Ice Ager", "Keep this card. Play to freeze this timeline for 5 months.", [5], CardVisualKind.IceAger, 1),
                CommunityHandCard("Time Dilator", "Keep this card. Play to freeze every other timeline for 2 months.", [2], CardVisualKind.TimeDilator, 1),
                CommunityMoneyCard("Forgotten Subscription", "You forgot to cancel your subscription before time traveling and have racked up fees for decades. Lose $200", -200, CardVisualKind.ForgottenSubscription, 2),
                CommunityMoneyCard("Compounding Interest", "Your meager savings account accrued boatloads of interest since you last checked it a few millenia ago. Collect $500", 500, CardVisualKind.CompoundingInterest, 1),
                CommunityMoneyCard("Smart Investments", "You went back in time to buy shares in large companies when they were small, and now your investment is paying off. Collect $300.", 300, CardVisualKind.SmartInvestments, 1),
                CommunityMoneyCard("Divorce Settlement", "Your partner caught you cheating on them with their younger self. Despite your attempts at justification, you got divorced and must pay $400.", -400, CardVisualKind.DivorceSettlement, 1),
                CommunityMoneyCard("Beauty Contest", "You won second place in the Miss Multiverse beauty contest. Win $10", 10, CardVisualKind.BeautyContest, 2),
                CommunityMoneyCard("Multiverse Mixup", "The bank made an error and swapped your account with that of a richer and happier you. Collect $200.", 200, CardVisualKind.MultiverseMixup, 2),
                CommunityMoneyCard("Multiplied Inflation", "You traveled into the future, but inflation has eroded the value of your savings. Lose $300.", -300, CardVisualKind.MultipliedInflation, 1),
                CommunityMoneyCard("4D Pickpocketing", "A 4D being took your wallet straight out of your pocket and into the fourth dimension. Lose $100.", -100, CardVisualKind.FourDPickpocketing, 2),
                CommunityMoneyCard("Spacetime Anomoly", "Money mysteriously appeared right in front of you through a spontaneous wormhole. Collect $100.", 100, CardVisualKind.SpacetimeAnomaly, 2),
                CommunityMoneyCard("Space Communists", "The space communists have seized control and have reappropriated your wealth. Lose $250.", -250, CardVisualKind.SpaceCommunists, 2),
                CommunityMoneyCard("Alien Investors", "Aliens from a far away galaxy have taken interest in your enterprise and have decided to invest. Collect $250", 250, CardVisualKind.AlienInvestors, 2)
            ];
        }

        private static CardDefinition CommunityHandCard(string title, string description, int[] values, CardVisualKind visualKind, int weight)
        {
            return new CardDefinition(title, description, values, CardEffectKind.None, visualKind, weight);
        }

        private static CardDefinition CommunityMoneyCard(string title, string description, int amount, CardVisualKind visualKind, int weight)
        {
            return new CardDefinition(title, description, [amount], CardEffectKind.Money, visualKind, weight);
        }

        private static int[] StreetValues(int propertyValue, int mortgageValue, int baseRent, int blockRent,
            int oneHouseRent, int twoHouseRent, int threeHouseRent, int fourHouseRent, int hotelRent, int houseCost)
        {
            return [propertyValue, mortgageValue, baseRent, blockRent, oneHouseRent, twoHouseRent, threeHouseRent, fourHouseRent, hotelRent, houseCost, houseCost / 2];
        }

        private static int GetRequiredSpaceIndex(IReadOnlyList<SpaceDefinition> spaces, SpaceCategory category)
        {
            for (int i = 0; i < spaces.Count; ++i)
            {
                if (spaces[i].Category == category)
                {
                    return i;
                }
            }

            throw new InvalidOperationException($"The classic game definition requires a {category} space.");
        }

        private static int GetSpaceValue(SpaceDefinition space, int valueIndex, int fallback = 0)
        {
            return valueIndex >= 0 && valueIndex < space.Values.Count ? space.Values[valueIndex] : fallback;
        }

        private static string FormatMoney(int amount)
        {
            return amount < 0 ? $"-${Math.Abs(amount)}" : $"${amount}";
        }
    }
}
