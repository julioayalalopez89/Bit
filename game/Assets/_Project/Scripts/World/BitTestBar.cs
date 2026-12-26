using Bit.Creature;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // Test tool: a bar at the bottom of the screen to give the animal more or fewer bits,
    // and a button for each action.
    // It only changes what is drawn. The soul (Bit's real bits) is never touched or saved from here.
    // VoidSetup creates it in the editor and in development builds only.
    public class BitTestBar : MonoBehaviour
    {
        const int Rows = 2;     // 0 = bits bar, 1 = action buttons
        static readonly AnimalAction[] Actions = (AnimalAction[])System.Enum.GetValues(typeof(AnimalAction));
        static bool active;

        Animal animal;
        int dragRow = -1;
        GUIStyle label;

        static float RowHeight => Mathf.Max(24f, Screen.height * 0.06f);

        // True if a press here (screen pixels, y up) belongs to the bar, not to the camera or the orb.
        public static bool Covers(Vector2 p) => active && p.y >= 0f && p.y <= RowHeight * (Rows + 0.5f);

        void OnEnable() => active = true;
        void OnDisable() => active = false;

        void Update()
        {
            if (animal == null) animal = FindAnyObjectByType<Animal>();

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
                    if (animal != null && Button(i).Contains(p)) animal.Action = Actions[i];
            }
            if (dragRow < 0) return;

            Rect track = Track(dragRow);
            float t = Mathf.InverseLerp(track.xMin, track.xMax, p.x);
            if (animal != null) animal.Bits = Mathf.RoundToInt(Mathf.Lerp(1, animal.MaxBits, t));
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

        static Rect Button(int i)
        {
            Rect r = Row(1);
            float gap = RowHeight * 0.25f;
            float width = (r.width - gap * (Actions.Length - 1)) / Actions.Length;
            return new Rect(r.x + i * (width + gap), r.y + r.height * 0.08f, width, r.height * 0.84f);
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            label.fontSize = Mathf.RoundToInt(RowHeight * 0.5f);

            if (animal == null) return;
            var color = new Color32(0xFF, 0xA8, 0x5C, 0xFF);
            DrawRow(0, $"Bits  {animal.Bits} / {animal.MaxBits}", animal.Bits, 1, animal.MaxBits, color);

            label.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < Actions.Length; i++)
            {
                bool on = animal.Action == Actions[i];
                Fill(Button(i), on ? (Color)color : color * new Color(1f, 1f, 1f, 0.18f));
                label.normal.textColor = label.hover.textColor = on ? Color.black : (Color)color;
                GUI.Label(Button(i), Actions[i].ToString(), label);
            }
            label.alignment = TextAnchor.MiddleLeft;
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
