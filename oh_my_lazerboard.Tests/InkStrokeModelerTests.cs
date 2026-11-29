using System;
using System.Collections.Generic;
using NUnit.Framework;
using osuTK;
using Whiteboard.App.Model;

namespace Whiteboard.Tests
{
    [TestFixture]
    public class InkStrokeModelerTests
    {
        [Test]
        public void TestWobbleSmootherDampensSlowJitter()
        {
            var modeler = new InkStrokeModeler();
            var output = new List<ModeledStrokePoint>
            {
                modeler.Start(new Vector2(0, 100), 0.0)
            };

            // Slow oscillating zigzag at 60Hz (~50 px/s horizontally, +/- 8px vertical jitter)
            for (int i = 1; i <= 40; i++)
            {
                float x = i * 0.8f;
                float y = 100f + (i % 2 == 0 ? 8f : -8f);
                output.AddRange(modeler.Update(new Vector2(x, y), i * 0.016));
            }

            output.AddRange(modeler.EndStroke());

            float maxDeviation = 0f;
            foreach (ModeledStrokePoint pt in output)
                maxDeviation = Math.Max(maxDeviation, Math.Abs(pt.Position.Y - 100f));

            Assert.That(output.Count, Is.GreaterThan(5));
            Assert.That(maxDeviation, Is.LessThan(5.5f));
        }

        [Test]
        public void TestSpringMassConvergesWithoutOvershoot()
        {
            var modeler = new InkStrokeModeler();
            var points = new List<ModeledStrokePoint>
            {
                modeler.Start(Vector2.Zero, 0.0)
            };

            for (int i = 1; i <= 20; i++)
                points.AddRange(modeler.Update(new Vector2(200f, 0f), i * 0.016));

            points.AddRange(modeler.EndStroke());

            foreach (ModeledStrokePoint pt in points)
            {
                Assert.That(float.IsNaN(pt.Position.X), Is.False);
                Assert.That(pt.Position.X, Is.LessThanOrEqualTo(201.5f));
            }

            Assert.That(Vector2.Distance(points[^1].Position, new Vector2(200f, 0f)), Is.LessThan(1.0f));
        }

        [Test]
        public void TestUpsamplingOnLowRefreshInput()
        {
            var modeler = new InkStrokeModeler();
            modeler.Start(Vector2.Zero, 0.0);

            // Simulate a coarse 30Hz input jump
            List<ModeledStrokePoint> emitted = modeler.Update(new Vector2(120f, 60f), 0.033);
            Assert.That(emitted.Count, Is.GreaterThan(3));
        }

        [Test]
        public void TestEndStrokeCatchesUpToAnchor()
        {
            var modeler = new InkStrokeModeler();
            modeler.Start(Vector2.Zero, 0.0);
            modeler.Update(new Vector2(150f, 80f), 0.016);

            List<ModeledStrokePoint> tail = modeler.EndStroke();
            Assert.That(tail.Count, Is.GreaterThan(0));
            Assert.That(Vector2.Distance(tail[^1].Position, new Vector2(150f, 80f)), Is.LessThanOrEqualTo(1.0f));
        }

        [Test]
        public void TestPredictToAnchorDoesNotMutateState()
        {
            var modeler = new InkStrokeModeler();
            modeler.Start(Vector2.Zero, 0.0);
            List<ModeledStrokePoint> committed = modeler.Update(new Vector2(180f, 0f), 0.012);

            List<ModeledStrokePoint> predictionA = modeler.PredictToAnchor();
            List<ModeledStrokePoint> predictionB = modeler.PredictToAnchor();

            Assert.That(predictionA.Count, Is.GreaterThan(0));
            Assert.That(predictionA.Count, Is.EqualTo(predictionB.Count));
            Assert.That(predictionA[^1].Position, Is.EqualTo(predictionB[^1].Position));

            if (committed.Count > 0)
                Assert.That(predictionA[^1].Position.X, Is.GreaterThan(committed[^1].Position.X));
        }

        [Test]
        public void TestModeledPhysicsNibVelocityMapping()
        {
            var slowPoints = new List<ModeledStrokePoint>();
            var fastPoints = new List<ModeledStrokePoint>();

            for (int i = 0; i <= 15; i++)
            {
                slowPoints.Add(new ModeledStrokePoint(new Vector2(i * 12f, 0), new Vector2(120f, 0), i * 0.05));
                fastPoints.Add(new ModeledStrokePoint(new Vector2(i * 12f, 0), new Vector2(1600f, 0), i * 0.01));
            }

            List<float> slowRadii = StrokeData.ComputeNibRadiiFromModeledPoints(slowPoints, 10f);
            List<float> fastRadii = StrokeData.ComputeNibRadiiFromModeledPoints(fastPoints, 10f);

            Assert.That(slowRadii[7], Is.GreaterThan(fastRadii[7]));
        }

        [Test]
        public void TestEndStrokePreservesFlickVelocityAndDoesNotSwellTail()
        {
            var modeler = new InkStrokeModeler();
            var points = new List<ModeledStrokePoint>
            {
                modeler.Start(Vector2.Zero, 0.0)
            };

            Vector2 lastRaw = Vector2.Zero;
            for (int i = 1; i <= 10; i++)
            {
                lastRaw = new Vector2(i * 40f, i * 4f);
                points.AddRange(modeler.Update(lastRaw, i * 0.012));
            }

            points.AddRange(modeler.EndStroke());

            Assert.That(Vector2.Distance(points[^1].Position, lastRaw), Is.LessThanOrEqualTo(1.0f));

            List<float> radii = StrokeData.ComputeNibRadiiFromModeledPoints(points, 10f, applyFullEndTaper: true);
            Assert.That(radii[^1], Is.LessThan(2.5f));
            Assert.That(radii[^1], Is.LessThanOrEqualTo(radii[^2] + 0.05f));
            Assert.That(radii[^2], Is.LessThanOrEqualTo(radii[^3] + 0.05f));
        }

        [Test]
        public void TestSharpCornerDoesNotFormBlob()
        {
            var modeler = new InkStrokeModeler();
            var points = new List<ModeledStrokePoint>
            {
                modeler.Start(Vector2.Zero, 0.0)
            };

            double t = 0.0;
            // Fast stroke down-right to a sharp V corner at (120, 220)
            for (int i = 1; i <= 8; i++)
            {
                t += 0.012;
                points.AddRange(modeler.Update(new Vector2(i * 15f, i * 27.5f), t));
            }

            // Sharp turn up-right to (240, 20)
            for (int i = 1; i <= 8; i++)
            {
                t += 0.012;
                points.AddRange(modeler.Update(new Vector2(120f + i * 15f, 220f - i * 25f), t));
            }

            points.AddRange(modeler.EndStroke());

            List<float> radii = StrokeData.ComputeNibRadiiFromModeledPoints(points, 10f, applyFullEndTaper: true);

            // Find the corner apex (maximum Y)
            int cornerIdx = 0;
            for (int i = 1; i < points.Count; i++)
            {
                if (points[i].Position.Y > points[cornerIdx].Position.Y)
                    cornerIdx = i;
            }

            // Check maximum radius gradient across the whole stroke never bulges abruptly
            for (int i = 1; i < points.Count; i++)
            {
                float ds = Vector2.Distance(points[i].Position, points[i - 1].Position);
                Assert.That(Math.Abs(radii[i] - radii[i - 1]), Is.LessThanOrEqualTo(0.30f * ds + 0.05f));
            }

            int stemIdx = Math.Max(1, cornerIdx / 2);
            Assert.That(radii[cornerIdx], Is.LessThanOrEqualTo(radii[stemIdx] * 1.35f));
        }
    }
}
