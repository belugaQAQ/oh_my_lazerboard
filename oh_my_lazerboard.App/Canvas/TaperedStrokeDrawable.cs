using System.Collections.Generic;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Shaders;
using osu.Framework.Graphics.Textures;
using osu.Framework.Utils;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// GPU DrawNode-based renderer for variable-width calligraphic strokes using
    /// feathered trapezoidal ribbon quads + anti-aliased circular joint/end caps.
    /// </summary>
    public partial class TaperedStrokeDrawable : Drawable
    {
        public StrokeData Stroke { get; }

        private IShader shader = null!;

        [Resolved]
        private StrokeTextureCache textureCache { get; set; } = null!;

        public TaperedStrokeDrawable(StrokeData stroke)
        {
            Stroke = stroke;
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load(ShaderManager shaders)
        {
            shader = shaders.Load(VertexShaderDescriptor.TEXTURE_2, FragmentShaderDescriptor.TEXTURE);
        }

        public void SyncFromData()
        {
            Colour = Stroke.Colour;
            Alpha = Stroke.Opacity;
            Invalidate(Invalidation.DrawNode);
        }

        protected override DrawNode CreateDrawNode() => new TaperedStrokeDrawNode(this);

        private sealed class TaperedStrokeDrawNode : DrawNode
        {
            private new TaperedStrokeDrawable Source => (TaperedStrokeDrawable)base.Source;

            private readonly List<Vector2> points = new List<Vector2>();
            private readonly List<float> radii = new List<float>();

            private IShader shader = null!;
            private StrokeTextureCache textureCache = null!;

            public TaperedStrokeDrawNode(TaperedStrokeDrawable source)
                : base(source)
            {
            }

            public override void ApplyState()
            {
                base.ApplyState();

                shader = Source.shader;
                textureCache = Source.textureCache;

                points.Clear();
                radii.Clear();

                StrokeData data = Source.Stroke;
                Vector2 offset = data.Offset.Value;

                for (int i = 0; i < data.Points.Count; i++)
                {
                    points.Add(data.Points[i] + offset);
                    radii.Add(data.GetPointRadius(i));
                }
            }

            protected override void Draw(IRenderer renderer)
            {
                base.Draw(renderer);

                if (points.Count == 0 || shader == null || textureCache == null)
                    return;

                Texture strip = textureCache.GetStripTexture(renderer);
                Texture circle = textureCache.GetCircleTexture(renderer);

                shader.Bind();

                // Draw circular caps/joints so variable-width corners and start/end tips are seamless.
                for (int i = 0; i < points.Count; i++)
                {
                    Vector2 p = points[i];
                    float r = radii[i];
                    if (r <= 0.05f)
                        continue;

                    // Compensate slightly for the circle texture's inner SDF padding (14.2 / 16).
                    float quadHalf = r * (16f / 14.2f);
                    var localQuad = new Quad(
                        p.X - quadHalf,
                        p.Y - quadHalf,
                        quadHalf * 2f,
                        quadHalf * 2f
                    );

                    var screenQuad = new Quad(
                        Vector2Extensions.Transform(localQuad.TopLeft, DrawInfo.Matrix),
                        Vector2Extensions.Transform(localQuad.TopRight, DrawInfo.Matrix),
                        Vector2Extensions.Transform(localQuad.BottomLeft, DrawInfo.Matrix),
                        Vector2Extensions.Transform(localQuad.BottomRight, DrawInfo.Matrix)
                    );

                    renderer.DrawQuad(circle, screenQuad, DrawColourInfo.Colour);
                }

                // Draw feathered ribbon quads connecting consecutive samples.
                for (int i = 0; i < points.Count - 1; i++)
                {
                    Vector2 p0 = points[i];
                    Vector2 p1 = points[i + 1];
                    Vector2 delta = p1 - p0;
                    float len = delta.Length;

                    if (len <= 0.001f)
                        continue;

                    Vector2 dir = delta / len;
                    Vector2 normal = new Vector2(-dir.Y, dir.X);

                    // Expand perpendicular edge slightly to match feathered 1x32 strip alpha falloff.
                    float r0 = radii[i] * 1.07f;
                    float r1 = radii[i + 1] * 1.07f;

                    Vector2 n0 = normal * r0;
                    Vector2 n1 = normal * r1;

                    var screenQuad = new Quad(
                        Vector2Extensions.Transform(p0 + n0, DrawInfo.Matrix),
                        Vector2Extensions.Transform(p1 + n1, DrawInfo.Matrix),
                        Vector2Extensions.Transform(p0 - n0, DrawInfo.Matrix),
                        Vector2Extensions.Transform(p1 - n1, DrawInfo.Matrix)
                    );

                    renderer.DrawQuad(strip, screenQuad, DrawColourInfo.Colour);
                }

                shader.Unbind();
            }
        }
    }
}
