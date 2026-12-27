using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using static Monopoly5D.TokenVisualLayout;

namespace Monopoly5D
{
    internal sealed partial class GameVisuals
    {
        private readonly TokenVisualRenderer _tokenVisualsRenderer;

        private sealed class TokenVisualRenderer
        {
            private readonly record struct TokenVisualReference(
                int Dimension,
                int Month,
                byte PlayerId,
                BoardPosition Position,
                int TokenIndex);

            private sealed class TokenRollPreviewState
            {
                public required TokenVisualReference Reference { get; init; }
                public required int[] Dice { get; init; }
                public required bool PersistsThroughRender { get; init; }
                public Canvas? Visual { get; set; }
            }

            private sealed class TokenMovementAnimationState
            {
                public required Token Token { get; init; }
                public required Ellipse Visual { get; init; }
                public required DispatcherTimer Timer { get; init; }
                public required Point[] Waypoints { get; init; }
                public required Action OnCompleted { get; init; }
                public required double SpeedPixelsPerSecond { get; init; }
                public required bool LocksInteraction { get; init; }
                public int SegmentIndex { get; set; }
                public double SegmentDistance { get; set; }
                public bool IsHoldingAtDestination { get; set; }
                public double DestinationHoldElapsedMs { get; set; }
                public DateTime LastTickUtc { get; set; }
            }

            private sealed class TokenMovementDestinationPreviewState
            {
                public required Token Token { get; init; }
                public required TokenVisualReference Reference { get; init; }
                public required byte DestinationPosition { get; init; }
                public required bool KeepUntilAuthoritativeDestination { get; init; }
                public required DateTime GuardExpiresUtc { get; set; }
                public Ellipse? Visual { get; set; }
            }

            private readonly GameVisuals _owner;
            private GameState _state => _owner._state;
            private MainWindow? _mainWindow => _owner._mainWindow;
            private int InactiveTokenSize => _owner.InactiveTokenSize;
            private int ActiveTokenSize => _owner.ActiveTokenSize;
            private Brush[][] ActiveTokenBrushes => _owner.ActiveTokenBrushes;
            private Brush[][] InactiveTokenBrushes => _owner.InactiveTokenBrushes;

            private readonly Dictionary<Token, Shape> _tokenVisuals = [];
            private readonly Dictionary<Token, GameButton> _tokenButtons = [];
            private TokenRollPreviewState? _activeRollPreview;
            private TokenMovementAnimationState? _activeMovementAnimation;
            private TokenMovementDestinationPreviewState? _movementDestinationPreview;

            public TokenVisualRenderer(GameVisuals owner)
            {
                _owner = owner;
            }

            public bool HasActiveTokenMovementAnimation => _activeMovementAnimation != null;

            public bool TrySkipMovementAnimationToEnd()
            {
                if (_activeMovementAnimation == null)
                {
                    return false;
                }

                TokenMovementAnimationState animation = _activeMovementAnimation;
                Point destination = animation.Waypoints[^1];
                Canvas.SetLeft(animation.Visual, destination.X);
                Canvas.SetTop(animation.Visual, destination.Y);
                FinishMovementAnimation(animation);
                return true;
            }

            public void ClearVisualState(bool preservePersistentRollPreview = false)
            {
                if (preservePersistentRollPreview && _activeRollPreview?.PersistsThroughRender == true)
                {
                    ClearRollPreviewVisual();
                }
                else
                {
                    ClearRollPreview();
                }

                CancelMovementAnimation();
                ClearMovementDestinationPreview();

                foreach (GameButton button in _tokenButtons.Values)
                {
                    _owner.UnregisterSelectableButton(button);
                    _mainWindow?.TokenButtonCanvas.Children.Remove(button.Visual);
                    button.Dispose();
                }

                foreach (Shape shape in _tokenVisuals.Values)
                {
                    _mainWindow?.TokenGraphicsCanvas.Children.Remove(shape);
                }

                _tokenButtons.Clear();
                _tokenVisuals.Clear();
            }

            public void ShowRollPreview(Token token, IReadOnlyList<int> dice, bool persistsThroughRender = false)
            {
                ClearRollPreview();

                if (dice.Count == 0 || !TryDrawRollPreview(token, dice, out Canvas? previewRoot))
                {
                    return;
                }

                _activeRollPreview = new TokenRollPreviewState
                {
                    Reference = CreateTokenReference(token),
                    Dice = [.. dice],
                    PersistsThroughRender = persistsThroughRender,
                    Visual = previewRoot
                };
            }

            public void RestorePersistentPreviews()
            {
                if (_activeRollPreview?.PersistsThroughRender != true || _activeRollPreview.Visual != null)
                {
                    return;
                }

                if (!TryFindToken(_activeRollPreview.Reference, out Token? token) || token == null)
                {
                    ClearRollPreview();
                    return;
                }

                if (TryDrawRollPreview(token, _activeRollPreview.Dice, out Canvas? previewRoot))
                {
                    _activeRollPreview.Visual = previewRoot;
                }
            }

            private bool TryDrawRollPreview(Token token, IReadOnlyList<int> dice, out Canvas? previewRoot)
            {
                previewRoot = null;

                Board? board = token.GetBoard();
                if (board == null || dice.Count == 0)
                {
                    return false;
                }

                int diceCount = dice.Count;
                double totalWidth = diceCount * RollPreviewDieSize + Math.Max(0, diceCount - 1) * RollPreviewDieGap;

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (int tokenX, int tokenY) = _owner.GetRelativeActiveTokenOrigin(token.SpaceIndex);
                double tokenCenterX = boardX + tokenX + ActiveTokenSize / 2.0;
                double left = tokenCenterX - totalWidth / 2.0;
                double top = boardY + tokenY - RollPreviewDieSize - RollPreviewBottomSpacing;

                previewRoot = new Canvas
                {
                    Width = totalWidth,
                    Height = RollPreviewDieSize,
                    Background = Brushes.Transparent,
                    IsHitTestVisible = false
                };

                for (int i = 0; i < diceCount; ++i)
                {
                    Rectangle die = new()
                    {
                        Width = RollPreviewDieSize,
                        Height = RollPreviewDieSize,
                        Fill = GameVisualDrawingHelpers.CreateDieBrush(dice[i], RollPreviewDieSize, RollPreviewDieSize),
                        IsHitTestVisible = false
                    };
                    Canvas.SetLeft(die, i * (RollPreviewDieSize + RollPreviewDieGap));
                    Canvas.SetTop(die, 0.0);
                    previewRoot.Children.Add(die);
                }

                Canvas.SetLeft(previewRoot, left);
                Canvas.SetTop(previewRoot, top);
                _mainWindow?.WorldTransientCanvas.Children.Add(previewRoot);
                return true;
            }

            public void ClearRollPreview()
            {
                if (_activeRollPreview == null)
                {
                    return;
                }

                ClearRollPreviewVisual();
                _activeRollPreview = null;
            }

            public void ClearRollPreview(
                int dimension,
                int month,
                byte playerId,
                BoardPosition position,
                int tokenIndex)
            {
                if (_activeRollPreview == null)
                {
                    return;
                }

                TokenVisualReference reference = new(dimension, month, playerId, position, tokenIndex);
                if (!MatchesPreviewReference(_activeRollPreview.Reference, reference))
                {
                    return;
                }

                ClearRollPreview();
            }

            private void ClearRollPreviewVisual()
            {
                if (_activeRollPreview?.Visual == null)
                {
                    return;
                }

                _mainWindow?.WorldTransientCanvas.Children.Remove(_activeRollPreview.Visual);
                _activeRollPreview.Visual = null;
            }

            public void UpdateTokenVisuals(Token token, bool preservePersistentRollPreview = false)
            {
                if (TryHandleMovementDestinationPreviewTokenUpdate(token, preservePersistentRollPreview))
                {
                    return;
                }

                RemoveToken(token, preservePersistentRollPreview);

                if (token.Dimension == -1)
                {
                    return;
                }

                if (_state.Timelines.Count > token.Dimension && token.Month > _state.Timelines[token.Dimension].Boards[^1].Month)
                {
                    return;
                }

                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(token.Dimension, token.Month);
                (int x, int y) = _owner.GetRelativeTokenOrigin(token);

                int size = token.CanRoll ? ActiveTokenSize : InactiveTokenSize;
                Brush[] brushes = token.CanRoll ? ActiveTokenBrushes[token.PlayerId] : InactiveTokenBrushes[token.PlayerId];

                Ellipse circle = new()
                {
                    Width = size,
                    Height = size,
                    Fill = brushes[1]
                };

                Canvas.SetLeft(circle, boardX + x);
                Canvas.SetTop(circle, boardY + y);

                if (token.CanRoll)
                {
                    GameButton button = new(circle, brushes)
                    {
                        Tag = token
                    };
                    button.Clicked += _owner.HandleTokenButtonClicked;

                    _tokenButtons[token] = button;
                    _owner.RegisterSelectableButton(button);
                    _mainWindow?.TokenButtonCanvas.Children.Add(button.Visual);
                    return;
                }

                _tokenVisuals[token] = circle;
                _mainWindow?.TokenGraphicsCanvas.Children.Add(circle);
            }

            public bool TryAnimateTokenAdvance(Token token, int distance, double speedPixelsPerSecond, bool animate, bool lockInteraction, Action onCompleted)
            {
                if (!animate || distance == 0 || speedPixelsPerSecond <= 0.0)
                {
                    return false;
                }

                Board? board = token.GetBoard();
                if (board == null || token.Dimension < 0 || token.Dimension >= _state.Timelines.Count)
                {
                    return false;
                }

                Point[] waypoints = BuildAdvanceWaypoints(token, distance);
                if (waypoints.Length < 2)
                {
                    return false;
                }

                ClearMovementDestinationPreview();
                CancelMovementAnimation();
                RemoveToken(token, keepPersistentRollPreviewVisual: !lockInteraction);

                Ellipse movingToken = new()
                {
                    Width = ActiveTokenSize,
                    Height = ActiveTokenSize,
                    Fill = ActiveTokenBrushes[token.PlayerId][1],
                    IsHitTestVisible = false
                };

                Canvas.SetLeft(movingToken, waypoints[0].X);
                Canvas.SetTop(movingToken, waypoints[0].Y);
                _mainWindow?.WorldTransientCanvas.Children.Add(movingToken);

                DispatcherTimer timer = new(DispatcherPriority.Render)
                {
                    Interval = TimeSpan.FromMilliseconds(MovementTickMs)
                };

                TokenMovementAnimationState animation = new()
                {
                    Token = token,
                    Visual = movingToken,
                    Timer = timer,
                    Waypoints = waypoints,
                    OnCompleted = onCompleted,
                    SpeedPixelsPerSecond = speedPixelsPerSecond,
                    LocksInteraction = lockInteraction,
                    SegmentIndex = 0,
                    SegmentDistance = 0.0,
                    LastTickUtc = DateTime.UtcNow
                };

                _activeMovementAnimation = animation;
                timer.Tick += HandleMovementAnimationTick;
                if (animation.LocksInteraction)
                {
                    _mainWindow?.SetTokenMovementInteractionLock(true);
                }
                timer.Start();
                return true;
            }

            public bool TryAnimateTokenAdvancePreview(
                Token token,
                int distance,
                double speedPixelsPerSecond,
                bool animate,
                bool commitDestinationAfterPreview)
            {
                void CompletePreview()
                {
                    ShowMovementDestinationPreview(token, distance, keepUntilAuthoritativeDestination: commitDestinationAfterPreview);
                    if (commitDestinationAfterPreview)
                    {
                        CommitPreviewDestination(token, distance);
                    }
                }

                if (TryAnimateTokenAdvance(
                        token,
                        distance,
                        speedPixelsPerSecond,
                        animate,
                        lockInteraction: false,
                        CompletePreview))
                {
                    return true;
                }

                if (!commitDestinationAfterPreview || distance == 0)
                {
                    return false;
                }

                ShowMovementDestinationPreview(token, distance, keepUntilAuthoritativeDestination: true);
                CommitPreviewDestination(token, distance);
                return true;
            }

            public void RemoveToken(
                Token token,
                bool preservePersistentRollPreview = false,
                bool keepPersistentRollPreviewVisual = false)
            {
                if (_activeRollPreview?.Visual != null && MatchesRollPreviewToken(token, _activeRollPreview.Reference))
                {
                    if (keepPersistentRollPreviewVisual && _activeRollPreview.PersistsThroughRender)
                    {
                        // Remote movement previews remove the stale source token before the host snapshot arrives.
                        // Keep the dice readout visible until the rolling player actually closes the roll overlay.
                    }
                    else if (preservePersistentRollPreview && _activeRollPreview.PersistsThroughRender)
                    {
                        ClearRollPreviewVisual();
                    }
                    else
                    {
                        ClearRollPreview();
                    }
                }

                if (_tokenButtons.TryGetValue(token, out GameButton? button))
                {
                    _owner.HandleTokenButtonRemoved(token);
                    _owner.UnregisterSelectableButton(button);
                    _mainWindow?.TokenButtonCanvas.Children.Remove(button.Visual);
                    button.Dispose();
                    _tokenButtons.Remove(token);
                }

                if (_tokenVisuals.TryGetValue(token, out Shape? shape))
                {
                    _mainWindow?.TokenGraphicsCanvas.Children.Remove(shape);
                    _tokenVisuals.Remove(token);
                }
            }

            public bool TryGetTokenButton(Token token, out GameButton? button)
            {
                return _tokenButtons.TryGetValue(token, out button);
            }

            public List<GameButton> GetTokenButtonsAt(Board board, byte position)
            {
                List<GameButton> buttons = [];
                foreach ((Token token, GameButton button) in _tokenButtons)
                {
                    if (token.GetBoard() == board && token.SpaceIndex == position)
                    {
                        buttons.Add(button);
                    }
                }

                buttons.Sort(static (left, right) =>
                {
                    Token? leftToken = left.Tag as Token;
                    Token? rightToken = right.Tag as Token;
                    if (leftToken == null || rightToken == null)
                    {
                        return 0;
                    }

                    return leftToken.PlayerId.CompareTo(rightToken.PlayerId);
                });

                return buttons;
            }

            private Point[] BuildAdvanceWaypoints(Token token, int distance)
            {
                int stepCount = Math.Abs(distance);
                if (stepCount == 0)
                {
                    return [];
                }

                Board? board = token.GetBoard();
                if (board == null)
                {
                    return [];
                }

                int direction = Math.Sign(distance);
                Point[] waypoints = new Point[stepCount + 1];
                byte position = token.SpaceIndex;
                for (int step = 0; step <= stepCount; ++step)
                {
                    waypoints[step] = GetWorldActiveTokenPoint(board, position);
                    if (step == stepCount)
                    {
                        continue;
                    }

                    position = OffsetPosition(position, direction);
                }

                return waypoints;
            }

            private Point GetWorldActiveTokenPoint(Board board, byte position)
            {
                (int boardX, int boardY) = _owner.GetRelativeBoardOrigin(board.Dimension, board.Month);
                (int tokenX, int tokenY) = _owner.GetRelativeActiveTokenOrigin(position);
                return new Point(boardX + tokenX, boardY + tokenY);
            }

            private byte OffsetPosition(byte position, int direction)
            {
                int next = (position + direction) % _state.BoardSize;
                if (next < 0)
                {
                    next += _state.BoardSize;
                }

                return (byte)next;
            }

            private void ShowMovementDestinationPreview(Token token, int distance, bool keepUntilAuthoritativeDestination)
            {
                ClearMovementDestinationPreview();

                Point[] waypoints = BuildAdvanceWaypoints(token, distance);
                if (waypoints.Length == 0)
                {
                    return;
                }

                Point destination = waypoints[^1];
                byte destinationPosition = OffsetPositionByDistance(token.SpaceIndex, distance);
                Ellipse visual = new()
                {
                    Width = ActiveTokenSize,
                    Height = ActiveTokenSize,
                    Fill = ActiveTokenBrushes[token.PlayerId][1],
                    IsHitTestVisible = false
                };

                Canvas.SetLeft(visual, destination.X);
                Canvas.SetTop(visual, destination.Y);
                _mainWindow?.WorldTransientCanvas.Children.Add(visual);
                _movementDestinationPreview = new TokenMovementDestinationPreviewState
                {
                    Token = token,
                    Reference = CreateTokenReference(token),
                    DestinationPosition = destinationPosition,
                    KeepUntilAuthoritativeDestination = keepUntilAuthoritativeDestination,
                    GuardExpiresUtc = DateTime.UtcNow.AddMilliseconds(MovementDestinationPreviewGuardMs),
                    Visual = visual
                };
            }

            private void CommitPreviewDestination(Token token, int distance)
            {
                Board? board = token.GetBoard();
                if (board == null || distance == 0)
                {
                    return;
                }

                byte destinationPosition = OffsetPositionByDistance(token.SpaceIndex, distance);
                if (token.SpaceIndex == destinationPosition)
                {
                    return;
                }

                token.MoveTo(destinationPosition);
            }

            private bool TryHandleMovementDestinationPreviewTokenUpdate(Token token, bool preservePersistentRollPreview)
            {
                if (_movementDestinationPreview == null || !MatchesMovementPreviewToken(token, _movementDestinationPreview))
                {
                    return false;
                }

                TokenMovementDestinationPreviewState preview = _movementDestinationPreview;
                if (preview.KeepUntilAuthoritativeDestination && DateTime.UtcNow > preview.GuardExpiresUtc)
                {
                    ClearMovementDestinationPreview();
                    return false;
                }

                if (token.Dimension != preview.Reference.Dimension
                    || token.Month != preview.Reference.Month)
                {
                    ClearMovementDestinationPreview();
                    return false;
                }

                if (token.SpaceIndex == preview.DestinationPosition)
                {
                    if (preview.KeepUntilAuthoritativeDestination && ReferenceEquals(token, preview.Token))
                    {
                        // This is the guest-side optimistic commit. Keep the destination marker visible
                        // until an authoritative snapshot catches up so stale source snapshots cannot
                        // create a brief no-token gap after the animation finishes.
                        return false;
                    }

                    ClearMovementDestinationPreview();
                    return false;
                }

                // A remote advance preview has finished, but the authoritative snapshot has not caught up yet.
                // Keep rendering the destination marker and suppress the stale source token to avoid snap-back.
                RemoveToken(token, preservePersistentRollPreview, keepPersistentRollPreviewVisual: true);
                return true;
            }

            private bool MatchesMovementPreviewToken(Token token, TokenMovementDestinationPreviewState preview)
            {
                if (ReferenceEquals(token, preview.Token))
                {
                    return true;
                }

                if (token.PlayerId != preview.Reference.PlayerId
                    || token.Dimension != preview.Reference.Dimension
                    || token.Month != preview.Reference.Month)
                {
                    return false;
                }

                Board? board = token.GetBoard();
                return board != null
                    && preview.Reference.TokenIndex >= 0
                    && preview.Reference.TokenIndex < board.Tokens.Count
                    && ReferenceEquals(board.Tokens[preview.Reference.TokenIndex], token);
            }

            private void ClearMovementDestinationPreview()
            {
                if (_movementDestinationPreview == null)
                {
                    return;
                }

                ClearMovementDestinationPreviewVisual();
                _movementDestinationPreview = null;
            }

            private void ClearMovementDestinationPreviewVisual()
            {
                if (_movementDestinationPreview?.Visual == null)
                {
                    return;
                }

                _mainWindow?.WorldTransientCanvas.Children.Remove(_movementDestinationPreview.Visual);
                _movementDestinationPreview.Visual = null;
            }

            private TokenVisualReference CreateTokenReference(Token token)
            {
                Board? board = token.GetBoard();
                return new TokenVisualReference(
                    token.Dimension,
                    token.Month,
                    token.PlayerId,
                    token.Position,
                    board?.Tokens.IndexOf(token) ?? -1);
            }

            private bool TryFindToken(TokenVisualReference reference, out Token? token)
            {
                token = null;
                if (reference.Dimension < 0 || reference.Dimension >= _state.Timelines.Count)
                {
                    return false;
                }

                Board? board = null;
                foreach (Board candidate in _state.Timelines[reference.Dimension].Boards)
                {
                    if (candidate.Month == reference.Month)
                    {
                        board = candidate;
                        break;
                    }
                }

                if (board == null)
                {
                    return false;
                }

                if (reference.TokenIndex >= 0
                    && reference.TokenIndex < board.Tokens.Count
                    && MatchesTokenReference(board.Tokens[reference.TokenIndex], reference))
                {
                    token = board.Tokens[reference.TokenIndex];
                    return true;
                }

                foreach (Token candidate in board.Tokens)
                {
                    if (MatchesTokenReference(candidate, reference))
                    {
                        token = candidate;
                        return true;
                    }
                }

                if (reference.TokenIndex >= 0
                    && reference.TokenIndex < board.Tokens.Count
                    && MatchesTokenOwnerReference(board.Tokens[reference.TokenIndex], reference))
                {
                    token = board.Tokens[reference.TokenIndex];
                    return true;
                }

                List<Token> ownerMatches = [];
                foreach (Token candidate in board.Tokens)
                {
                    if (MatchesTokenOwnerReference(candidate, reference))
                    {
                        ownerMatches.Add(candidate);
                    }
                }

                if (ownerMatches.Count == 1)
                {
                    token = ownerMatches[0];
                    return true;
                }

                return false;
            }

            private static bool MatchesTokenReference(Token token, TokenVisualReference reference)
            {
                return token.PlayerId == reference.PlayerId
                    && token.Position == reference.Position
                    && token.Dimension == reference.Dimension
                    && token.Month == reference.Month;
            }

            private static bool MatchesTokenOwnerReference(Token token, TokenVisualReference reference)
            {
                return token.PlayerId == reference.PlayerId
                    && token.Dimension == reference.Dimension
                    && token.Month == reference.Month;
            }

            private static bool MatchesRollPreviewToken(Token token, TokenVisualReference reference)
            {
                if (MatchesTokenReference(token, reference))
                {
                    return true;
                }

                if (!MatchesTokenOwnerReference(token, reference))
                {
                    return false;
                }

                Board? board = token.GetBoard();
                if (board == null)
                {
                    return false;
                }

                if (reference.TokenIndex >= 0)
                {
                    return reference.TokenIndex < board.Tokens.Count
                        && ReferenceEquals(board.Tokens[reference.TokenIndex], token);
                }

                int ownerTokenCount = 0;
                foreach (Token candidate in board.Tokens)
                {
                    if (MatchesTokenOwnerReference(candidate, reference))
                    {
                        ownerTokenCount++;
                    }
                }

                return ownerTokenCount == 1;
            }

            private static bool MatchesPreviewReference(TokenVisualReference active, TokenVisualReference incoming)
            {
                if (active.Dimension != incoming.Dimension
                    || active.Month != incoming.Month
                    || active.PlayerId != incoming.PlayerId)
                {
                    return false;
                }

                if (active.TokenIndex >= 0 && incoming.TokenIndex >= 0)
                {
                    return active.TokenIndex == incoming.TokenIndex;
                }

                return active.Position == incoming.Position;
            }

            private byte OffsetPositionByDistance(byte position, int distance)
            {
                int direction = Math.Sign(distance);
                int stepCount = Math.Abs(distance);
                byte result = position;
                for (int i = 0; i < stepCount; ++i)
                {
                    result = OffsetPosition(result, direction);
                }

                return result;
            }

            private void HandleMovementAnimationTick(object? sender, EventArgs e)
            {
                if (_activeMovementAnimation == null)
                {
                    return;
                }

                TokenMovementAnimationState animation = _activeMovementAnimation;
                DateTime nowUtc = DateTime.UtcNow;
                double deltaSeconds = Math.Max(0.0, (nowUtc - animation.LastTickUtc).TotalSeconds);
                animation.LastTickUtc = nowUtc;
                if (deltaSeconds <= 0.0)
                {
                    return;
                }

                double remainingPixels = animation.SpeedPixelsPerSecond * deltaSeconds;
                while (remainingPixels > 0.0 && animation.SegmentIndex < animation.Waypoints.Length - 1)
                {
                    Point start = animation.Waypoints[animation.SegmentIndex];
                    Point end = animation.Waypoints[animation.SegmentIndex + 1];
                    Vector segmentVector = end - start;
                    double segmentLength = segmentVector.Length;

                    if (segmentLength <= double.Epsilon)
                    {
                        animation.SegmentIndex++;
                        animation.SegmentDistance = 0.0;
                        continue;
                    }

                    double pixelsLeftInSegment = segmentLength - animation.SegmentDistance;
                    if (remainingPixels >= pixelsLeftInSegment)
                    {
                        animation.SegmentIndex++;
                        animation.SegmentDistance = 0.0;
                        remainingPixels -= pixelsLeftInSegment;
                        Canvas.SetLeft(animation.Visual, end.X);
                        Canvas.SetTop(animation.Visual, end.Y);
                        continue;
                    }

                    animation.SegmentDistance += remainingPixels;
                    double progress = animation.SegmentDistance / segmentLength;
                    Point current = start + (segmentVector * progress);
                    Canvas.SetLeft(animation.Visual, current.X);
                    Canvas.SetTop(animation.Visual, current.Y);
                    remainingPixels = 0.0;
                }

                if (animation.SegmentIndex < animation.Waypoints.Length - 1)
                {
                    return;
                }

                if (!animation.IsHoldingAtDestination)
                {
                    animation.IsHoldingAtDestination = true;
                    animation.DestinationHoldElapsedMs = 0.0;
                    return;
                }

                animation.DestinationHoldElapsedMs += deltaSeconds * 1000.0;
                if (animation.DestinationHoldElapsedMs < DestinationHoldMs)
                {
                    return;
                }

                FinishMovementAnimation(animation);
            }

            private void FinishMovementAnimation(TokenMovementAnimationState animation)
            {
                animation.Timer.Stop();
                animation.Timer.Tick -= HandleMovementAnimationTick;

                if (ReferenceEquals(_activeMovementAnimation, animation))
                {
                    _activeMovementAnimation = null;
                }

                if (animation.LocksInteraction)
                {
                    _mainWindow?.SetTokenMovementInteractionLock(false);
                }

                try
                {
                    animation.OnCompleted();
                }
                finally
                {
                    _mainWindow?.WorldTransientCanvas.Children.Remove(animation.Visual);
                }
            }

            private void CancelMovementAnimation()
            {
                if (_activeMovementAnimation == null)
                {
                    return;
                }

                TokenMovementAnimationState animation = _activeMovementAnimation;
                _activeMovementAnimation = null;
                animation.Timer.Stop();
                animation.Timer.Tick -= HandleMovementAnimationTick;
                _mainWindow?.WorldTransientCanvas.Children.Remove(animation.Visual);
                if (animation.LocksInteraction)
                {
                    _mainWindow?.SetTokenMovementInteractionLock(false);
                }
            }
        }
    }
}
