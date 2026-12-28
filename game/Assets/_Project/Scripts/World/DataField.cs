using UnityEngine;

namespace Bit.World
{
    // The background: a wall of 0s and 1s all around the camera (see WallSphere), with light falling down its columns like
    // digital rain. The character is not in front of it: it is made by lighting up digits of this wall (see
    // Character.IntoTheWall), so both share the same grid and the same digits. The wall uses the character's pixel size.
    // It is cut in parts from side to side. A part is built when the camera sees it, so a phone never holds all of it.
    // The digits stay in their place; the shader moves the light (GlyphInstance.fall), so it costs nothing per frame.
    // Put it on an empty GameObject at (0, 0, 0).
    public class DataField : MonoBehaviour
    {
        public const float FlipRate = 0.5f; // how often a digit changes. The character uses the same
        const float RoundHeight = 24f;      // the light starts again at the top after this height
        const int Parts = 16;
        const int PartsPerFrame = 3;
        const float FarHeight = 1.8f;       // of the big columns, up and down, times their distance
        const float FarRound = 24f;         // digits. In a big column the light starts again after this many, or after RoundHeight
        const float Highest = 75f;          // degrees up and down. The camera never sees more

        [Header("Wall")]
        [SerializeField] Color wallColor = new Color(0.08f, 0.8f, 0.28f);
        [Tooltip("Low, so the character stands out.")]
        [SerializeField] float wallLight = 0.2f;

        [Header("Columns of big digits far behind the wall")]
        [Tooltip("All around. 0 = none.")]
        [SerializeField] int farColumns = 60;
        [Tooltip("Dimmer than the wall.")]
        [SerializeField] float farRainLight = 0.13f;
        [SerializeField] Vector2 farSize = new Vector2(1.3f, 4.2f);
        [Tooltip("From the middle of the world. The wall is at 11.")]
        [SerializeField] Vector2 farDistance = new Vector2(15f, 27f);
        [Tooltip("How much of their light the nearest of them keep at the dark borders. 0 = the dark covers them like the rest.")]
        [SerializeField, Range(0f, 1f)] float nearestKeepLight = 1f;
        const float NearestPart = 0.45f; // of the distances. The light they keep gets less until here

        [Header("Flashlight")]
        [Tooltip("The player sees the world like with a flashlight. 1 = from the middle to the nearest side of the screen. x = the light starts to fade here, y = dark from here.")]
        [SerializeField] Vector2 beam = new Vector2(0.25f, 1.45f);

        [Header("Camera")]
        [Tooltip("Set the main camera to a solid background color (palette background).")]
        [SerializeField] bool setupCamera = true;
        [SerializeField] Color darkness = new Color32(0x02, 0x05, 0x03, 0xFF);

        static readonly int BeamId = Shader.PropertyToID("_BitBeam");

        readonly GlyphRenderer[] parts = new GlyphRenderer[Parts];
        readonly float[] builtStep = new float[Parts];
        GlyphRenderer far;

        void Start()
        {
            for (int i = 0; i < Parts; i++)
            {
                parts[i] = new GameObject("Wall " + i, typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
                parts[i].transform.SetParent(transform, false);
                parts[i].OnSphere = true;
                parts[i].SetLook(wallColor, hueVariation: 0f, fadeNear: 14f, fadeFar: 24f, drift: 0f, flipRate: FlipRate);
            }

            if (farColumns > 0)
            {
                far = new GameObject("Far digits", typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
                far.transform.SetParent(transform, false);
                far.transform.position = WallSphere.Middle;
                far.SetLook(wallColor, hueVariation: 0.03f, fadeNear: 14f, fadeFar: 42f, drift: 0f, flipRate: 0.12f);
                far.SetGlyphs(BuildFar());
            }

            var cam = Camera.main;
            if (setupCamera && cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = darkness;
            }
        }

        void LateUpdate()
        {
            Shader.SetGlobalVector(BeamId, new Vector4(beam.x, beam.y, farDistance.x, Mathf.Lerp(farDistance.x, farDistance.y, NearestPart)));
            if (far != null) far.LeastLight = nearestKeepLight;
            var main = VoidSetup.Main;
            var cam = Camera.main;
            if (main == null || main.Step <= 0f || cam == null) return;

            // How far to each side the camera sees. Looking up or down it sees more columns, because they come together.
            float up = cam.fieldOfView * 0.5f, side = Mathf.Atan(Mathf.Tan(up * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;
            Vector3 angles = cam.transform.eulerAngles;
            float highest = Mathf.Min(80f, Mathf.Abs(Mathf.DeltaAngle(0f, angles.x)) + up);
            float sees = side / Mathf.Cos(highest * Mathf.Deg2Rad) + 12f; // 12 = the camera can be a little off the middle

            int left = PartsPerFrame;
            for (int i = 0; i < Parts && left > 0; i++)
            {
                if (Mathf.Approximately(builtStep[i], main.Step)) continue;
                float middle = (i + 0.5f) * 360f / Parts - 180f;
                if (Mathf.Abs(Mathf.DeltaAngle(middle, angles.y)) > sees + 180f / Parts) continue;
                builtStep[i] = main.Step;
                parts[i].SetGlyphs(Build(i, main.Step));
                left--;
            }
        }

        void OnDestroy() => Shader.SetGlobalVector(BeamId, Vector4.zero);

        GlyphInstance[] Build(int part, float step)
        {
            int around = WallSphere.Columns(step);
            int from = around * part / Parts - around / 2, to = around * (part + 1) / Parts - around / 2;
            int up = Mathf.FloorToInt(Highest * Mathf.Deg2Rad * WallSphere.Radius / step);
            var all = new System.Collections.Generic.List<GlyphInstance>((to - from) * (up * 2 + 1));
            for (int r = -up; r <= up; r++)
            {
                // Near the top and the bottom the columns come together, so some of them end.
                float narrow = Mathf.Cos(r * step / WallSphere.Radius);
                int every = narrow > 0.55f ? 1 : 2;
                float size = step * 1.15f * Mathf.Min(1f, narrow * every);
                for (int c = from; c < to; c++)
                {
                    if (every == 2 && (c & 1) != 0) continue;
                    all.Add(new GlyphInstance
                    {
                        position = new Vector3(c * step, r * step, 0f),
                        size = size,
                        glyph = DigitAt(c, r),
                        brightness = wallLight * (0.55f + 0.45f * Chance(c, 77)),
                        phase = PhaseAt(c, r),
                        flicker = SpeedAt(c),
                        fall = 1f + PlaceAt(c, r, step),
                    });
                }
            }
            return all.ToArray();
        }

        // Columns of big digits all around, each at its own distance, with light falling down them like on the wall. The
        // light falls as fast as on the wall, so in the farther ones it looks slower. The columns also move less than the
        // wall when the camera swings (DepthParallax), so the world looks deep.
        GlyphInstance[] BuildFar()
        {
            var all = new System.Collections.Generic.List<GlyphInstance>();
            for (int c = 0; c < farColumns; c++)
            {
                float turn = c * 2f * Mathf.PI / farColumns;
                float distance = Mathf.Lerp(farDistance.x, farDistance.y, Chance(c, 203));
                float size = Mathf.Lerp(farSize.x, farSize.y, Chance(c, 204) * Chance(c, 205)); // more small ones than big ones
                float step = size / 1.15f; // as close together as on the wall
                float round = Mathf.Max(RoundHeight, FarRound * step);
                float light = farRainLight * Mathf.Lerp(0.6f, 1f, Chance(c, 207));
                int up = Mathf.CeilToInt(FarHeight * distance / step);
                for (int r = -up; r <= up; r++)
                {
                    all.Add(new GlyphInstance
                    {
                        position = new Vector3(Mathf.Sin(turn) * distance, r * step, Mathf.Cos(turn) * distance),
                        size = size,
                        glyph = DigitAt(c + 5000, r),
                        brightness = light,
                        phase = PhaseAt(c + 5000, r),
                        flicker = RoundHeight * SpeedAt(c) / round,
                        fall = 1f + Mathf.Repeat(r * step / round + Chance(c, 210), 0.9999f),
                    });
                }
            }
            return all.ToArray();
        }

        // How much of the flashlight's light a place gets, 0..1. The same as in Glyph.shader.
        public static float LightOn(Camera cam, Vector3 place)
        {
            Vector4 beam = Shader.GetGlobalVector(BeamId);
            if (beam.y <= 0f) return 1f;
            Vector3 p = cam.WorldToViewportPoint(place);
            if (p.z <= 0f) return 0f;
            Vector2 fromMiddle = new Vector2((p.x * 2f - 1f) * cam.aspect, p.y * 2f - 1f) / Mathf.Min(1f, cam.aspect);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beam.x, beam.y, fromMiddle.magnitude));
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
