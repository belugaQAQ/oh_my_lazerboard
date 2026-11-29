using NUnit.Framework;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using Whiteboard.App.Model;
using Whiteboard.App.UI;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class ColourPickerPopoverTests
    {
        [Test]
        public void TestDisposingColourPickerPopoverDoesNotUnbindExternalColourListeners()
        {
            var sourceColour = new Bindable<Colour4>(WhiteboardToolState.PresetColours[0]);
            var boundCopy = sourceColour.GetBoundCopy();

            Colour4? directObserved = null;
            Colour4? copyObserved = null;

            sourceColour.ValueChanged += e => directObserved = e.NewValue;
            boundCopy.ValueChanged += e => copyObserved = e.NewValue;

            var popover = new ColourPickerPopover(sourceColour);
            popover.Dispose();

            Colour4 nextColour = WhiteboardToolState.PresetColours[2];
            sourceColour.Value = nextColour;

            Assert.That(directObserved, Is.EqualTo(nextColour));
            Assert.That(copyObserved, Is.EqualTo(nextColour));
        }
    }
}
