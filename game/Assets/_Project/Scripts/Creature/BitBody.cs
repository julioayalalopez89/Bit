using System.Collections.Generic;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.Creature
{
    // Bit's body: a flat image made of 0s and 1s that always faces the camera.
    // It shows as many pixels as Bit has bits. The first is in the middle and the body grows outward
    // from there until the whole picture is complete. New bits fly in from the orb.
    [RequireComponent(typeof(GlyphRenderer))]
    public class BitBody : MonoBehaviour
    {
        // The grown-up picture. '#' = one pixel, space = gap.
        static readonly string[] Picture =
        {
            "    #    ",
            "    #    ",
            " ####### ",
            "#  # #  #",
            "#########",
            "## ### ##",
            " ####### ",
            "  ## ##  ",
            "  #   #  ",
        };

        [Tooltip("Distance between pixels, in world units.")]
        [SerializeField] float pixelStep = 0.24f;
        [SerializeField] Color color = new Color32(0x9D, 0xFF, 0xBD, 0xFF);
        [Tooltip("Seconds a new bit takes to fly to its place.")]
        [SerializeField] float flySeconds = 0.7f;

        [Header("Life")]
        [SerializeField] float floatHeight = 0.1f;
        [SerializeField] float floatSeconds = 3f;
        [Tooltip("Shortest and longest wait between blinks, in seconds.")]
        [SerializeField] Vector2 blinkEvery = new Vector2(1.5f, 4.5f);
        [SerializeField] float blinkSeconds = 0.14f;

        GlyphRenderer glyphs;
        SoulKeeper keeper;
        Orb orb;
        Transform cam;
        GlyphInstance[] pixels;   // every pixel at its final place, in growing order
        Vector3[] flyFrom;        // world position where each new bit started
        float[] flyStart;         // time each bit started to fly; negative = already in place
        int shown;
        bool flying;
        Vector3 home;
        float nextBlink;

        void Start()
        {
            home = transform.localPosition;
            keeper = SoulKeeper.Instance;
            orb = FindAnyObjectByType<Orb>();
            if (Camera.main != null) cam = Camera.main.transform;

            glyphs = GetComponent<GlyphRenderer>();
            glyphs.SetLook(color, hueVariation: 0f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: 0.3f);

            pixels = BuildPixels();
            flyFrom = new Vector3[pixels.Length];
            flyStart = new float[pixels.Length];
            for (int i = 0; i < flyStart.Length; i++) flyStart[i] = -1f;

            shown = TargetCount();
            Draw();
            nextBlink = Time.time + blinkEvery.x;
        }

        // Bits beyond the full picture are kept in the soul, but there is no pixel for them yet.
        int TargetCount()
        {
            int bits = keeper != null && keeper.Soul != null ? keeper.Soul.Bits : 1;
            return Mathf.Clamp(bits, 1, pixels.Length);
        }

        void LateUpdate()
        {
            float bob = Mathf.Sin(Time.time * 2f * Mathf.PI / floatSeconds);
            transform.localPosition = home + Vector3.up * (floatHeight * bob);
            if (cam != null) transform.rotation = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);

            int target = TargetCount();
            while (shown < target)
            {
                flyFrom[shown] = orb != null ? orb.transform.position : transform.position;
                flyStart[shown] = Time.time;
                shown++;
                flying = true;
            }
            if (flying) Draw();

            if (Time.time >= nextBlink + blinkSeconds)
                nextBlink = Time.time + Random.Range(blinkEvery.x, blinkEvery.y);
            glyphs.Intensity = Time.time >= nextBlink ? 0.15f : 1f;
        }

        void Draw()
        {
            flying = false;
            var now = new GlyphInstance[shown];
            for (int i = 0; i < shown; i++)
            {
                now[i] = pixels[i];
                if (flyStart[i] < 0f) continue;

                float t = (Time.time - flyStart[i]) / Mathf.Max(0.01f, flySeconds);
                if (t >= 1f) { flyStart[i] = -1f; continue; }
                flying = true;
                Vector3 from = transform.InverseTransformPoint(flyFrom[i]);
                now[i].position = Vector3.Lerp(from, pixels[i].position, Mathf.SmoothStep(0f, 1f, t));
                now[i].brightness *= 1f + (1f - t); // brighter while it flies
            }
            glyphs.SetGlyphs(now);
        }

        GlyphInstance[] BuildPixels()
        {
            int rows = Picture.Length, cols = Picture[0].Length;
            var rng = new System.Random(4); // same seed = every pixel keeps its 0 or 1 between games
            var list = new List<GlyphInstance>();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    if (Picture[r][c] != '#') continue;
                    list.Add(new GlyphInstance
                    {
                        position = new Vector3(c - (cols - 1) * 0.5f, (rows - 1) * 0.5f - r, 0f) * pixelStep,
                        size = pixelStep * 1.15f,
                        glyph = rng.Next(2),
                        brightness = 1.2f,
                        phase = (float)rng.NextDouble(),
                        flicker = (float)rng.NextDouble(),
                    });
                }
            }
            // From the middle outward; ties are broken by the phase, so it grows a bit unevenly.
            list.Sort((a, b) =>
            {
                int byDistance = Mathf.RoundToInt(a.position.sqrMagnitude * 1000f)
                    .CompareTo(Mathf.RoundToInt(b.position.sqrMagnitude * 1000f));
                return byDistance != 0 ? byDistance : a.phase.CompareTo(b.phase);
            });
            return list.ToArray();
        }
    }
}
