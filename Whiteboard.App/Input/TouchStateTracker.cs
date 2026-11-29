using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input.Events;
using osu.Framework.Input.StateChanges;
using osuTK;

namespace Whiteboard.App.Input
{
    /// <summary>
    /// Tracks whether the most recent positional input came from touch or mouse/stylus,
    /// adapted from osu!lazer's TouchInputInterceptor.
    /// </summary>
    public partial class TouchStateTracker : Component
    {
        public readonly BindableBool TouchInputActive = new BindableBool();

        public override bool ReceivePositionalInputAt(Vector2 screenSpacePos) => true;

        protected override bool Handle(UIEvent e)
        {
            switch (e)
            {
                case MouseEvent:
                    if (e.CurrentState.Mouse.LastSource is not ISourcedFromTouch)
                        TouchInputActive.Value = false;
                    break;

                case TouchEvent:
                    TouchInputActive.Value = true;
                    break;
            }

            return false;
        }
    }
}
