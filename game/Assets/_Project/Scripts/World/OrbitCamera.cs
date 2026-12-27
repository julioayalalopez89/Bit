using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The camera stands in the middle of the wall's sphere and looks around. Drag (mouse or finger) to look anywhere;
    // a few seconds after letting go it returns to the character, with a very slow swing.
    // It never moves the camera itself: it gives DepthParallax the rest pose, so both effects add up.
    // VoidSetup adds it to the Main Camera, so no setup is needed.
    [RequireComponent(typeof(DepthParallax))]
    public class OrbitCamera : MonoBehaviour
    {
        [Tooltip("Starting height angle in degrees. Positive = looks down.")]
        [SerializeField] float pitch = 0f;
        [SerializeField] Vector2 pitchLimits = new Vector2(-30f, 30f);

        [Header("Automatic turn")]
        [Tooltip("Degrees of the slow swing to each side. 0 = off.")]
        [SerializeField] float swing = 1.5f;
        [SerializeField] float swingSeconds = 24f;
        [Tooltip("Seconds without dragging before the automatic turn starts again.")]
        [SerializeField] float autoDelay = 3f;

        [Header("Drag")]
        [Tooltip("Degrees for a drag as long as the screen is tall.")]
        [SerializeField] float dragDegrees = 90f;
        [Tooltip("How fast the turn stops after letting go. Higher = stops sooner.")]
        [SerializeField] float friction = 4f;

        DepthParallax parallax;
        float yaw;
        Vector2 speed;      // degrees per second: x = yaw, y = pitch
        Vector2 lastPointer;
        bool dragging;
        float sinceDrag;
        float auto = 1f;    // 0..1, eases the automatic turn in

        float restPitch;

        void Awake()
        {
            restPitch = pitch;
            parallax = GetComponent<DepthParallax>();
            sinceDrag = autoDelay;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            Vector2 drag = ReadDrag(); // degrees this frame
            if (dragging)
            {
                yaw -= drag.x; // the wall follows the finger
                pitch += drag.y;
                speed = Vector2.Lerp(speed, new Vector2(-drag.x, drag.y) / dt, 0.4f);
                sinceDrag = 0f;
                auto = 0f;
            }
            else
            {
                yaw += speed.x * dt;
                pitch += speed.y * dt;
                speed *= Mathf.Exp(-friction * dt);
                sinceDrag += dt;
                if (sinceDrag >= autoDelay) auto = Mathf.MoveTowards(auto, 1f, dt * 0.5f);
                if (GameScreen.Current != Screens.Home) { auto = 3f; speed = Vector2.zero; } // the game is where the character is
                float side = GameScreen.Current == Screens.Home ? swing * Mathf.Sin(Time.time * 2f * Mathf.PI / Mathf.Max(1f, swingSeconds)) : 0f;
                float back = 1f - Mathf.Exp(-1.5f * auto * dt);
                yaw = Mathf.LerpAngle(yaw, side, back);
                pitch = Mathf.Lerp(pitch, restPitch, back);
            }

            yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y);

            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            parallax.SetRestPose(WallSphere.Middle, rotation);
        }

        Vector2 ReadDrag()
        {
            var pointer = Pointer.current; // mouse or touch, whichever was used last
            if (pointer == null || !pointer.press.isPressed) { dragging = false; return Vector2.zero; }

            Vector2 p = pointer.position.ReadValue();
            if (pointer.press.wasPressedThisFrame)
            {
                // Only drags that start inside the game view count, and not on the test bars.
                dragging = p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height
                    && !BitTestBar.Covers(p) && !FormPicker.Covers(p)
                    && GameScreen.Current == Screens.Home && !CareScreen.Covers(p);
                lastPointer = p;
                speed = Vector2.zero;
            }
            if (!dragging) return Vector2.zero;

            Vector2 delta = (p - lastPointer) * (dragDegrees / Mathf.Max(1, Screen.height));
            lastPointer = p;
            return delta;
        }
    }
}
