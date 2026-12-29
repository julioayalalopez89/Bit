using UnityEngine;

namespace Bit.World
{
    // The wall is the inside of a big sphere with the camera in the middle, so it has no end.
    // All scripts work on a flat wall (x = right, y = up, z = 0), which is easier. Glyph.shader bends it into the sphere
    // for each GlyphRenderer with OnSphere, and Bend does the same here for the code that needs the real place.
    public static class WallSphere
    {
        public const float Radius = 11f;
        public static readonly Vector3 Middle = new Vector3(0f, 0f, -Radius);

        // Once around the sphere, on the flat wall.
        public const float Around = 2f * Mathf.PI * Radius;

        // The same place, between half a round to the left and half a round to the right.
        public static float Wrap(float x) => Mathf.Repeat(x + Around * 0.5f, Around) - Around * 0.5f;

        // How many columns of this size the wall has. The first one is -Columns / 2.
        public static int Columns(float step) => Mathf.FloorToInt(Around / step);

        public static int WrapColumn(int column, int columns)
        {
            int c = (column + columns / 2) % columns;
            return (c < 0 ? c + columns : c) - columns / 2;
        }

        // On the Windows desktop there is no sphere: the wall stays flat.
        public static bool Flat => DesktopWindow.On;

        // Where the camera has to look to see a place of the flat wall: x = turn, y = up, in degrees.
        public static Vector2 Angles(Vector3 flat) => new Vector2(flat.x, flat.y) * (Mathf.Rad2Deg / Radius);

        // From the flat wall to the world. The shader has a copy of this.
        public static Vector3 Bend(Vector3 flat)
        {
            if (Flat) return flat;
            float turn = flat.x / Radius, rise = flat.y / Radius;
            return Middle + (Radius + flat.z) * new Vector3(Mathf.Sin(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Cos(turn) * Mathf.Cos(rise));
        }

        // The place on the flat wall that a ray from inside the sphere hits.
        public static Vector3 Hit(Ray ray)
        {
            if (Flat) return ray.origin - ray.direction * (ray.origin.z / ray.direction.z);
            Vector3 from = ray.origin - Middle;
            float along = Vector3.Dot(from, ray.direction);
            float far = -along + Mathf.Sqrt(Mathf.Max(0f, along * along - from.sqrMagnitude + Radius * Radius));
            Vector3 p = (from + ray.direction * far) / Radius;
            return new Vector3(Mathf.Atan2(p.x, p.z), Mathf.Asin(Mathf.Clamp(p.y, -1f, 1f)), 0f) * Radius;
        }
    }
}
