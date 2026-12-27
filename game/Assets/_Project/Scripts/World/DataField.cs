using UnityEngine;

namespace Bit.World
{
    // The background: a wall of 0s and 1s, with light falling down its columns like digital rain. The character is not in
    // front of it: it is made by lighting up digits of this wall (see Character.IntoTheWall), so both share the same grid
    // and the same digits. The wall uses the character's pixel size and is built again when that changes.
    // The digits stay in their place; the shader moves the light (GlyphInstance.fall), so it costs nothing per frame.
    // Put it on an empty GameObject at (0, 0, 0). It adds a GlyphRenderer if there isn't one.
    [RequireComponent(typeof(GlyphRenderer))]
    public class DataField : MonoBehaviour
    {
        public const float FlipRate = 0.5f; // how often a digit changes. The character uses the same
        const int MostDigits = 45000;
        const float RoundHeight = 24f;      // the light starts again at the top after this height

        [Header("Wall")]
        [SerializeField] Color wallColor = new Color(0.08f, 0.8f, 0.28f);
        [Tooltip("The character must stay brighter.")]
        [SerializeField] float wallBrightness = 0.6f;
        [Tooltip("Size of the wall compared with what the screen shows, so its end is not seen when the camera turns.")]
        [SerializeField] Vector2 wallSize = new Vector2(1.9f, 21f);

        [Header("Camera")]
        [Tooltip("Set the main camera to a solid background color (palette background).")]
        [SerializeField] bool setupCamera = true;
        [SerializeField] Color background = new Color32(0x07, 0x11, 0x0B, 0xFF);

        GlyphRenderer glyphs;
        float step, width;

        void Start()
        {
            glyphs = GetComponent<GlyphRenderer>();
            glyphs.SetLook(wallColor, hueVariation: 0f, fadeNear: 11f, fadeFar: 24f, drift: 0f, flipRate: FlipRate);

            var cam = Camera.main;
            if (setupCamera && cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background;
            }
        }

        void LateUpdate()
        {
            var main = VoidSetup.Main;
            if (main == null || main.Step <= 0f) return;
            if (Mathf.Approximately(main.Step, step) && Mathf.Abs(main.VisibleWidth - width) < 0.3f) return;
            step = main.Step;
            width = main.VisibleWidth;
            glyphs.SetGlyphs(Build());
        }

        GlyphInstance[] Build()
        {
            int right = Mathf.CeilToInt(width * wallSize.x * 0.5f / step), up = Mathf.CeilToInt(wallSize.y * 0.5f / step);
            right = Mathf.Min(right, (MostDigits / (up * 2 + 1) - 1) / 2);
            var all = new GlyphInstance[(right * 2 + 1) * (up * 2 + 1)];
            int i = 0;
            for (int c = -right; c <= right; c++)
            {
                float bright = wallBrightness * (0.55f + 0.45f * Chance(c, 77));
                for (int r = -up; r <= up; r++)
                    all[i++] = new GlyphInstance
                    {
                        position = new Vector3(c * step, r * step, 0f),
                        size = step * 1.15f,
                        glyph = DigitAt(c, r),
                        brightness = bright,
                        phase = PhaseAt(c, r),
                        flicker = SpeedAt(c),
                        fall = 1f + PlaceAt(c, r, step),
                    };
            }
            return all;
        }

        // What each cell of the wall shows. The character asks for the cells it lights up.
        public static int DigitAt(int column, int row) => Chance(column, row) < 0.5f ? 0 : 1;
        public static float PhaseAt(int column, int row) => Chance(row, column + 1000);

        // Rounds per second of the light in a column.
        public static float SpeedAt(int column) => 1f / Mathf.Lerp(4f, 10f, Chance(column, 5));

        // 0..1, where the cell is in the round of the light, at the start.
        public static float PlaceAt(int column, int row, float step) => Mathf.Repeat(row * step / RoundHeight + Chance(column, 9), 0.9999f);

        // The same light at this moment, for the character: 0 = it is here, then it fades until 1.
        public static float LightAt(int column, int row, float step) =>
            Mathf.Repeat(PlaceAt(column, row, step) + Time.timeSinceLevelLoad * SpeedAt(column), 1f);

        // 0..1, always the same for the same numbers.
        static float Chance(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
