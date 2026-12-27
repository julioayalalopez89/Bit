using UnityEngine;

namespace Bit.World
{
    // The void's background: columns of 0s and 1s all around, with light falling down each one like digital rain.
    // The digits stay in their place; the shader moves the light (GlyphInstance.fall), so it costs nothing per frame.
    // Put it on an empty GameObject at (0, 0, 0). It adds a GlyphRenderer if there isn't one.
    [RequireComponent(typeof(GlyphRenderer))]
    public class DataField : MonoBehaviour
    {
        [Header("Rain")]
        [SerializeField] Color rainColor = new Color(0.08f, 0.8f, 0.28f);
        [SerializeField] int columns = 190;
        [Tooltip("Distance of the columns from the center. Farther than the camera, so none passes in front of the character.")]
        [SerializeField] Vector2 columnDistance = new Vector2(13f, 31f);
        [SerializeField] float columnHeight = 46f;
        [SerializeField] float digitSize = 0.8f;
        [Tooltip("Brightness of the nearest and brightest columns. The character must stay brighter.")]
        [SerializeField] float rainBrightness = 0.75f;
        [Tooltip("Seconds the light takes to fall down a column: fastest and slowest.")]
        [SerializeField] Vector2 fallSeconds = new Vector2(6f, 15f);
        [SerializeField] int seed = 1;

        [Header("Camera")]
        [Tooltip("Set the main camera to a solid background color (palette background).")]
        [SerializeField] bool setupCamera = true;
        [SerializeField] Color background = new Color32(0x07, 0x11, 0x0B, 0xFF);

        void Start()
        {
            var glyphs = GetComponent<GlyphRenderer>();
            glyphs.SetLook(rainColor, hueVariation: 0.02f, fadeNear: 18f, fadeFar: 52f, drift: 0f, flipRate: 1.2f);
            glyphs.SetGlyphs(Build());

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
            int rows = Mathf.Max(1, Mathf.RoundToInt(columnHeight / Mathf.Max(0.1f, digitSize)));
            var glyphs = new GlyphInstance[Mathf.Max(0, columns) * rows];

            for (int c = 0; c < columns; c++)
            {
                // The golden angle spreads the columns evenly around, and the square root spreads them evenly in depth.
                float angle = c * 2.399963f + Next(rng) * 0.5f;
                float far = Mathf.Sqrt(Mathf.Lerp(columnDistance.x * columnDistance.x, columnDistance.y * columnDistance.y, (c + Next(rng)) / columns));
                float start = Next(rng);
                float speed = 1f / Mathf.Lerp(fallSeconds.x, fallSeconds.y, Next(rng));
                float bright = rainBrightness * Mathf.Lerp(0.45f, 1f, Next(rng));
                for (int r = 0; r < rows; r++)
                {
                    float height = r / (float)rows;
                    glyphs[c * rows + r] = new GlyphInstance
                    {
                        position = new Vector3(Mathf.Cos(angle) * far, (height - 0.5f) * columnHeight, Mathf.Sin(angle) * far),
                        size = digitSize,
                        glyph = rng.Next(2),
                        brightness = bright,
                        phase = Next(rng),
                        flicker = speed,
                        fall = 1f + Mathf.Repeat(height + start, 1f),
                    };
                }
            }
            return glyphs;
        }

        static float Next(System.Random rng) => (float)rng.NextDouble();
    }
}
