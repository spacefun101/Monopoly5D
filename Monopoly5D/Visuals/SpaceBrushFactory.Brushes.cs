using System.Windows;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed partial class SpaceBrushFactory
    {
        public Brush DrawStreet(Board board, byte position, byte shading)
        {
            // Set up space to draw on
            DrawingGroup group = CreatePropertyTile(board, position, shading);

            // If mortgaged, return just the background
            if (board.PropertyValues[position] == 0)
                return new DrawingBrush(group) { Stretch = Stretch.Fill };

            // Draw street color
            Brush streetcolor = StreetColors[(int)_state.Spaces[position].Category][shading];

            group.Children.Add(new GeometryDrawing(BorderBlack, null, new RectangleGeometry(new Rect(0, 0, BoardSpaceWidth, BoardSpaceWidth + BigBorderWidth))));
            group.Children.Add(new GeometryDrawing(streetcolor, null, new RectangleGeometry(new Rect(BigBorderWidth, BigBorderWidth,
                BoardSpaceWidth - 2 * BigBorderWidth, BoardSpaceWidth - 2 * BigBorderWidth))));

            // If no houses or hotels, return the group
            if (board.PropertyValues[position] < 3)
                return new DrawingBrush(group) { Stretch = Stretch.Fill };

            // Draw hotel
            if (board.PropertyValues[position] == 7)
            {
                group.Children.Add(new GeometryDrawing(BorderBlack, null,
                    new RectangleGeometry(new Rect(HouseLocations[4].Item1, HouseLocations[4].Item2, HotelWidth, HotelWidth))));
                group.Children.Add(new GeometryDrawing(HotelRed[shading], null,
                    new RectangleGeometry(new Rect(HouseLocations[4].Item1 + BigBorderWidth, HouseLocations[4].Item2 + BigBorderWidth,
                    HotelWidth - 2 * BigBorderWidth, HotelWidth - 2 * BigBorderWidth))));
                return new DrawingBrush(group) { Stretch = Stretch.Fill };
            }

            // Draw houses
            for (int i = 0; i < board.PropertyValues[position] - 2; ++i)
            {
                group.Children.Add(new GeometryDrawing(BorderBlack, null,
                    new RectangleGeometry(new Rect(HouseLocations[i].Item1, HouseLocations[i].Item2, HouseWidth, HouseWidth))));
                group.Children.Add(new GeometryDrawing(HouseGreen[shading], null,
                    new RectangleGeometry(new Rect(HouseLocations[i].Item1 + SmallBorderWidth, HouseLocations[i].Item2 + SmallBorderWidth,
                    HouseWidth - 2 * SmallBorderWidth, HouseWidth - 2 * SmallBorderWidth))));
            }

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawRailroad(Board board, byte position, byte shading)
        {
            DrawingGroup group = CreatePropertyTile(board, position, shading);

            if (board.PropertyValues[position] == 0)
            {
                group.Freeze();
                return new DrawingBrush(group) { Stretch = Stretch.Fill };
            }

            AddRailroadArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawElectricCompany(Board board, byte position, byte shading)
        {
            DrawingGroup group = CreatePropertyTile(board, position, shading);

            if (board.PropertyValues[position] == 0)
            {
                group.Freeze();
                return new DrawingBrush(group) { Stretch = Stretch.Fill };
            }

            AddElectricCompanyArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawWaterWorks(Board board, byte position, byte shading)
        {
            DrawingGroup group = CreatePropertyTile(board, position, shading);

            if (board.PropertyValues[position] == 0)
            {
                group.Freeze();
                return new DrawingBrush(group) { Stretch = Stretch.Fill };
            }

            AddWaterWorksArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawChance(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, false);
            AddChanceArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawCommunityChest(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, false);
            AddCommunityChestArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawGo(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, true);
            AddBoardOrientedCornerArt(group, SpaceCategory.Go, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawCrime(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, false);
            AddCrimeArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }

        private Brush DrawJail(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, true);
            AddBoardOrientedCornerArt(group, SpaceCategory.Jail, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawTimeMachine(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, true);
            AddBoardOrientedCornerArt(group, SpaceCategory.TimeMachine, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawMultiversePortal(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, true);
            AddBoardOrientedCornerArt(group, SpaceCategory.MultiversePortal, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }
        public Brush DrawTravelToTheFuture(byte shading)
        {
            DrawingGroup group = CreateSpaceTile(shading, false);
            AddFutureTicketArt(group, shading);

            group.Freeze();
            return new DrawingBrush(group) { Stretch = Stretch.Fill };
        }

        public Brush DrawPropertyIcon(SpaceCategory category, byte shading, Brush? backgroundBrush = null)
        {
            return DrawSpaceIcon(category, shading, backgroundBrush);
        }

        public Brush DrawSpaceIcon(SpaceCategory category, byte shading, Brush? backgroundBrush = null)
        {
            DrawingGroup artGroup = new();

            switch (category)
            {
                case SpaceCategory.Railroad:
                    AddRailroadArt(artGroup, shading);
                    break;
                case SpaceCategory.ElectricCompany:
                    AddElectricCompanyArt(artGroup, shading);
                    break;
                case SpaceCategory.WaterWorks:
                    AddWaterWorksArt(artGroup, shading);
                    break;
                case SpaceCategory.Chance:
                    AddChanceArt(artGroup, shading);
                    break;
                case SpaceCategory.CommunityChest:
                    AddCommunityChestArt(artGroup, shading);
                    break;
                case SpaceCategory.Go:
                    AddBoardOrientedCornerArt(artGroup, category, shading, backgroundBrush);
                    break;
                case SpaceCategory.Crime:
                    AddCrimeArt(artGroup, shading, backgroundBrush);
                    break;
                case SpaceCategory.Jail:
                    AddBoardOrientedCornerArt(artGroup, category, shading, backgroundBrush);
                    break;
                case SpaceCategory.TimeMachine:
                    AddBoardOrientedCornerArt(artGroup, category, shading, backgroundBrush);
                    break;
                case SpaceCategory.MultiversePortal:
                    AddBoardOrientedCornerArt(artGroup, category, shading, backgroundBrush);
                    break;
                case SpaceCategory.TravelToTheFuture:
                    AddFutureTicketArt(artGroup, shading);
                    break;
            }

            double iconSurfaceSize = Math.Max(BoardSpaceWidth, BoardSpaceHeight);
            DrawingGroup group = new();
            group.Children.Add(new GeometryDrawing(
                Brushes.Transparent,
                null,
                new RectangleGeometry(new Rect(0, 0, iconSurfaceSize, iconSurfaceSize))));

            Rect artBounds = artGroup.Bounds;
            if (!artBounds.IsEmpty && artBounds.Width > 0.0 && artBounds.Height > 0.0)
            {
                double targetPadding = iconSurfaceSize * 0.02;
                double targetSize = iconSurfaceSize - 2.0 * targetPadding;
                double scale = Math.Min(targetSize / artBounds.Width, targetSize / artBounds.Height);

                TransformGroup transform = new();
                transform.Children.Add(new TranslateTransform(
                    -(artBounds.X + artBounds.Width / 2.0),
                    -(artBounds.Y + artBounds.Height / 2.0)));
                transform.Children.Add(new ScaleTransform(scale, scale));
                transform.Children.Add(new TranslateTransform(iconSurfaceSize / 2.0, iconSurfaceSize / 2.0));

                artGroup.Transform = transform;
                group.Children.Add(artGroup);
            }

            group.Freeze();
            DrawingBrush brush = new(group)
            {
                Stretch = Stretch.Fill
            };
            brush.Freeze();
            return brush;
        }

        private void AddBoardOrientedCornerArt(DrawingGroup group, SpaceCategory category, byte shading, Brush? backgroundBrush = null)
        {
            DrawingGroup artGroup = new();

            switch (category)
            {
                case SpaceCategory.Go:
                    AddGoArt(artGroup, shading);
                    break;
                case SpaceCategory.Jail:
                    AddJailArt(artGroup, shading, backgroundBrush);
                    break;
                case SpaceCategory.TimeMachine:
                    AddTimeMachineArt(artGroup, shading, backgroundBrush);
                    break;
                case SpaceCategory.MultiversePortal:
                    AddMultiversePortalArt(artGroup, shading, backgroundBrush);
                    break;
                default:
                    return;
            }

            int rotation = GetCornerBoardRotation(category);
            if (rotation != 0)
            {
                double center = BoardSpaceHeight / 2.0;
                artGroup.Transform = new RotateTransform(90.0 * rotation, center, center);
            }

            group.Children.Add(artGroup);
        }

        private static int GetCornerBoardRotation(SpaceCategory category)
        {
            return category switch
            {
                SpaceCategory.Go => 0,
                SpaceCategory.Jail => 1,
                SpaceCategory.TimeMachine => 2,
                SpaceCategory.MultiversePortal => 3,
                _ => 0
            };
        }
    }
}
