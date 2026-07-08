using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly TimelineVisualRenderer _timelineVisuals;

        private sealed class TimelineVisualRenderer
        {
            private readonly GameVisuals _owner;
            private MainWindow? _mainWindow => _owner._mainWindow;
            private Random _rng => _owner._rng;
            private int BoardSize => _owner.BoardSize;
            private int BoardSpacing => _owner.BoardSpacing;
            private Brush BorderBlack => _owner.BorderBlack;
            private Brush[][] PlayerColors => _owner.PlayerColors;
            private Brush TimelineLineFillBrush => _owner.TimelineLineFillBrush;
            private Brush TimelineLabelFillBrush => _owner.TimelineLabelFillBrush;
            private Brush FrozenTimelineBorderBrush => _owner.FrozenTimelineBorderBrush;
            private Typeface LogoTypeface => _owner.LogoTypeface;
            private double PixelsPerDip => _owner.PixelsPerDip;

            private readonly Dictionary<Board, FrameworkElement> _timelineConnectionVisuals = [];
            private readonly Dictionary<Timeline, (Board Board, FrameworkElement Visual)> _timelineContinuationVisuals = [];
            private readonly Dictionary<Timeline, FrameworkElement> _timelineBranchLabelVisuals = [];
            private readonly Dictionary<Timeline, (Board Board, FrameworkElement Connector, FrameworkElement Label)> _timelineOriginVisuals = [];
            private readonly Dictionary<Timeline, (Board Board, FrameworkElement Visual)> _timelineFrozenBorderVisuals = [];
            private readonly Dictionary<(int, int, int, int), double> _timelineBranchOffsets = [];

            private double TimelineLineWidth { get; } = 150.0;
            private double TimelineBorderThickness { get; } = 8.0;
            private double TimelineCurveRadius { get; } = 55.0;
            private double TimelineArrowLength { get; } = 160.0;
            private double TimelineArrowHeadLength { get; } = 190.0;
            private double TimelineArrowHeadHalfHeight { get; } = 150.0;
            private double TimelineStartPlayerMarkerLength { get; } = 30.0;
            private double TimelineStartPlayerMarkerHalfHeight { get; } = 50.0;
            private double TimelineStartPlayerMarkerHiddenInset { get; } = 20.0;
            private double TimelineStartPlayerMarkerBorderThickness { get; } = 6.0;
            private double TimelineBranchOffsetMin { get; } = 150.0;
            private double TimelineBranchOffsetMax { get; } = 450.0;
            private double TimelineRasterScale { get; } = 1.0;
            private int MaxTimelineRasterSidePixels { get; } = 4096;
            private long MaxTimelineRasterAreaPixels { get; } = 8_000_000;
            private double TimelineLabelFontSize { get; } = 60.0;
            private double TimelineLabelOffsetX { get; } = 35.0;
            private double TimelineLabelOffsetY { get; } = -75.0;
            private double TimelineLabelBorderThickness { get; } = 1.5;
            private double TimelineFrozenBorderOutset { get; } = 50.0;
            private double TimelineFrozenBorderOutlineThickness { get; } = 8.0;
            private int TimelineLayerStride { get; } = 100000;
            private int TimelineLayerMonthStride { get; } = 50;
            private int TimelineFrozenBorderLayerOffset { get; } = 25;
            private int TimelineArrowLayerOffset { get; } = 20;
            private int TimelineLabelLayerOffset { get; } = 30;
            private const string TimelineLeftArrow = "\U0001F828";
            private const string TimelineRightArrow = "\U0001F82A";

            public TimelineVisualRenderer(GameVisuals owner)
            {
                _owner = owner;
            }


            private void DeactivateBoard(Board board)
                => _owner.DeactivateBoard(board);

            private void DrawBoard(Board board)
                => _owner.DrawBoard(board);

            private void UpdateTokenVisuals(Token token)
                => _owner.UpdateTokenVisuals(token);

            private (int, int) GetRelativeBoardOrigin(int dimension, int month)
                => _owner.GetRelativeBoardOrigin(dimension, month);

            private FormattedText BuildFormattedText(string text, Typeface typeface, double fontSize, Brush brush)
                => GameVisualDrawingHelpers.BuildFormattedText(text, typeface, fontSize, brush, PixelsPerDip);

            public void ClearVisualState()
            {
                _timelineConnectionVisuals.Clear();
                _timelineContinuationVisuals.Clear();
                _timelineBranchLabelVisuals.Clear();
                _timelineOriginVisuals.Clear();
                _timelineFrozenBorderVisuals.Clear();
                _timelineBranchOffsets.Clear();
            }
            public void UpdateTimelineVisuals(Timeline timeline)
            {
                Board latestBoard = timeline.Boards[^1];
                if (timeline.Boards.Count > 1)
                {
                    DeactivateBoard(timeline.Boards[^2]);
                }

                if (!HasActiveBoardSurface(latestBoard))
                {
                    DrawBoard(latestBoard);

                    foreach (Token token in latestBoard.Tokens)
                    {
                        UpdateTokenVisuals(token);
                    }
                }

                if (timeline.Ended)
                {
                    DeactivateBoard(latestBoard);
                    DrawTimelineContinuationArrow(timeline);
                    DrawTimelineBranchLabel(timeline);
                    DrawFrozenTimelineBorder(timeline);
                    return;
                }

                DrawTimelineContinuationArrow(timeline);
                DrawTimelineBranchLabel(timeline);
                DrawFrozenTimelineBorder(timeline);
            }

            private bool HasActiveBoardSurface(Board board)
            {
                return _owner._boardVisualRegistry.TryGetBoardButtons(board, out List<GameButton>? boardButtons)
                    && boardButtons is { Count: > 0 }
                    && _owner._boardVisualRegistry.TryGetSpaceButtons(board, out List<GameButton>? spaceButtons)
                    && spaceButtons is { Count: > 0 };
            }

            public void DrawTimelineConnector(Board board)
            {
                RemoveTimelineConnectorVisual(board);

                if (_mainWindow == null || board.Parent is not Board parent)
                {
                    return;
                }

                DrawingGroup drawing = CreateTimelineConnectorDrawing(parent, board, out Rect worldBounds);
                FrameworkElement visual = CreateRasterizedDrawingVisual(drawing, worldBounds, TimelineRasterScale);
                Canvas.SetZIndex(visual, GetTimelineConnectorLayer(board));

                _mainWindow.WorldGraphicsCanvas.Children.Add(visual);
                if (parent.Dimension == board.Dimension)
                {
                    _owner._boardVisualRegistry.RegisterBoardVisual(board, visual, false);
                }
                _timelineConnectionVisuals[board] = visual;
            }

            public void DrawTimelineContinuationArrow(Timeline timeline)
            {
                if (_timelineContinuationVisuals.TryGetValue(timeline, out (Board Board, FrameworkElement Visual) existing))
                {
                    _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing.Visual);
                    _owner._boardVisualRegistry.UnregisterBoardVisual(existing.Board, existing.Visual);
                    _timelineContinuationVisuals.Remove(timeline);
                }

                if (_mainWindow == null || timeline.Boards.Count == 0 || timeline.Ended)
                {
                    return;
                }

                Board latestBoard = timeline.Boards[^1];
                DrawingGroup drawing = CreateTimelineContinuationArrowDrawing(timeline, latestBoard, out Rect worldBounds);
                FrameworkElement visual = CreateRasterizedDrawingVisual(drawing, worldBounds, TimelineRasterScale);
                Canvas.SetZIndex(visual, GetTimelineArrowLayer(latestBoard));

                _mainWindow.WorldGraphicsCanvas.Children.Add(visual);
                _owner._boardVisualRegistry.RegisterBoardVisual(latestBoard, visual, false);
                _timelineContinuationVisuals[timeline] = (latestBoard, visual);
            }

            public void DrawTimelineBranchLabel(Timeline timeline)
            {
                if (_timelineBranchLabelVisuals.TryGetValue(timeline, out FrameworkElement? existing))
                {
                    _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing);
                    if (timeline.Boards.Count > 0)
                    {
                        _owner._boardVisualRegistry.UnregisterBoardVisual(timeline.Boards[0], existing);
                    }
                    _timelineBranchLabelVisuals.Remove(timeline);
                }

                RemoveTimelineOriginMarker(timeline);

                if (_mainWindow == null || timeline.Boards.Count == 0)
                {
                    return;
                }

                Board firstBoard = timeline.Boards[0];
                Board? parentBoard = firstBoard.Parent;
                if (parentBoard == null)
                {
                    if (timeline.Dimension == 0 && firstBoard.Month == 0)
                    {
                        DrawTimelineOriginMarker(timeline, firstBoard);
                    }
                    return;
                }

                if (parentBoard.Dimension == firstBoard.Dimension)
                {
                    return;
                }

                string labelText = $"{TimelineLeftArrow}{parentBoard.Dimension + 1}\n{firstBoard.Dimension + 1}{TimelineRightArrow}";
                DrawingGroup drawing = CreateTimelineBranchLabelDrawing(firstBoard, labelText, out Rect worldBounds);
                FrameworkElement visual = CreateRasterizedDrawingVisual(drawing, worldBounds, TimelineRasterScale);
                Canvas.SetZIndex(visual, GetTimelineLabelLayer(firstBoard));

                _mainWindow.WorldGraphicsCanvas.Children.Add(visual);
                _owner._boardVisualRegistry.RegisterBoardVisual(firstBoard, visual, false);
                _timelineBranchLabelVisuals[timeline] = visual;
            }

            public void DrawFrozenTimelineBorder(Timeline timeline)
            {
                RemoveFrozenTimelineBorder(timeline);

                if (_mainWindow == null || timeline.Boards.Count == 0 || timeline.Ended || timeline.FrozenTimer == 0)
                {
                    return;
                }

                Board latestBoard = timeline.Boards[^1];
                DrawingGroup drawing = CreateFrozenTimelineBorderDrawing(latestBoard, out Rect worldBounds);
                FrameworkElement visual = CreateRasterizedDrawingVisual(drawing, worldBounds, TimelineRasterScale);
                Canvas.SetZIndex(visual, GetTimelineLayer(latestBoard.Dimension, latestBoard.Month, latestBoard.Dimension, TimelineFrozenBorderLayerOffset));

                _mainWindow.WorldGraphicsCanvas.Children.Add(visual);
                _owner._boardVisualRegistry.RegisterBoardVisual(latestBoard, visual, false);
                _timelineFrozenBorderVisuals[timeline] = (latestBoard, visual);
            }

            private DrawingGroup CreateTimelineConnectorDrawing(Board parentBoard, Board childBoard, out Rect worldBounds)
            {
                StreamGeometry centerLine = BuildTimelineConnectorGeometry(parentBoard, childBoard);
                centerLine.Freeze();

                CreateTimelineStrokeGeometries(centerLine, out Geometry borderGeometry, out Geometry fillGeometry, out worldBounds);

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(BorderBlack, null, borderGeometry));
                group.Children.Add(new GeometryDrawing(TimelineLineFillBrush, null, fillGeometry));
                group.Freeze();

                return group;
            }

            private DrawingGroup CreateTimelineContinuationArrowDrawing(Timeline timeline, Board board, out Rect worldBounds)
            {
                Point boardExit = GetBoardRightCenter(board);
                double shaftEndX = boardExit.X + TimelineArrowLength;
                double tipX = shaftEndX + TimelineArrowHeadLength;
                double frontX = timeline.Ended ? tipX : shaftEndX;
                double lineHalf = TimelineLineWidth / 2.0;
                double headHalf = Math.Max(TimelineArrowHeadHalfHeight, lineHalf + 6.0);
                double hiddenBackInset = lineHalf + TimelineBorderThickness;
                double backX = boardExit.X - hiddenBackInset;

                StreamGeometry arrowGeometry = new();
                using (StreamGeometryContext context = arrowGeometry.Open())
                {
                    context.BeginFigure(new Point(backX, boardExit.Y - lineHalf), true, true);
                    context.LineTo(new Point(shaftEndX, boardExit.Y - lineHalf), true, true);
                    if (timeline.Ended)
                    {
                        context.LineTo(new Point(frontX, boardExit.Y - lineHalf), true, true);
                        context.LineTo(new Point(frontX, boardExit.Y + lineHalf), true, true);
                    }
                    else
                    {
                        context.LineTo(new Point(shaftEndX, boardExit.Y - headHalf), true, true);
                        context.LineTo(new Point(tipX, boardExit.Y), true, true);
                        context.LineTo(new Point(shaftEndX, boardExit.Y + headHalf), true, true);
                    }
                    context.LineTo(new Point(shaftEndX, boardExit.Y + lineHalf), true, true);
                    context.LineTo(new Point(backX, boardExit.Y + lineHalf), true, true);
                }
                arrowGeometry.Freeze();

                Pen arrowOutlinePen = new(BorderBlack, TimelineBorderThickness)
                {
                    LineJoin = PenLineJoin.Round,
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round
                };
                arrowOutlinePen.Freeze();

                Geometry startPlayerMarker = CreateTimelineStartPlayerMarkerGeometry(timeline, boardExit, out Brush markerFillBrush);
                Pen markerOutlinePen = new(BorderBlack, TimelineStartPlayerMarkerBorderThickness)
                {
                    LineJoin = PenLineJoin.Round
                };
                markerOutlinePen.Freeze();

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(TimelineLineFillBrush, arrowOutlinePen, arrowGeometry));
                if (!timeline.Ended)
                {
                    group.Children.Add(new GeometryDrawing(markerFillBrush, markerOutlinePen, startPlayerMarker));
                }
                group.Freeze();

                worldBounds = arrowGeometry.Bounds;
                if (!timeline.Ended)
                {
                    worldBounds.Union(startPlayerMarker.Bounds);
                }
                worldBounds.Inflate(Math.Max(TimelineBorderThickness, TimelineStartPlayerMarkerBorderThickness) + 2.0,
                    Math.Max(TimelineBorderThickness, TimelineStartPlayerMarkerBorderThickness) + 2.0);

                return group;
            }

            private Geometry CreateTimelineStartPlayerMarkerGeometry(Timeline timeline, Point boardExit, out Brush markerFillBrush)
            {
                double markerBaseX = boardExit.X - TimelineStartPlayerMarkerHiddenInset;
                double markerTipX = boardExit.X + TimelineStartPlayerMarkerLength;
                double markerHalfHeight = Math.Min(TimelineStartPlayerMarkerHalfHeight, TimelineLineWidth / 2.0 - 4.0);

                StreamGeometry geometry = new();
                using (StreamGeometryContext context = geometry.Open())
                {
                    context.BeginFigure(new Point(markerBaseX, boardExit.Y - markerHalfHeight), true, true);
                    context.LineTo(new Point(markerTipX, boardExit.Y), true, true);
                    context.LineTo(new Point(markerBaseX, boardExit.Y + markerHalfHeight), true, true);
                }
                geometry.Freeze();

                if (timeline.StartingPlayer < PlayerColors.Length)
                {
                    markerFillBrush = PlayerColors[timeline.StartingPlayer][1];
                }
                else
                {
                    markerFillBrush = TimelineLabelFillBrush;
                }

                return geometry;
            }

            private DrawingGroup CreateFrozenTimelineBorderDrawing(Board board, out Rect worldBounds)
            {
                (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                Rect boardRect = new(boardX, boardY, BoardSize, BoardSize);
                double outlineThickness = Math.Max(1.0, TimelineFrozenBorderOutlineThickness);
                double totalOutset = Math.Max(TimelineFrozenBorderOutset, 2.0 * outlineThickness + 2.0);

                Rect outerRect = boardRect;
                outerRect.Inflate(totalOutset, totalOutset);

                Rect fillOuterRect = boardRect;
                fillOuterRect.Inflate(totalOutset - outlineThickness, totalOutset - outlineThickness);

                Rect fillInnerRect = boardRect;
                fillInnerRect.Inflate(outlineThickness, outlineThickness);

                RectangleGeometry boardGeometry = new(boardRect);
                RectangleGeometry outerGeometry = new(outerRect);
                RectangleGeometry fillOuterGeometry = new(fillOuterRect);
                RectangleGeometry fillInnerGeometry = new(fillInnerRect);

                boardGeometry.Freeze();
                outerGeometry.Freeze();
                fillOuterGeometry.Freeze();
                fillInnerGeometry.Freeze();

                CombinedGeometry outerBorder = new(GeometryCombineMode.Exclude, outerGeometry, fillOuterGeometry);
                CombinedGeometry fillRing = new(GeometryCombineMode.Exclude, fillOuterGeometry, fillInnerGeometry);
                CombinedGeometry innerBorder = new(GeometryCombineMode.Exclude, fillInnerGeometry, boardGeometry);

                outerBorder.Freeze();
                fillRing.Freeze();
                innerBorder.Freeze();

                GeometryGroup borderGeometry = new();
                borderGeometry.Children.Add(outerBorder);
                borderGeometry.Children.Add(innerBorder);
                borderGeometry.Freeze();

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(BorderBlack, null, borderGeometry));
                group.Children.Add(new GeometryDrawing(FrozenTimelineBorderBrush, null, fillRing));
                group.Freeze();

                worldBounds = outerRect;
                worldBounds.Inflate(2.0, 2.0);

                return group;
            }

            private DrawingGroup CreateTimelineBranchLabelDrawing(Board board, string label, out Rect worldBounds)
            {
                Point entryPoint = GetBoardLeftCenter(board);
                FormattedText text = BuildFormattedText(label, LogoTypeface, TimelineLabelFontSize, TimelineLabelFillBrush);

                double labelX = entryPoint.X - TimelineLabelOffsetX - text.Width;
                double labelY = entryPoint.Y - TimelineLabelOffsetY - text.Height;
                Geometry textGeometry = text.BuildGeometry(new Point(labelX, labelY));

                Pen textOutline = new(BorderBlack, TimelineLabelBorderThickness)
                {
                    LineJoin = PenLineJoin.Round
                };
                textOutline.Freeze();

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(TimelineLabelFillBrush, textOutline, textGeometry));
                group.Freeze();

                worldBounds = textGeometry.Bounds;
                worldBounds.Inflate(TimelineLabelBorderThickness + 2.0, TimelineLabelBorderThickness + 2.0);

                return group;
            }

            private void DrawTimelineOriginMarker(Timeline timeline, Board startBoard)
            {
                if (_mainWindow == null)
                {
                    return;
                }

                DrawingGroup connectorDrawing = CreateTimelineOriginConnectorDrawing(startBoard, out Rect connectorBounds);
                FrameworkElement connectorVisual = CreateRasterizedDrawingVisual(connectorDrawing, connectorBounds, TimelineRasterScale);
                Canvas.SetZIndex(connectorVisual, GetTimelineLayer(startBoard.Dimension, 0, startBoard.Dimension, 0));

                _mainWindow.WorldGraphicsCanvas.Children.Add(connectorVisual);
                _owner._boardVisualRegistry.RegisterBoardVisual(startBoard, connectorVisual, false);

                DrawingGroup labelDrawing = CreateTimelineOriginLabelDrawing(startBoard, $"1{TimelineRightArrow}", out Rect labelBounds);
                FrameworkElement labelVisual = CreateRasterizedDrawingVisual(labelDrawing, labelBounds, TimelineRasterScale);
                Canvas.SetZIndex(labelVisual, GetTimelineLabelLayer(startBoard));

                _mainWindow.WorldGraphicsCanvas.Children.Add(labelVisual);
                _owner._boardVisualRegistry.RegisterBoardVisual(startBoard, labelVisual, false);

                _timelineOriginVisuals[timeline] = (startBoard, connectorVisual, labelVisual);
            }

            private void RemoveTimelineOriginMarker(Timeline timeline)
            {
                if (!_timelineOriginVisuals.TryGetValue(timeline, out (Board Board, FrameworkElement Connector, FrameworkElement Label) existing))
                {
                    return;
                }

                _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing.Connector);
                _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing.Label);
                _owner._boardVisualRegistry.UnregisterBoardVisual(existing.Board, existing.Connector);
                _owner._boardVisualRegistry.UnregisterBoardVisual(existing.Board, existing.Label);
                _timelineOriginVisuals.Remove(timeline);
            }

            private void RemoveFrozenTimelineBorder(Timeline timeline)
            {
                if (!_timelineFrozenBorderVisuals.TryGetValue(timeline, out (Board Board, FrameworkElement Visual) existing))
                {
                    return;
                }

                _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing.Visual);
                _owner._boardVisualRegistry.UnregisterBoardVisual(existing.Board, existing.Visual);
                _timelineFrozenBorderVisuals.Remove(timeline);
            }

            private DrawingGroup CreateTimelineOriginConnectorDrawing(Board board, out Rect worldBounds)
            {
                (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                Point end = new(boardX, boardY + BoardSize / 2.0);
                Point start = new(boardX - BoardSpacing, end.Y);

                StreamGeometry centerLine = new();
                using (StreamGeometryContext context = centerLine.Open())
                {
                    context.BeginFigure(start, false, false);
                    context.LineTo(end, true, true);
                }
                centerLine.Freeze();

                CreateTimelineStrokeGeometries(centerLine, out Geometry borderGeometry, out Geometry fillGeometry, out worldBounds);

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(BorderBlack, null, borderGeometry));
                group.Children.Add(new GeometryDrawing(TimelineLineFillBrush, null, fillGeometry));
                group.Freeze();

                return group;
            }

            private DrawingGroup CreateTimelineOriginLabelDrawing(Board board, string label, out Rect worldBounds)
            {
                (int boardX, int boardY) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                Point lineStart = new(boardX - BoardSpacing, boardY + BoardSize / 2.0);
                FormattedText text = BuildFormattedText(label, LogoTypeface, TimelineLabelFontSize, TimelineLabelFillBrush);

                double labelX = lineStart.X + TimelineLabelOffsetX;
                double labelY = lineStart.Y - TimelineLabelOffsetY - text.Height;
                Geometry textGeometry = text.BuildGeometry(new Point(labelX, labelY));

                Pen textOutline = new(BorderBlack, TimelineLabelBorderThickness)
                {
                    LineJoin = PenLineJoin.Round
                };
                textOutline.Freeze();

                DrawingGroup group = new();
                group.Children.Add(new GeometryDrawing(TimelineLabelFillBrush, textOutline, textGeometry));
                group.Freeze();

                worldBounds = textGeometry.Bounds;
                worldBounds.Inflate(TimelineLabelBorderThickness + 2.0, TimelineLabelBorderThickness + 2.0);

                return group;
            }
            private StreamGeometry BuildTimelineConnectorGeometry(Board parentBoard, Board childBoard)
            {
                Point parentRight = GetBoardRightCenter(parentBoard);
                Point childLeft = GetBoardLeftCenter(childBoard);

                StreamGeometry geometry = new();
                using (StreamGeometryContext context = geometry.Open())
                {
                    if (parentBoard.Dimension == childBoard.Dimension)
                    {
                        context.BeginFigure(parentRight, false, false);
                        context.LineTo(childLeft, true, true);
                        return geometry;
                    }

                    Point branchStart = GetBoardBottomBranchStart(parentBoard, childBoard);

                    double xDelta = childLeft.X - branchStart.X;
                    double yDelta = childLeft.Y - branchStart.Y;
                    double xDirection = Math.Sign(xDelta);
                    double yDirection = Math.Sign(yDelta);

                    if (xDirection == 0.0)
                    {
                        xDirection = 1.0;
                    }
                    if (yDirection == 0.0)
                    {
                        yDirection = 1.0;
                    }

                    double curveRadius = Math.Min(TimelineCurveRadius,
                        Math.Max(6.0, Math.Min(Math.Abs(xDelta), Math.Abs(yDelta))));

                    double verticalEndY = childLeft.Y - yDirection * curveRadius;
                    double minVerticalRunY = branchStart.Y + yDirection * 6.0;
                    if (yDirection > 0.0)
                    {
                        verticalEndY = Math.Max(verticalEndY, minVerticalRunY);
                    }
                    else
                    {
                        verticalEndY = Math.Min(verticalEndY, minVerticalRunY);
                    }

                    Point verticalEnd = new(branchStart.X, verticalEndY);

                    context.BeginFigure(branchStart, false, false);
                    context.LineTo(verticalEnd, true, true);

                    bool needsCurve = Math.Abs(xDelta) > 0.5 && Math.Abs(childLeft.Y - verticalEnd.Y) > 0.5;
                    if (needsCurve)
                    {
                        Point curveControl = new(branchStart.X, childLeft.Y);
                        Point curveEnd = new(branchStart.X + xDirection * curveRadius, childLeft.Y);
                        context.QuadraticBezierTo(curveControl, curveEnd, true, true);
                    }

                    context.LineTo(childLeft, true, true);
                }

                return geometry;
            }

            private void CreateTimelineStrokeGeometries(Geometry centerLine, out Geometry borderGeometry, out Geometry fillGeometry, out Rect worldBounds)
            {
                Pen outerPen = CreateTimelineGeometryPen(TimelineLineWidth + 2.0 * TimelineBorderThickness);
                Pen innerPen = CreateTimelineGeometryPen(TimelineLineWidth);

                PathGeometry outerGeometry = centerLine.GetWidenedPathGeometry(outerPen);
                PathGeometry innerGeometry = centerLine.GetWidenedPathGeometry(innerPen);
                CombinedGeometry ringGeometry = new(GeometryCombineMode.Exclude, outerGeometry, innerGeometry);

                outerGeometry.Freeze();
                innerGeometry.Freeze();
                ringGeometry.Freeze();

                borderGeometry = ringGeometry;
                fillGeometry = innerGeometry;

                worldBounds = outerGeometry.Bounds;
                worldBounds.Inflate(2.0, 2.0);
            }

            private Pen CreateTimelineGeometryPen(double thickness)
            {
                Pen pen = new(BorderBlack, thickness)
                {
                    StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round,
                    LineJoin = PenLineJoin.Round
                };
                pen.Freeze();
                return pen;
            }

            private double GetTimelineBranchOffset(Board parentBoard, Board childBoard)
            {
                (int, int, int, int) key = (parentBoard.Dimension, parentBoard.Month, childBoard.Dimension, childBoard.Month);
                if (_timelineBranchOffsets.TryGetValue(key, out double offset))
                {
                    return offset;
                }

                double min = Math.Min(TimelineBranchOffsetMin, TimelineBranchOffsetMax);
                double max = Math.Max(TimelineBranchOffsetMin, TimelineBranchOffsetMax);
                offset = min + _rng.NextDouble() * (max - min);
                offset = Math.Clamp(offset, TimelineBorderThickness, BoardSize - TimelineBorderThickness);

                _timelineBranchOffsets[key] = offset;
                return offset;
            }

            private Point GetBoardLeftCenter(Board board)
            {
                (int x, int y) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                return new Point(x, y + BoardSize / 2.0);
            }

            private Point GetBoardRightCenter(Board board)
            {
                (int x, int y) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                return new Point(x + BoardSize, y + BoardSize / 2.0);
            }

            private Point GetBoardBottomCenter(Board board)
            {
                (int x, int y) = GetRelativeBoardOrigin(board.Dimension, board.Month);
                return new Point(x + BoardSize / 2.0, y + BoardSize);
            }

            private Point GetBoardBottomBranchStart(Board parentBoard, Board childBoard)
            {
                (int parentX, int parentY) = GetRelativeBoardOrigin(parentBoard.Dimension, parentBoard.Month);
                double localX = GetTimelineBranchOffset(parentBoard, childBoard);
                double clampedLocalX = Math.Clamp(localX, TimelineBorderThickness, BoardSize - TimelineBorderThickness);
                return new Point(parentX + clampedLocalX, parentY + BoardSize);
            }

            private int GetTimelineConnectorLayer(Board childBoard)
            {
                if (childBoard.Parent is not Board parent)
                {
                    return 0;
                }

                return GetTimelineLayer(parent.Dimension, parent.Month, childBoard.Dimension, 0);
            }

            private int GetTimelineArrowLayer(Board board)
            {
                return GetTimelineLayer(board.Dimension, board.Month, board.Dimension, TimelineArrowLayerOffset);
            }

            private int GetTimelineLabelLayer(Board board)
            {
                int sourceDimension = board.Parent?.Dimension ?? board.Dimension;
                int sourceMonth = board.Parent?.Month ?? board.Month;
                return GetTimelineLayer(sourceDimension, sourceMonth, board.Dimension, TimelineLabelLayerOffset);
            }

            private int GetTimelineLayer(int sourceDimension, int sourceMonth, int tieBreaker, int localOffset)
            {
                int safeTieBreaker = Math.Clamp(tieBreaker, 0, TimelineLayerMonthStride - 1);
                long layer = (long)Math.Max(0, sourceDimension) * TimelineLayerStride
                    + (long)Math.Max(0, sourceMonth) * TimelineLayerMonthStride
                    + safeTieBreaker
                    + localOffset;

                return (int)Math.Clamp(layer, int.MinValue, int.MaxValue);
            }

            private FrameworkElement CreateRasterizedDrawingVisual(Drawing drawing, Rect worldBounds, double rasterScale)
            {
                double widthDip = Math.Max(1.0, worldBounds.Width);
                double heightDip = Math.Max(1.0, worldBounds.Height);
                double clampedScale = Math.Max(1.0, rasterScale);

                DpiScale dpi = _mainWindow is null
                    ? new DpiScale(1.0, 1.0)
                    : VisualTreeHelper.GetDpi(_mainWindow);

                int pixelWidth = Math.Max(1, (int)Math.Ceiling(widthDip * dpi.DpiScaleX * clampedScale));
                int pixelHeight = Math.Max(1, (int)Math.Ceiling(heightDip * dpi.DpiScaleY * clampedScale));
                if (pixelWidth > MaxTimelineRasterSidePixels
                    || pixelHeight > MaxTimelineRasterSidePixels
                    || (long)pixelWidth * pixelHeight > MaxTimelineRasterAreaPixels)
                {
                    return CreateVectorDrawingVisual(drawing, worldBounds);
                }

                DrawingVisual visual = new();
                using (DrawingContext dc = visual.RenderOpen())
                {
                    dc.PushTransform(new TranslateTransform(-worldBounds.X, -worldBounds.Y));
                    dc.DrawDrawing(drawing);
                    dc.Pop();
                }

                RenderTargetBitmap bitmap = new(pixelWidth, pixelHeight,
                    96.0 * dpi.DpiScaleX * clampedScale, 96.0 * dpi.DpiScaleY * clampedScale,
                    PixelFormats.Pbgra32);
                bitmap.Render(visual);
                bitmap.Freeze();

                Image image = new()
                {
                    Width = widthDip,
                    Height = heightDip,
                    Source = bitmap,
                    IsHitTestVisible = false,
                    CacheMode = new BitmapCache()
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                Canvas.SetLeft(image, worldBounds.X);
                Canvas.SetTop(image, worldBounds.Y);
                return image;
            }

            private static FrameworkElement CreateVectorDrawingVisual(Drawing drawing, Rect worldBounds)
            {
                DrawingGroup translatedDrawing = new();
                using (DrawingContext dc = translatedDrawing.Open())
                {
                    dc.PushTransform(new TranslateTransform(-worldBounds.X, -worldBounds.Y));
                    dc.DrawDrawing(drawing);
                    dc.Pop();
                }

                translatedDrawing.Freeze();
                DrawingImage source = new(translatedDrawing);
                source.Freeze();

                Image image = new()
                {
                    Width = Math.Max(1.0, worldBounds.Width),
                    Height = Math.Max(1.0, worldBounds.Height),
                    Source = source,
                    IsHitTestVisible = false
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                Canvas.SetLeft(image, worldBounds.X);
                Canvas.SetTop(image, worldBounds.Y);
                return image;
            }

            private void RemoveTimelineConnectorVisual(Board board)
            {
                if (!_timelineConnectionVisuals.TryGetValue(board, out FrameworkElement? existing))
                {
                    return;
                }

                _mainWindow?.WorldGraphicsCanvas.Children.Remove(existing);
                if (board.Parent?.Dimension == board.Dimension)
                {
                    _owner._boardVisualRegistry.UnregisterBoardVisual(board, existing);
                }
                _timelineConnectionVisuals.Remove(board);
            }
        }
    }
}


