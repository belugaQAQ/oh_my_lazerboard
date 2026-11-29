using System;
using osu.Framework.Bindables;
using osuTK;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Tracks zoom and pan state for the slide workspace and provides focal-point
    /// zoom and two-finger pinch/pan math independent of UI widgets.
    /// </summary>
    public class CanvasViewportState
    {
        public const float MIN_ZOOM = 0.25f;
        public const float MAX_ZOOM = 6.0f;
        public const float DEFAULT_ZOOM = 1.0f;

        public readonly BindableFloat Zoom = new BindableFloat(DEFAULT_ZOOM)
        {
            MinValue = MIN_ZOOM,
            MaxValue = MAX_ZOOM,
            Default = DEFAULT_ZOOM
        };

        public readonly Bindable<Vector2> Pan = new Bindable<Vector2>(Vector2.Zero);

        public bool IsDefault => MathF.Abs(Zoom.Value - DEFAULT_ZOOM) < 0.001f && Pan.Value.LengthSquared < 0.25f;

        public void ZoomAroundFocalPoint(float zoomFactor, Vector2 focalFromCentre, Vector2 viewportSize)
        {
            float oldZoom = Zoom.Value;
            float newZoom = Math.Clamp(oldZoom * zoomFactor, MIN_ZOOM, MAX_ZOOM);

            Vector2 newPan = focalFromCentre - (focalFromCentre - Pan.Value) * (newZoom / oldZoom);

            Zoom.Value = newZoom;
            Pan.Value = clampPan(newPan, newZoom, viewportSize);
        }

        public void PanBy(Vector2 delta, Vector2 viewportSize)
        {
            Pan.Value = clampPan(Pan.Value + delta, Zoom.Value, viewportSize);
        }

        public void ApplyPinchAndPan(Vector2 oldFocalFromCentre, Vector2 newFocalFromCentre, float scaleFactor, Vector2 viewportSize)
        {
            float oldZoom = Zoom.Value;
            float newZoom = Math.Clamp(oldZoom * scaleFactor, MIN_ZOOM, MAX_ZOOM);

            Vector2 newPan = newFocalFromCentre - (oldFocalFromCentre - Pan.Value) * (newZoom / oldZoom);

            Zoom.Value = newZoom;
            Pan.Value = clampPan(newPan, newZoom, viewportSize);
        }

        public void Reset()
        {
            Zoom.Value = DEFAULT_ZOOM;
            Pan.Value = Vector2.Zero;
        }

        private static Vector2 clampPan(Vector2 pan, float zoom, Vector2 viewportSize)
        {
            if (viewportSize.X <= 0 || viewportSize.Y <= 0)
                return pan;

            float maxX = viewportSize.X * 0.65f * zoom + 120f;
            float maxY = viewportSize.Y * 0.65f * zoom + 120f;

            return new Vector2(
                Math.Clamp(pan.X, -maxX, maxX),
                Math.Clamp(pan.Y, -maxY, maxY));
        }
    }
}
