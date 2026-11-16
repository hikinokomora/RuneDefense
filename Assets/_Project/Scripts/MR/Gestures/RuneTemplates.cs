using System.Collections.Generic;
using UnityEngine;

namespace RuneDefense.MR.Gestures
{
    /// <summary>
    /// Programmatic rune shapes (no assets needed). Each shape is a closed or open stroke
    /// of 2D points, roughly 200 units across; the recognizer normalizes scale anyway.
    /// </summary>
    public static class RuneTemplates
    {
        public const string Archer = "archer";
        public const string Frost = "frost";
        public const string Fire = "fire";
        public const string Golem = "golem";

        public static void RegisterAll(UnistrokeRecognizer recognizer)
        {
            recognizer.Clear();
            recognizer.AddTemplate(Archer, Triangle());
            recognizer.AddTemplate(Frost, Circle());
            recognizer.AddTemplate(Fire, Zigzag());
            recognizer.AddTemplate(Golem, Square());
        }

        /// <summary>Triangle: three corners, drawn counter clockwise.</summary>
        public static List<Vector2> Triangle()
        {
            var points = new List<Vector2>(32);
            var a = new Vector2(0f, 100f);
            var b = new Vector2(-90f, -70f);
            var c = new Vector2(90f, -70f);
            AppendSegment(points, a, b, 8);
            AppendSegment(points, b, c, 8);
            AppendSegment(points, c, a, 8);
            return points;
        }

        /// <summary>Circle: full loop.</summary>
        public static List<Vector2> Circle()
        {
            const int steps = 32;
            var points = new List<Vector2>(steps + 1);
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps * Mathf.PI * 2f;
                points.Add(new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * 100f);
            }
            return points;
        }

        /// <summary>Zigzag: lightning bolt.</summary>
        public static List<Vector2> Zigzag()
        {
            var points = new List<Vector2>(32);
            var a = new Vector2(-70f, 100f);
            var b = new Vector2(40f, 20f);
            var c = new Vector2(-40f, 10f);
            var d = new Vector2(70f, -100f);
            AppendSegment(points, a, b, 6);
            AppendSegment(points, b, c, 5);
            AppendSegment(points, c, d, 6);
            return points;
        }

        /// <summary>Square: closed box.</summary>
        public static List<Vector2> Square()
        {
            var points = new List<Vector2>(36);
            var a = new Vector2(-90f, 90f);
            var b = new Vector2(90f, 90f);
            var c = new Vector2(90f, -90f);
            var d = new Vector2(-90f, -90f);
            AppendSegment(points, a, b, 7);
            AppendSegment(points, b, c, 7);
            AppendSegment(points, c, d, 7);
            AppendSegment(points, d, a, 7);
            return points;
        }

        private static void AppendSegment(List<Vector2> points, Vector2 from, Vector2 to, int count)
        {
            for (var i = 0; i < count; i++)
                points.Add(Vector2.Lerp(from, to, i / (float)count));
        }
    }
}
