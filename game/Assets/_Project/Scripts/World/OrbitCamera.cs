using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The camera stands in the middle of the wall's sphere and looks around, always with a very slow movement.
    // It follows the character softly: it only turns when the character gets near the side, so it is not always centered.
    // Drag (mouse or finger, or two fingers while the light is on because one moves it) to look anywhere. The light held at the side of a phone turns it too.
    // Then it stops following until Center is called (the button at home).
    // It never moves the camera itself: it gives DepthParallax the rest pose, so both effects add up.
    // VoidSetup adds it to the Main Camera, so no setup is needed.
    [RequireComponent(typeof(DepthParallax))]
    public class OrbitCamera : MonoBehaviour
    {
        [SerializeField] Vector2 pitchLimits = new Vector2(-30f, 30f);

        [Header("Slow movement")]
        [Tooltip("Degrees to each side: x = up/down, y = left/right, z = lean. 0 = off.")]
        [SerializeField] Vector3 sway = new Vector3(1.4f, 2.4f, 0.9f);
        [Tooltip("Seconds of one round for each. Different, so it never looks repeated.")]
        [SerializeField] Vector3 swaySeconds = new Vector3(29f, 37f, 43f);
        [Tooltip("The part of it that stays while playing and fighting.")]
        [SerializeField, Range(0f, 1f)] float swayInGames = 0.3f;

        [Header("Follow")]
        [Tooltip("The character can be this far from the middle before the camera turns. Part of the half screen, and the most degrees.")]
        [SerializeField] Vector2 freeSpace = new Vector2(0.22f, 9f);
        [SerializeField] float followSpeed = 2f;
        [SerializeField] float centerSpeed = 4f;

        [Header("Drag")]
        [Tooltip("Degrees for a drag as long as the screen is tall.")]
        [SerializeField] float dragDegrees = 90f;
        [Tooltip("Degrees per second while a finger holds the light at the side of the screen.")]
        [SerializeField] float edgeSpeed = 40f;
        [Tooltip("How fast the turn stops after letting go. Higher = stops sooner.")]
        [SerializeField] float friction = 4f;

        static OrbitCamera instance;

        DepthParallax parallax;
        Camera cam;
        float yaw, pitch;   // where it looks, without the slow movement
        Vector2 speed;      // degrees per second: x = yaw, y = pitch
        Vector2 lastPointer;
        bool dragging, twoFingers, following = true, centering, inGame;
        float dragged;      // degrees since the press. A tap is not a drag
        float swayPart = 1f;
        Vector2 seen;       // where the character was, in degrees

        // Turns to the character and follows it again.
        public static void Center()
        {
            if (instance == null) return;
            instance.following = instance.centering = true;
            instance.speed = Vector2.zero;
        }

        // True while it turns to the character.
        public static bool Centering => instance != null && instance.centering;

        // Degrees from the middle of the view to the character. Below 0 = it is to the left.
        public static float CharacterSide => instance == null ? 0f : Mathf.DeltaAngle(instance.yaw, instance.seen.x);

        // False also when it is on the screen but in the dark.
        public static bool SeesCharacter => instance == null ||
            (VoidSetup.Main == null || DataField.LightOn(instance.cam, WallSphere.Bend(VoidSetup.Main.transform.position)) > 0.2f) &&
            Mathf.Abs(CharacterSide) < instance.HalfWidth && Mathf.Abs(instance.pitch + instance.seen.y) < instance.cam.fieldOfView * 0.4f;

        // The place on the flat wall that the player looks at.
        public static Vector2 LooksAt => instance == null ? Vector2.zero : new Vector2(instance.yaw, -instance.pitch) * (Mathf.Deg2Rad * WallSphere.Radius);

        // Degrees from the middle of the view to its side.
        float HalfWidth => Mathf.Atan(Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect) * Mathf.Rad2Deg;

        void Awake()
        {
            instance = this;
            parallax = GetComponent<DepthParallax>();
            cam = GetComponent<Camera>();
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (dt <= 0f) return;

            var character = VoidSetup.Main;
            Vector2 drag = ReadDrag(); // degrees this frame
            if (GameScreen.InGame)
            {
                // The character goes to the front of the world for this. The camera goes with it, so the player does not notice.
                if (!inGame && character != null)
                {
                    Vector2 front = WallSphere.Angles(character.Home);
                    yaw -= seen.x - front.x;
                    pitch += seen.y - front.y;
                }
                inGame = true;
                following = true;
                centering = false;
                speed = Vector2.zero;
                float back = 1f - Mathf.Exp(-4.5f * dt);
                yaw = Mathf.LerpAngle(yaw, 0f, back);
                pitch = Mathf.Lerp(pitch, 0f, back);
            }
            else
            {
                inGame = false;
                if (character != null) seen = WallSphere.Angles(character.transform.position);
                if (dragging)
                {
                    yaw -= drag.x; // the wall follows the finger
                    pitch += drag.y;
                    speed = Vector2.Lerp(speed, new Vector2(-drag.x, drag.y) / dt, 0.4f);
                    dragged += drag.magnitude;
                    if (dragged > 2f) following = centering = false;
                }
                else
                {
                    if (Flashlight.Edge != 0f)
                    {
                        speed.x = Mathf.MoveTowards(speed.x, Flashlight.Edge * edgeSpeed, edgeSpeed * 6f * dt);
                        following = centering = false;
                    }
                    yaw += speed.x * dt;
                    pitch += speed.y * dt;
                    speed *= Mathf.Exp(-friction * dt);
                    if (following) Follow(dt);
                }
            }

            yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            pitch = Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y);

            swayPart = Mathf.MoveTowards(swayPart, inGame ? swayInGames : 1f, dt * 0.5f);
            float t = Time.time * 2f * Mathf.PI;
            Quaternion rotation = Quaternion.Euler(
                pitch + swayPart * sway.x * Mathf.Sin(t / swaySeconds.x),
                yaw + swayPart * sway.y * Mathf.Sin(t / swaySeconds.y),
                swayPart * sway.z * Mathf.Sin(t / swaySeconds.z));
            parallax.SetRestPose(WallSphere.Middle, rotation, WallSphere.Middle + rotation * Vector3.forward * WallSphere.Radius);
        }

        void Follow(float dt)
        {
            float right = Mathf.DeltaAngle(yaw, seen.x), down = -seen.y - pitch;
            if (centering && Mathf.Abs(right) < 0.5f && Mathf.Abs(down) < 0.5f) centering = false;
            float free = centering ? 0f : Mathf.Min(HalfWidth * freeSpace.x, freeSpace.y);
            float turn = 1f - Mathf.Exp(-(centering ? centerSpeed : followSpeed) * dt);
            yaw += Beyond(right, free) * turn;
            pitch += Beyond(down, free) * turn;
        }

        // The part of a distance that is more than the free space.
        static float Beyond(float distance, float free) => Mathf.Sign(distance) * Mathf.Max(0f, Mathf.Abs(distance) - free);

        Vector2 ReadDrag()
        {
            var pointer = Pointer.current; // mouse or touch, whichever was used last
            bool touch = pointer is Touchscreen && Flashlight.Lit; // then one finger is for the light
            if (pointer == null || !pointer.press.isPressed || touch && Flashlight.Fingers < 2) { dragging = twoFingers = false; return Vector2.zero; }

            Vector2 p = pointer.position.ReadValue();
            if (touch ? !twoFingers : pointer.press.wasPressedThisFrame)
            {
                twoFingers = touch;
                // Only drags that start inside the game view count, and not on the test bars.
                dragging = p.x >= 0f && p.y >= 0f && p.x <= Screen.width && p.y <= Screen.height
                    && !BitTestBar.Covers(p) && !FormPicker.Covers(p)
                    && GameScreen.Current == Screens.Home && !CareScreen.Covers(p);
                lastPointer = p;
                speed = Vector2.zero;
                dragged = 0f;
            }
            if (!dragging) return Vector2.zero;

            Vector2 delta = (p - lastPointer) * (dragDegrees / Mathf.Max(1, Screen.height));
            lastPointer = p;
            return delta;
        }
    }
}
