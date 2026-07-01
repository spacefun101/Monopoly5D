using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        public InformationOverlaySurface ShowRulesOverlay()
        {
            return ShowInformationOverlay(CreateRulesOverlaySpec());
        }

        private InformationOverlaySpec CreateRulesOverlaySpec()
        {
            InformationOverlaySpec spec = new("Rules");
            spec.Add(new InformationTextOverlayItem(
                "5D Monopoly with Multiverse Time Travel is about building wealth across branching timelines. This page is a broad manual for the current game. Exact prices, rents, card text, and current ownership are always shown on the relevant card or holdings overlay.")
            {
                FontWeight = FontWeights.SemiBold
            });

            spec.Add(new InformationSectionOverlayItem("Objective", [
                Text("The win condition is chosen during setup, and usually consists of becoming the wealthiest player while bankrupting opponents. There are three types of win conditions, nth monopoly, last bankruptcy, and richest by year n, each with unique requirements and strategies."),
                Text("The nth monopoly win condition requires a player to be the only player not bankrupt on n timelines to win."),
                Text("The last bankruptcy win condition requires a player to be the last player not to bankrupt anywhere to win."),
                Text("The richest by year n condition requires a player to have the highest total wealth across all active timelines once at least one timeline has advanced to year n."),
                Text("It is possible for multiple players to meet the win condition simultaneously, resulting in a shared victory. A game can also end with no winner if it reaches a stalemate, in which case no one wins.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Game Setup", [
                Text("Starting a game opens the setup screen where 2-8 players can join. Each player much choose a color and name before starting. There are several gamerules that can be adjusted during setup by the host, which will affect the gameplay for the entire game."),
                Text("\"Randomize Order\" will shuffle the order of players at the start of the game, and players will take turns in the order on the roster with it off."),
                Text("\"Hard Bankruptcies\" controls how bankruptcies are handled. If it is on, going bankrupt on any timeline results in complete elimination from the game. If it is off, going bankrupt on one timeline only eliminates the player on that timeline."),
                Text("\"Jail Present\" controls whether imprisoned tokens count as being present on a board, which has a number of implications for gameplay. \"Force Auctions\" will force players to either auction or buy an unowned property when landing on it, disallowing it to be left unowned."),
                Text("\"Travel Money\" and \"Travel Cards\" set how much a token may carry when traveling back in time or across dimensions.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Saving and Loading", [
                Text("Games can be saved to be played later. Up to eight games can be saved. To save a game, hit \"Save\" or \"Save As\" in the settings while playing. Only the host can save. \"Save As\" will save a game to a new save slot allowing you to keep an older version, whereas \"Save\" will overwrite that last slot the game was saved to. There is option to autosave every turn, but it requires the game to be saved to a slot first."),
                Text("A saved game can then be continued by selecting it in the \"Load Game\" menu. The X on the left will wipe the save slot. A new game can be started from the load menu by selecting an empty slot, which will automatically assign that game to the slot.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Turn Flow", [
                Text("On your turn, all of your tokens on present boards will become active, meaning that you must roll dice and move them."),
                new InformationRowOverlayItem([
                    new InformationOverlayRowCell(Figure(CreateDiceFigure(3, 3, "Roll Prompt")), 1.0),
                    new InformationOverlayRowCell(Text("Select a token to open the dice roll screen. This allows you to roll dice to move, play roll cards, and pay bail."), 1.8)
                ]),
                Text("After rolling, the token moves forward the amount rolled, and activates the effect of the space it lands on. Unless a token earns another roll, it becomes inactive, and cannot roll until your next turn"),
                Text("During your turn, you may also play cards you own using the card rail at the bottom and selecting the right timeline. Other actions such as developing properties, trading, and looking at information can be performed any time, not just during your turn"),
                Text("When no active tokens remain, Submit can be pressed to advance the turn to the next player.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Dice Rolls", [
                new InformationRowOverlayItem([
                    new InformationOverlayRowCell(Figure(CreateDiceFigure(4, 4, "Doubles")), 1.0),
                    new InformationOverlayRowCell(Text("Rolling doubles grants another roll. If a token rolls three doubles in a row, it attempts to go to Jail and become inactive. Rolling triples awards the player 3 jail passes, which are automatically used to block the token from going to Jail."), 1.8)
                ]),
                Text("Before rolling, special roll cards can be played to alter the result of your roll. For example, you may add a dice, double your total, or allow you to reroll. Cards that affect the number after the roll are applied in the order they were played."),
                Text("Some events in the game require the player to roll dice. In these situations, if doubles are rolled, then the extra roll happens immediately. The event then takes the total of all rolls as its value.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Board Spaces", [
                Text("Selecting a space will open a card-style information display, which provides details about that space. Most spaces are properties that can be owned by players, but some are special spaces with unique effects on gameplay."),
                new InformationRowOverlayItem([
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.Go, "Go"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.Jail, "Jail"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.Chance, "Chance"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.CommunityChest, "Chest"), 1.0)
                ]),
                new InformationRowOverlayItem([
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.Crime, "Crime"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.TimeMachine, "Time Machine"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.TravelToTheFuture, "Future"), 1.0),
                    new InformationOverlayRowCell(SpaceIconFigure(SpaceCategory.MultiversePortal, "Portal"), 1.0)
                ]),
                Text("Go is where everyone starts the game. Passing Go earns a $200 salary, while landing on Go grants an additional $100 bonus. Landing on Crime lets you choose an absent, non-bankrupt player on that board to steal $150 from. If no valid target exists, pay a $200 penalty instead. Landing on Jail immediately attempts to imprison you and end that token's turn. Pay $50 in bail or roll doubles to get out. If you fail to get out by you third turn in Jail, immediately pay $100 to get out instead."),
                Text("Landing on Time Machine forces you to roll a die, then travel that many months into the past. This will usually branch off a new timeline from the destination board because the past can't be changed. Landing on Multiverse Portal forces you to travel to another timeline of your choice. Landing on Travel To The Future makes you roll one die, then travel that many months into the future, paying $25 per month. Traveling to the future effectively removes the token until the timeline advances to the destination"),
                Text("Community Chest and Chance spaces require you to draw a card from the respective deck and resolve it immediately.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Properties And Rent", [
                Text("Every other tile is a property that can be bought and owned by players. Landing on an unowned property opens a choice to Leave, Buy, or Auction. Buy lets you buy the property for its listed price if you can afford it. Leave leaves the property unowned. Auction starts an auction where anyone present can put in a bid to buy it. If Force Auctions is enabled, the Leave option is removed."),
                Text("Properties are divided into streets, railroads, and utilities, each with different rules. Streets come in color groups. Owning all properties in a color group allows you to build houses on them, which increases the rent. Houses must be built evenly across the group. Properties with houses can still be traded, but they can still only be built if one player owns the whole group. If houses are forced into an unnatural state, they can only be bought or sold in a way that approaches a natural state. Railroads charge rent based on how many railroads you own. Utilities charge rent based on the dice roll that led you there, multiplied by 4 if you own one utility or 10 if you own both."),
                Text("All properties can be mortgaged to gain money. Mortgaged properties do not charge players that land on them. Unmortgaging requires paying the mortgage value back to the bank. Landing on another player's unmortgaged property charges you according to the property's current state. Property cards bold the currently applicable rate.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Auctions", [
                Text("Unless otherwise specified, the player who begins an auction is the host. Only players present on that timeline are entered into the auction. Bidding starts with the host, then proceeds through normal player order. On a turn, a bidder must raise the current bid or fold. Folded players may not reenter the auction. Players cannot bid more money than they currently have. The last player not to fold wins, pays their bid, and receives the property. The host receives a 10 percent payment, rounded down, for hosting the auction. The auction timer automatically folds the current bidder if it expires to keep the auction moving. The View button allows you to view the auctioned property in the world, but does not allow normal board actions.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Jail", [
                Text("When a token lands on the Jail space or rolls doubles three times in a row, an attempt is made to immediately imprison it. If a token is successfully imprisoned, then it is sent to Jail and becomes inactive for the rest of the turn."),
                Text("When a token is imprisoned, then you can pay a $50 bail to free it before rolling. If you choose not to pay the bail before rolling, then the token can also be freed immediately by rolling doubles. Otherwise, the token does not move and remains imprisoned. If a token fails to escape for three turns, you must pay a $100 fine to release the token for your next turn."),
                Text("If Jail Present is off, then an imprisoned token does not count as being present on the board, which is explained later."),
                Text("A token can also earn Jail Passes, which are automatically used to block imprisonment.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Cards", [
                Text("There are two types of tiles where players must draw a card when landing: Chance and Community Chest. Chance cards have a variety of effects that can alter the game in unpredictable ways. Community Chest cards either grant you a card you can play for a special ability or provide a monetary reward or punishment."),
                Text("The effect a card can be found in its description. Most cards are resolved immediately upon drawing, but some cards can be kept and later played by players. This latter type of card is stored in the player's hand on the relevant timeline."),
                new InformationRowOverlayItem([
                    new InformationOverlayRowCell(Figure(CreateHudCardFigure()), 1.0),
                    new InformationOverlayRowCell(Text("The card rail shows your held cards for the selected or relevant timeline's present board."), 1.8)
                ]),
                Text("When a token draws a card, a small card preview appears above that token so that other players can see it. It can be clicked for details. The card decks are infinite and never run out, with there always being a chance to draw any given card."),
            ]));

            spec.Add(new InformationSectionOverlayItem("Timelines", [
                Text("Every timeline is independent of the rest. They have their own tokens, properties, and banks, and actions on one timeline usually do not affect others. The rightmost board on a timeline is the present board where actions can happen, while the rest are past boards that cannot be changed."),
                Text("Each timeline advances to the next month or board once every turn cycle, on the turn of the player who created it. Some card effects can freeze timelines, which prevents the timeline from advancing and any tokens on it from becoming active. Timelines can also be ended rarely, which acts like deleting the timeline as it stops it from advancing or changing ever again."),
                Text("Some cards and the Multiverse Portal allow tokens to travel between timelines. They may bring money and cards along unless otherwise stated or disabled in game setup.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Board Presence", [
                Text("If a player has at least one token on a board, they are counted as present on that board. Otherwise they are absent. If the Jail Present game rule was disabled in the setup, then imprisoned tokens do not count toward board presence."),
                Text("In general, players can only affect boards they are present on, such as by attending auctions, developing property, and playing card, and trading. Some card effects and the Crime space also depend on board presence. Players can still collect rent on boards they are absent on.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Time Travel", [
                Text("The Time Machine and Travel to the Future spaces along with some cards allow players to travel through time."),
                Text("Traveling into the past follows the timeline arrow backwards, even if it goes to another timeline. The only exception is the first month 0 board, where traveling stops because there is no earlier board. Since the past cannot be changed, traveling into the past typically branches off a new timeline from the destination board. This creates a new timeline starting with the board that it was branched from, that advances on the turn of whoever caused the branch. The only exception to this is if there is already a timeline branched from the destination board that has not advanced. Then, tokens travel there rather than branching off another timeline."),
                Text("Traveling to the future is a bit different because the future does not exist yet. This will cause tokens to disappear until reappearing when destination exists, without branching new timelines. They will appear on any timeline that has their original board in their past, including timelines that were branched after the token began traveling.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Trading", [
                Text("Players can draft and negotiate trade deals to exchange money, properties, and cards using the Trade menu. Both players must agree to a trade for it to be ratified. Trades may be drafted across multiple timelines, however both players must be present on a timeline for any exchange to occur there. Players may only trade money, properties, and cards they own, including properties with houses built on them.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Bankruptcy", [
                Text("If a player has less than 0 capital in their bank on a timeline when the timeline advances, then they go bankrupt. This immediately disowns all their properties and deletes all their tokens on that board. Any timeline a player is bankrupt on acts as if it no longer exists for that player. They may not travel to, trade on, or affect any timeline they are bankrupt on."),
                Text("If the Hard Bankruptcies game rule was enabled in setup, then going bankrupt on any timeline means going bankrupt on all current and future timelines. This essentially eliminates that player from the game.")
            ]));

            spec.Add(new InformationSectionOverlayItem("Information", [
                Text("Most important information can be seen on boards in the world, but there are other helpful menus too. The bank buttons can be pressed on present boards to see that player's money, properties, cards, and tokens on that timeline. Present and past board backgrounds can be pressed to see that information for all players on that board. The Portfolio button allows you to quickly view your present holdings across all timelines."),
                Text("There is also an event log keeping track of important game events. Clicking on an event in the log may either send you to the relevant location or give more details. Pressing shift+~ will take you to an expanded event log storing the last 128 events.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("HUD And Keyboard", [
                Text("The permanent HUD stays fixed to the screen. The left side is the timeline card rail. The right side has Submit, Trade, Portfolio, Autoroll, Rules, and Settings."),
                Text("Default navigation uses A/D for previous/next, W/S for up/down, Shift for faster movement or skipping groups, and Enter to press the selected control. Settings > Controls shows the current bindings and allows rebinding most keys."),
                Text("Common default hotkeys: Y Submit, T Trade, P Portfolio, O Autoroll, / Rules, Esc Settings/back, B board focus or world return, C card focus or timeline sync, Tab next active token, and 1-0 quick card or player/bank selection."),
                Text("Camera defaults: arrow keys pan, + and - zoom, R resets, right mouse drag pans, and F11 toggles fullscreen. Ctrl+S saves to the current slot, Ctrl+R resets the current settings submenu, and Alt+F4 closes the app."),
                Text("Keyboard selection can be disabled in Game Options. Hotkeys still work, but selection movement is disabled. This is useful for players who prefer mostly mouse control.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            spec.Add(new InformationSectionOverlayItem("Settings And Testing", [
                Text("Settings contains Game Options, Video Options, Controls, Save Game, Save As, Quit to Main Menu, and Quit to Desktop. Save buttons are inactive when no playable game is loaded."),
                Text("Game Options include keyboard selection navigation, HUD event log visibility, autosave after turn, camera feel sliders, and autoroll pacing sliders."),
                Text("Video Options include dice roll animations, token movement animations, and visual theme. Current themes include Classic, Red-Green Safe, and Light."),
                Text("Controls lets you rebind most gameplay keys. Click a binding, then press the key or mouse button to assign it. Escape cancels rebinding; reserved safety controls cannot be rebound.")
            ])
            {
                IsExpandedByDefault = false,
                BorderBrush = InformationSectionAlternateBorder
            });

            return spec;
        }

        private static InformationTextOverlayItem Text(string text)
        {
            return new InformationTextOverlayItem(text);
        }

        private InformationFigureOverlayItem SpaceIconFigure(SpaceCategory category, string caption)
        {
            return Figure(CreateSpaceIconFigure(category, caption));
        }

        private InformationFigureOverlayItem Figure(FrameworkElement visual)
        {
            return new InformationFigureOverlayItem(() => visual)
            {
                Width = visual.Width,
                Height = visual.Height,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent
            };
        }

        private FrameworkElement CreateSpaceIconFigure(SpaceCategory category, string caption)
        {
            const double iconSize = 132.0;
            const double figureWidth = 168.0;
            const double figureHeight = 190.0;

            StackPanel stack = CreateFigureStack(figureWidth, figureHeight);
            stack.Children.Add(new Rectangle
            {
                Width = iconSize,
                Height = iconSize,
                Fill = _spaceBrushFactory.DrawSpaceIcon(category, 1, InformationPanelBackground),
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false
            });
            stack.Children.Add(CreateFigureCaption(caption));
            return stack;
        }

        private FrameworkElement CreateDiceFigure(int dieA, int dieB, string caption)
        {
            const double dieSize = 82.0;
            const double figureWidth = 216.0;
            const double figureHeight = 142.0;

            StackPanel stack = CreateFigureStack(figureWidth, figureHeight);
            StackPanel diceRow = new()
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            diceRow.Children.Add(new Rectangle
            {
                Width = dieSize,
                Height = dieSize,
                Fill = GameVisualDrawingHelpers.CreateDieBrush(dieA, dieSize, dieSize),
                Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
                IsHitTestVisible = false
            });
            diceRow.Children.Add(new Rectangle
            {
                Width = dieSize,
                Height = dieSize,
                Fill = GameVisualDrawingHelpers.CreateDieBrush(dieB, dieSize, dieSize),
                Margin = new Thickness(10.0, 0.0, 0.0, 0.0),
                IsHitTestVisible = false
            });
            stack.Children.Add(diceRow);
            stack.Children.Add(CreateFigureCaption(caption));
            return stack;
        }

        private FrameworkElement CreateHudCardFigure()
        {
            const double figureWidth = 228.0;
            const double figureHeight = 154.0;
            const double cardWidth = 70.0;
            const double cardHeight = 104.0;

            Canvas canvas = new()
            {
                Width = figureWidth,
                Height = figureHeight,
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };

            for (int i = 0; i < 5; ++i)
            {
                Rectangle card = new()
                {
                    Width = cardWidth,
                    Height = cardHeight,
                    RadiusX = 8.0,
                    RadiusY = 8.0,
                    Fill = CardWhite[1],
                    Stroke = BorderBlack,
                    StrokeThickness = 3.0,
                    IsHitTestVisible = false
                };
                Canvas.SetLeft(card, 18.0 + i * 30.0);
                Canvas.SetTop(card, i == 2 ? 8.0 : 34.0);
                Panel.SetZIndex(card, i == 2 ? 10 : 5 - i);
                canvas.Children.Add(card);
            }

            TextBlock caption = CreateFigureCaption("Card Rail");
            canvas.Children.Add(caption);
            caption.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(caption, (figureWidth - caption.DesiredSize.Width) / 2.0);
            Canvas.SetTop(caption, figureHeight - caption.DesiredSize.Height);
            return canvas;
        }

        private static StackPanel CreateFigureStack(double width, double height)
        {
            return new StackPanel
            {
                Width = width,
                Height = height,
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Background = Brushes.Transparent,
                IsHitTestVisible = false
            };
        }

        private TextBlock CreateFigureCaption(string caption)
        {
            return new TextBlock
            {
                Text = caption,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 20.0,
                FontWeight = FontWeights.SemiBold,
                Foreground = LogoWhite[2],
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0.0, 10.0, 0.0, 0.0),
                IsHitTestVisible = false
            };
        }
    }
}
