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

        // From the flat wall to the world. The shader has a copy of this.
        public static Vector3 Bend(Vector3 flat)
        {
            float turn = flat.x / Radius, rise = flat.y / Radius;
            return Middle + (Radius + flat.z) * new Vector3(Mathf.Sin(turn) * Mathf.Cos(rise), Mathf.Sin(rise), Mathf.Cos(turn) * Mathf.Cos(rise));
        }

        // The place on the flat wall that a ray from inside the sphere hits.
        public static Vector3 Hit(Ray ray)
        {
            Vector3 from = ray.origin - Middle;
            float along = Vector3.Dot(from, ray.direction);
            float far = -along + Mathf.Sqrt(Mathf.Max(0f, along * along - from.sqrMagnitude + Radius * Radius));
            Vector3 p = (from + ray.direction * far) / Radius;
            return new Vector3(Mathf.Atan2(p.x, p.z), Mathf.Asin(Mathf.Clamp(p.y, -1f, 1f)), 0f) * Radius;
        }
    }
}
