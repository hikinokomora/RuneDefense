using System;
using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.MR.Gestures
{
    /// <summary>
    /// Single stroke gesture recognizer ($1 Unistroke, Wobbrock et al.).
    /// Points are 2D samples of a stroke, already projected into a plane.
    /// Recognizes a candidate against a small set of templates; allocation free at runtime
    /// when the caller reuses its buffers.
    /// </summary>
    public sealed class UnistrokeRecognizer
    {
        public const int ResamplePoints = 64;
        private const float SquareSize = 250f;
        private static readonly float HalfDiagonal = 0.5f * Mathf.Sqrt(2f * SquareSize * SquareSize);
        private const float AngleRange = Mathf.PI / 4f;
        private const float AnglePrecision = Mathf.PI / 90f;

        private readonly List<RuneTemplate> _templates = new List<RuneTemplate>(8);
        private readonly float[] _candidateBuffer = new float[ResamplePoints * 2];
        private readonly float[] _workBuffer = new float[ResamplePoints * 2];

        public int TemplateCount => _templates.Count;

        public void Clear() => _templates.Clear();

        /// <summary>Registers a known gesture from raw 2D points.</summary>
        public void AddTemplate(string name, IReadOnlyList<Vector2> points)
        {
            if (points == null || points.Count < 2) return;

            var normalized = Normalize(points, out _);

            // Normalize reuses an internal buffer, so the template must own a copy.
            _templates.Add(new RuneTemplate(name, (float[])normalized.Clone()));
        }

        /// <summary>
        /// Matches a candidate stroke. Returns false when the score is below <paramref name="minScore"/>.
        /// </summary>
        public bool TryRecognize(IReadOnlyList<Vector2> candidate, float minScore,
            out string name, out float score)
        {
            name = null;
            score = 0f;
            if (candidate == null || candidate.Count < 3 || _templates.Count == 0) return false;

            Normalize(candidate, out _);

            var best = float.MaxValue;
            var bestIndex = -1;

            for (var t = 0; t < _templates.Count; t++)
            {
                var template = _templates[t];
                var distance = DistanceAtBestAngle(_candidateBuffer, template.Points,
                    -AngleRange, AngleRange, AnglePrecision);
                if (distance >= best) continue;
                best = distance;
                bestIndex = t;
            }

            if (bestIndex < 0) return false;

            score = 1f - best / HalfDiagonal;
            name = _templates[bestIndex].Name;
            return score >= minScore;
        }

        /// <summary>Full normalization chain: resample, rotate to zero, scale to square, translate.</summary>
        private float[] Normalize(IReadOnlyList<Vector2> points, out int stepCount)
        {
            Resample(points, ResamplePoints, _workBuffer);

            var cx = 0f;
            var cy = 0f;
            for (var i = 0; i < ResamplePoints; i++)
            {
                cx += _workBuffer[i * 2];
                cy += _workBuffer[i * 2 + 1];
            }
            cx /= ResamplePoints;
            cy /= ResamplePoints;

            // Rotate so that the indicative angle (centroid -> first point) is zero.
            var angle = Mathf.Atan2(cy - _workBuffer[1], cx - _workBuffer[0]);
            var cos = Mathf.Cos(-angle);
            var sin = Mathf.Sin(-angle);
            for (var i = 0; i < ResamplePoints; i++)
            {
                var x = _workBuffer[i * 2] - cx;
                var y = _workBuffer[i * 2 + 1] - cy;
                _workBuffer[i * 2] = x * cos - y * sin;
                _workBuffer[i * 2 + 1] = x * sin + y * cos;
            }

            // Scale to a square.
            var minX = float.MaxValue;
            var minY = float.MaxValue;
            var maxX = float.MinValue;
            var maxY = float.MinValue;
            for (var i = 0; i < ResamplePoints; i++)
            {
                minX = Mathf.Min(minX, _workBuffer[i * 2]);
                maxX = Mathf.Max(maxX, _workBuffer[i * 2]);
                minY = Mathf.Min(minY, _workBuffer[i * 2 + 1]);
                maxY = Mathf.Max(maxY, _workBuffer[i * 2 + 1]);
            }

            var width = Mathf.Max(maxX - minX, 0.001f);
            var height = Mathf.Max(maxY - minY, 0.001f);
            for (var i = 0; i < ResamplePoints; i++)
            {
                _workBuffer[i * 2] = SquareSize * (_workBuffer[i * 2] - minX) / width;
                _workBuffer[i * 2 + 1] = SquareSize * (_workBuffer[i * 2 + 1] - minY) / height;
            }

            // Translate to origin.
            cx = 0f;
            cy = 0f;
            for (var i = 0; i < ResamplePoints; i++)
            {
                cx += _workBuffer[i * 2];
                cy += _workBuffer[i * 2 + 1];
            }
            cx /= ResamplePoints;
            cy /= ResamplePoints;
            for (var i = 0; i < ResamplePoints; i++)
            {
                _workBuffer[i * 2] -= cx;
                _workBuffer[i * 2 + 1] -= cy;
            }

            Array.Copy(_workBuffer, _candidateBuffer, _workBuffer.Length);
            stepCount = ResamplePoints;
            return _candidateBuffer;
        }

        private static void Resample(IReadOnlyList<Vector2> points, int count, float[] output)
        {
            var total = 0f;
            for (var i = 1; i < points.Count; i++)
                total += Vector2.Distance(points[i - 1], points[i]);

            if (total <= 0.0001f)
            {
                for (var i = 0; i < count; i++)
                {
                    output[i * 2] = points[0].x;
                    output[i * 2 + 1] = points[0].y;
                }
                return;
            }

            var interval = total / (count - 1);
            var accumulated = 0f;
            var previous = points[0];
            var index = 0;

            output[0] = previous.x;
            output[1] = previous.y;

            for (var i = 1; i < points.Count; i++)
            {
                var current = points[i];
                var segment = Vector2.Distance(previous, current);

                if (accumulated + segment >= interval && segment > 0f)
                {
                    var ratio = (interval - accumulated) / segment;
                    var point = Vector2.Lerp(previous, current, ratio);
                    index++;
                    if (index >= count) return;
                    output[index * 2] = point.x;
                    output[index * 2 + 1] = point.y;
                    previous = point;
                    accumulated = 0f;
                    i--;
                }
                else
                {
                    accumulated += segment;
                    previous = current;
                }
            }

            while (index < count - 1)
            {
                index++;
                output[index * 2] = points[points.Count - 1].x;
                output[index * 2 + 1] = points[points.Count - 1].y;
            }
        }

        private static float DistanceAtBestAngle(float[] candidate, float[] template,
            float from, float to, float precision)
        {
            var phi = 0.5f * (-1f + Mathf.Sqrt(5f));
            var x1 = phi * from + (1f - phi) * to;
            var x2 = (1f - phi) * from + phi * to;
            var f1 = DistanceAtAngle(candidate, template, x1);
            var f2 = DistanceAtAngle(candidate, template, x2);

            while (Mathf.Abs(to - from) > precision)
            {
                if (f1 < f2)
                {
                    to = x2;
                    x2 = x1;
                    f2 = f1;
                    x1 = phi * from + (1f - phi) * to;
                    f1 = DistanceAtAngle(candidate, template, x1);
                }
                else
                {
                    from = x1;
                    x1 = x2;
                    f1 = f2;
                    x2 = (1f - phi) * from + phi * to;
                    f2 = DistanceAtAngle(candidate, template, x2);
                }
            }

            return Mathf.Min(f1, f2);
        }

        private static float DistanceAtAngle(float[] candidate, float[] template, float angle)
        {
            var cos = Mathf.Cos(angle);
            var sin = Mathf.Sin(angle);
            var sum = 0f;

            for (var i = 0; i < ResamplePoints; i++)
            {
                var x = candidate[i * 2];
                var y = candidate[i * 2 + 1];
                var rx = x * cos - y * sin;
                var ry = x * sin + y * cos;
                var dx = rx - template[i * 2];
                var dy = ry - template[i * 2 + 1];
                sum += dx * dx + dy * dy;
            }

            return Mathf.Sqrt(sum / ResamplePoints);
        }

        private readonly struct RuneTemplate
        {
            public readonly string Name;
            public readonly float[] Points;

            public RuneTemplate(string name, float[] points)
            {
                Name = name;
                Points = points;
            }
        }
    }
}
