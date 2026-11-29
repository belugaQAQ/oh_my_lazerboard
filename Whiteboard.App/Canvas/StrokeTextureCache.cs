using System;
using osu.Framework.Graphics.Rendering;
using osu.Framework.Graphics.Textures;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Whiteboard.App.Canvas
{
    /// <summary>
    /// Shared GPU textures (feathered edge strip + SDF anti-aliased circle)
    /// used by <see cref="TaperedStrokeDrawable"/> to render smooth variable-width strokes.
    /// </summary>
    public sealed class StrokeTextureCache : IDisposable
    {
        private Texture? stripTexture;
        private Texture? circleTexture;

        public Texture GetStripTexture(IRenderer renderer)
        {
            if (stripTexture != null)
                return stripTexture;

            const int height = 32;
            var image = new Image<Rgba32>(1, height);

            for (int y = 0; y < height; y++)
            {
                byte alpha = y switch
                {
                    0 or height - 1 => 0,
                    1 or height - 2 => 180,
                    _ => 255
                };

                image[0, y] = new Rgba32(255, 255, 255, alpha);
            }

            stripTexture = renderer.CreateTexture(1, height, true, TextureFilteringMode.Linear, WrapMode.ClampToEdge, WrapMode.ClampToEdge);
            stripTexture.SetData(new TextureUpload(image));
            return stripTexture;
        }

        public Texture GetCircleTexture(IRenderer renderer)
        {
            if (circleTexture != null)
                return circleTexture;

            const int size = 32;
            const float center = (size - 1) * 0.5f;
            const float radius = 14.2f;
            const float aa_width = 1.6f;

            var image = new Image<Rgba32>(size, size);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    float coverage = Math.Clamp((radius - dist) / aa_width + 0.5f, 0f, 1f);
                    byte alpha = (byte)Math.Round(coverage * 255f);
                    image[x, y] = new Rgba32(255, 255, 255, alpha);
                }
            }

            circleTexture = renderer.CreateTexture(size, size, true, TextureFilteringMode.Linear, WrapMode.ClampToEdge, WrapMode.ClampToEdge);
            circleTexture.SetData(new TextureUpload(image));
            return circleTexture;
        }

        public void Dispose()
        {
            stripTexture?.Dispose();
            circleTexture?.Dispose();
            stripTexture = null;
            circleTexture = null;
        }
    }
}
