using System;
using System.Collections.Generic;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Primitives;
using osu.Framework.Utils;
using osuTK;

namespace Whiteboard.App.Model
{
    public class StrokeData
    {
        public Guid Id { get; } = Guid.NewGuid();

        public List<Vector2> Points { get; }

        public List<float> Radii { get; }

        public Colour4 Colour { get; set; }

        public float Radius { get; set; }

        public float Opacity { get; set; } = 1f;

        public bool IsHighlighter { get; set; }

        public bool UseCalligraphicNib { get; set; }

        public readonly Bindable<Vector2> Offset = new Bindable<Vector2>();

        public StrokeData(
            IEnumerable<Vector2> points,
            Colour4 colour,
            float radius,
            float opacity = 1f,
            bool isHighlighter = false,
            IEnumerable<float>? radii = null,
            bool useCalligraphicNib = false)
        {
            Points = new List<Vector2>(points);
            Radii = radii != null ? new List<float>(radii) : new List<float>();
            Colour = colour;
            Radius = radius;
            Opacity = opacity;
            IsHighlighter = isHighlighter;
            UseCalligraphicNib = useCalligraphicNib;
        }

        public float GetPointRadius(int index)
            => Radii.Count == Points.Count ? Radii[index] : Radius;

        public RectangleF GetBoundingBox()
        {
            if (Points.Count == 0)
                return RectangleF.Empty;

            float minX = float.MaxValue;
            float minY = float.MaxValue;
            float maxX = float.MinValue;
            float maxY = float.MinValue;

            Vector2 offset = Offset.Value;

            for (int i = 0; i < Points.Count; i++)
            {
                Vector2 p = Points[i];
                float r = GetPointRadius(i);
                float x = p.X + offset.X;
                float y = p.Y + offset.Y;
                if (x - r < minX) minX = x - r;
                if (y - r < minY) minY = y - r;
                if (x + r > maxX) maxX = x + r;
                if (y + r > maxY) maxY = y + r;
            }

            return new RectangleF(minX, minY, maxX - minX, maxY - minY);
        }

        public bool HitTest(Vector2 point, float extraTolerance = 0f)
        {
            if (Points.Count == 0)
                return false;

            Vector2 localPoint = point - Offset.Value;

            if (Points.Count == 1)
            {
                float maxDist = GetPointRadius(0) + extraTolerance;
                return Vector2.DistanceSquared(localPoint, Points[0]) <= maxDist * maxDist;
            }

            for (int i = 0; i < Points.Count - 1; i++)
            {
                float segRadius = Math.Max(GetPointRadius(i), GetPointRadius(i + 1));
                float maxDist = segRadius + extraTolerance;
                if (distanceToSegmentSquared(localPoint, Points[i], Points[i + 1]) <= maxDist * maxDist)
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Computes point-set calligraphic nib radii from timestamped pointer samples:
        /// slower movement produces fuller ink, faster movement produces thinner strokes,
        /// with smooth start entry and sharp end tapering (起笔/收笔笔锋).
        /// </summary>
        public static List<float> ComputeNibRadii(IReadOnlyList<StrokeSample> samples, float baseRadius, bool applyFullEndTaper = true)
        {
            int count = samples.Count;
            var result = new List<float>(count);

            if (count == 0)
                return result;

            if (count == 1)
            {
                float singleScale = applyFullEndTaper ? 0.75f : 0.45f;
                result.Add(Math.Max(0.6f, baseRadius * singleScale));
                return result;
            }

            var cumLen = new float[count];
            var speedScales = new float[count];

            const float ema_alpha = 0.28f;
            float smoothedSpeed = 0.6f;

            for (int i = 0; i < count; i++)
            {
                if (i == 0)
                {
                    cumLen[0] = 0f;
                    speedScales[0] = 1.0f;
                    continue;
                }

                float ds = Vector2.Distance(samples[i].Position, samples[i - 1].Position);
                double dt = Math.Max(samples[i].Timestamp - samples[i - 1].Timestamp, 1.0);
                float instantSpeed = (float)(ds / dt);

                smoothedSpeed = ema_alpha * instantSpeed + (1f - ema_alpha) * smoothedSpeed;
                cumLen[i] = cumLen[i - 1] + ds;

                float speedT = Math.Clamp(smoothedSpeed / 2.0f, 0f, 1f);
                speedScales[i] = lerp(1.18f, 0.42f, smoothstep(speedT));
            }

            // Initialize start velocity scale from initial movement so point 0 blends smoothly into point 1.
            speedScales[0] = speedScales[1];

            float totalLen = cumLen[count - 1];
            float startLen = Math.Min(totalLen * 0.25f, Math.Max(baseRadius * 3.5f, 22f));
            float endLen = applyFullEndTaper
                ? Math.Min(totalLen * 0.45f, Math.Max(baseRadius * 7.0f, 56f))
                : Math.Min(totalLen * 0.22f, Math.Max(baseRadius * 3.0f, 24f));

            float minRadius = Math.Max(0.6f, baseRadius * 0.08f);

            for (int i = 0; i < count; i++)
            {
                float s = cumLen[i];

                float startTaper = startLen > 0.001f
                    ? lerp(0.45f, 1.0f, smoothstep(Math.Clamp(s / startLen, 0f, 1f)))
                    : 1.0f;

                float distFromEnd = totalLen - s;
                float endMin = applyFullEndTaper ? 0.08f : 0.35f;
                float endTaper = endLen > 0.001f
                    ? lerp(endMin, 1.0f, smoothstep(Math.Clamp(distFromEnd / endLen, 0f, 1f)))
                    : 1.0f;

                float r = baseRadius * speedScales[i] * startTaper * endTaper;
                result.Add(Math.Max(minRadius, r));
            }

            return result;
        }

        /// <summary>
        /// Computes point-set calligraphic nib radii from spring-mass modeled stroke points,
        /// using the continuous physical velocity produced by <see cref="InkStrokeModeler"/>.
        /// </summary>
        public static List<float> ComputeNibRadiiFromModeledPoints(
            IReadOnlyList<ModeledStrokePoint> points,
            float baseRadius,
            bool applyFullEndTaper = true)
        {
            int count = points.Count;
            var result = new List<float>(count);

            if (count == 0)
                return result;

            if (count == 1)
            {
                float singleScale = applyFullEndTaper ? 0.75f : 0.45f;
                result.Add(Math.Max(0.6f, baseRadius * singleScale));
                return result;
            }

            var cumLen = new float[count];
            var segLen = new float[count];
            var rawSpeed = new float[count];

            for (int i = 0; i < count; i++)
            {
                if (i > 0)
                {
                    segLen[i] = Vector2.Distance(points[i].Position, points[i - 1].Position);
                    cumLen[i] = cumLen[i - 1] + segLen[i];
                }

                rawSpeed[i] = points[i].Velocity.Length;
            }

            // Use initial movement velocity for point 0 so start radius doesn't spike at v=0.
            rawSpeed[0] = rawSpeed[1];

            // Zero-phase (forward + backward) arc-length EMA smooths out transient velocity zeroes
            // at sharp directional reversals so tight corners don't bulge into circular blobs.
            float smoothLen = Math.Max(baseRadius * 4.5f, 32f);
            var fwdSpeed = new float[count];
            var bwdSpeed = new float[count];

            fwdSpeed[0] = rawSpeed[0];
            for (int i = 1; i < count; i++)
            {
                float alpha = 1f - MathF.Exp(-segLen[i] / smoothLen);
                fwdSpeed[i] = lerp(fwdSpeed[i - 1], rawSpeed[i], alpha);
            }

            bwdSpeed[count - 1] = rawSpeed[count - 1];
            for (int i = count - 2; i >= 0; i--)
            {
                float alpha = 1f - MathF.Exp(-segLen[i + 1] / smoothLen);
                bwdSpeed[i] = lerp(bwdSpeed[i + 1], rawSpeed[i], alpha);
            }

            var speedScales = new float[count];
            for (int i = 0; i < count; i++)
            {
                float smoothedSpeed = 0.5f * (fwdSpeed[i] + bwdSpeed[i]);
                float speedT = Math.Clamp(smoothedSpeed / 1800f, 0f, 1f);
                speedScales[i] = lerp(1.18f, 0.40f, smoothstep(speedT));
            }

            float totalLen = cumLen[count - 1];
            float startLen = Math.Min(totalLen * 0.25f, Math.Max(baseRadius * 3.5f, 22f));
            float endLen = applyFullEndTaper
                ? Math.Min(totalLen * 0.45f, Math.Max(baseRadius * 7.0f, 56f))
                : Math.Min(totalLen * 0.22f, Math.Max(baseRadius * 3.0f, 24f));

            float minRadius = Math.Max(0.6f, baseRadius * 0.08f);
            var radii = new float[count];

            for (int i = 0; i < count; i++)
            {
                float s = cumLen[i];

                float startTaper = startLen > 0.001f
                    ? lerp(0.45f, 1.0f, smoothstep(Math.Clamp(s / startLen, 0f, 1f)))
                    : 1.0f;

                float distFromEnd = totalLen - s;
                float endMin = applyFullEndTaper ? 0.08f : 0.35f;
                float endTaper = endLen > 0.001f
                    ? lerp(endMin, 1.0f, smoothstep(Math.Clamp(distFromEnd / endLen, 0f, 1f)))
                    : 1.0f;

                radii[i] = Math.Max(minRadius, baseRadius * speedScales[i] * startTaper * endTaper);
            }

            // Cap spatial radius change rate (|dr/ds| <= 0.25) to prevent localized corner bulges.
            const float max_radius_slope = 0.25f;
            for (int i = 1; i < count; i++)
                radii[i] = Math.Min(radii[i], radii[i - 1] + max_radius_slope * segLen[i]);

            for (int i = count - 2; i >= 0; i--)
                radii[i] = Math.Min(radii[i], radii[i + 1] + max_radius_slope * segLen[i + 1]);

            for (int i = 0; i < count; i++)
                result.Add(Math.Max(minRadius, radii[i]));

            return result;
        }

        /// <summary>
        /// Jointly smooths positions and per-point radii using Chaikin corner-cutting
        /// while preserving exact start and end points and their nib radii.
        /// </summary>
        public static (List<Vector2> Points, List<float> Radii) SmoothPointsWithRadii(
            IReadOnlyList<Vector2> points,
            IReadOnlyList<float> radii,
            int iterations = 2)
        {
            if (points.Count <= 2 || radii.Count != points.Count)
                return (new List<Vector2>(points), new List<float>(radii));

            var curPts = new List<Vector2>(points);
            var curRadii = new List<float>(radii);

            for (int iter = 0; iter < iterations; iter++)
            {
                if (curPts.Count <= 2)
                    break;

                var nextPts = new List<Vector2>(curPts.Count * 2) { curPts[0] };
                var nextRadii = new List<float>(curRadii.Count * 2) { curRadii[0] };

                for (int i = 0; i < curPts.Count - 1; i++)
                {
                    Vector2 p0 = curPts[i];
                    Vector2 p1 = curPts[i + 1];
                    float r0 = curRadii[i];
                    float r1 = curRadii[i + 1];

                    nextPts.Add(Vector2.Lerp(p0, p1, 0.25f));
                    nextRadii.Add(lerp(r0, r1, 0.25f));

                    nextPts.Add(Vector2.Lerp(p0, p1, 0.75f));
                    nextRadii.Add(lerp(r0, r1, 0.75f));
                }

                nextPts.Add(curPts[^1]);
                nextRadii.Add(curRadii[^1]);

                curPts = nextPts;
                curRadii = nextRadii;
            }

            return (curPts, curRadii);
        }

        /// <summary>
        /// Smooths raw sampled pointer points using osu.Framework's IncrementalBSplineBuilder
        /// and PathApproximator (adapted from SliderPlacementBlueprint).
        /// </summary>
        public static List<Vector2> SmoothPoints(IReadOnlyList<Vector2> rawPoints, float tolerance = 1.8f, float cornerThreshold = 0.4f)
        {
            if (rawPoints.Count <= 2)
                return new List<Vector2>(rawPoints);

            var builder = new IncrementalBSplineBuilder
            {
                Degree = 4,
                Tolerance = tolerance,
                CornerThreshold = cornerThreshold
            };

            foreach (Vector2 p in rawPoints)
                builder.AddLinearPoint(p);

            builder.Finish();

            var result = new List<Vector2>();

            foreach (List<Vector2> segment in builder.ControlPoints)
            {
                if (segment.Count == 0)
                    continue;

                if (segment.Count == 1)
                {
                    appendIfDistinct(result, segment[0]);
                    continue;
                }

                List<Vector2> approximated = PathApproximator.BSplineToPiecewiseLinear(segment.ToArray(), builder.Degree);
                foreach (Vector2 pt in approximated)
                    appendIfDistinct(result, pt);
            }

            return result.Count >= 2 ? result : new List<Vector2>(rawPoints);
        }

        private static float smoothstep(float t) => t * t * (3f - 2f * t);

        private static float lerp(float a, float b, float t) => a + (b - a) * t;

        private static void appendIfDistinct(List<Vector2> list, Vector2 point)
        {
            if (list.Count == 0 || Vector2.DistanceSquared(list[^1], point) > 0.25f)
                list.Add(point);
        }

        private static float distanceToSegmentSquared(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared;
            if (lenSq <= float.Epsilon)
                return Vector2.DistanceSquared(p, a);

            float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            Vector2 proj = a + ab * t;
            return Vector2.DistanceSquared(p, proj);
        }
    }
}
