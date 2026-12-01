using osu.Framework.Bindables;
using osu.Framework.Graphics;

namespace Whiteboard.App.Model
{
    public class WhiteboardToolState
    {
        public static readonly Colour4[] PresetColours =
        [
            Colour4.FromHex("#1F2328"),
            Colour4.FromHex("#FFFFFF"),
            Colour4.FromHex("#E5484D"),
            Colour4.FromHex("#F76B15"),
            Colour4.FromHex("#FFB224"),
            Colour4.FromHex("#30A46C"),
            Colour4.FromHex("#0090FF"),
            Colour4.FromHex("#8E4EC6"),
        ];

        public static readonly float[] PresetStrokeWidths = [3f, 6f, 12f, 22f];

        public readonly Bindable<WhiteboardTool> ActiveTool = new Bindable<WhiteboardTool>(WhiteboardTool.Pen);
        public readonly Bindable<Colour4> Colour = new Bindable<Colour4>(Colour4.FromHex("#1F2328"));
        public readonly BindableFloat StrokeWidth = new BindableFloat(6f)
        {
            MinValue = 2f,
            MaxValue = 40f,
            Precision = 0.5f
        };

        public readonly BindableBool SmoothingEnabled = new BindableBool(true);
        public readonly BindableBool NibEnabled = new BindableBool(true);
        public readonly BindableBool DarkBoardMode = new BindableBool(false);
        public readonly BindableBool MultiTouchEnabled = new BindableBool(false);

        public WhiteboardToolState()
        {
            DarkBoardMode.BindValueChanged(e =>
            {
                // Swap default ink automatically between dark ink on light paper and white ink on dark board.
                if (e.NewValue && Colour.Value == PresetColours[0])
                    Colour.Value = PresetColours[1];
                else if (!e.NewValue && Colour.Value == PresetColours[1])
                    Colour.Value = PresetColours[0];
            });
        }
    }
}
