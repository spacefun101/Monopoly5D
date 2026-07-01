using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed partial class SpaceBrushFactory
    {
        private readonly GameState _state;
        private readonly GameVisualLayout _layout;
        private readonly GameVisualTheme _theme;
        private readonly double _pixelsPerDip;

        private int BoardSpaceWidth => _layout.BoardSpaceWidth;
        private int BoardSpaceHeight => _layout.BoardSpaceHeight;
        private double BigBorderWidth => _layout.BigBorderWidth;
        private double SmallBorderWidth => _layout.SmallBorderWidth;
        private int HouseWidth => _layout.HouseWidth;
        private int HotelWidth => _layout.HotelWidth;
        private (int, int)[] HouseLocations => _layout.HouseLocations;
        private Brush[][] OwnerColors => _theme.OwnerColors;
        private Brush[][] StreetColors => _theme.StreetColors;
        private Brush[] BoardLightGreen => _theme.BoardLightGreen;
        private Brush[] LogoWhite => _theme.LogoWhite;
        private Brush[] ChanceAmber => _theme.ChanceAmber;
        private Brush[] ChanceAmberGlow => _theme.ChanceAmberGlow;
        private Brush[] RailSteel => _theme.RailSteel;
        private Brush[] RailSteelGlow => _theme.RailSteelGlow;
        private Brush[] PowerGold => _theme.PowerGold;
        private Brush[] PowerGoldGlow => _theme.PowerGoldGlow;
        private Brush[] WaterBlue => _theme.WaterBlue;
        private Brush[] WaterBlueGlow => _theme.WaterBlueGlow;
        private Brush[] CrimeIndigo => _theme.CrimeIndigo;
        private Brush[] CrimeIndigoGlow => _theme.CrimeIndigoGlow;
        private Brush[] CommunityChestTeal => _theme.CommunityChestTeal;
        private Brush[] CommunityChestTealGlow => _theme.CommunityChestTealGlow;
        private Brush[] CommunityChestGlyphWhite => _theme.CommunityChestGlyphWhite;
        private Brush[] FutureTicketCyan => _theme.FutureTicketCyan;
        private Brush[] FutureTicketCyanGlow => _theme.FutureTicketCyanGlow;
        private Brush[] FutureTicketCoreWhite => _theme.FutureTicketCoreWhite;
        private Brush[] GoRocketGreen => _theme.GoRocketGreen;
        private Brush[] GoRocketTrimGreen => _theme.GoRocketTrimGreen;
        private Brush[] GoRocketWindowWhite => _theme.GoRocketWindowWhite;
        private Brush[] GoRocketFlameYellow => _theme.GoRocketFlameYellow;
        private Brush[] GoArrowRed => _theme.GoArrowRed;
        private Brush[] JailFrameOrange => _theme.JailFrameOrange;
        private Brush[] JailBarCream => _theme.JailBarCream;
        private Brush[] TimeMachineCyan => _theme.TimeMachineCyan;
        private Brush[] TimeMachineCyanGlow => _theme.TimeMachineCyanGlow;
        private Brush[] TimeMachineCoreWhite => _theme.TimeMachineCoreWhite;
        private Brush[] PortalPurple => _theme.PortalIndigo;
        private Brush[] PortalPurpleGlow => _theme.PortalIndigoGlow;
        private Brush[] PortalCoreWhite => _theme.PortalCoreWhite;
        private Brush[] HouseGreen => _theme.HouseGreen;
        private Brush[] HotelRed => _theme.HotelRed;
        private Brush BorderBlack => _theme.BorderBlack;
        private Typeface LogoTypeface => _theme.LogoTypeface;
        private Typeface LightningTypeface => _theme.LightningTypeface;
        private Typeface WaterTypeface => _theme.WaterTypeface;
        private double PixelsPerDip => _pixelsPerDip;

        private readonly Dictionary<(SpaceCategory, byte, byte, byte), Brush> _tileBrushCache = [];

        public SpaceBrushFactory(GameState state, GameVisualLayout layout, GameVisualTheme theme, double pixelsPerDip)
        {
            _state = state;
            _layout = layout;
            _theme = theme;
            _pixelsPerDip = pixelsPerDip;
        }
        private Geometry CreateCenteredGlyphGeometry(string glyph, Typeface typeface, double fontSize,
            Rect bounds, double scaleX = 1.0, double scaleY = 1.0, double rotation = 0.0)
            => GameVisualDrawingHelpers.CreateCenteredGlyphGeometry(glyph, typeface, fontSize, bounds, BorderBlack, PixelsPerDip, scaleX, scaleY, rotation);

        public void ClearCache()
        {
            _tileBrushCache.Clear();
        }
        public Brush DrawSpace(Board board, byte position, byte shading)
        {
            if (_tileBrushCache.TryGetValue((_state.Spaces[position].Category, 
                board.Owners[position], board.PropertyValues[position], shading), out var cached))
                return cached;

            Brush brush;
            Space space = _state.Spaces[position];
            // First check if the space is a street
            if (space.Buildable)
            {
                brush = DrawStreet(board, position, shading);
            }
            else
            {
                // Use appropriate method to draw the space
                brush = space.Category switch
                {
                    SpaceCategory.Railroad => DrawRailroad(board, position, shading),
                    SpaceCategory.ElectricCompany => DrawElectricCompany(board, position, shading),
                    SpaceCategory.WaterWorks => DrawWaterWorks(board, position, shading),
                    SpaceCategory.Chance => DrawChance(shading),
                    SpaceCategory.CommunityChest => DrawCommunityChest(shading),
                    SpaceCategory.Go => DrawGo(shading),
                    SpaceCategory.Crime => DrawCrime(shading),
                    SpaceCategory.Jail => DrawJail(shading),
                    SpaceCategory.TimeMachine => DrawTimeMachine(shading),
                    SpaceCategory.MultiversePortal => DrawMultiversePortal(shading),
                    SpaceCategory.TravelToTheFuture => DrawTravelToTheFuture(shading),
                    _ => new DrawingBrush(CreateSpaceTile(shading, false)) { Stretch = Stretch.Fill },
                };
            }
            // Freeze brush for performance
            brush.Freeze();
            _tileBrushCache.Add((_state.Spaces[position].Category, board.Owners[position], board.PropertyValues[position], shading), brush);
            return brush;
        }

        // Creates a space with the background color and border for visuals to be added
        public DrawingGroup CreatePropertyTile(Board board, byte position, byte shading)
        {
            // Create a container for the space face
            Brush backgroundColor = board.Owners[position] == 255 ? BoardLightGreen[shading] :
                OwnerColors[board.Owners[position]][shading];
            RectangleGeometry border = new(new Rect(0, 0, BoardSpaceWidth, BoardSpaceHeight));
            RectangleGeometry background = new(new Rect(BigBorderWidth, BigBorderWidth, 
                BoardSpaceWidth - 2 * BigBorderWidth, BoardSpaceHeight - 2 * BigBorderWidth));

            DrawingGroup group = new();

            group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
            group.Children.Add(new GeometryDrawing(backgroundColor, null, background));

            return group;
        }

        public DrawingGroup CreateSpaceTile(byte shading, bool corner)
        {
            // Create a container for the space face
            Brush backgroundColor = BoardLightGreen[shading];
            RectangleGeometry border = corner ? new(new Rect(0, 0, BoardSpaceHeight, BoardSpaceHeight)) : new(new Rect(0, 0, BoardSpaceWidth, BoardSpaceHeight));
            RectangleGeometry background = corner ? new(new Rect(BigBorderWidth, BigBorderWidth, BoardSpaceHeight - 2 * BigBorderWidth, BoardSpaceHeight - 2 * BigBorderWidth))
                : new(new Rect(BigBorderWidth, BigBorderWidth, BoardSpaceWidth - 2 * BigBorderWidth, BoardSpaceHeight - 2 * BigBorderWidth));

            DrawingGroup group = new();

            group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
            group.Children.Add(new GeometryDrawing(backgroundColor, null, background));

            return group;
        }

        private Rect GetEdgeIconBounds(double margin = 4.0)
        {
            return new Rect(margin, margin, BoardSpaceWidth - 2 * margin, BoardSpaceWidth - 2 * margin);
        }

        private Rect GetCornerIconBounds(double margin = 12.0)
        {
            return new Rect(margin, margin, BoardSpaceHeight - 2 * margin, BoardSpaceHeight - 2 * margin);
        }
        private void AddBorderedRectangle(DrawingGroup group, Rect rect, Brush fill, double cornerRadius = 0.0, double inset = 1.0)
        {
            RectangleGeometry border = new(rect, cornerRadius, cornerRadius);
            Rect innerRect = new(
                rect.X + inset,
                rect.Y + inset,
                Math.Max(0.0, rect.Width - 2 * inset),
                Math.Max(0.0, rect.Height - 2 * inset));
            RectangleGeometry inner = new(
                innerRect,
                Math.Max(0.0, cornerRadius - inset * 0.5),
                Math.Max(0.0, cornerRadius - inset * 0.5));

            group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
            group.Children.Add(new GeometryDrawing(fill, null, inner));
        }

        private void AddBorderedEllipse(DrawingGroup group, Point center, double radiusX, double radiusY, Brush fill, double inset = 1.0)
        {
            EllipseGeometry border = new(center, radiusX, radiusY);
            EllipseGeometry inner = new(center, Math.Max(0.0, radiusX - inset), Math.Max(0.0, radiusY - inset));

            group.Children.Add(new GeometryDrawing(BorderBlack, null, border));
            group.Children.Add(new GeometryDrawing(fill, null, inner));
        }

        private void AddBorderedGeometry(DrawingGroup group, Geometry borderGeometry, Geometry innerGeometry, Brush fill)
        {
            group.Children.Add(new GeometryDrawing(BorderBlack, null, borderGeometry));
            group.Children.Add(new GeometryDrawing(fill, null, innerGeometry));
        }
    }
}


