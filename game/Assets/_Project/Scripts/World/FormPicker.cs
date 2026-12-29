using Bit.Creature;
using Bit.Soul;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The screen where the player chooses what the character looks like. It opens by itself while the soul has no form.
    // The arrows go through the forms, shown at their biggest size in the void; the choice is saved in the soul.
    public class FormPicker : MonoBehaviour
    {
        static FormPicker instance;

        static bool open;
        static int closedFrame = -1;

        // Still true in the frame it closes, so the tap on "Choose" does not also press what is under it.
        // The story that follows the choice is part of it.
        public static bool IsOpen => open || EvolutionStory.IsPlaying || closedFrame == Time.frameCount;

        public static void CloseNow() => closedFrame = Time.frameCount;

        Character character;
        int index;
        int openedFrame;
        GUIStyle label;

        static float RowHeight => Mathf.Clamp(Mathf.Min(Screen.height * 0.075f, Screen.width * 0.13f), 28f, 140f);
        static float PanelWidth => Mathf.Min(Screen.width * 0.92f, RowHeight * 9f);

        // GUI space: y down.
        static Rect Previous => new Rect(Left, NameTop, RowHeight, RowHeight);
        static Rect Next => new Rect(Left + PanelWidth - RowHeight, NameTop, RowHeight, RowHeight);
        static Rect NameArea => new Rect(Left + RowHeight, NameTop, PanelWidth - RowHeight * 2f, RowHeight);
        static Rect Choose => new Rect(Left, NameTop + RowHeight * 1.2f, PanelWidth, RowHeight);
        static float Left => (Screen.width - PanelWidth) * 0.5f;
        static float NameTop => Screen.height - RowHeight * 2.7f;

        // True if a press here (screen pixels, y up) belongs to the picker, not to the camera.
        public static bool Covers(Vector2 p) => IsOpen && Screen.height - p.y >= NameTop;

        public static void Open()
        {
            if (instance != null) instance.Show();
        }

        void Awake() => instance = this;

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            open = false;
        }

        void Start()
        {
            var keeper = SoulKeeper.Instance;
            if (keeper != null && keeper.Soul != null && string.IsNullOrEmpty(keeper.Soul.Form)) Show();
        }

        void Show()
        {
            character = VoidSetup.Main;
            if (character == null || CharacterForm.All.Length == 0) return;
            open = true;
            openedFrame = Time.frameCount;
            index = Mathf.Max(0, System.Array.IndexOf(CharacterForm.All, character.Form));
            character.ResetPlace();
            Preview();
        }

        void Preview()
        {
            character.Form = CharacterForm.All[index];
            character.Bits = character.MaxBits;
        }

        void Step(int by)
        {
            int count = CharacterForm.All.Length;
            index = (index + by + count) % count;
            Preview();
        }

        void Confirm()
        {
            open = false;
            CloseNow();
            if (SoulKeeper.Instance != null) SoulKeeper.Instance.ChooseForm(character.Form.Name);
            if (!EvolutionStory.Play()) character.ShowSoul();
        }

        void Update()
        {
            if (!open || Time.frameCount == openedFrame) return;

            var keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.leftArrowKey.wasPressedThisFrame) Step(-1);
                if (keys.rightArrowKey.wasPressedThisFrame) Step(1);
                if (keys.enterKey.wasPressedThisFrame) { Confirm(); return; }
            }

            // Read the pointer directly: the project uses only the new Input System, so OnGUI gets no clicks.
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.wasPressedThisFrame) return;
            Vector2 p = pointer.position.ReadValue();
            p.y = Screen.height - p.y;
            if (Previous.Contains(p)) Step(-1);
            else if (Next.Contains(p)) Step(1);
            else if (Choose.Contains(p)) Confirm();
        }

        void OnGUI()
        {
            if (!open || Event.current.type != EventType.Repaint) return;
            if (label == null) label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false };

            Color color = character.Form.Color;
            Color soft = color * new Color(1f, 1f, 1f, 0.18f);
            Draw(Previous, "<", soft, color, 0.6f);
            Draw(Next, ">", soft, color, 0.6f);
            Draw(NameArea, character.Form.Name + "  " + (index + 1) + "/" + CharacterForm.All.Length, Color.clear, color, 0.5f);
            Draw(Choose, "Choose", color, Color.black, 0.5f);
        }

        void Draw(Rect rect, string text, Color back, Color front, float size)
        {
            if (back.a > 0f) GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, back, 0f, 0f);
            label.fontSize = Mathf.RoundToInt(RowHeight * size);
            label.normal.textColor = label.hover.textColor = front;
            GUI.Label(rect, text, label);
        }
    }
}
