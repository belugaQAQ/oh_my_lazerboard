using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Lines;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Renders a <see cref="StrokeData"/> in 1920x1080 slide coordinates.
    /// Uses <see cref="TaperedStrokeDrawable"/> when point-set calligraphic nib is enabled,
    /// and <see cref="SmoothPath"/> for uniform pens / translucent highlighters.
    /// </summary>
    public partial class DrawableStroke : CompositeDrawable
    {
        public StrokeData Stroke { get; }

        private readonly SmoothPath? smoothPath;
        private readonly TaperedStrokeDrawable? taperedPath;
        private readonly IBindable<Vector2> offsetBindable = new Bindable<Vector2>();
        private readonly System.Action? onVisualChanged;
        private Vector2 anchorPoint;

        public DrawableStroke(StrokeData stroke, System.Action? onVisualChanged = null)
        {
            Stroke = stroke;
            this.onVisualChanged = onVisualChanged;
            RelativeSizeAxes = Axes.Both;

            if (stroke.UseCalligraphicNib && !stroke.IsHighlighter)
            {
                InternalChild = taperedPath = new TaperedStrokeDrawable(stroke)
                {
                    Colour = stroke.Colour,
                    Alpha = stroke.Opacity
                };
            }
            else
            {
                InternalChild = smoothPath = new SmoothPath
                {
                    PathRadius = stroke.Radius,
                    Colour = stroke.Colour,
                    Alpha = stroke.Opacity,
                    Blending = BlendingParameters.Inherit
                };
            }

            offsetBindable.BindTo(stroke.Offset);
            offsetBindable.BindValueChanged(_ => updatePosition(), true);

            SyncFromData();
        }

        public void SyncFromData()
        {
            if (taperedPath != null)
            {
                taperedPath.SyncFromData();
                return;
            }

            if (smoothPath == null)
                return;

            IReadOnlyList<Vector2> points = Stroke.Points;

            smoothPath.PathRadius = Stroke.Radius;
            smoothPath.Colour = Stroke.Colour;
            smoothPath.Alpha = Stroke.Opacity;

            if (points.Count == 0)
            {
                smoothPath.Vertices = [];
                return;
            }

            anchorPoint = points[0];

            var relativeVertices = new Vector2[points.Count];
            for (int i = 0; i < points.Count; i++)
                relativeVertices[i] = points[i] - anchorPoint;

            // SmoothPath needs at least 2 points (or duplicated single point) to generate a visible dot.
            if (relativeVertices.Length == 1)
                smoothPath.Vertices = [Vector2.Zero, new Vector2(0.01f, 0f)];
            else
                smoothPath.Vertices = relativeVertices;

            smoothPath.OriginPosition = smoothPath.PositionInBoundingBox(Vector2.Zero);
            updatePosition();
        }

        private void updatePosition()
        {
            if (taperedPath != null)
            {
                taperedPath.Invalidate(Invalidation.DrawNode);
                onVisualChanged?.Invoke();
                return;
            }

            if (smoothPath != null)
            {
                smoothPath.Position = anchorPoint + Stroke.Offset.Value;
                onVisualChanged?.Invoke();
            }
        }
    }
}
