using osu.Framework.Graphics.Sprites;
using osuTK;

namespace Whiteboard.App.Theme
{
    public static class WhiteboardFont
    {
        /// <summary>
        /// Signature osu!lazer shear vector (matches OsuGame.SHEAR).
        /// </summary>
        public static readonly Vector2 SHEAR = new Vector2(0.2f, 0);

        public static FontUsage Torus(float size = 16, string weight = "Regular")
            => new FontUsage("Torus", size, weight);

        public static FontUsage TorusAlternate(float size = 16, string weight = "Regular")
            => new FontUsage("Torus-Alternate", size, weight);
    }
}
