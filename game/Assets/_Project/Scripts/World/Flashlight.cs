using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The player's light. It is off until the player turns it on at home, with the Light button or a quick click or tap on
    // the world, and the same turns it off. Then it follows the mouse, or one finger on a phone, and the character reacts
    // to it (see CareScreen.WithLight). When it is off or over the buttons, it is in the middle of the screen.
    // Its look is on DataField and in Glyph.shader. Places on the screen are measured from the middle, and 1 is half of its
    // shorter side. VoidSetup creates it.
    [DefaultExecutionOrder(-50)]
    public class Flashlight : MonoBehaviour
    {
        const float TapSeconds = 0.35f, TapMove = 0.02f; // a longer press, or one that moves more (of the screen height), is a drag
        const float EdgePart = 0.8f, EdgeSeconds = 0.3f;

        // The player has turned it on.
        public static bool Lit { get; private set; }
        // True while it is on and the player holds it.
        public static bool On { get; private set; }
        public static Vector2 At { get; private set; }
        // 0..1, how strong its bright middle is.
        public static float Core { get; private set; }
        // Where it shines, on the flat wall.
        public static Vector2 Place { get; private set; }
        // Seconds since it moved.
        public static float Still { get; private set; }
        // -1 or 1 while a finger holds it at the left or right side of the screen, so the camera turns there.
        public static float Edge { get; private set; }

        static bool circle;
        readonly CircleGesture gesture = new CircleGesture();
        Vector2 last;
        Vector2 pressedAt;
        bool held, tap; // held: the press started in a free place. tap: it can still be a tap
        float edgeTime, pressTime;

        public static void Toggle() => Lit = !Lit;

        // True once for each circle the player draws.
        public static bool TakeCircle()
        {
            bool was = circle;
            circle = false;
            return was;
        }

        // How many fingers are on the screen.
        public static int Fingers
        {
            get
            {
                int count = 0;
                if (Touchscreen.current != null)
                    foreach (var touch in Touchscreen.current.touches)
                        if (touch.press.isPressed) count++;
                return count;
            }
        }

        void OnDestroy()
        {
            Lit = On = circle = false;
            At = Vector2.zero;
            Core = Edge = 0f;
        }

        void Update()
        {
            circle = false;
            var cam = Camera.main;
            var pointer = Pointer.current;
            if (cam == null) return;

            Vector2 size = new Vector2(Screen.width, Screen.height), p = pointer != null ? pointer.position.ReadValue() : last;
            float small = Mathf.Max(1f, Mathf.Min(size.x, size.y)), dt = Mathf.Min(Time.deltaTime, 0.1f);
            bool touch = pointer is Touchscreen, pressed = pointer != null && pointer.press.isPressed;
            if ((p - last).magnitude > small * 0.004f)
            {
                last = p;
                Still = 0f;
            }
            else Still += dt;

            bool free = GameScreen.Is(Screens.Home) && p.x >= 0f && p.y >= 0f && p.x <= size.x && p.y <= size.y
                && !BitTestBar.Covers(p) && !CareScreen.Covers(p);
            if (GameScreen.Current != Screens.Home) Lit = false;
            if (pointer != null && pointer.press.wasPressedThisFrame)
            {
                held = free;
                tap = free && !Orb.Covers(p); // a tap on the orb feeds the character
                pressedAt = p;
                pressTime = Time.unscaledTime;
                Still = 0f;
            }
            if (Fingers > 1 || Time.unscaledTime - pressTime > TapSeconds || (p - pressedAt).magnitude > TapMove * size.y) tap = false;
            if (tap && pointer != null && pointer.press.wasReleasedThisFrame) { tap = false; Toggle(); }
            On = Lit && GameScreen.Is(Screens.Home) && pointer != null && (touch ? pressed && held && Fingers < 2 : free);

            Vector2 to = On ? (p * 2f - size) / small : Vector2.zero;
            At = Vector2.Lerp(At, to, 1f - Mathf.Exp(-(On ? 14f : 4f) * dt));
            Core = Mathf.MoveTowards(Core, Lit ? 1f : 0f, dt * 4f);
            Place = WallSphere.Hit(cam.ScreenPointToRay((At * small + size) * 0.5f));

            float side = touch && On ? p.x / size.x * 2f - 1f : 0f;
            edgeTime = Mathf.Abs(side) > EdgePart ? edgeTime + dt : 0f;
            Edge = edgeTime > EdgeSeconds ? Mathf.Sign(side) : 0f;

            // With the mouse button down the player turns the camera.
            if (On && (touch || !pressed)) circle = gesture.Add(to.x, to.y, Time.time);
            else gesture.Clear();
        }
    }
}
