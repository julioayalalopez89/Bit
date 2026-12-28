using System;
using System.Collections.Generic;

namespace Bit.World
{
    // Knows two more signs of the light: a straight line up that stops, and shaking it from side to side.
    // Circles: CircleGesture. Pure logic, no UnityEngine. A length of 1 is half of the shorter side of the screen.
    public class LineGesture
    {
        const float Step = 0.04f;
        const float UpHeight = 0.6f, UpSeconds = 0.8f, StopSeconds = 0.15f;
        const float ShakeWidth = 0.25f, ShakeHeight = 0.35f, ShakeSeconds = 1.8f;
        const int ShakeTurns = 4;

        struct Point { public float x, y, time; }
        readonly List<Point> points = new List<Point>();

        public void Clear() => points.Clear();

        // Call every frame, also when the light does not move.
        public void Add(float x, float y, float time, out bool up, out bool shake)
        {
            up = shake = false;
            points.RemoveAll(p => time - p.time > ShakeSeconds);
            if (points.Count > 0)
            {
                Point last = points[points.Count - 1];
                if (Length(x - last.x, y - last.y) < Step)
                {
                    if (time - last.time < StopSeconds || !IsUp()) return;
                    up = true;
                    points.Clear();
                    return;
                }
            }
            points.Add(new Point { x = x, y = y, time = time });
            shake = IsShake();
            if (shake) points.Clear();
        }

        // The way to the last point is straight and goes up.
        bool IsUp()
        {
            Point end = points[points.Count - 1];
            float path = 0f;
            for (int i = points.Count - 2; i >= 0 && end.time - points[i].time <= UpSeconds; i--)
            {
                Point p = points[i], next = points[i + 1];
                path += Length(next.x - p.x, next.y - p.y);
                float high = end.y - p.y;
                if (high >= UpHeight && path <= high * 1.12f) return true;
            }
            return false;
        }

        bool IsShake()
        {
            int turns = 0, way = 0;
            Point first = points[points.Count - 1];
            float extreme = first.x, low = first.y, high = first.y;
            for (int i = points.Count - 2; i >= 0; i--)
            {
                Point p = points[i];
                low = Math.Min(low, p.y);
                high = Math.Max(high, p.y);
                if (high - low > ShakeHeight) return false;
                // The furthest place of this swing, until it has gone far enough the other way.
                if (way != 0 && (p.x - extreme) * way > 0f) extreme = p.x;
                else if (Math.Abs(p.x - extreme) >= ShakeWidth)
                {
                    way = p.x > extreme ? 1 : -1;
                    extreme = p.x;
                    if (++turns > ShakeTurns) return true; // the first one is the start of the last swing
                }
            }
            return false;
        }

        static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }
}
