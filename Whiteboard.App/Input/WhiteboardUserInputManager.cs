using osu.Framework.Input;

namespace Whiteboard.App.Input
{
    /// <summary>
    /// Root user input manager for the whiteboard.
    /// Disables synthetic right-click from long touch so holding a finger/stylus on the canvas
    /// never interrupts strokes or opens a context menu mid-drawing.
    /// </summary>
    public partial class WhiteboardUserInputManager : UserInputManager
    {
        protected override bool AllowRightClickFromLongTouch => false;
    }
}
