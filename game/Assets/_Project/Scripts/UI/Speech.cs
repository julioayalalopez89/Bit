using System.Collections.Generic;
using Bit.Creature;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // The words of a character at home. The background says them: digits of the wall light up and form the letters, in the
    // same cells and with the same digits, like the character itself (see Character.IntoTheWall).
    // They light up from top to bottom, like the rain, and the dark borders do not cover them.
    public class Speech : MonoBehaviour
    {
        static readonly Color Light = new Color(0.4f, 1f, 0.6f); // the green of the wall, but bright
        const float RowSeconds = 0.025f, FadeSeconds = 0.2f;
        const int MostColumns = 62; // in a wide window
        const float JumpSpace = 1f;  // so it does not jump into its words

        GlyphRenderer glyphs;
        Character who;
        string text;
        float start, end = -1f;
        float builtFor;        // the character's step
        Vector2Int builtScreen;
        float cell;            // the distance between two digits
        int top;               // the highest row
        readonly List<Vector2Int> cells = new List<Vector2Int>();

        public bool Speaking => Time.time < end;

        public static Speech Create(Transform parent)
        {
            var made = new GameObject("Speech", typeof(GlyphRenderer), typeof(Speech)).GetComponent<Speech>();
            made.transform.SetParent(parent, false);
            made.glyphs = made.GetComponent<GlyphRenderer>();
            made.glyphs.OnSphere = true;
            made.glyphs.LeastLight = 1f; // the player has to read it
            made.glyphs.SetLook(Light, hueVariation: 0f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: DataField.FlipRate);
            made.glyphs.enabled = false;
            return made;
        }

        public void Say(Character character, string words, float seconds)
        {
            who = character;
            text = words;
            start = Time.time;
            end = start + seconds;
            builtFor = 0f;
        }

        public void Hush() => end = Mathf.Min(end, Time.time);

        void LateUpdate()
        {
            var cam = Camera.main;
            bool shown = Speaking && who != null && who.Step > 0f && cam != null && GameScreen.Current == Screens.Home && !FormPicker.IsOpen && !BitTestBar.Active;
            glyphs.enabled = shown;
            if (!shown) return;

            var screen = new Vector2Int(Screen.width, Screen.height);
            if (builtFor != who.Step || builtScreen != screen) // the wall changes its cells when the character grows
            {
                builtFor = who.Step;
                builtScreen = screen;
                Place(cam);
            }

            var now = new GlyphInstance[cells.Count];
            int columns = WallSphere.Columns(cell);
            for (int i = 0; i < now.Length; i++)
            {
                int r = cells[i].y, c = WallSphere.WrapColumn(cells[i].x, columns);
                float lit = Mathf.Min(Time.time - start - (top - r) * RowSeconds, end - Time.time) / FadeSeconds;
                now[i] = new GlyphInstance
                {
                    position = new Vector3(c * cell, r * cell, 0f),
                    size = cell * 1.15f * (WallSphere.Flat ? 1f : Mathf.Cos(r * cell / WallSphere.Radius)),
                    glyph = DataField.DigitAt(c, r),
                    brightness = 1.5f * Mathf.Clamp01(lit),
                    phase = DataField.PhaseAt(c, r),
                    flicker = DataField.SpeedAt(c),
                    fall = 3f + DataField.LightAt(c, r, cell),
                };
            }
            glyphs.SetGlyphs(now);
        }

        // Chooses the digits of the wall that form the words: above the character, or below it if it jumps or there is more space.
        void Place(Camera cam)
        {
            // What the player sees of the flat wall, or will see when the camera has turned.
            Vector2 body = who.transform.position;
            Vector2 view = OrbitCamera.Centering ? body : (Vector2)WallSphere.Hit(cam.ViewportPointToRay(new Vector3(0.5f, 0.5f)));
            float half = who.VisibleWidth * 0.5f, u = GameUi.Unit;
            float highest = view.y + UpAt(cam, GameUi.Top + u), lowest = view.y + UpAt(cam, GameUi.Bottom - u * 3.7f); // between the counter and the buttons

            float bodyHalf = who.DrawnSize.y * 0.5f;
            bool jumps = who.Action == CharacterAction.Jump;
            float above = highest - body.y - bodyHalf - (jumps ? JumpSpace : 0f), below = body.y - bodyHalf - lowest;

            // The camera moves a little while they are read, so they do not use the whole width.
            // A character of a few bits has a wall of big digits. If the words do not fit then, they use half cells.
            cell = who.Step;
            List<string> lines = null;
            int width = 0, rows = 0;
            for (int part = 1; part <= 2; part++)
            {
                cell = who.Step / part;
                int most = Mathf.FloorToInt(half * 2f / cell) - 4 * part;
                lines = BitFont.Lines(text, Mathf.Min(most, MostColumns));
                rows = lines.Count * BitFont.LineRows - (BitFont.LineRows - BitFont.Rows);
                width = 0;
                foreach (string line in lines) width = Mathf.Max(width, BitFont.Width(line));
                if (width <= most && (rows + 2) * cell <= Mathf.Max(above, below)) break;
            }

            float high = rows * cell, gap = cell * 2f;
            bool under = below >= high + gap && (jumps || above < high + gap);
            float y = under ? body.y - bodyHalf - gap : highest - above + gap + high; // the top of the words
            y = Mathf.Clamp(y, lowest + high, highest);
            float side = Mathf.Max(0f, half - (width * 0.5f + 2f) * cell);
            float x = view.x + Mathf.Clamp(WallSphere.Wrap(body.x - view.x), -side, side);

            top = Mathf.FloorToInt(y / cell);
            cells.Clear();
            for (int i = 0; i < lines.Count; i++)
            {
                int left = Mathf.RoundToInt(x / cell - (BitFont.Width(lines[i]) - 1) * 0.5f), first = top - i * BitFont.LineRows;
                BitFont.Draw(lines[i], (column, row) => cells.Add(new Vector2Int(left + column, first - row)));
            }
        }

        // How far above the middle of the view a height of the screen is on the wall (pixels, y down).
        static float UpAt(Camera cam, float y) => cam.orthographic ? (1f - 2f * y / Screen.height) * cam.orthographicSize :
            WallSphere.Radius * Mathf.Atan((1f - 2f * y / Screen.height) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
    }
}
