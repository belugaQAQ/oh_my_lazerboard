using NUnit.Framework;
using Whiteboard.App.Model;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class ToolStateTests
    {
        [Test]
        public void TestMultiTouchDisabledByDefault()
        {
            var toolState = new WhiteboardToolState();
            Assert.That(toolState.MultiTouchEnabled.Value, Is.False);

            toolState.MultiTouchEnabled.Toggle();
            Assert.That(toolState.MultiTouchEnabled.Value, Is.True);
        }
    }
}
