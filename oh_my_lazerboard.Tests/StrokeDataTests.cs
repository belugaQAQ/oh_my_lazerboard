using System.Collections.Generic;
using NUnit.Framework;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Primitives;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class StrokeDataTests
    {
        [Test]
        public void TestHitTestWithAndWithoutOffset()
        {
            var stroke = new StrokeData(
                [new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100)],
                Colour4.Black,
                radius: 5f);

            Assert.That(stroke.HitTest(new Vector2(50, 4)), Is.True);
            Assert.That(stroke.HitTest(new Vector2(50, 20)), Is.False);
            Assert.That(stroke.HitTest(new Vector2(102, 60)), Is.True);

            stroke.Offset.Value = new Vector2(200, 300);
            Assert.That(stroke.HitTest(new Vector2(50, 4)), Is.False);
            Assert.That(stroke.HitTest(new Vector2(250, 304)), Is.True);
        }

        [Test]
        public void TestBoundingBox()
        {
            var stroke = new StrokeData(
                [new Vector2(20, 40), new Vector2(120, 90)],
                Colour4.Black,
                radius: 10f);

            stroke.Offset.Value = new Vector2(5, -10);
            RectangleF box = stroke.GetBoundingBox();

            Assert.That(box.Left, Is.EqualTo(15f).Within(0.01f));
            Assert.That(box.Top, Is.EqualTo(20f).Within(0.01f));
            Assert.That(box.Width, Is.EqualTo(120f).Within(0.01f));
            Assert.That(box.Height, Is.EqualTo(70f).Within(0.01f));
        }

        [Test]
        public void TestSmoothPointsProducesValidCurve()
        {
            var raw = new List<Vector2>();
            for (int i = 0; i <= 20; i++)
                raw.Add(new Vector2(i * 15f, (i % 2 == 0 ? 0f : 6f) + i * 3f));

            List<Vector2> smoothed = StrokeData.SmoothPoints(raw);
            Assert.That(smoothed.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(Vector2.Distance(smoothed[0], raw[0]), Is.LessThan(5f));
            Assert.That(Vector2.Distance(smoothed[^1], raw[^1]), Is.LessThan(5f));
        }

        [Test]
        public void TestNibVelocityModulation()
        {
            var slowSamples = new List<StrokeSample>();
            var fastSamples = new List<StrokeSample>();

            for (int i = 0; i <= 20; i++)
            {
                slowSamples.Add(new StrokeSample(new Vector2(i * 10f, 100f), i * 35.0)); // ~0.28 px/ms
                fastSamples.Add(new StrokeSample(new Vector2(i * 40f, 100f), i * 8.0));  // ~5.0 px/ms
            }

            List<float> slowRadii = StrokeData.ComputeNibRadii(slowSamples, 10f);
            List<float> fastRadii = StrokeData.ComputeNibRadii(fastSamples, 10f);

            Assert.That(slowRadii[10], Is.GreaterThan(fastRadii[10]));
        }

        [Test]
        public void TestNibStartAndEndTaper()
        {
            var samples = new List<StrokeSample>();
            for (int i = 0; i <= 24; i++)
                samples.Add(new StrokeSample(new Vector2(i * 15f, 200f), i * 16.0));

            const float base_radius = 10f;
            List<float> radii = StrokeData.ComputeNibRadii(samples, base_radius, applyFullEndTaper: true);

            Assert.That(radii.Count, Is.EqualTo(samples.Count));
            float midPeak = radii[12];
            Assert.That(radii[0], Is.LessThan(midPeak));
            Assert.That(radii[^1], Is.LessThan(base_radius * 0.25f));
            Assert.That(radii[^1], Is.LessThan(radii[0]));
        }

        [Test]
        public void TestSmoothPointsWithRadiiPreservesEndpointsAndCount()
        {
            var pts = new List<Vector2>
            {
                new Vector2(0, 0),
                new Vector2(40, 20),
                new Vector2(90, 10),
                new Vector2(140, 50)
            };
            var radii = new List<float> { 4f, 10f, 8f, 1.2f };

            (List<Vector2> smoothedPts, List<float> smoothedRadii) = StrokeData.SmoothPointsWithRadii(pts, radii);

            Assert.That(smoothedPts.Count, Is.EqualTo(smoothedRadii.Count));
            Assert.That(smoothedPts.Count, Is.GreaterThan(pts.Count));
            Assert.That(smoothedPts[0], Is.EqualTo(pts[0]));
            Assert.That(smoothedPts[^1], Is.EqualTo(pts[^1]));
            Assert.That(smoothedRadii[0], Is.EqualTo(radii[0]));
            Assert.That(smoothedRadii[^1], Is.EqualTo(radii[^1]));
        }

        [Test]
        public void TestSinglePointNibDoesNotThrow()
        {
            var single = new List<StrokeSample> { new StrokeSample(new Vector2(50, 60), 100.0) };
            List<float> radii = StrokeData.ComputeNibRadii(single, 8f);

            Assert.That(radii.Count, Is.EqualTo(1));
            Assert.That(radii[0], Is.GreaterThan(0f));
        }
    }
}
