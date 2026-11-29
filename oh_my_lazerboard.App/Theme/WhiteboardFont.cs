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
            => Default(size, isBoldWeight(weight));

        public static FontUsage TorusAlternate(float size = 16, string weight = "Regular")
            => Default(size, isBoldWeight(weight));

        public static FontUsage Default(float size = 16, bool bold = false)
            => new FontUsage("ChillRoundF", size, bold ? "Bold" : "Regular");

        private static bool isBoldWeight(string weight)
            => string.Equals(weight, "Bold", System.StringComparison.OrdinalIgnoreCase)
               || string.Equals(weight, "SemiBold", System.StringComparison.OrdinalIgnoreCase);
    }
}
