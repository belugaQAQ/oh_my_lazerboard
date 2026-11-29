using System;
using System.Collections.Generic;
using osuTK;

namespace Whiteboard.App.Model
{
    public readonly record struct ModeledStrokePoint(Vector2 Position, Vector2 Velocity, double Timestamp);

    public sealed class InkStrokeModelerParams
    {
        public double WobbleTimeoutSeconds { get; init; } = 0.06;
        public float WobbleSpeedFloor { get; init; } = 40f;
        public float WobbleSpeedCeiling { get; init; } = 220f;

        /// <summary>
        /// Spring stiffness divided by pen mass (k_s / m).
        /// </summary>
        public float SpringStiffness { get; init; } = 2800f;

        /// <summary>
        /// Linear drag divided by pen mass (k_d / m). Slightly overdamped (~2.12 * sqrt(k_s/m))
        /// to prevent ringing or overshoot on abrupt stops.
        /// </summary>
        public float DragConstant { get; init; } = 112f;

        /// <summary>
        /// Fixed minimum upsampling frequency (Hz) for Euler integration.
        /// </summary>
        public float MinOutputRate { get; init; } = 240f;

        /// <summary>
        /// Minimum spatial distance (px in 1920x1080 space) between emitted modeled points.
        /// </summary>
        public float MinOutputDistance { get; init; } = 1.5f;

        public float EndOfStrokeStoppingDistance { get; init; } = 0.75f;
        public int EndOfStrokeMaxIterations { get; init; } = 24;
        public int PredictionSteps { get; init; } = 4;
    }

    /// <summary>
    /// Real-time freehand ink modeler inspired by google/ink-stroke-modeler:
    /// 1) Time-window velocity-blended WobbleSmoother to suppress slow quantization jitter.
    /// 2) Spring-mass-damper PositionModeler with fixed-rate upsampling and semi-implicit Euler integration.
    /// 3) End-of-stroke catch-up and non-mutating lookahead prediction for zero-lag preview.
    /// </summary>
    public sealed class InkStrokeModeler
    {
        private readonly InkStrokeModelerParams parameters;
        private readonly Queue<(Vector2 Position, double Timestamp)> wobbleWindow = new Queue<(Vector2, double)>();

        private bool isStarted;
        private Vector2 position;
        private Vector2 velocity;
        private Vector2 lastAnchor;
        private Vector2 lastRawPosition;
        private float lastWobbleBlend;
        private double lastTime;
        private Vector2 lastEmittedPosition;
        private Vector2 prevWobbleAvg;
        private double prevWobbleTime;
        private float wobbleSpeedEma;

        private Vector2 endTarget => Vector2.Lerp(lastAnchor, lastRawPosition, lastWobbleBlend);

        public InkStrokeModeler(InkStrokeModelerParams? parameters = null)
        {
            this.parameters = parameters ?? new InkStrokeModelerParams();
        }

        public ModeledStrokePoint Start(Vector2 startPosition, double timestampSeconds)
        {
            wobbleWindow.Clear();
            wobbleWindow.Enqueue((startPosition, timestampSeconds));

            isStarted = true;
            position = startPosition;
            velocity = Vector2.Zero;
            lastAnchor = startPosition;
            lastRawPosition = startPosition;
            lastWobbleBlend = 0f;
            lastTime = timestampSeconds;
            lastEmittedPosition = startPosition;
            prevWobbleAvg = startPosition;
            prevWobbleTime = timestampSeconds;
            wobbleSpeedEma = 0f;

            return new ModeledStrokePoint(position, velocity, timestampSeconds);
        }

        public List<ModeledStrokePoint> Update(Vector2 rawPosition, double timestampSeconds)
        {
            var emitted = new List<ModeledStrokePoint>();

            if (!isStarted)
            {
                emitted.Add(Start(rawPosition, timestampSeconds));
                return emitted;
            }

            Vector2 filteredAnchor = applyWobbleSmoother(rawPosition, timestampSeconds);

            double dt = Math.Max(timestampSeconds - lastTime, 1e-4);
            int steps = Math.Clamp((int)Math.Ceiling(dt * parameters.MinOutputRate), 1, 24);
            float stepDt = (float)(dt / steps);

            Vector2 startAnchor = lastAnchor;
            double startTime = lastTime;

            for (int i = 1; i <= steps; i++)
            {
                float alpha = i / (float)steps;
                Vector2 anchor = Vector2.Lerp(startAnchor, filteredAnchor, alpha);
                double stepTime = startTime + dt * alpha;

                stepPhysics(ref position, ref velocity, anchor, stepDt);

                if (Vector2.Distance(position, lastEmittedPosition) >= parameters.MinOutputDistance)
                {
                    emitted.Add(new ModeledStrokePoint(position, velocity, stepTime));
                    lastEmittedPosition = position;
                }
            }

            lastRawPosition = rawPosition;
            lastAnchor = filteredAnchor;
            lastTime = timestampSeconds;

            return emitted;
        }

        public List<ModeledStrokePoint> EndStroke()
        {
            var emitted = new List<ModeledStrokePoint>();
            if (!isStarted)
                return emitted;

            Vector2 target = endTarget;
            Vector2 releaseVelocity = velocity;
            float stepDt = 1f / parameters.MinOutputRate;
            double stepTime = lastTime;

            for (int i = 0; i < parameters.EndOfStrokeMaxIterations; i++)
            {
                stepTime += stepDt;
                stepPhysics(ref position, ref velocity, target, stepDt);

                Vector2 emittedVelocity = velocity.Length > releaseVelocity.Length ? velocity : releaseVelocity;

                if (Vector2.Distance(position, lastEmittedPosition) >= parameters.MinOutputDistance)
                {
                    emitted.Add(new ModeledStrokePoint(position, emittedVelocity, stepTime));
                    lastEmittedPosition = position;
                }

                if (Vector2.Distance(position, target) <= parameters.EndOfStrokeStoppingDistance && velocity.Length <= 15f)
                    break;
            }

            if (Vector2.Distance(lastEmittedPosition, target) > 0.2f)
            {
                emitted.Add(new ModeledStrokePoint(target, releaseVelocity, stepTime));
                position = target;
                velocity = Vector2.Zero;
                lastEmittedPosition = target;
            }

            return emitted;
        }

        public List<ModeledStrokePoint> PredictToAnchor()
        {
            var predicted = new List<ModeledStrokePoint>();
            if (!isStarted)
                return predicted;

            Vector2 target = endTarget;
            Vector2 releaseVelocity = velocity;
            Vector2 simPos = position;
            Vector2 simVel = velocity;
            Vector2 simLastEmitted = lastEmittedPosition;
            double simTime = lastTime;
            float stepDt = 1f / parameters.MinOutputRate;

            for (int i = 0; i < parameters.PredictionSteps; i++)
            {
                simTime += stepDt;
                stepPhysics(ref simPos, ref simVel, target, stepDt);

                Vector2 emittedVelocity = simVel.Length > releaseVelocity.Length ? simVel : releaseVelocity;

                if (Vector2.Distance(simPos, simLastEmitted) >= parameters.MinOutputDistance)
                {
                    predicted.Add(new ModeledStrokePoint(simPos, emittedVelocity, simTime));
                    simLastEmitted = simPos;
                }

                if (Vector2.Distance(simPos, target) <= parameters.EndOfStrokeStoppingDistance)
                    break;
            }

            return predicted;
        }

        private Vector2 applyWobbleSmoother(Vector2 rawPosition, double timestampSeconds)
        {
            wobbleWindow.Enqueue((rawPosition, timestampSeconds));

            while (wobbleWindow.Count > 1 && timestampSeconds - wobbleWindow.Peek().Timestamp > parameters.WobbleTimeoutSeconds)
                wobbleWindow.Dequeue();

            if (wobbleWindow.Count <= 1)
            {
                lastWobbleBlend = 0f;
                return rawPosition;
            }

            Vector2 sum = Vector2.Zero;
            foreach ((Vector2 p, double _) in wobbleWindow)
                sum += p;

            Vector2 avgPosition = sum / wobbleWindow.Count;
            double dt = Math.Max(timestampSeconds - prevWobbleTime, 1e-4);
            float instantAvgSpeed = Vector2.Distance(prevWobbleAvg, avgPosition) / (float)dt;
            prevWobbleAvg = avgPosition;
            prevWobbleTime = timestampSeconds;
            wobbleSpeedEma = 0.25f * instantAvgSpeed + 0.75f * wobbleSpeedEma;

            float tBlend = Math.Clamp(
                (wobbleSpeedEma - parameters.WobbleSpeedFloor) / Math.Max(parameters.WobbleSpeedCeiling - parameters.WobbleSpeedFloor, 1f),
                0f,
                1f);

            float smoothT = tBlend * tBlend * (3f - 2f * tBlend);
            lastWobbleBlend = smoothT;
            return Vector2.Lerp(avgPosition, rawPosition, smoothT);
        }

        private void stepPhysics(ref Vector2 pos, ref Vector2 vel, Vector2 anchor, float stepDt)
        {
            vel = (vel + (anchor - pos) * (parameters.SpringStiffness * stepDt)) / (1f + parameters.DragConstant * stepDt);
            pos += vel * stepDt;
        }
    }
}
