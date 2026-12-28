using System;
using System.Collections.Generic;

namespace Bit.World
{
    // Knows when the player has drawn a circle with the light, in any direction and at any place. It does not have to be
    // a good one, but the line has to turn almost all the way around and come back near its start.
    // Pure logic, no UnityEngine. A length of 1 is half of the shorter side of the screen.
    public class CircleGesture
    {
        const float Step = 0.06f;       // closer points are not used, so a shaking hand does not count
        const float Seconds = 3f;       // a slower circle does not count
        const float Smallest = 0.25f;   // width and height
        const double Turn = 5.2;        // almost 2 pi

        struct Point { public float x, y, time; }
        readonly List<Point> points = new List<Point>();

        public void Clear() => points.Clear();

        // Call with each new place of the light. Returns true when a circle is complete.
        public bool Add(float x, float y, float time)
        {
            if (points.Count > 0)
            {
                Point last = points[points.Count - 1];
                if (Length(x - last.x, y - last.y) < Step) return false;
            }
            points.Add(new Point { x = x, y = y, time = time });
            points.RemoveAll(p => time - p.time > Seconds);
            if (points.Count < 8) return false;

            // Back from the newest point until the line has turned all the way around.
            float left = x, right = x, low = y, high = y;
            double turned = 0, all = 0;
            for (int i = points.Count - 2; i >= 0; i--)
            {
                Point p = points[i], next = points[i + 1];
                left = Math.Min(left, p.x);
                right = Math.Max(right, p.x);
                low = Math.Min(low, p.y);
                high = Math.Max(high, p.y);
                if (i + 2 < points.Count)
                {
                    Point after = points[i + 2];
                    float ax = next.x - p.x, ay = next.y - p.y, bx = after.x - next.x, by = after.y - next.y;
                    double angle = Math.Atan2(ax * by - ay * bx, ax * bx + ay * by);
                    turned += angle;
                    all += Math.Abs(angle);
                }
                if (Math.Abs(turned) < Turn) continue;

                float width = right - left, height = high - low, most = Math.Max(width, height), least = Math.Min(width, height);
                bool closed = Length(x - p.x, y - p.y) < 0.45f * most;
                if (least < Smallest || least < 0.4f * most || !closed || all > 1.8 * Math.Abs(turned)) continue;
                points.Clear(); // the next circle starts from here
                return true;
            }
            return false;
        }

        static float Length(float x, float y) => (float)Math.Sqrt(x * x + y * y);
    }
}
