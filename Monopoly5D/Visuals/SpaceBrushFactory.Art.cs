using System;
using System.Windows;
using System.Windows.Media;

namespace Monopoly5D
{
    internal sealed partial class SpaceBrushFactory
    {
        private void AddChanceArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds(1.0);
            Brush shadowBrush = ChanceAmber[shading];
            Brush fillBrush = ChanceAmberGlow[shading];
            Rect glyphBounds = new(icon.X, icon.Y - 0.5, icon.Width, icon.Height + 1.0);

            Geometry shadowGeometry = CreateCenteredGlyphGeometry("?", LogoTypeface, 34,
                new Rect(glyphBounds.X + 1.4, glyphBounds.Y + 1.4, glyphBounds.Width, glyphBounds.Height),
                1.08, 1.18, 0.0);
            Geometry questionGeometry = CreateCenteredGlyphGeometry("?", LogoTypeface, 34,
                glyphBounds,
                1.08, 1.18, 0.0);
            Pen outline = new(BorderBlack, 1.7)
            {
                LineJoin = PenLineJoin.Round
            };
            outline.Freeze();

            group.Children.Add(new GeometryDrawing(shadowBrush, null, shadowGeometry));
            group.Children.Add(new GeometryDrawing(fillBrush, outline, questionGeometry));
        }
        private void AddCommunityChestArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds(2.0);
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = CommunityChestTeal[shading];
            Brush trimBrush = CommunityChestTealGlow[shading];
            Brush glyphBrush = CommunityChestGlyphWhite[shading];

            Rect crate = new(left + 0.03 * width, top + 0.17 * height, 0.94 * width, 0.74 * height);
            Rect face = new(left + 0.08 * width, top + 0.22 * height, 0.84 * width, 0.64 * height);

            AddBorderedRectangle(group, crate, bodyBrush, 5.0, 1.0);
            AddBorderedRectangle(group, face, trimBrush, 4.0, 0.9);

            AddBorderedEllipse(group, new Point(left + 0.20 * width, top + 0.34 * height), 0.07 * width, 0.07 * height, bodyBrush, 0.6);
            AddBorderedEllipse(group, new Point(left + 0.80 * width, top + 0.34 * height), 0.07 * width, 0.07 * height, bodyBrush, 0.6);
            AddBorderedEllipse(group, new Point(left + 0.20 * width, top + 0.74 * height), 0.07 * width, 0.07 * height, bodyBrush, 0.6);
            AddBorderedEllipse(group, new Point(left + 0.80 * width, top + 0.74 * height), 0.07 * width, 0.07 * height, bodyBrush, 0.6);

            Rect glyphBounds = new(left + 0.28 * width, top + 0.30 * height, 0.44 * width, 0.48 * height);
            Geometry dollarGeometry = CreateCenteredGlyphGeometry("$", LogoTypeface, 26,
                glyphBounds,
                1.0, 1.08, 0.0);
            Pen outline = new(BorderBlack, 1.2)
            {
                LineJoin = PenLineJoin.Round
            };
            outline.Freeze();

            group.Children.Add(new GeometryDrawing(glyphBrush, outline, dollarGeometry));
        }
        private void AddRailroadArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = RailSteel[shading];
            Brush trimBrush = RailSteelGlow[shading];

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.10 * width, top + 0.86 * height),
                    new Point(left + 0.28 * width, top + 0.60 * height),
                    new Point(left + 0.40 * width, top + 0.60 * height),
                    new Point(left + 0.30 * width, top + 0.86 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.14 * width, top + 0.84 * height),
                    new Point(left + 0.28 * width, top + 0.63 * height),
                    new Point(left + 0.37 * width, top + 0.63 * height),
                    new Point(left + 0.28 * width, top + 0.84 * height)),
                bodyBrush);

            AddBorderedEllipse(group, new Point(left + 0.50 * width, top + 0.72 * height), 0.13 * width, 0.13 * height, bodyBrush, 0.8);
            AddBorderedEllipse(group, new Point(left + 0.78 * width, top + 0.72 * height), 0.13 * width, 0.13 * height, bodyBrush, 0.8);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.22 * width, top + 0.14 * height),
                    new Point(left + 0.41 * width, top + 0.14 * height),
                    new Point(left + 0.46 * width, top + 0.20 * height),
                    new Point(left + 0.38 * width, top + 0.42 * height),
                    new Point(left + 0.27 * width, top + 0.42 * height),
                    new Point(left + 0.18 * width, top + 0.20 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.25 * width, top + 0.17 * height),
                    new Point(left + 0.39 * width, top + 0.17 * height),
                    new Point(left + 0.42 * width, top + 0.21 * height),
                    new Point(left + 0.36 * width, top + 0.39 * height),
                    new Point(left + 0.29 * width, top + 0.39 * height),
                    new Point(left + 0.22 * width, top + 0.21 * height)),
                bodyBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.63 * width, top + 0.40 * height),
                    new Point(left + 0.57 * width, top + 0.30 * height),
                    new Point(left + 0.57 * width, top + 0.19 * height),
                    new Point(left + 0.63 * width, top + 0.09 * height),
                    new Point(left + 0.91 * width, top + 0.09 * height),
                    new Point(left + 0.91 * width, top + 0.20 * height),
                    new Point(left + 0.84 * width, top + 0.40 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.65 * width, top + 0.38 * height),
                    new Point(left + 0.59 * width, top + 0.29 * height),
                    new Point(left + 0.59 * width, top + 0.20 * height),
                    new Point(left + 0.65 * width, top + 0.11 * height),
                    new Point(left + 0.89 * width, top + 0.11 * height),
                    new Point(left + 0.89 * width, top + 0.19 * height),
                    new Point(left + 0.82 * width, top + 0.38 * height)),
                bodyBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.18 * width, top + 0.38 * height),
                    new Point(left + 0.91 * width, top + 0.38 * height),
                    new Point(left + 0.82 * width, top + 0.51 * height),
                    new Point(left + 0.91 * width, top + 0.64 * height),
                    new Point(left + 0.18 * width, top + 0.64 * height),
                    new Point(left + 0.09 * width, top + 0.51 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.19 * width, top + 0.40 * height),
                    new Point(left + 0.87 * width, top + 0.40 * height),
                    new Point(left + 0.79 * width, top + 0.51 * height),
                    new Point(left + 0.87 * width, top + 0.62 * height),
                    new Point(left + 0.19 * width, top + 0.62 * height),
                    new Point(left + 0.12 * width, top + 0.51 * height)),
                bodyBrush);

            AddBorderedRectangle(group, new Rect(left + 0.66 * width, top + 0.18 * height, 0.15 * width, 0.12 * height), trimBrush, 1.0, 0.5);
        }
        private void AddElectricCompanyArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush shadowBrush = PowerGold[shading];
            Brush fillBrush = PowerGoldGlow[shading];
            Rect glyphBounds = new(left + 0.18 * width, top + 0.12 * height, 0.60 * width, 0.68 * height);

            Geometry shadowGeometry = CreateCenteredGlyphGeometry("\U0001F5F2", LightningTypeface, 30,
                new Rect(glyphBounds.X + 1.2, glyphBounds.Y - 1.2, glyphBounds.Width, glyphBounds.Height),
                1.0, 1.0, -75.0);
            Geometry boltGeometry = CreateCenteredGlyphGeometry("\U0001F5F2", LightningTypeface, 30,
                glyphBounds,
                1.0, 1.0, -75.0);
            Pen outline = new(BorderBlack, 1.5)
            {
                LineJoin = PenLineJoin.Round
            };
            outline.Freeze();

            group.Children.Add(new GeometryDrawing(shadowBrush, null, shadowGeometry));
            group.Children.Add(new GeometryDrawing(fillBrush, outline, boltGeometry));

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.22 * width, top + 0.67 * height), 0.08 * width, 0.08 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.22 * width, top + 0.67 * height), 0.05 * width, 0.05 * height),
                shadowBrush);
            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.78 * width, top + 0.28 * height), 0.06 * width, 0.06 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.78 * width, top + 0.28 * height), 0.038 * width, 0.038 * height),
                fillBrush);
            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.68 * width, top + 0.12 * height), 0.045 * width, 0.045 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.68 * width, top + 0.12 * height), 0.028 * width, 0.028 * height),
                fillBrush);
        }
        private void AddWaterWorksArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush shadowBrush = WaterBlue[shading];
            Brush fillBrush = WaterBlueGlow[shading];
            Rect glyphBounds = new(left + 0.18 * width, top + 0.10 * height, 0.60 * width, 0.72 * height);

            Geometry shadowGeometry = CreateCenteredGlyphGeometry("\U0001F322", WaterTypeface, 28,
                new Rect(glyphBounds.X + 1.2, glyphBounds.Y + 1.2, glyphBounds.Width, glyphBounds.Height),
                0.9, 1.2, 0.0);
            Geometry dropGeometry = CreateCenteredGlyphGeometry("\U0001F322", WaterTypeface, 28,
                glyphBounds,
                0.9, 1.2, 0.0);
            Pen outline = new(BorderBlack, 1.5)
            {
                LineJoin = PenLineJoin.Round
            };
            outline.Freeze();

            group.Children.Add(new GeometryDrawing(shadowBrush, null, shadowGeometry));
            group.Children.Add(new GeometryDrawing(fillBrush, outline, dropGeometry));

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.26 * width, top + 0.72 * height), 0.12 * width, 0.12 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.26 * width, top + 0.72 * height), 0.08 * width, 0.08 * height),
                shadowBrush);
            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.76 * width, top + 0.20 * height), 0.07 * width, 0.07 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.76 * width, top + 0.20 * height), 0.04 * width, 0.04 * height),
                fillBrush);
            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.25 * width, top + 0.11 * height), 0.06 * width, 0.06 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.25 * width, top + 0.11 * height), 0.03 * width, 0.03 * height),
                fillBrush);
        }
        private void AddCrimeArt(DrawingGroup group, byte shading, Brush? backgroundBrush = null)
        {
            Rect icon = GetEdgeIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = CrimeIndigo[shading];
            Brush trimBrush = CrimeIndigoGlow[shading];
            Brush cutoutBrush = backgroundBrush ?? BoardLightGreen[shading];

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.12 * width, top + 0.30 * height),
                    new Point(left + 0.26 * width, top + 0.18 * height),
                    new Point(left + 0.44 * width, top + 0.24 * height),
                    new Point(left + 0.56 * width, top + 0.24 * height),
                    new Point(left + 0.74 * width, top + 0.18 * height),
                    new Point(left + 0.88 * width, top + 0.30 * height),
                    new Point(left + 0.78 * width, top + 0.66 * height),
                    new Point(left + 0.22 * width, top + 0.66 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.16 * width, top + 0.32 * height),
                    new Point(left + 0.28 * width, top + 0.22 * height),
                    new Point(left + 0.45 * width, top + 0.27 * height),
                    new Point(left + 0.55 * width, top + 0.27 * height),
                    new Point(left + 0.72 * width, top + 0.22 * height),
                    new Point(left + 0.84 * width, top + 0.32 * height),
                    new Point(left + 0.75 * width, top + 0.62 * height),
                    new Point(left + 0.25 * width, top + 0.62 * height)),
                bodyBrush);

            AddBorderedRectangle(group, new Rect(left + 0.06 * width, top + 0.36 * height, 0.14 * width, 0.06 * height), trimBrush, 1.0, 0.6);
            AddBorderedRectangle(group, new Rect(left + 0.80 * width, top + 0.36 * height, 0.14 * width, 0.06 * height), trimBrush, 1.0, 0.6);
            AddBorderedEllipse(group, new Point(left + 0.34 * width, top + 0.42 * height), 0.10 * width, 0.08 * height, cutoutBrush, 0.7);
            AddBorderedEllipse(group, new Point(left + 0.66 * width, top + 0.42 * height), 0.10 * width, 0.08 * height, cutoutBrush, 0.7);
            AddBorderedRectangle(group, new Rect(left + 0.42 * width, top + 0.54 * height, 0.16 * width, 0.05 * height), trimBrush, 1.0, 0.5);
        }
        private void AddFutureTicketArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetEdgeIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = FutureTicketCyan[shading];
            Brush trimBrush = FutureTicketCyanGlow[shading];
            Brush coreBrush = FutureTicketCoreWhite[shading];

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.16 * width, top + 0.24 * height),
                    new Point(left + 0.84 * width, top + 0.24 * height),
                    new Point(left + 0.96 * width, top + 0.38 * height),
                    new Point(left + 0.96 * width, top + 0.62 * height),
                    new Point(left + 0.84 * width, top + 0.76 * height),
                    new Point(left + 0.16 * width, top + 0.76 * height),
                    new Point(left + 0.04 * width, top + 0.62 * height),
                    new Point(left + 0.04 * width, top + 0.38 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.19 * width, top + 0.27 * height),
                    new Point(left + 0.81 * width, top + 0.27 * height),
                    new Point(left + 0.92 * width, top + 0.39 * height),
                    new Point(left + 0.92 * width, top + 0.61 * height),
                    new Point(left + 0.81 * width, top + 0.73 * height),
                    new Point(left + 0.19 * width, top + 0.73 * height),
                    new Point(left + 0.08 * width, top + 0.61 * height),
                    new Point(left + 0.08 * width, top + 0.39 * height)),
                bodyBrush);

            AddBorderedRectangle(group, new Rect(left + 0.18 * width, top + 0.36 * height, 0.22 * width, 0.12 * height), trimBrush, 1.0, 0.6);
            AddBorderedRectangle(group, new Rect(left + 0.18 * width, top + 0.53 * height, 0.29 * width, 0.09 * height), trimBrush, 1.0, 0.6);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.46 * width, top + 0.33 * height),
                    new Point(left + 0.69 * width, top + 0.33 * height),
                    new Point(left + 0.88 * width, top + 0.50 * height),
                    new Point(left + 0.69 * width, top + 0.67 * height),
                    new Point(left + 0.46 * width, top + 0.67 * height),
                    new Point(left + 0.60 * width, top + 0.50 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.52 * width, top + 0.36 * height),
                    new Point(left + 0.68 * width, top + 0.36 * height),
                    new Point(left + 0.83 * width, top + 0.50 * height),
                    new Point(left + 0.68 * width, top + 0.64 * height),
                    new Point(left + 0.52 * width, top + 0.64 * height),
                    new Point(left + 0.63 * width, top + 0.50 * height)),
                coreBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.90 * width, top + 0.18 * height), 0.06 * width, 0.06 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.90 * width, top + 0.18 * height), 0.04 * width, 0.04 * height),
                trimBrush);
        }
        private void AddGoArt(DrawingGroup group, byte shading)
        {
            Rect icon = GetCornerIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = GoRocketGreen[shading];
            Brush trimBrush = GoRocketTrimGreen[shading];
            Brush windowBrush = GoRocketWindowWhite[shading];
            Brush flameBrush = GoRocketFlameYellow[shading];
            Brush arrowBrush = GoArrowRed[shading];

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.86 * width, top + 0.84 * height),
                    new Point(left + 0.30 * width, top + 0.84 * height),
                    new Point(left + 0.30 * width, top + 0.92 * height),
                    new Point(left + 0.10 * width, top + 0.78 * height),
                    new Point(left + 0.30 * width, top + 0.64 * height),
                    new Point(left + 0.30 * width, top + 0.72 * height),
                    new Point(left + 0.86 * width, top + 0.72 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.84 * width, top + 0.82 * height),
                    new Point(left + 0.28 * width, top + 0.82 * height),
                    new Point(left + 0.28 * width, top + 0.88 * height),
                    new Point(left + 0.14 * width, top + 0.78 * height),
                    new Point(left + 0.28 * width, top + 0.68 * height),
                    new Point(left + 0.28 * width, top + 0.74 * height),
                    new Point(left + 0.84 * width, top + 0.74 * height)),
                arrowBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.14 * width, top + 0.36 * height),
                    new Point(left + 0.32 * width, top + 0.18 * height),
                    new Point(left + 0.66 * width, top + 0.18 * height),
                    new Point(left + 0.80 * width, top + 0.30 * height),
                    new Point(left + 0.80 * width, top + 0.42 * height),
                    new Point(left + 0.66 * width, top + 0.54 * height),
                    new Point(left + 0.32 * width, top + 0.54 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.19 * width, top + 0.36 * height),
                    new Point(left + 0.34 * width, top + 0.22 * height),
                    new Point(left + 0.64 * width, top + 0.22 * height),
                    new Point(left + 0.76 * width, top + 0.32 * height),
                    new Point(left + 0.76 * width, top + 0.40 * height),
                    new Point(left + 0.64 * width, top + 0.50 * height),
                    new Point(left + 0.34 * width, top + 0.50 * height)),
                bodyBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.58 * width, top + 0.18 * height),
                    new Point(left + 0.82 * width, top + 0.10 * height),
                    new Point(left + 0.74 * width, top + 0.30 * height),
                    new Point(left + 0.62 * width, top + 0.30 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.61 * width, top + 0.20 * height),
                    new Point(left + 0.78 * width, top + 0.14 * height),
                    new Point(left + 0.72 * width, top + 0.28 * height),
                    new Point(left + 0.64 * width, top + 0.28 * height)),
                trimBrush);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.58 * width, top + 0.54 * height),
                    new Point(left + 0.82 * width, top + 0.62 * height),
                    new Point(left + 0.74 * width, top + 0.42 * height),
                    new Point(left + 0.62 * width, top + 0.42 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.61 * width, top + 0.52 * height),
                    new Point(left + 0.78 * width, top + 0.58 * height),
                    new Point(left + 0.72 * width, top + 0.44 * height),
                    new Point(left + 0.64 * width, top + 0.44 * height)),
                trimBrush);

            AddBorderedEllipse(group, new Point(left + 0.45 * width, top + 0.36 * height), 0.09 * width, 0.09 * height, windowBrush, 0.8);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.77 * width, top + 0.30 * height),
                    new Point(left + 0.96 * width, top + 0.25 * height),
                    new Point(left + 0.89 * width, top + 0.32 * height),
                    new Point(left + 0.98 * width, top + 0.36 * height),
                    new Point(left + 0.89 * width, top + 0.40 * height),
                    new Point(left + 0.96 * width, top + 0.47 * height),
                    new Point(left + 0.77 * width, top + 0.42 * height),
                    new Point(left + 0.73 * width, top + 0.36 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.78 * width, top + 0.31 * height),
                    new Point(left + 0.94 * width, top + 0.26 * height),
                    new Point(left + 0.87 * width, top + 0.32 * height),
                    new Point(left + 0.96 * width, top + 0.36 * height),
                    new Point(left + 0.87 * width, top + 0.40 * height),
                    new Point(left + 0.94 * width, top + 0.46 * height),
                    new Point(left + 0.78 * width, top + 0.41 * height),
                    new Point(left + 0.75 * width, top + 0.36 * height)),
                flameBrush);
        }
        private void AddJailArt(DrawingGroup group, byte shading, Brush? backgroundBrush = null)
        {
            Rect icon = GetCornerIconBounds(14.0);
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;
            Rect RotateCounterClockwise(double x, double y, double rectWidth, double rectHeight)
            {
                return new Rect(
                    left + y * width,
                    top + (1.0 - x - rectWidth) * height,
                    rectHeight * width,
                    rectWidth * height);
            }

            Brush frameBrush = JailFrameOrange[shading];
            Brush barBrush = JailBarCream[shading];
            Brush openingBrush = backgroundBrush ?? BoardLightGreen[shading];
            Brush handleBrush = frameBrush;

            Rect outerFrame = RotateCounterClockwise(0.10, 0.08, 0.80, 0.80);
            Rect innerOpening = RotateCounterClockwise(0.16, 0.14, 0.68, 0.68);

            AddBorderedRectangle(group, outerFrame, frameBrush, 18.0, 1.0);

            RectangleGeometry openingFill = new(innerOpening, 15.0, 15.0);
            openingFill.Freeze();
            group.Children.Add(new GeometryDrawing(openingBrush, null, openingFill));

            foreach (double x in new[] { 0.27, 0.40, 0.53, 0.66 })
            {
                AddBorderedRectangle(group, RotateCounterClockwise(x, 0.14, 0.08, 0.68), barBrush, 0.0, 0.8);
            }

            RectangleGeometry openingOutline = new(innerOpening, 15.0, 15.0);
            Pen openingOutlinePen = new(BorderBlack, 1.4)
            {
                LineJoin = PenLineJoin.Round
            };
            openingOutlinePen.Freeze();
            openingOutline.Freeze();
            group.Children.Add(new GeometryDrawing(null, openingOutlinePen, openingOutline));

            AddBorderedRectangle(group, RotateCounterClockwise(0.05, 0.45, 0.20, 0.10), handleBrush, 2.0, 0.9);
        }
        private void AddTimeMachineArt(DrawingGroup group, byte shading, Brush? backgroundBrush = null)
        {
            Rect icon = GetCornerIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;

            Brush bodyBrush = TimeMachineCyan[shading];
            Brush trimBrush = TimeMachineCyanGlow[shading];
            Brush coreBrush = TimeMachineCoreWhite[shading];
            Brush cutoutBrush = backgroundBrush ?? BoardLightGreen[shading];

            AddBorderedEllipse(group, new Point(left + 0.50 * width, top + 0.50 * height), 0.42 * width, 0.42 * height, trimBrush, 1.2);
            group.Children.Add(new GeometryDrawing(cutoutBrush, null, new EllipseGeometry(new Point(left + 0.50 * width, top + 0.50 * height), 0.34 * width, 0.34 * height)));

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.32 * width, top + 0.18 * height),
                    new Point(left + 0.68 * width, top + 0.18 * height),
                    new Point(left + 0.56 * width, top + 0.50 * height),
                    new Point(left + 0.68 * width, top + 0.82 * height),
                    new Point(left + 0.32 * width, top + 0.82 * height),
                    new Point(left + 0.44 * width, top + 0.50 * height)),
                GameVisualDrawingHelpers.CreateClosedGeometry(
                    new Point(left + 0.36 * width, top + 0.22 * height),
                    new Point(left + 0.64 * width, top + 0.22 * height),
                    new Point(left + 0.54 * width, top + 0.50 * height),
                    new Point(left + 0.64 * width, top + 0.78 * height),
                    new Point(left + 0.36 * width, top + 0.78 * height),
                    new Point(left + 0.46 * width, top + 0.50 * height)),
                bodyBrush);

            AddBorderedRectangle(group, new Rect(left + 0.30 * width, top + 0.16 * height, 0.40 * width, 0.06 * height), trimBrush, 2.0, 0.6);
            AddBorderedRectangle(group, new Rect(left + 0.30 * width, top + 0.78 * height, 0.40 * width, 0.06 * height), trimBrush, 2.0, 0.6);
            AddBorderedEllipse(group, new Point(left + 0.50 * width, top + 0.50 * height), 0.06 * width, 0.06 * height, coreBrush, 0.6);

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.78 * width, top + 0.28 * height), 0.05 * width, 0.05 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.78 * width, top + 0.28 * height), 0.03 * width, 0.03 * height),
                bodyBrush);
            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.38 * width, top + 0.68 * height), 0.04 * width, 0.04 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(new Point(left + 0.38 * width, top + 0.68 * height), 0.02 * width, 0.02 * height),
                trimBrush);
        }
        private void AddMultiversePortalArt(DrawingGroup group, byte shading, Brush? backgroundBrush = null)
        {
            Rect icon = GetCornerIconBounds();
            double left = icon.Left;
            double top = icon.Top;
            double width = icon.Width;
            double height = icon.Height;
            Point center = new(left + 0.50 * width, top + 0.50 * height);

            Brush bodyBrush = PortalPurple[shading];
            Brush trimBrush = PortalPurpleGlow[shading];
            Brush coreBrush = PortalCoreWhite[shading];
            Brush cutoutBrush = backgroundBrush ?? BoardLightGreen[shading];

            AddBorderedEllipse(group, center, 0.42 * width, 0.42 * height, trimBrush, 1.2);
            group.Children.Add(new GeometryDrawing(cutoutBrush, null, new EllipseGeometry(center, 0.31 * width, 0.31 * height)));
            AddBorderedEllipse(group, center, 0.24 * width, 0.24 * height, bodyBrush, 1.0);
            group.Children.Add(new GeometryDrawing(cutoutBrush, null, new EllipseGeometry(center, 0.14 * width, 0.14 * height)));

            AddBorderedGeometry(group,
                GameVisualDrawingHelpers.CreateDiamondGeometry(center, 0.10 * width, 0.10 * height),
                GameVisualDrawingHelpers.CreateDiamondGeometry(center, 0.07 * width, 0.07 * height),
                coreBrush);
            AddBorderedEllipse(group, new Point(left + 0.24 * width, top + 0.34 * height), 0.05 * width, 0.05 * height, bodyBrush, 0.5);
            AddBorderedEllipse(group, new Point(left + 0.76 * width, top + 0.64 * height), 0.05 * width, 0.05 * height, trimBrush, 0.5);
            AddBorderedEllipse(group, new Point(left + 0.68 * width, top + 0.22 * height), 0.03 * width, 0.03 * height, coreBrush, 0.4);
        }
        // Methods for drawing the spaces on the board
    }
}
