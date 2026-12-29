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
        const float BigHeight = 1.8f;       // of the big columns, up and down, times their distance
        const float BigRound = 24f;         // digits. In a big column the light starts again after this many, or after RoundHeight
        const float Highest = 75f;          // degrees up and down. The camera never sees more

        [Header("Wall")]
        [SerializeField] Color wallColor = new Color(0.08f, 0.8f, 0.28f);
        [Tooltip("Low, so the character stands out.")]
        [SerializeField] float wallLight = 0.2f;

        [Header("Columns of big digits in front of the wall")]
        [Tooltip("All around. 0 = none.")]
        [SerializeField] int bigColumns = 60;
        [Tooltip("Dimmer than the wall, because they also pass in front of the character.")]
        [SerializeField] float bigLight = 0.11f;
        [SerializeField] Vector2 bigSize = new Vector2(0.5f, 1.6f);
        [Tooltip("From the middle of the world. The wall is at 11, and the camera moves up to 1.5 to the sides.")]
        [SerializeField] Vector2 bigDistance = new Vector2(6f, 9.5f);
        [Tooltip("When the player looks around, they pass this much faster than the wall. 0 = the same.")]
        [SerializeField] float passFaster = 0.3f;
        [Tooltip("How much of their light the nearest of them keep at the dark borders. 0 = the dark covers them like the rest.")]
        [SerializeField, Range(0f, 1f)] float nearestKeepLight = 1f;
        const float NearestPart = 0.45f; // of the distances. The light they keep gets less until here

        [Header("Flashlight")]
        [Tooltip("The player sees the world like with a flashlight. 1 = from the middle to the nearest side of the screen. x = the light starts to fade here, y = dark from here.")]
        [SerializeField] Vector2 beam = new Vector2(0.25f, 1.45f);
        [Tooltip("The bright spot in its middle while the player moves it (see Flashlight). x = its size, y = its light.")]
        [SerializeField] Vector2 spot = new Vector2(0.26f, 0.4f);

        [Header("Camera")]
        [Tooltip("Set the main camera to a solid background color (palette background).")]
        [SerializeField] bool setupCamera = true;
        [SerializeField] Color darkness = new Color32(0x02, 0x05, 0x03, 0xFF);

        static readonly int BeamId = Shader.PropertyToID("_BitBeam"), LightId = Shader.PropertyToID("_BitLight");

        readonly GlyphRenderer[] parts = new GlyphRenderer[Parts];
        readonly float[] builtStep = new float[Parts];
        GlyphRenderer big;
        float bigTurn, lookedAt; // degrees

        void Start()
        {
            if (DesktopWindow.On) { enabled = false; return; } // no wall there
            for (int i = 0; i < Parts; i++)
            {
                parts[i] = new GameObject("Wall " + i, typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
                parts[i].transform.SetParent(transform, false);
                parts[i].OnSphere = true;
                parts[i].SetLook(wallColor, hueVariation: 0f, fadeNear: 14f, fadeFar: 24f, drift: 0f, flipRate: FlipRate);
            }

            if (bigColumns > 0)
            {
                big = new GameObject("Big digits", typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
                big.transform.SetParent(transform, false);
                big.transform.position = WallSphere.Middle;
                big.SetLook(wallColor, hueVariation: 0.03f, fadeNear: 6f, fadeFar: 20f, drift: 0f, flipRate: 0.12f);
                big.SetGlyphs(BuildBig());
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
            Shader.SetGlobalVector(BeamId, new Vector4(beam.x, beam.y, bigDistance.x, Mathf.Lerp(bigDistance.x, bigDistance.y, NearestPart)));
            Shader.SetGlobalVector(LightId, new Vector4(Flashlight.At.x, Flashlight.At.y, spot.x, spot.y * Flashlight.Core));
            if (big != null) MoveBig();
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

        // The camera only turns when the player looks around, and then near and far things move the same on the screen.
        // So the big digits turn a little the other way, to look closer than the wall. When the camera swings
        // (DepthParallax) it really moves, and that needs no help.
        void MoveBig()
        {
            big.LeastLight = nearestKeepLight;
            Vector2 looks = OrbitCamera.LooksAt / WallSphere.Radius * Mathf.Rad2Deg;
            bigTurn = Mathf.Repeat(bigTurn - Mathf.DeltaAngle(lookedAt, looks.x) * passFaster, 360f);
            lookedAt = looks.x;
            float down = looks.y * Mathf.Deg2Rad * passFaster * (bigDistance.x + bigDistance.y) * 0.5f;
            big.transform.SetPositionAndRotation(WallSphere.Middle + Vector3.down * down, Quaternion.Euler(0f, bigTurn, 0f));
        }

        // Columns of big digits all around, between the camera and the wall, each at its own distance, with light falling
        // down them like on the wall. The light falls as fast as on the wall, so in the nearer ones it looks faster.
        // They are dim, and darker over the character (Glyph.shader), so it stays easy to see.
        GlyphInstance[] BuildBig()
        {
            var all = new System.Collections.Generic.List<GlyphInstance>();
            for (int c = 0; c < bigColumns; c++)
            {
                float turn = c * 2f * Mathf.PI / bigColumns;
                float distance = Mathf.Lerp(bigDistance.x, bigDistance.y, Chance(c, 203));
                float size = Mathf.Lerp(bigSize.x, bigSize.y, Chance(c, 204) * Chance(c, 205)); // more small ones than big ones
                float step = size / 1.15f; // as close together as on the wall
                float round = Mathf.Max(RoundHeight, BigRound * step);
                float light = bigLight * Mathf.Lerp(0.6f, 1f, Chance(c, 207));
                int up = Mathf.CeilToInt(BigHeight * distance / step);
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
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(beam.x, beam.y, (fromMiddle - Flashlight.At).magnitude));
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
