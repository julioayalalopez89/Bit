using System.Collections.Generic;
using Bit.Creature;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // The words of a character at home: letters made of small 0s and 1s, above its head and in its color.
    // They stay on the screen when the character is outside of it, and the dark borders do not cover them.
    public class Speech : MonoBehaviour
    {
        const float Distance = 9f;     // from the camera, so they are in front of the character
        const float Narrow = 0.76f;    // a digit is taller than wide, so the columns are closer than the rows
        const float FadeSeconds = 0.25f;

        GlyphRenderer glyphs;
        Character who;
        string text;
        float start, end = -1f;
        Vector2 size;                  // of all the words, in world units
        Vector2Int builtFor;           // the screen size

        public bool Speaking => Time.time < end;

        public static Speech Create(Transform parent)
        {
            var made = new GameObject("Speech", typeof(GlyphRenderer), typeof(Speech)).GetComponent<Speech>();
            made.transform.SetParent(parent, false);
            made.glyphs = made.GetComponent<GlyphRenderer>();
            made.glyphs.LeastLight = 1f; // the player has to read it
            made.glyphs.enabled = false;
            return made;
        }

        public void Say(Character character, string words, float seconds)
        {
            who = character;
            text = words;
            start = Time.time;
            end = start + seconds;
            builtFor = Vector2Int.zero;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            bool shown = Speaking && who != null && cam != null && GameScreen.Current == Screens.Home && !FormPicker.IsOpen && !BitTestBar.Active;
            glyphs.enabled = shown;
            if (!shown) return;

            float high = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * Distance; // half of what the camera sees there
            float wide = high * cam.aspect;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (builtFor != screen)
            {
                builtFor = screen;
                Build(high * 2f, wide * 2f);
            }
            glyphs.Intensity = Mathf.Clamp01(Mathf.Min(Time.time - start, end - Time.time) / FadeSeconds);

            // Above its head. If there is no space for that, as near as the screen allows.
            Vector3 head = who.transform.position + Vector3.up * (who.DrawnSize.y * 0.5f);
            Vector3 p = cam.transform.InverseTransformPoint(WallSphere.Bend(head));
            p = p.z > 0.5f ? p * (Distance / p.z) : new Vector3(Mathf.Sign(p.x) * wide, 0f, Distance); // behind the camera
            float pixel = high * 2f / Screen.height, u = GameUi.Unit;
            float top = high - (GameUi.Top + u) * pixel, bottom = high - (GameUi.Bottom - u * 3.8f) * pixel; // between the counter and the buttons
            p.x = Mathf.Clamp(p.x, size.x * 0.5f - wide * 0.94f, wide * 0.94f - size.x * 0.5f);
            p.y = Mathf.Clamp(p.y + u * 0.3f * pixel + size.y * 0.5f, bottom + size.y * 0.5f, top - size.y * 0.5f);
            transform.SetPositionAndRotation(cam.transform.TransformPoint(p), cam.transform.rotation);
        }

        void Build(float high, float wide)
        {
            var lines = BitFont.Lines(text, wide > high ? 115 : 74);
            int columns = 1;
            foreach (string line in lines) columns = Mathf.Max(columns, BitFont.Width(line));
            float step = Mathf.Min(high * 0.0105f, wide * 0.92f / (columns * Narrow));
            int rows = lines.Count * BitFont.LineRows - (BitFont.LineRows - BitFont.Rows);
            size = new Vector2(columns * Narrow, rows) * step;

            var bits = new List<GlyphInstance>();
            for (int i = 0; i < lines.Count; i++)
            {
                float left = -(BitFont.Width(lines[i]) - 1) * 0.5f, top = (rows - 1) * 0.5f - i * BitFont.LineRows;
                BitFont.Draw(lines[i], (x, y) => bits.Add(new GlyphInstance
                {
                    position = new Vector3((left + x) * Narrow, top - y, 0f) * step,
                    size = step * 1.15f,
                    glyph = Random.Range(0, 2),
                    brightness = 1.8f,
                    phase = Random.value,
                    flicker = Random.value,
                }));
            }
            glyphs.SetLook(Color.Lerp(GameUi.ColorOf(who.Form), Color.white, 0.35f), hueVariation: 0.02f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: DataField.FlipRate);
            glyphs.SetGlyphs(bits.ToArray());
        }
    }
}
