using NUnit.Framework;
using osuTK;
using Whiteboard.App.Canvas;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class CanvasViewportStateTests
    {
        [Test]
        public void TestZoomClamping()
        {
            var viewport = new CanvasViewportState();
            Vector2 size = new Vector2(1280, 720);

            viewport.ZoomAroundFocalPoint(100f, Vector2.Zero, size);
            Assert.That(viewport.Zoom.Value, Is.EqualTo(CanvasViewportState.MAX_ZOOM).Within(0.0001f));

            viewport.ZoomAroundFocalPoint(0.001f, Vector2.Zero, size);
            Assert.That(viewport.Zoom.Value, Is.EqualTo(CanvasViewportState.MIN_ZOOM).Within(0.0001f));
        }

        [Test]
        public void TestZoomAroundFocalPointPreservesCanvasPointUnderCursor()
        {
            var viewport = new CanvasViewportState();
            Vector2 size = new Vector2(1600, 900);
            Vector2 focal = new Vector2(240, -135);
            Vector2 initialPan = new Vector2(-40, 25);

            viewport.Pan.Value = initialPan;
            Vector2 canvasPointBefore = (focal - viewport.Pan.Value) / viewport.Zoom.Value;

            viewport.ZoomAroundFocalPoint(1.8f, focal, size);

            Vector2 screenPointAfter = canvasPointBefore * viewport.Zoom.Value + viewport.Pan.Value;
            Assert.That(screenPointAfter.X, Is.EqualTo(focal.X).Within(0.01f));
            Assert.That(screenPointAfter.Y, Is.EqualTo(focal.Y).Within(0.01f));

            viewport.ZoomAroundFocalPoint(0.45f, focal, size);
            Vector2 screenPointZoomOut = canvasPointBefore * viewport.Zoom.Value + viewport.Pan.Value;
            Assert.That(screenPointZoomOut.X, Is.EqualTo(focal.X).Within(0.01f));
            Assert.That(screenPointZoomOut.Y, Is.EqualTo(focal.Y).Within(0.01f));
        }

        [Test]
        public void TestPinchAndPanAnchorsMovingMidpoint()
        {
            var viewport = new CanvasViewportState();
            Vector2 size = new Vector2(1280, 720);

            Vector2 oldMid = new Vector2(-100, 60);
            Vector2 newMid = new Vector2(-60, 95);
            Vector2 canvasAtMidBefore = (oldMid - viewport.Pan.Value) / viewport.Zoom.Value;

            viewport.ApplyPinchAndPan(oldMid, newMid, 1.5f, size);

            Assert.That(viewport.Zoom.Value, Is.EqualTo(1.5f).Within(0.0001f));

            Vector2 projectedMid = canvasAtMidBefore * viewport.Zoom.Value + viewport.Pan.Value;
            Assert.That(projectedMid.X, Is.EqualTo(newMid.X).Within(0.01f));
            Assert.That(projectedMid.Y, Is.EqualTo(newMid.Y).Within(0.01f));
        }

        [Test]
        public void TestResetRestoresDefaults()
        {
            var viewport = new CanvasViewportState();
            Vector2 size = new Vector2(1280, 720);

            viewport.ZoomAroundFocalPoint(2.2f, new Vector2(120, -80), size);
            Assert.That(viewport.IsDefault, Is.False);

            viewport.Reset();

            Assert.That(viewport.Zoom.Value, Is.EqualTo(CanvasViewportState.DEFAULT_ZOOM).Within(0.0001f));
            Assert.That(viewport.Pan.Value, Is.EqualTo(Vector2.Zero));
            Assert.That(viewport.IsDefault, Is.True);
        }
    }
}
