using System;
using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Utils;
using osuTK;
using Whiteboard.App.Theme;

namespace Whiteboard.App.UI
{
    /// <summary>
    /// Animated drifting triangle backdrop inspired by osu!lazer's TrianglesV2.
    /// </summary>
    public partial class TrianglesBackdrop : CompositeDrawable
    {
        private const int triangle_count = 28;

        private readonly Box gradientBg;
        private readonly Container trianglesLayer;
        private readonly List<TriangleParticle> particles = new List<TriangleParticle>();
        private readonly Random rng = new Random(1337);

        [Resolved]
        private WhiteboardColourProvider colours { get; set; } = null!;

        private osu.Framework.Bindables.IBindable<int> themeHue = null!;

        public float BaseOpacity { get; init; } = 1f;

        public TrianglesBackdrop()
        {
            RelativeSizeAxes = Axes.Both;
            Masking = true;

            InternalChildren =
            [
                gradientBg = new Box { RelativeSizeAxes = Axes.Both },
                trianglesLayer = new Container { RelativeSizeAxes = Axes.Both }
            ];
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            for (int i = 0; i < triangle_count; i++)
            {
                float size = 44f + (float)rng.NextDouble() * 96f;
                float speed = 0.015f + (float)rng.NextDouble() * 0.032f;
                float alpha = (0.045f + (float)rng.NextDouble() * 0.075f) * BaseOpacity;
                float shade = (float)rng.NextDouble();

                var tri = new Triangle
                {
                    RelativePositionAxes = Axes.Both,
                    Origin = Anchor.Centre,
                    Size = new Vector2(size, size * 0.866f),
                    Position = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()),
                    Alpha = alpha
                };

                particles.Add(new TriangleParticle(tri, speed, shade));
                trianglesLayer.Add(tri);
            }

            themeHue = colours.Hue.GetBoundCopy();
            themeHue.BindValueChanged(_ => applyThemeColours(), true);
        }

        private void applyThemeColours()
        {
            gradientBg.Colour = ColourInfo.GradientVertical(colours.Background6, colours.Background5);

            foreach (TriangleParticle p in particles)
                p.Drawable.Colour = Interpolation.ValueAt(p.Shade, colours.Dark1, colours.Highlight1, 0, 1);
        }

        protected override void Update()
        {
            base.Update();

            float dt = (float)(Time.Elapsed / 1000.0);
            if (dt <= 0)
                return;

            foreach (TriangleParticle p in particles)
            {
                float y = p.Drawable.Y - p.Speed * dt;
                if (y < -0.15f)
                {
                    y = 1.15f;
                    p.Drawable.X = (float)rng.NextDouble();
                }

                p.Drawable.Y = y;
            }
        }

        private readonly struct TriangleParticle
        {
            public readonly Triangle Drawable;
            public readonly float Speed;
            public readonly float Shade;

            public TriangleParticle(Triangle drawable, float speed, float shade)
            {
                Drawable = drawable;
                Speed = speed;
                Shade = shade;
            }
        }
    }
}
