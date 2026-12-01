using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Input.StateChanges;
using osuTK;
using osuTK.Input;
using Whiteboard.App.History;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Interactive 1920x1080 slide drawing surface supporting simultaneous native multi-touch
    /// (keyed by <see cref="TouchSource"/>) and mouse/stylus input without double-firing.
    /// </summary>
    public partial class SlideCanvas : CompositeDrawable
    {
        public static readonly Vector2 SLIDE_SIZE = new Vector2(1920, 1080);

        [Resolved]
        private WhiteboardDocument document { get; set; } = null!;

        [Resolved]
        private WhiteboardToolState toolState { get; set; } = null!;

        [Resolved]
        private CommandHistory history { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        [Resolved(canBeNull: true)]
        private Whiteboard.App.Diagnostics.WhiteboardDiagnostics? diagnostics { get; set; }

        private readonly Box background;
        private readonly BufferedContainer strokeBuffer;
        private readonly Container<DrawableStroke> strokeLayer;
        private readonly Container<DrawableStroke> previewLayer;
        private readonly SelectionOverlay selectionOverlay;

        private readonly Dictionary<StrokeData, DrawableStroke> strokeDrawables = new Dictionary<StrokeData, DrawableStroke>();
        private readonly List<StrokeData> selectedStrokes = new List<StrokeData>();

        private SlideData? boundSlide;

        // Active multi-touch sessions keyed by TouchSource.
        private readonly Dictionary<TouchSource, ActiveDrawSession> touchDrawSessions = new Dictionary<TouchSource, ActiveDrawSession>();
        private readonly Dictionary<TouchSource, HashSet<StrokeData>> touchEraseSessions = new Dictionary<TouchSource, HashSet<StrokeData>>();
        private TouchSource? primarySelectTouch;

        // Active mouse/stylus session.
        private ActiveDrawSession? mouseDrawSession;
        private HashSet<StrokeData>? mouseEraseSession;
        private SelectDragMode mouseSelectMode = SelectDragMode.None;
        private Vector2 selectDragStart;
        private Vector2 selectLastPos;
        private Vector2 selectAccumulatedDelta;

        public IReadOnlyList<StrokeData> SelectedStrokes => selectedStrokes;

        internal Func<TouchDownEvent, bool>? OnTouchDownIntercept { get; set; }
        internal Action<TouchMoveEvent>? OnTouchMoveIntercept { get; set; }
        internal Action<TouchUpEvent>? OnTouchUpIntercept { get; set; }
        internal Func<Vector2, bool>? IsTouchBlockedByOverlay { get; set; }

        public SlideCanvas()
        {
            Size = SLIDE_SIZE;
            Masking = true;

            InternalChildren =
            [
                background = new Box { RelativeSizeAxes = Axes.Both },
                strokeBuffer = new BufferedContainer(cachedFrameBuffer: true)
                {
                    RelativeSizeAxes = Axes.Both,
                    RedrawOnScale = false,
                    BackgroundColour = Colour4.Transparent,
                    Child = strokeLayer = new Container<DrawableStroke> { RelativeSizeAxes = Axes.Both }
                },
                previewLayer = new Container<DrawableStroke> { RelativeSizeAxes = Axes.Both },
                selectionOverlay = new SelectionOverlay()
            ];
        }

        public void UpdateViewportZoom(float zoom)
        {
            float fbScale = zoom > 1.5f ? 1.5f / zoom : 1f;
            strokeBuffer.FrameBufferScale = new Vector2(fbScale);
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            toolState.DarkBoardMode.BindValueChanged(e =>
            {
                background.FadeColour(e.NewValue ? colours.DarkBoard : colours.LightPaper, 200, Easing.OutQuint);
            }, true);

            toolState.ActiveTool.BindValueChanged(e =>
            {
                if (e.NewValue != WhiteboardTool.Select)
                    ClearSelection();
            });

            document.ActiveSlideChanged += bindSlide;
            bindSlide(document.CurrentSlide);
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            requestBufferRedraw();
        }

        private void requestBufferRedraw() => Scheduler.AddOnce(strokeBuffer.ForceRedraw);

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            if (boundSlide != null)
                boundSlide.Strokes.CollectionChanged -= onStrokesCollectionChanged;

            document.ActiveSlideChanged -= bindSlide;
        }

        private void bindSlide(SlideData slide)
        {
            if (boundSlide != null)
                boundSlide.Strokes.CollectionChanged -= onStrokesCollectionChanged;

            cancelAllActiveInputs();
            ClearSelection();

            boundSlide = slide;
            boundSlide.Strokes.CollectionChanged += onStrokesCollectionChanged;

            diagnostics?.LogEvent("Slide", $"Bound slide {document.CurrentSlideIndex.Value + 1}/{document.Slides.Count} (strokes={boundSlide.Strokes.Count})");
            rebuildStrokeLayer();
        }

        private void rebuildStrokeLayer()
        {
            strokeLayer.Clear();
            strokeDrawables.Clear();

            if (boundSlide == null)
                return;

            foreach (StrokeData stroke in boundSlide.Strokes)
                addDrawableStroke(stroke);

            requestBufferRedraw();
        }

        private void onStrokesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                rebuildStrokeLayer();
                ClearSelection();
                return;
            }

            if (e.OldItems != null)
            {
                foreach (StrokeData oldStroke in e.OldItems)
                {
                    if (strokeDrawables.Remove(oldStroke, out DrawableStroke? drawable))
                        strokeLayer.Remove(drawable, true);

                    selectedStrokes.Remove(oldStroke);
                }
            }

            if (e.NewItems != null)
            {
                foreach (StrokeData newStroke in e.NewItems)
                    addDrawableStroke(newStroke);
            }

            selectionOverlay.SetSelection(selectedStrokes);
            requestBufferRedraw();
        }

        private void addDrawableStroke(StrokeData stroke)
        {
            if (strokeDrawables.ContainsKey(stroke))
                return;

            var drawable = new DrawableStroke(stroke, requestBufferRedraw);
            strokeDrawables[stroke] = drawable;
            strokeLayer.Add(drawable);
        }

        public void ClearSelection()
        {
            selectedStrokes.Clear();
            selectionOverlay.SetSelection(selectedStrokes);
            selectionOverlay.ClearMarquee();
        }

        public void DeleteSelection()
        {
            if (boundSlide == null || selectedStrokes.Count == 0)
                return;

            var toRemove = selectedStrokes.ToArray();
            ClearSelection();
            history.Execute(new RemoveStrokesCommand(boundSlide, toRemove));
            diagnostics?.LogEvent("Select", $"Deleted strokes={toRemove.Length}");
        }

        #region Native Multi-Touch Input

        public void CancelActiveTouchSessions()
        {
            foreach (ActiveDrawSession session in touchDrawSessions.Values)
                previewLayer.Remove(session.Preview, true);

            touchDrawSessions.Clear();

            bool restoredEraser = false;
            foreach (HashSet<StrokeData> eraseSet in touchEraseSessions.Values)
            {
                foreach (StrokeData stroke in eraseSet)
                {
                    if (strokeDrawables.TryGetValue(stroke, out DrawableStroke? drawable))
                    {
                        drawable.Alpha = 1f;
                        restoredEraser = true;
                    }
                }
            }

            if (restoredEraser)
                requestBufferRedraw();

            touchEraseSessions.Clear();
            primarySelectTouch = null;
        }

        private bool hasActiveTouchSession()
            => touchDrawSessions.Count > 0 || touchEraseSessions.Count > 0 || primarySelectTouch != null;

        protected override bool OnTouchDown(TouchDownEvent e)
        {
            if (IsTouchBlockedByOverlay?.Invoke(e.ScreenSpaceTouchDownPosition) == true)
                return false;

            if (OnTouchDownIntercept?.Invoke(e) == true)
                return true;

            if (boundSlide == null)
                return false;

            if (!toolState.MultiTouchEnabled.Value && hasActiveTouchSession())
                return true;

            Vector2 localPos = ToLocalSpace(e.ScreenSpaceTouchDownPosition);

            switch (toolState.ActiveTool.Value)
            {
                case WhiteboardTool.Pen:
                case WhiteboardTool.Highlighter:
                    beginTouchDraw(e.Touch.Source, localPos);
                    return true;

                case WhiteboardTool.Eraser:
                    var hitSet = new HashSet<StrokeData>();
                    touchEraseSessions[e.Touch.Source] = hitSet;
                    collectEraserHits(localPos, hitSet);
                    return true;

                case WhiteboardTool.Select:
                    if (primarySelectTouch != null)
                        return true;

                    primarySelectTouch = e.Touch.Source;
                    beginSelectInteraction(localPos);
                    return true;
            }

            return false;
        }

        protected override void OnTouchMove(TouchMoveEvent e)
        {
            OnTouchMoveIntercept?.Invoke(e);

            if (touchDrawSessions.Count == 0 && touchEraseSessions.Count == 0 && primarySelectTouch == null)
                return;

            Vector2 localPos = ToLocalSpace(e.ScreenSpaceTouch.Position);

            if (touchDrawSessions.TryGetValue(e.Touch.Source, out ActiveDrawSession? session))
            {
                extendDrawSession(session, localPos);
                return;
            }

            if (touchEraseSessions.TryGetValue(e.Touch.Source, out HashSet<StrokeData>? eraseSet))
            {
                collectEraserHits(localPos, eraseSet);
                return;
            }

            if (primarySelectTouch == e.Touch.Source)
                updateSelectInteraction(localPos);
        }

        protected override void OnTouchUp(TouchUpEvent e)
        {
            OnTouchUpIntercept?.Invoke(e);

            if (touchDrawSessions.Remove(e.Touch.Source, out ActiveDrawSession? session))
            {
                finishDrawSession(session);
                return;
            }

            if (touchEraseSessions.Remove(e.Touch.Source, out HashSet<StrokeData>? eraseSet))
            {
                commitEraserHits(eraseSet);
                return;
            }

            if (primarySelectTouch == e.Touch.Source)
            {
                finishSelectInteraction(ToLocalSpace(e.ScreenSpaceTouch.Position));
                primarySelectTouch = null;
            }
        }

        #endregion

        #region Mouse & Stylus-as-Mouse Input

        protected override bool OnMouseDown(MouseDownEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return false;

            if (e.CurrentState.Keyboard.Keys.IsPressed(Key.Space))
                return false;

            if (e.Button != MouseButton.Left || boundSlide == null)
                return false;

            Vector2 localPos = e.MousePosition;

            switch (toolState.ActiveTool.Value)
            {
                case WhiteboardTool.Pen:
                case WhiteboardTool.Highlighter:
                    mouseDrawSession = createDrawSession(localPos);
                    return true;

                case WhiteboardTool.Eraser:
                    mouseEraseSession = new HashSet<StrokeData>();
                    collectEraserHits(localPos, mouseEraseSession);
                    return true;

                case WhiteboardTool.Select:
                    beginSelectInteraction(localPos);
                    return true;
            }

            return false;
        }

        protected override bool OnDragStart(DragStartEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return false;

            return e.Button == MouseButton.Left &&
                   (mouseDrawSession != null || mouseEraseSession != null || mouseSelectMode != SelectDragMode.None);
        }

        protected override void OnDrag(DragEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return;

            Vector2 localPos = e.MousePosition;

            if (mouseDrawSession != null)
            {
                extendDrawSession(mouseDrawSession, localPos);
                return;
            }

            if (mouseEraseSession != null)
            {
                collectEraserHits(localPos, mouseEraseSession);
                return;
            }

            if (mouseSelectMode != SelectDragMode.None)
                updateSelectInteraction(localPos);
        }

        protected override void OnDragEnd(DragEndEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return;

            finishMouseSession(e.MousePosition);
        }

        protected override void OnMouseUp(MouseUpEvent e)
        {
            if (e.CurrentState.Mouse.LastSource is ISourcedFromTouch)
                return;

            if (e.Button != MouseButton.Left)
                return;

            finishMouseSession(e.MousePosition);
        }

        private void finishMouseSession(Vector2 localPos)
        {
            if (mouseDrawSession != null)
            {
                ActiveDrawSession session = mouseDrawSession;
                mouseDrawSession = null;
                finishDrawSession(session);
            }

            if (mouseEraseSession != null)
            {
                HashSet<StrokeData> eraseSet = mouseEraseSession;
                mouseEraseSession = null;
                commitEraserHits(eraseSet);
            }

            if (mouseSelectMode != SelectDragMode.None)
                finishSelectInteraction(localPos);
        }

        #endregion

        #region Drawing / Erasing / Selection Helpers

        private void beginTouchDraw(TouchSource source, Vector2 localPos)
        {
            if (touchDrawSessions.Remove(source, out ActiveDrawSession? existing))
                previewLayer.Remove(existing.Preview, true);

            touchDrawSessions[source] = createDrawSession(localPos);
        }

        private ActiveDrawSession createDrawSession(Vector2 startPos)
        {
            bool isHighlighter = toolState.ActiveTool.Value == WhiteboardTool.Highlighter;
            bool useNib = !isHighlighter && toolState.NibEnabled.Value;
            float radius = isHighlighter ? toolState.StrokeWidth.Value * 2.2f : toolState.StrokeWidth.Value;
            float opacity = isHighlighter ? 0.35f : 1f;

            var rawSamples = new List<StrokeSample> { new StrokeSample(startPos, Time.Current) };
            InkStrokeModeler? modeler = null;
            List<ModeledStrokePoint>? modeledPoints = null;
            List<float>? initialRadii = null;

            if (toolState.SmoothingEnabled.Value)
            {
                modeler = new InkStrokeModeler();
                ModeledStrokePoint first = modeler.Start(startPos, Time.Current / 1000.0);
                modeledPoints = new List<ModeledStrokePoint> { first };

                if (useNib)
                    initialRadii = StrokeData.ComputeNibRadiiFromModeledPoints(modeledPoints, radius, applyFullEndTaper: false);
            }
            else if (useNib)
            {
                initialRadii = StrokeData.ComputeNibRadii(rawSamples, radius, applyFullEndTaper: false);
            }

            var data = new StrokeData([startPos], toolState.Colour.Value, radius, opacity, isHighlighter, initialRadii, useNib);
            var preview = new DrawableStroke(data);
            previewLayer.Add(preview);

            return new ActiveDrawSession(rawSamples, modeler, modeledPoints, data, preview);
        }

        private void extendDrawSession(ActiveDrawSession session, Vector2 pos)
        {
            if (session.Modeler != null && session.ModeledPoints != null)
            {
                if (Vector2.DistanceSquared(session.RawSamples[^1].Position, pos) < 0.25f)
                    return;

                double nowMs = Time.Current;
                session.RawSamples.Add(new StrokeSample(pos, nowMs));
                session.ModeledPoints.AddRange(session.Modeler.Update(pos, nowMs / 1000.0));

                List<ModeledStrokePoint> predicted = session.Modeler.PredictToAnchor();
                var previewPoints = new List<ModeledStrokePoint>(session.ModeledPoints.Count + predicted.Count);
                previewPoints.AddRange(session.ModeledPoints);
                previewPoints.AddRange(predicted);

                session.Stroke.Points.Clear();
                foreach (ModeledStrokePoint pt in previewPoints)
                    session.Stroke.Points.Add(pt.Position);

                if (session.Stroke.UseCalligraphicNib)
                {
                    List<float> liveRadii = StrokeData.ComputeNibRadiiFromModeledPoints(previewPoints, session.Stroke.Radius, applyFullEndTaper: true);
                    session.Stroke.Radii.Clear();
                    session.Stroke.Radii.AddRange(liveRadii);
                }

                session.Preview.SyncFromData();
                return;
            }

            if (Vector2.DistanceSquared(session.RawSamples[^1].Position, pos) < 4f)
                return;

            session.RawSamples.Add(new StrokeSample(pos, Time.Current));
            session.Stroke.Points.Add(pos);

            if (session.Stroke.UseCalligraphicNib)
            {
                List<float> liveRadii = StrokeData.ComputeNibRadii(session.RawSamples, session.Stroke.Radius, applyFullEndTaper: true);
                session.Stroke.Radii.Clear();
                session.Stroke.Radii.AddRange(liveRadii);
            }

            session.Preview.SyncFromData();
        }

        private void finishDrawSession(ActiveDrawSession session)
        {
            previewLayer.Remove(session.Preview, true);

            if (boundSlide == null)
                return;

            List<Vector2> finalPoints;
            List<float>? finalRadii = null;

            if (session.Modeler != null && session.ModeledPoints != null)
            {
                session.ModeledPoints.AddRange(session.Modeler.EndStroke());

                finalPoints = new List<Vector2>(session.ModeledPoints.Count);
                foreach (ModeledStrokePoint pt in session.ModeledPoints)
                    finalPoints.Add(pt.Position);

                if (session.Stroke.UseCalligraphicNib)
                    finalRadii = StrokeData.ComputeNibRadiiFromModeledPoints(session.ModeledPoints, session.Stroke.Radius, applyFullEndTaper: true);
            }
            else if (session.Stroke.UseCalligraphicNib)
            {
                finalPoints = session.RawSamples.ConvertAll(s => s.Position);
                finalRadii = StrokeData.ComputeNibRadii(session.RawSamples, session.Stroke.Radius, applyFullEndTaper: true);
            }
            else
            {
                finalPoints = session.RawSamples.ConvertAll(s => s.Position);
            }

            var committed = new StrokeData(
                finalPoints,
                session.Stroke.Colour,
                session.Stroke.Radius,
                session.Stroke.Opacity,
                session.Stroke.IsHighlighter,
                finalRadii,
                session.Stroke.UseCalligraphicNib);

            history.Execute(new AddStrokeCommand(boundSlide, committed));
            diagnostics?.LogEvent("Stroke", $"Added points={committed.Points.Count} nib={committed.UseCalligraphicNib} smooth={session.Modeler != null} highlighter={committed.IsHighlighter}");
        }

        private void collectEraserHits(Vector2 localPos, HashSet<StrokeData> hitSet)
        {
            if (boundSlide == null)
                return;

            const float eraser_tolerance = 14f;

            foreach (StrokeData stroke in boundSlide.Strokes)
            {
                if (hitSet.Contains(stroke))
                    continue;

                if (stroke.HitTest(localPos, eraser_tolerance))
                {
                    hitSet.Add(stroke);
                    if (strokeDrawables.TryGetValue(stroke, out DrawableStroke? drawable))
                    {
                        drawable.Alpha = 0.25f;
                        requestBufferRedraw();
                    }
                }
            }
        }

        private void commitEraserHits(HashSet<StrokeData> hitSet)
        {
            if (boundSlide == null || hitSet.Count == 0)
                return;

            foreach (StrokeData stroke in hitSet)
            {
                if (strokeDrawables.TryGetValue(stroke, out DrawableStroke? drawable))
                    drawable.Alpha = 1f;
            }

            requestBufferRedraw();
            int removedCount = hitSet.Count;
            history.Execute(new RemoveStrokesCommand(boundSlide, hitSet));
            diagnostics?.LogEvent("Erase", $"Removed strokes={removedCount}");
        }

        private void beginSelectInteraction(Vector2 localPos)
        {
            selectDragStart = localPos;
            selectLastPos = localPos;
            selectAccumulatedDelta = Vector2.Zero;

            if (selectionOverlay.ContainsPointInSelection(localPos))
            {
                mouseSelectMode = SelectDragMode.MovingSelection;
                return;
            }

            StrokeData? hitStroke = findTopStrokeAt(localPos);
            if (hitStroke != null)
            {
                selectedStrokes.Clear();
                selectedStrokes.Add(hitStroke);
                selectionOverlay.SetSelection(selectedStrokes);
                mouseSelectMode = SelectDragMode.MovingSelection;
                return;
            }

            ClearSelection();
            mouseSelectMode = SelectDragMode.Marquee;
            selectionOverlay.SetMarquee(localPos, localPos);
        }

        private void updateSelectInteraction(Vector2 localPos)
        {
            if (mouseSelectMode == SelectDragMode.Marquee)
            {
                selectionOverlay.SetMarquee(selectDragStart, localPos);
                return;
            }

            if (mouseSelectMode == SelectDragMode.MovingSelection)
            {
                Vector2 step = localPos - selectLastPos;
                selectLastPos = localPos;
                selectAccumulatedDelta += step;

                foreach (StrokeData stroke in selectedStrokes)
                    stroke.Offset.Value += step;

                selectionOverlay.RefreshBounds();
            }
        }

        private void finishSelectInteraction(Vector2 localPos)
        {
            if (mouseSelectMode == SelectDragMode.Marquee)
            {
                selectionOverlay.ClearMarquee();

                float x = Math.Min(selectDragStart.X, localPos.X);
                float y = Math.Min(selectDragStart.Y, localPos.Y);
                float w = Math.Abs(localPos.X - selectDragStart.X);
                float h = Math.Abs(localPos.Y - selectDragStart.Y);

                selectedStrokes.Clear();
                if (boundSlide != null && (w > 4f || h > 4f))
                {
                    var marqueeRect = new RectangleF(x, y, w, h);
                    foreach (StrokeData stroke in boundSlide.Strokes)
                    {
                        if (marqueeRect.IntersectsWith(stroke.GetBoundingBox()))
                            selectedStrokes.Add(stroke);
                    }
                }

                selectionOverlay.SetSelection(selectedStrokes);
            }
            else if (mouseSelectMode == SelectDragMode.MovingSelection)
            {
                if (selectAccumulatedDelta.LengthSquared > 0.5f && selectedStrokes.Count > 0)
                {
                    // Revert temporary live drag offset, then commit via CommandHistory so Undo/Redo stays exact.
                    foreach (StrokeData stroke in selectedStrokes)
                        stroke.Offset.Value -= selectAccumulatedDelta;

                    history.Execute(new MoveStrokesCommand(selectedStrokes, selectAccumulatedDelta));
                    selectionOverlay.RefreshBounds();
                }
            }

            mouseSelectMode = SelectDragMode.None;
        }

        private StrokeData? findTopStrokeAt(Vector2 localPos)
        {
            if (boundSlide == null)
                return null;

            const float hit_padding = 12f;
            for (int i = boundSlide.Strokes.Count - 1; i >= 0; i--)
            {
                StrokeData stroke = boundSlide.Strokes[i];
                if (stroke.HitTest(localPos, hit_padding))
                    return stroke;
            }

            return null;
        }

        private void cancelAllActiveInputs()
        {
            foreach (ActiveDrawSession session in touchDrawSessions.Values)
                previewLayer.Remove(session.Preview, true);

            touchDrawSessions.Clear();
            touchEraseSessions.Clear();
            primarySelectTouch = null;

            if (mouseDrawSession != null)
            {
                previewLayer.Remove(mouseDrawSession.Preview, true);
                mouseDrawSession = null;
            }

            mouseEraseSession = null;
            mouseSelectMode = SelectDragMode.None;
        }

        private sealed class ActiveDrawSession
        {
            public readonly List<StrokeSample> RawSamples;
            public readonly InkStrokeModeler? Modeler;
            public readonly List<ModeledStrokePoint>? ModeledPoints;
            public readonly StrokeData Stroke;
            public readonly DrawableStroke Preview;

            public ActiveDrawSession(
                List<StrokeSample> rawSamples,
                InkStrokeModeler? modeler,
                List<ModeledStrokePoint>? modeledPoints,
                StrokeData stroke,
                DrawableStroke preview)
            {
                RawSamples = rawSamples;
                Modeler = modeler;
                ModeledPoints = modeledPoints;
                Stroke = stroke;
                Preview = preview;
            }
        }

        private enum SelectDragMode
        {
            None,
            Marquee,
            MovingSelection
        }

        #endregion
    }
}
