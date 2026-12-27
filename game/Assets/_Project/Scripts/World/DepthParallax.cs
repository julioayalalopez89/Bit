using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // A small depth effect: the camera swings a few degrees around the focus point
    // following the mouse (PC/Web) or the phone's tilt (Android). Near glyphs move more
    // than far ones, so the void reads as 3D even when nothing else moves.
    // It adds itself to the Main Camera (see AddToMainCamera). It keeps the camera's starting pose as the "rest" pose.
    // OrbitCamera calls SetRestPose instead of moving the transform directly, so both effects add up.
    public class DepthParallax : MonoBehaviour
    {
        [Tooltip("Point the camera keeps looking at (Bit's spot).")]
        [SerializeField] Vector3 focus = Vector3.zero;
        [Tooltip("Max swing in degrees: x = left/right, y = up/down.")]
        [SerializeField] Vector2 maxAngle = new Vector2(8f, 6f);
        [Tooltip("Higher = follows faster. Lower = softer, floatier.")]
        [SerializeField] float smoothing = 4f;

        [Header("Phone tilt")]
        [Tooltip("How much tilt (in g) gives the full swing.")]
        [SerializeField] float tiltRange = 0.35f;
        [Tooltip("How fast the 'straight' pose follows the way the phone is held (per second).")]
        [SerializeField] float tiltRecenter = 0.3f;

        public Vector3 Focus => focus;

        Vector3 restOffset;      // camera position relative to focus, at rest
        Quaternion restRotation;
        Vector2 current;         // smoothed input, -1..1
        Vector3 tiltRest;
        bool tiltReady;

        // Adds itself to the Main Camera when a scene loads, so no setup is needed.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AddToMainCamera()
        {
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<DepthParallax>() == null)
                cam.gameObject.AddComponent<DepthParallax>();
        }

        void Start()
        {
            SetRestPose(transform.position, transform.rotation);
            if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
        }

        void OnDisable()
        {
            if (Accelerometer.current != null && Accelerometer.current.enabled)
                InputSystem.DisableDevice(Accelerometer.current);
        }

        // The same, looking at another point from now on.
        public void SetRestPose(Vector3 position, Quaternion rotation, Vector3 lookAt)
        {
            focus = lookAt;
            SetRestPose(position, rotation);
        }

        public void SetRestPose(Vector3 position, Quaternion rotation)
        {
            restOffset = position - focus;
            restRotation = rotation;
        }

        void LateUpdate()
        {
            Vector2 target = ReadInput();
            float k = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            current = Vector2.Lerp(current, target, k);

            // Yaw around world up, pitch around the camera's right axis, both around the focus.
            Quaternion yaw = Quaternion.AngleAxis(current.x * maxAngle.x, Vector3.up);
            Quaternion pitch = Quaternion.AngleAxis(-current.y * maxAngle.y, restRotation * Vector3.right);
            Quaternion swing = yaw * pitch;

            transform.position = focus + swing * restOffset;
            transform.rotation = swing * restRotation;
        }

        Vector2 ReadInput()
        {
            var accel = Accelerometer.current;
            if (accel != null && accel.enabled && Application.isMobilePlatform)
                return ReadTilt(accel.acceleration.ReadValue());

            var mouse = Mouse.current;
            if (mouse != null && Application.isFocused)
            {
                Vector2 p = mouse.position.ReadValue();
                if (Screen.width > 0 && Screen.height > 0)
                {
                    var n = new Vector2(p.x / Screen.width * 2f - 1f, p.y / Screen.height * 2f - 1f);
                    return new Vector2(Mathf.Clamp(n.x, -1f, 1f), Mathf.Clamp(n.y, -1f, 1f));
                }
            }
            return current; // no input this frame: hold the last value
        }

        Vector2 ReadTilt(Vector3 a)
        {
            // Tilt is measured against the way the phone is being held, which drifts slowly
            // so the player can hold it at any angle.
            if (!tiltReady) { tiltRest = a; tiltReady = true; }
            tiltRest = Vector3.Lerp(tiltRest, a, 1f - Mathf.Exp(-tiltRecenter * Time.unscaledDeltaTime));
            Vector3 d = a - tiltRest;
            return new Vector2(Mathf.Clamp(d.x / tiltRange, -1f, 1f), Mathf.Clamp(d.y / tiltRange, -1f, 1f));
        }
    }
}
