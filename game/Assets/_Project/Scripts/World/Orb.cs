using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The glowing orb: the only object in the void when Bit is born, and the first thing it can learn about.
    // A small hollow ball of 0s and 1s that spins, floats and pulses. Tapping it feeds the character, which gives it one bit. It hides while the character plays or fights.
    [RequireComponent(typeof(GlyphRenderer))]
    public class Orb : MonoBehaviour
    {
        [SerializeField] int count = 140;
        [SerializeField] float radius = 0.6f;
        [SerializeField] float glyphSize = 0.15f;
        [SerializeField] Color color = new Color(1f, 0.72f, 0.25f);

        [Header("Motion")]
        [Tooltip("Degrees per second.")]
        [SerializeField] float spin = 25f;
        [SerializeField] float floatHeight = 0.15f;
        [SerializeField] float floatSeconds = 5f;
        [SerializeField] float pulseSeconds = 3f;

        [Header("Tap")]
        [Tooltip("The orb's tap area compared to its size, so it is easy to hit on a phone.")]
        [SerializeField] float tapScale = 1.6f;
        [Tooltip("A press that moves more than this part of the screen height is a drag, not a tap.")]
        [SerializeField] float maxTapMove = 0.02f;

        static Orb instance;

        GlyphRenderer glyphs;
        Vector3 home;
        Vector2 pressPosition;
        bool pressed;
        float flash;

        // True if a tap here (screen pixels, y up) is on the orb.
        public static bool Covers(Vector2 p) => instance != null && instance.IsOver(p);

        void Start()
        {
            instance = this;
            home = transform.localPosition;
            glyphs = GetComponent<GlyphRenderer>();
            glyphs.SetLook(color, hueVariation: 0.03f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: 0.6f);
            glyphs.SetGlyphs(Build());
        }

        void Update()
        {
            float t = Time.time * 2f * Mathf.PI;
            transform.localPosition = home + Vector3.up * (floatHeight * Mathf.Sin(t / floatSeconds));
            transform.localRotation = Quaternion.Euler(0f, Time.time * spin, 15f);
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
            glyphs.Intensity = 0.55f + 0.15f * Mathf.Sin(t / pulseSeconds) + flash;

            if (GameScreen.Current != Screens.Home) glyphs.Intensity = 0f;

            // It goes dark for a moment instead of flashing when the character is full.
            if (WasTapped() && GameScreen.Is(Screens.Home)) flash = CareScreen.FeedFromOrb() ? 1f : -0.8f;
        }

        bool WasTapped()
        {
            var pointer = Pointer.current; // mouse or touch
            if (pointer == null) return false;
            Vector2 p = pointer.position.ReadValue();

            if (pointer.press.wasPressedThisFrame)
            {
                pressed = IsOver(p);
                pressPosition = p;
            }
            if (!pressed || !pointer.press.wasReleasedThisFrame) return false;
            pressed = false;
            return (p - pressPosition).magnitude <= maxTapMove * Screen.height;
        }

        bool IsOver(Vector2 screenPoint)
        {
            var cam = Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPoint);
            Vector3 toOrb = transform.position - ray.origin;
            return Vector3.Cross(ray.direction, toOrb).magnitude <= radius * tapScale;
        }

        // Fibonacci sphere: spreads the glyphs evenly over the ball.
        GlyphInstance[] Build()
        {
            var rng = new System.Random(3);
            var result = new GlyphInstance[Mathf.Max(1, count)];
            float golden = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < result.Length; i++)
            {
                float y = 1f - 2f * (i + 0.5f) / result.Length;
                float ring = Mathf.Sqrt(1f - y * y);
                result[i] = new GlyphInstance
                {
                    position = new Vector3(Mathf.Cos(golden * i) * ring, y, Mathf.Sin(golden * i) * ring) * radius,
                    size = glyphSize,
                    glyph = rng.Next(2),
                    brightness = 1f,
                    phase = (float)rng.NextDouble(),
                    flicker = (float)rng.NextDouble(),
                };
            }
            return result;
        }
    }
}
