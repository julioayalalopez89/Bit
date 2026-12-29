using Bit.Creature;
using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // Test tool, opened with the "Test" button at the top right: a bar at the bottom of the screen to show the character with more or fewer bits,
    // a button for each action, one to choose the form again and one to see the story of the start again.
    // It only changes what is drawn, until the next real bit arrives. The soul is never touched or saved from here.
    // VoidSetup creates it in the editor and in development builds only.
    public class BitTestBar : MonoBehaviour
    {
        const int Rows = 3;     // 0 = bits bar, 1 = action buttons, 2 = form and story buttons
        static readonly CharacterAction[] Actions = (CharacterAction[])System.Enum.GetValues(typeof(CharacterAction));
        static bool active;

        // True while it is open. The normal buttons are hidden then.
        public static bool Active => active;

        static Rect Toggle => new Rect(GameUi.Left + GameUi.Width - GameUi.Unit * 1.6f, GameUi.Top, GameUi.Unit * 1.6f, GameUi.Unit * 0.65f);

        Character character;
        int dragRow = -1;
        GUIStyle label;

        static float RowHeight => Mathf.Max(24f, Screen.height * 0.06f);

        // True if a press here (screen pixels, y up) belongs to the bar, not to the camera or the orb.
        public static bool Covers(Vector2 p) => active && !FormPicker.IsOpen && p.y >= 0f && p.y <= RowHeight * (Rows + 0.5f);

        void OnDisable() => active = false;

        void Update()
        {
            if (character == null) character = VoidSetup.Main;
            if (!GameScreen.Is(Screens.Home)) { dragRow = -1; return; }
            if (GameUi.PointerDown(out Vector2 down) && Toggle.Contains(down))
            {
                active = !active;
                if (!active && character != null) character.ShowSoul();
                return;
            }
            if (!active) return;

            // Read the pointer directly: the project uses only the new Input System, so OnGUI gets no clicks.
            var pointer = Pointer.current;
            if (pointer == null || !(pointer.press.isPressed || pointer.press.wasPressedThisFrame)) { dragRow = -1; return; }

            Vector2 p = pointer.position.ReadValue();
            p.y = Screen.height - p.y; // GUI space: y down
            if (pointer.press.wasPressedThisFrame)
            {
                Rect area = Track(0);
                float grab = RowHeight * 0.4f;
                dragRow = p.x >= area.xMin - grab && p.x <= area.xMax + grab &&
                          Mathf.Abs(p.y - area.center.y) <= RowHeight * 0.5f ? 0 : -1;

                for (int i = 0; i < Actions.Length; i++)
                    if (character != null && Button(1, i, Actions.Length).Contains(p)) character.Action = Actions[i];

                if (Button(2, 0, 2).Contains(p)) FormPicker.Open();
                if (Button(2, 1, 2).Contains(p))
                {
                    active = false; // so it ends like for a new player
                    EvolutionStory.Play();
                    return;
                }
            }
            if (dragRow < 0) return;

            Rect track = Track(dragRow);
            float t = Mathf.InverseLerp(track.xMin, track.xMax, p.x);
            if (character != null) character.Bits = Mathf.RoundToInt(Mathf.Lerp(1, character.MaxBits, t));
        }

        static Rect Row(int row) => new Rect(Screen.width * 0.04f,
            Screen.height - RowHeight * (Rows - row + 0.25f), Screen.width * 0.92f, RowHeight);

        static Rect Track(int row)
        {
            Rect r = Row(row);
            float text = Mathf.Min(RowHeight * 5f, r.width * 0.4f);
            float thick = RowHeight * 0.14f;
            return new Rect(r.x + text, r.center.y - thick * 0.5f, r.width - text, thick);
        }

        static Rect Button(int row, int i, int count)
        {
            Rect r = Row(row);
            float gap = RowHeight * 0.25f;
            float width = (r.width - gap * (count - 1)) / count;
            return new Rect(r.x + i * (width + gap), r.y + r.height * 0.08f, width, r.height * 0.84f);
        }

        void OnGUI()
        {
            if (FormPicker.IsOpen || GameScreen.Current != Screens.Home || Event.current.type != EventType.Repaint) return;
            if (character != null) GameUi.Button(Toggle, active ? "Close" : "Test", null, character.Form.Color, false);
            if (!active) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            label.fontSize = Mathf.RoundToInt(RowHeight * 0.5f);

            if (character == null) return;
            Color color = character.Form.Color;
            DrawRow(0, $"Bits  {character.Bits} / {character.MaxBits}", character.Bits, 1, character.MaxBits, color);

            label.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < Actions.Length; i++)
                DrawButton(Button(1, i, Actions.Length), Actions[i].ToString(), character.Action == Actions[i], color);

            DrawButton(Button(2, 0, 2), character.Form.Name + " - change", false, color);
            DrawButton(Button(2, 1, 2), "Story", false, color);
            label.alignment = TextAnchor.MiddleLeft;
        }

        void DrawButton(Rect rect, string text, bool on, Color color)
        {
            Fill(rect, on ? color : color * new Color(1f, 1f, 1f, 0.18f));
            label.normal.textColor = label.hover.textColor = on ? Color.black : color;
            GUI.Label(rect, text, label);
        }

        void DrawRow(int row, string text, int value, int min, int max, Color color)
        {
            label.normal.textColor = label.hover.textColor = color;
            GUI.Label(Row(row), text, label);

            Rect track = Track(row);
            float x = Mathf.Lerp(track.xMin, track.xMax, Mathf.InverseLerp(min, max, value));
            Fill(track, color * new Color(1f, 1f, 1f, 0.25f));
            Fill(new Rect(track.x, track.y, x - track.x, track.height), color);
            float knob = RowHeight * 0.5f;
            Fill(new Rect(x - knob * 0.25f, track.center.y - knob * 0.5f, knob * 0.5f, knob), color);
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);
        }
    }
}
