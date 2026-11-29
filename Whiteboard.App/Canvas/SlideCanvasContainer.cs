using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Effects;
using osuTK;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Centers a fixed 16:9 slide paper frame inside the osu!lazer workspace
    /// with clearance for the 40px top toolbar and 50px bottom footer + protruding buttons.
    /// </summary>
    public partial class SlideCanvasContainer : Container
    {
        public SlideCanvas Canvas { get; }

        public SlideCanvasContainer()
        {
            RelativeSizeAxes = Axes.Both;
            Padding = new MarginPadding
            {
                Top = 54,
                Bottom = 92,
                Horizontal = 28
            };

            Child = new Container
            {
                RelativeSizeAxes = Axes.Both,
                Anchor = Anchor.Centre,
                Origin = Anchor.Centre,
                FillMode = FillMode.Fit,
                FillAspectRatio = 16f / 9f,
                Masking = true,
                CornerRadius = 10f,
                EdgeEffect = new EdgeEffectParameters
                {
                    Type = EdgeEffectType.Shadow,
                    Colour = Colour4.Black.Opacity(0.55f),
                    Radius = 24f,
                    Offset = new Vector2(0, 6)
                },
                Child = new DrawSizePreservingFillContainer
                {
                    TargetDrawSize = SlideCanvas.SLIDE_SIZE,
                    Child = Canvas = new SlideCanvas()
                }
            };
        }
    }
}
