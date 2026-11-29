using System.Collections.Generic;
using System.Collections.Specialized;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using Whiteboard.App.Model;
using Whiteboard.App.Theme;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Cached 16:9 live thumbnail preview of a <see cref="SlideData"/>.
    /// Uses a <see cref="BufferedContainer"/> so redraws only happen when strokes or board theme change.
    /// </summary>
    public partial class SlideThumbnail : CompositeDrawable
    {
        public override bool HandlePositionalInput => false;

        private readonly SlideData slide;
        private readonly BufferedContainer buffer;
        private readonly Box background;
        private readonly Container<DrawableStroke> strokeLayer;
        private readonly Dictionary<StrokeData, DrawableStroke> strokeDrawables = new Dictionary<StrokeData, DrawableStroke>();

        [Resolved]
        private WhiteboardToolState toolState { get; set; } = null!;

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        private IBindable<bool> darkBoardMode = null!;
        private bool isDirty = true;

        public SlideThumbnail(SlideData slide)
        {
            this.slide = slide;
            RelativeSizeAxes = Axes.Both;
            Masking = true;

            InternalChild = buffer = new BufferedContainer(cachedFrameBuffer: true)
            {
                RelativeSizeAxes = Axes.Both,
                RedrawOnScale = false,
                BackgroundColour = Colour4.Transparent,
                Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = SlideCanvas.SLIDE_SIZE,
                    Strategy = DrawSizePreservationStrategy.Minimum,
                    Child = new Container
                    {
                        Size = SlideCanvas.SLIDE_SIZE,
                        Children =
                        [
                            background = new Box
                            {
                                RelativeSizeAxes = Axes.Both,
                                Colour = Colour4.Transparent
                            },
                            strokeLayer = new Container<DrawableStroke> { RelativeSizeAxes = Axes.Both }
                        ]
                    }
                }
            };
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            darkBoardMode = toolState.DarkBoardMode.GetBoundCopy();
            darkBoardMode.BindValueChanged(e =>
            {
                background.Colour = e.NewValue ? colours.DarkBoard : colours.LightPaper;
                RequestRedraw();
            }, true);

            slide.Strokes.CollectionChanged += onStrokesChanged;
            rebuildStrokes();
        }

        protected override void LoadComplete()
        {
            base.LoadComplete();
            redrawIfNeeded();
        }

        public void RequestRedraw()
        {
            isDirty = true;
            Scheduler.AddOnce(redrawIfNeeded);
        }

        public void RefreshIfDirty()
        {
            if (isDirty)
                Scheduler.AddOnce(redrawIfNeeded);
        }

        private void redrawIfNeeded()
        {
            if (!isDirty || !IsPresent)
                return;

            isDirty = false;
            buffer.ForceRedraw();
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);
            slide.Strokes.CollectionChanged -= onStrokesChanged;
        }

        private void rebuildStrokes()
        {
            strokeLayer.Clear();
            strokeDrawables.Clear();

            foreach (StrokeData stroke in slide.Strokes)
                addDrawableStroke(stroke);

            RequestRedraw();
        }

        private void onStrokesChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            switch (e.Action)
            {
                case NotifyCollectionChangedAction.Add when e.NewItems != null:
                    foreach (StrokeData stroke in e.NewItems)
                        addDrawableStroke(stroke);
                    break;

                case NotifyCollectionChangedAction.Remove when e.OldItems != null:
                    foreach (StrokeData stroke in e.OldItems)
                    {
                        if (strokeDrawables.Remove(stroke, out DrawableStroke? drawable))
                            strokeLayer.Remove(drawable, true);
                    }
                    break;

                default:
                    rebuildStrokes();
                    return;
            }

            RequestRedraw();
        }

        private void addDrawableStroke(StrokeData stroke)
        {
            if (strokeDrawables.ContainsKey(stroke))
                return;

            var drawable = new DrawableStroke(stroke, RequestRedraw);
            strokeDrawables[stroke] = drawable;
            strokeLayer.Add(drawable);
        }
    }
}
