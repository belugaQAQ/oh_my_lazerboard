using osu.Framework.Bindables;
using osu.Framework.Graphics;

namespace Whiteboard.App.Theme
{
    /// <summary>
    /// HSL-derived colour provider faithfully matching osu!lazer's OverlayColourProvider
    /// with reactive Hue switching across authentic OverlayColourSchemes.
    /// </summary>
    public class WhiteboardColourProvider
    {
        public static readonly int[] SchemeHues = [200, 333, 160, 255, 45];

        public readonly BindableInt Hue = new BindableInt(200);

        private int schemeIndex;

        public WhiteboardColourProvider(int hue = 200)
        {
            Hue.Value = hue;
        }

        public void CycleColourScheme()
        {
            schemeIndex = (schemeIndex + 1) % SchemeHues.Length;
            Hue.Value = SchemeHues[schemeIndex];
        }

        public static Colour4 Gray(float amt) => new Colour4(amt, amt, amt, 1f);

        public Colour4 LightPaper => Colour4.FromHex("#FAFAFA");
        public Colour4 DarkBoard => Colour4.FromHex("#1E2229");

        public Colour4 Colour0 => getColour(1f, 0.8f);
        public Colour4 Colour1 => getColour(1f, 0.7f);
        public Colour4 Colour2 => getColour(0.8f, 0.6f);
        public Colour4 Colour3 => getColour(0.6f, 0.5f);
        public Colour4 Colour4 => getColour(0.4f, 0.3f);

        public Colour4 Highlight1 => getColour(1f, 0.7f);
        public Colour4 Highlight2 => getColour(0.5f, 0.45f);
        public Colour4 Content1 => getColour(0.4f, 1f);
        public Colour4 Content2 => getColour(0.4f, 0.9f);
        public Colour4 Light1 => getColour(0.4f, 0.8f);
        public Colour4 Light2 => getColour(0.4f, 0.75f);
        public Colour4 Light3 => getColour(0.4f, 0.7f);
        public Colour4 Light4 => getColour(0.4f, 0.5f);
        public Colour4 Dark1 => getColour(0.2f, 0.35f);
        public Colour4 Dark2 => getColour(0.2f, 0.3f);
        public Colour4 Dark3 => getColour(0.2f, 0.25f);
        public Colour4 Dark4 => getColour(0.2f, 0.2f);
        public Colour4 Dark5 => getColour(0.2f, 0.15f);
        public Colour4 Dark6 => getColour(0.2f, 0.1f);
        public Colour4 Foreground1 => getColour(0.1f, 0.6f);
        public Colour4 Background1 => getColour(0.1f, 0.4f);
        public Colour4 Background2 => getColour(0.1f, 0.3f);
        public Colour4 Background3 => getColour(0.1f, 0.25f);
        public Colour4 Background4 => getColour(0.1f, 0.2f);
        public Colour4 Background5 => getColour(0.1f, 0.15f);
        public Colour4 Background6 => getColour(0.1f, 0.1f);

        private Colour4 getColour(float saturation, float lightness)
            => Colour4.FromHSL(Hue.Value / 360f, saturation, lightness);
    }
}
