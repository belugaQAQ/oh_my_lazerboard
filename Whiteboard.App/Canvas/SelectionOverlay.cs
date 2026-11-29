using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Extensions.Color4Extensions;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Shapes;
using osuTK;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Displays marquee selection rectangle (DragBox) and the bounding frame around selected strokes.
    /// </summary>
    public partial class SelectionOverlay : CompositeDrawable
    {
        private readonly Container marqueeBox;
        private readonly Container selectionFrame;
        private readonly Box selectionFill;

        private RectangleF? activeMarquee;
        private readonly List<StrokeData> selectedStrokes = new List<StrokeData>();

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        public SelectionOverlay()
        {
            RelativeSizeAxes = Axes.Both;

            InternalChildren =
            [
                selectionFrame = new Container
                {
                    Alpha = 0,
                    Masking = true,
                    BorderThickness = 3f,
                    CornerRadius = 6f,
                    Child = selectionFill = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.08f
                    }
                },
                marqueeBox = new Container
                {
                    Alpha = 0,
                    Masking = true,
                    BorderThickness = 2.5f,
                    CornerRadius = 4f,
                    Child = new Box
                    {
                        RelativeSizeAxes = Axes.Both,
                        Alpha = 0.14f,
                        Colour = Colour4.FromHex("#3B82F6")
                    }
                }
            ];
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            selectionFrame.BorderColour = colours.Highlight1;
            selectionFill.Colour = colours.Highlight1;
            marqueeBox.BorderColour = colours.Highlight1;
        }

        public void SetMarquee(Vector2 start, Vector2 end)
        {
            float x = Math.Min(start.X, end.X);
            float y = Math.Min(start.Y, end.Y);
            float w = Math.Abs(end.X - start.X);
            float h = Math.Abs(end.Y - start.Y);

            activeMarquee = new RectangleF(x, y, w, h);
            marqueeBox.Position = new Vector2(x, y);
            marqueeBox.Size = new Vector2(w, h);
            marqueeBox.Alpha = 1;
        }

        public void ClearMarquee()
        {
            activeMarquee = null;
            marqueeBox.Alpha = 0;
        }

        public void SetSelection(IEnumerable<StrokeData> strokes)
        {
            selectedStrokes.Clear();
            selectedStrokes.AddRange(strokes);
            RefreshBounds();
        }

        public void RefreshBounds()
        {
            if (selectedStrokes.Count == 0)
            {
                selectionFrame.Alpha = 0;
                return;
            }

            RectangleF bounds = selectedStrokes[0].GetBoundingBox();
            for (int i = 1; i < selectedStrokes.Count; i++)
                bounds = RectangleF.Union(bounds, selectedStrokes[i].GetBoundingBox());

            const float pad = 10f;
            bounds = bounds.Inflate(pad);

            selectionFrame.Position = bounds.Location;
            selectionFrame.Size = bounds.Size;
            selectionFrame.Alpha = 1;
        }

        public bool ContainsPointInSelection(Vector2 canvasPos)
        {
            if (selectedStrokes.Count == 0)
                return false;

            RectangleF bounds = selectedStrokes[0].GetBoundingBox();
            for (int i = 1; i < selectedStrokes.Count; i++)
                bounds = RectangleF.Union(bounds, selectedStrokes[i].GetBoundingBox());

            return bounds.Inflate(14f).Contains(canvasPos);
        }
    }
}
