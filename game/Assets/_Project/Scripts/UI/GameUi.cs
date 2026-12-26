using Bit.Creature;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.UI
{
    // Small helpers to draw flat buttons, bars and text, and to know when one was pressed.
    // The project uses only the new Input System, so OnGUI gets no clicks: the pointer is read directly.
    // All rectangles are in GUI space: pixels, y down.
    public static class GameUi
    {
        static GUIStyle label;

        // The height of one line. Fits a phone held upright and a wide window.
        public static float Unit => Mathf.Clamp(Mathf.Min(Screen.height * 0.06f, Screen.width * 0.11f), 22f, 120f);
        public static float Width => Mathf.Min(Screen.width * 0.94f, Unit * 11f);
        public static float Left => (Screen.width - Width) * 0.5f;
        // The part of the screen without a camera hole or rounded corners.
        public static float Top => Screen.height - Screen.safeArea.yMax + Unit * 0.2f;
        public static float Bottom => Screen.height - Screen.safeArea.yMin - Unit * 0.25f;

        // The color of a form, never too dark to read.
        public static Color ColorOf(CharacterForm form)
        {
            Color.RGBToHSV(form.Color, out float h, out float s, out float v);
            return Color.HSVToRGB(h, s, Mathf.Max(v, 0.8f));
        }

        public static bool Drawing => Event.current.type == EventType.Repaint;

        // One of several equal buttons next to each other.
        public static Rect Cell(float y, float height, int i, int count)
        {
            float gap = Unit * 0.2f;
            float width = (Width - gap * (count - 1)) / count;
            return new Rect(Left + i * (width + gap), y, width, height);
        }

        public static bool PointerDown(out Vector2 p)
        {
            var pointer = Pointer.current; // mouse or touch
            p = pointer != null ? pointer.position.ReadValue() : Vector2.zero;
            p.y = Screen.height - p.y;
            return pointer != null && pointer.press.wasPressedThisFrame;
        }

        public static void Fill(Rect rect, Color color) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, 0f);

        // Text that is too wide for its space gets smaller.
        public static void Text(Rect rect, string text, Color color, float size = 0.5f, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (label == null) label = new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset() };
            label.alignment = anchor;
            label.normal.textColor = label.hover.textColor = color;
            label.fontSize = Mathf.Max(8, Mathf.RoundToInt(Unit * size));
            float wide = label.CalcSize(new GUIContent(text)).x;
            if (wide > rect.width) label.fontSize = Mathf.Max(8, Mathf.FloorToInt(label.fontSize * rect.width / wide));
            GUI.Label(rect, text, label);
        }

        public static void Button(Rect rect, string text, string note, Color color, bool on = true)
        {
            Fill(rect, on ? color : color * new Color(1f, 1f, 1f, 0.2f));
            Color front = on ? Color.black : color;
            Rect inside = new Rect(rect.x + Unit * 0.1f, rect.y, rect.width - Unit * 0.2f, rect.height);
            if (note == null) { Text(inside, text, front); return; }
            Text(new Rect(inside.x, inside.y + rect.height * 0.1f, inside.width, rect.height * 0.5f), text, front);
            Text(new Rect(inside.x, inside.y + rect.height * 0.55f, inside.width, rect.height * 0.35f), note, front, 0.3f);
        }

        public static void Bar(Rect rect, string text, float value, Color color)
        {
            Fill(rect, color * new Color(1f, 1f, 1f, 0.2f));
            Fill(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(value), rect.height), color * new Color(1f, 1f, 1f, 0.6f));
            Text(new Rect(rect.x + Unit * 0.12f, rect.y, rect.width - Unit * 0.24f, rect.height), text, Color.white, 0.34f, TextAnchor.MiddleLeft);
        }
    }
}
