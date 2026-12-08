using UnityEngine;

namespace Bit.World
{
    // The void's background: a shell of dim 0s and 1s around the center, where Bit will be.
    // Put it on an empty GameObject at (0, 0, 0). It adds a GlyphRenderer if there isn't one.
    [RequireComponent(typeof(GlyphRenderer))]
    public class DataField : MonoBehaviour
    {
        [SerializeField] int count = 4000;
        [Tooltip("Empty space around the center, kept free for Bit.")]
        [SerializeField] float innerRadius = 6f;
        [SerializeField] float outerRadius = 40f;
        [SerializeField] Vector2 sizeRange = new Vector2(0.25f, 0.6f);
        [SerializeField] Vector2 brightnessRange = new Vector2(0.5f, 1.6f);
        [SerializeField] int seed = 1;

        [Header("Camera")]
        [Tooltip("Set the main camera to a solid background color (palette background).")]
        [SerializeField] bool setupCamera = true;
        [SerializeField] Color background = new Color32(0x07, 0x11, 0x0B, 0xFF);

        void Start()
        {
            GetComponent<GlyphRenderer>().SetGlyphs(Build());

            var cam = Camera.main;
            if (setupCamera && cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background;
            }
        }

        GlyphInstance[] Build()
        {
            var rng = new System.Random(seed);
            var glyphs = new GlyphInstance[Mathf.Max(0, count)];
            float in3 = innerRadius * innerRadius * innerRadius;
            float out3 = outerRadius * outerRadius * outerRadius;

            for (int i = 0; i < glyphs.Length; i++)
            {
                // Uniform in the shell's volume: random direction, radius from the cube-root rule.
                float r = Mathf.Pow(Mathf.Lerp(in3, out3, Next(rng)), 1f / 3f);
                glyphs[i] = new GlyphInstance
                {
                    position = RandomDirection(rng) * r,
                    size = Mathf.Lerp(sizeRange.x, sizeRange.y, Next(rng)),
                    glyph = rng.Next(2),
                    brightness = Mathf.Lerp(brightnessRange.x, brightnessRange.y, Next(rng)),
                    phase = Next(rng),
                    flicker = Next(rng),
                };
            }
            return glyphs;
        }

        static float Next(System.Random rng) => (float)rng.NextDouble();

        static Vector3 RandomDirection(System.Random rng)
        {
            while (true)
            {
                var v = new Vector3(Next(rng) * 2f - 1f, Next(rng) * 2f - 1f, Next(rng) * 2f - 1f);
                float m = v.sqrMagnitude;
                if (m > 0.0001f && m <= 1f) return v / Mathf.Sqrt(m);
            }
        }
    }
}
