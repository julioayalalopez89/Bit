using System.Collections.Generic;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.Creature
{
    public enum CharacterAction { Idle, Walk, Jump, Call, Sleep }

    // A flat character made of 0s and 1s that always faces the camera. Its form (robot, dog, ghost...) can be anything:
    // the drawings come from text files (see CharacterForm).
    // More bits = a bigger, more detailed drawing, always with a complete shape. Bits that are not enough for the next
    // drawing yet make this one grow (see DrawingGrowth), so every bit is part of the body.
    // Each action is written once and moves the body parts marked in the drawing (see CharacterDrawing),
    // so it works for every drawing. It has as many bits as the soul; new bits fly in from the orb.
    [RequireComponent(typeof(GlyphRenderer))]
    public class Character : MonoBehaviour
    {
        const int SoundBits = 3; // little bits that fly out of the mouth when it calls

        [Tooltip("Most space it fills, in world units: width and height. On a narrow screen it uses less width.")]
        [SerializeField] Vector2 fitSize = new Vector2(7f, 4.4f);
        [Tooltip("Largest distance between pixels, so small drawings don't get huge.")]
        [SerializeField] float maxPixelStep = 0.3f;
        [Tooltip("Seconds the pixels take to move into a new drawing or action.")]
        [SerializeField] float morphSeconds = 0.5f;
        [Tooltip("Seconds a new bit takes to fly from the orb.")]
        [SerializeField] float flySeconds = 0.6f;

        [Header("Life")]
        [Tooltip("How far the tip of the tail swings, in world units.")]
        [SerializeField] float wagWidth = 0.45f;
        [SerializeField] float wagSeconds = 0.6f;
        [SerializeField] float blinkEvery = 3.5f;
        [SerializeField] float blinkSeconds = 0.15f;

        [Header("Actions")]
        [Tooltip("How far it walks to each side.")]
        [SerializeField] float walkRange = 1.3f;
        [Tooltip("Seconds to walk to both sides and back.")]
        [SerializeField] float walkSeconds = 9f;
        [SerializeField] float stepSeconds = 0.8f;
        [SerializeField] float jumpHeight = 1.3f;
        [SerializeField] float jumpSeconds = 1.6f;
        [SerializeField] float barkSeconds = 1.5f;

        // One pixel at rest and what it needs to move.
        struct Pixel
        {
            public GlyphInstance glyph;
            public char mark, part;
            public float reach; // tail: 0 = where it joins the body, 1 = tip. Legs: 0 = hip, 1 = foot
        }

        CharacterForm form;
        SoulKeeper keeper;
        bool wild;               // an opponent: it does not follow the soul
        float room = 1f, flash;
        Vector3 home;
        Orb orb;
        readonly List<float> flying = new List<float>(); // when each new bit left the orb
        int soulBits = -1;       // the soul's bits last seen
        float fitWidth;
        bool hasHead;            // true = the head moves on its own; false = it is part of the body
        bool flatTail;           // the tail lies flat, so it swings up and down
        GlyphRenderer glyphs;
        Pixel[] pixels;          // from the middle of the body outward
        Pixel[][] frames;        // the pictures of this action, or null when code moves it
        float clock;             // the time used for tails and floating
        GlyphInstance[] current; // what was drawn last
        Vector3[] morphFrom;     // where each pixel was before the last change
        float morphStart = -100f, actionTime;
        int bits, shown, legCount;
        CharacterDrawing original, picture; // the drawing of the file, and the same one grown to the bits it has
        CharacterAction action;
        float facing = 1f;       // 1 = right, -1 = left

        // Measures of the drawing at rest.
        float step, ground, hip, bodyRight, headLeft, headBottom;
        Vector3 mouth;

        public int MaxBits => form.MaxBits;

        // Where it usually is. The other screens move it from there.
        public Vector3 Home => home;
        // How far it is from home on the wall: x = right, y = up.
        public Vector3 Place { get; set; }
        public bool LooksLeft { get; set; }
        // When it walks, it stays in its place instead of going to both sides.
        public bool OnTheSpot { get; set; }
        // How fast its legs go when it walks: 1 = calm.
        public float Hurry { get; set; } = 1f;
        // Width and height of the drawing now, in world units.
        public Vector2 DrawnSize { get; private set; }

        // The part of its usual space it fills: 1 = all, 0.5 = half as wide and high.
        public float Room
        {
            get => room;
            set
            {
                if (Mathf.Approximately(value, room)) return;
                room = value;
                fitWidth = FitWidth();
                Build();
                StartMorph();
                shown = Mathf.Min(bits, pixels.Length);
            }
        }

        // Distance between two bits, which is also the size of the wall's cells.
        public float Step => step;

        // Two characters in the same wall need the same size: the smaller one of both.
        public static void SameStep(Character a, Character b) => a.MaxStep = b.MaxStep = Mathf.Min(a.step, b.step);

        float maxStep = float.MaxValue;
        float MaxStep
        {
            set
            {
                maxStep = value;
                Build();
                StartMorph();
                shown = Mathf.Min(bits, pixels.Length);
            }
        }

        // Back to how it is at home.
        public void ResetPlace()
        {
            Place = Vector3.zero;
            LooksLeft = OnTheSpot = false;
            spinTurns = 0f;
            maxStep = float.MaxValue;
            room = 0f; // so it is always built again
            Room = 1f;
            Action = CharacterAction.Idle;
        }

        // Turns around itself this many times (half turns count too: it ends looking the other way). A dizzy one sways after it.
        // Returns the seconds it takes.
        public float Spin(float turns, bool dizzy)
        {
            Action = CharacterAction.Idle;
            spinStart = Time.time;
            spinTurns = turns;
            spinDizzy = dizzy;
            return turns * TurnSeconds + (dizzy ? DizzySeconds : 0f);
        }

        // One jump, this many times as high as usual. It turns over in the air this many times. Returns the seconds it takes.
        public float Leap(float power, float turns)
        {
            Action = CharacterAction.Jump;
            actionTime = 0f;
            leapPower = power;
            leapTurns = turns;
            return jumpSeconds;
        }

        float leapPower = 1f, leapTurns;

        const float TakeOff = 0.25f, Landing = 0.75f; // parts of a jump

        // How high the middle of the body is now and how far it has turned over (0..1), if it is in the air.
        float InTheAir(float time, out float part)
        {
            float c = Mathf.Repeat(time / Mathf.Max(0.1f, jumpSeconds), 1f);
            part = Mathf.Clamp01((c - TakeOff) / (Landing - TakeOff));
            return 4f * part * (1f - part) * jumpHeight;
        }

        const float TurnSeconds = 0.8f, DizzySeconds = 0.8f;
        float spinStart, spinTurns; // 0 turns = it does not spin
        bool spinDizzy;

        // side: 1 = as it was, 0 = seen from its narrow side, -1 = the other way around. lean: in degrees.
        void SpinNow(out float side, out float lean)
        {
            side = 1f;
            lean = 0f;
            if (spinTurns <= 0f) return;
            float turning = spinTurns * TurnSeconds, age = Time.time - spinStart;
            side = Mathf.Cos(2f * Mathf.PI * spinTurns * Mathf.SmoothStep(0f, 1f, age / turning));
            float after = (age - turning) / DizzySeconds;
            if (after < 0f) return;
            if (spinDizzy && after < 1f)
            {
                lean = 16f * Mathf.Sin(after * 3f * Mathf.PI);
                return;
            }
            if (side < 0f)
            {
                LooksLeft = !LooksLeft;
                facing = -facing;
                side = 1f;
            }
            spinTurns = 0f;
        }

        // Lights up (or goes dark, below 0) for a moment.
        public void Flash(float amount) => flash = amount;

        // Breaks into bits that fly away, fall and go dark. Only the one in the middle stays. 0 seconds = whole again.
        public void Break(float seconds)
        {
            breakSeconds = seconds;
            breakStart = Time.time;
            if (seconds > 0f) waveStart = Time.time; // the rain feels it
        }

        float breakSeconds, breakStart;

        GlyphInstance[] Broken(GlyphInstance[] body)
        {
            float t = Mathf.Clamp01((Time.time - breakStart) / breakSeconds);
            var all = (GlyphInstance[])body.Clone();
            if (all.Length > 0) all[0].brightness = Mathf.Max(all[0].brightness, 1.5f * t); // the one that stays
            for (int i = 1; i < all.Length; i++)
            {
                // Different for every bit, but always the same.
                float a = Mathf.Repeat(i * 0.618034f, 1f), b = Mathf.Repeat(i * 0.754878f, 1f);
                float u = Mathf.Clamp01((t - a * 0.3f) / 0.7f); // they do not all leave together
                Vector3 p = all[i].position;
                Vector3 away = p.sqrMagnitude > 0.0001f ? p.normalized : Vector3.up;
                p += away * ((0.5f + 2f * b) * u * (2f - u));
                p.y -= 3f * u * u;
                all[i].position = p;
                all[i].brightness *= 1f - u * u;
            }
            return all;
        }

        // An opponent: another character that is not the player's.
        public static Character CreateWild(CharacterForm form, int bits, Vector3 home)
        {
            var made = new GameObject("Wild " + form.Name, typeof(Character)).GetComponent<Character>();
            made.wild = true;
            made.transform.position = made.home = home;
            made.fitWidth = made.FitWidth();
            made.Form = form;
            made.Bits = bits;
            return made;
        }

        // The place under a point of the screen (pixels, y up).
        public Vector3 ScreenToPlace(Vector2 screenPoint)
        {
            if (Camera.main == null) return Vector3.zero;
            return WallSphere.Hit(Camera.main.ScreenPointToRay(screenPoint)) - home;
        }

        // On the Windows desktop every character is green, like the digits of its world. Its own color does not change.
        static readonly Color DesktopColor = new Color(0.1f, 0.95f, 0.35f);
        public Color ShownColor => DesktopWindow.On ? DesktopColor : form.Color;

        public CharacterForm Form
        {
            get => form;
            set
            {
                if (value == null || value == form) return;
                form = value;
                glyphs.SetLook(ShownColor, hueVariation: 0.02f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: DataField.FlipRate);
                if (bits > 0) Bits = bits;
            }
        }

        // How many bits it has. Below the smallest drawing, that one is drawn incomplete.
        public int Bits
        {
            get => bits;
            set
            {
                bits = Mathf.Clamp(value, 1, MaxBits);
                ChoosePicture();
            }
        }

        public CharacterAction Action
        {
            get => action;
            set
            {
                if (value == action) return;
                action = value;
                actionTime = 0f;
                leapPower = 1f;
                leapTurns = 0f;
                ChoosePicture();
                BuildFrames();
                StartMorph();
            }
        }

        void Awake()
        {
            glyphs = GetComponent<GlyphRenderer>();
            glyphs.OnSphere = true;
            fitWidth = FitWidth();
            Form = CharacterForm.Find("Robot"); // until the player has chosen
            if (form == null) { Debug.LogError("[Character] No forms in Resources/Characters."); enabled = false; }
        }

        void Start()
        {
            if (wild) return;
            home = transform.position;
            keeper = SoulKeeper.Instance;
            orb = FindAnyObjectByType<Orb>();
            if (keeper != null && keeper.Soul != null && !string.IsNullOrEmpty(keeper.Soul.Form))
                Form = CharacterForm.Find(keeper.Soul.Form);
            FollowSoul();
        }

        // Shows the soul's real bits again.
        public void ShowSoul() => soulBits = -1;

        // Only reacts when the soul changes, so the test bar can show other sizes meanwhile.
        void FollowSoul()
        {
            if (wild) return;
            int now = keeper != null && keeper.Soul != null ? keeper.Soul.Bits : 1;
            if (now == soulBits) return;
            if (soulBits >= 0 && now > soulBits && orb != null) flying.Add(Time.time);
            soulBits = now;
            Bits = now;
        }

        // The width it can use, so it is not cut off on a phone held upright.
        float FitWidth() => Mathf.Clamp(VisibleWidth * 0.8f, 1f, fitSize.x) * room;

        // How much of the world the screen shows from side to side, where the character is.
        public float VisibleWidth
        {
            get
            {
                var camera = Camera.main;
                if (camera == null) return fitSize.x;
                if (camera.orthographic) return 2f * camera.orthographicSize * camera.aspect;
                return 2f * WallSphere.Radius * Mathf.Atan(Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera.aspect);
            }
        }

        void ChoosePicture()
        {
            CharacterDrawing best = form.Drawings[0];
            foreach (var p in form.Drawings)
                if (p.Bits <= bits) best = p;

            // Sitting or playing drawings stand up first.
            bool needsLegs = action == CharacterAction.Walk || action == CharacterAction.Jump || action == CharacterAction.Sleep;
            if (needsLegs && best.Standing != null)
                foreach (var p in form.Drawings)
                    if (p.Name == best.Standing) { best = p; break; }

            if (best != original || picture == null || picture.Bits != Mathf.Max(bits, best.Bits))
            {
                original = best;
                picture = DrawingGrowth.Grow(best, bits);
                Build();
                StartMorph();
            }
            shown = Mathf.Min(bits, pixels.Length);
        }

        // Pixels start where they are now; extra ones come out of the middle.
        void StartMorph()
        {
            bool first = current == null;
            var from = new Vector3[pixels.Length];
            for (int i = 0; i < from.Length; i++)
                from[i] = first ? pixels[i].glyph.position : i < current.Length ? current[i].position : Vector3.zero;
            morphFrom = from;
            morphStart = Time.time;
        }

        void LateUpdate()
        {
            FollowSoul();
            float width = FitWidth();
            if (Mathf.Abs(width - fitWidth) > 0.3f) // the phone was turned or the window resized
            {
                fitWidth = width;
                Build();
                StartMorph();
            }

            transform.position = home + transform.rotation * Place;
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
            glyphs.Intensity = 1.25f + flash; // clearly brighter than the wall

            actionTime += Time.deltaTime * (action == CharacterAction.Walk ? Hurry : 1f);
            float time = actionTime;
            float turnTo = LooksLeft ? -1f : 1f, walkX = 0f;
            if (action == CharacterAction.Walk && !OnTheSpot)
            {
                float a = time * 2f * Mathf.PI / Mathf.Max(0.1f, walkSeconds);
                walkX = Mathf.Sin(a) * walkRange;
                turnTo = Mathf.Cos(a) >= 0f ? 1f : -1f;
            }
            facing = Mathf.MoveTowards(facing, turnTo, Time.deltaTime * 4f);

            SpinNow(out float side, out float lean);
            Quaternion leaning = Quaternion.Euler(0f, 0f, lean);
            Vector3 pivot = new Vector3(0f, ground, 0f);
            float higher = 0f; // than a usual jump
            if (action == CharacterAction.Jump)
            {
                float air = InTheAir(time, out float part);
                higher = air * (leapPower - 1f);
                if (leapTurns > 0f && part > 0f && part < 1f)
                {
                    lean = -360f * leapTurns * Mathf.SmoothStep(0f, 1f, part) * Mathf.Sign(facing);
                    leaning = Quaternion.Euler(0f, 0f, lean);
                    pivot = new Vector3(0f, air + higher, 0f);
                }
            }

            float t = Mathf.SmoothStep(0f, 1f, (Time.time - morphStart) / Mathf.Max(0.01f, morphSeconds));
            bool asleep = action == CharacterAction.Sleep;
            bool eyeClosed = asleep || Mathf.Repeat(Time.time, blinkEvery) < blinkSeconds;

            clock = Time.time;
            Pixel[] source = pixels;
            int count = shown;
            if (frames != null)
            {
                source = frames[(int)(Mathf.Repeat(time / CycleSeconds(action), 1f) * frames.Length) % frames.Length];
                count = bits < picture.Bits ? Mathf.Min(bits, source.Length) : source.Length;
            }

            var now = new GlyphInstance[count];
            for (int i = 0; i < count; i++)
            {
                now[i] = source[i].glyph;
                Vector3 p = frames != null ? now[i].position : Pose(source[i], time);
                p.x = p.x * facing * side + walkX;
                p.y += higher;
                if (lean != 0f) p = pivot + leaning * (p - pivot);
                now[i].position = i < morphFrom.Length ? Vector3.Lerp(morphFrom[i], p, t) : p;
                if (source[i].part == 'o' && eyeClosed) now[i].brightness = 0.9f;
                if (asleep) now[i].brightness *= 0.6f;
            }
            current = now;
            if (breakSeconds > 0f) now = Broken(now);
            now = IntoTheWall(now);
            if (!wild) TouchTheRain(time);
            if (action == CharacterAction.Call) now = WithSound(now, time);
            glyphs.SetGlyphs(flying.Count > 0 ? WithFlyingBits(now) : now);
        }

        // The character is made of the wall behind it: every bit goes to the nearest cell of the wall and shows the digit
        // that is there, so it looks like the wall lights up. Two bits never share a cell if there is a free one near.
        GlyphInstance[] IntoTheWall(GlyphInstance[] body)
        {
            var all = (GlyphInstance[])body.Clone();
            taken.Clear();
            Vector3 origin = transform.position;
            int columns = WallSphere.Columns(step);
            for (int i = 0; i < all.Length; i++)
            {
                float x = (origin.x + all[i].position.x) / step, y = (origin.y + all[i].position.y) / step;
                int c = Mathf.RoundToInt(x), r = Mathf.RoundToInt(y);
                if (taken.Contains(new Vector2Int(c, r)))
                {
                    int nearC = c, nearR = r;
                    float best = float.MaxValue;
                    for (int dr = -2; dr <= 2; dr++)
                        for (int dc = -2; dc <= 2; dc++)
                        {
                            float far = (c + dc - x) * (c + dc - x) + (r + dr - y) * (r + dr - y);
                            if (far >= best || taken.Contains(new Vector2Int(c + dc, r + dr))) continue;
                            best = far;
                            nearC = c + dc;
                            nearR = r + dr;
                        }
                    c = nearC;
                    r = nearR;
                }
                taken.Add(new Vector2Int(c, r));
                c = WallSphere.WrapColumn(c, columns); // it can walk all around
                all[i].position = new Vector3(c * step - origin.x, r * step - origin.y, 0f);
                all[i].glyph = DataField.DigitAt(c, r);
                all[i].phase = DataField.PhaseAt(c, r);
                all[i].flicker = DataField.SpeedAt(c);
                // The light of the wall also goes through it. On the Windows desktop there is no wall: 4 = the light is gone.
                all[i].fall = DesktopWindow.On ? 4f : 3f + DataField.LightAt(c, r, step);
            }
            return all;
        }

        readonly HashSet<Vector2Int> taken = new HashSet<Vector2Int>();

        static readonly int CenterId = Shader.PropertyToID("_BitCenter"), TintId = Shader.PropertyToID("_BitTint");
        float waveStart = -100f;
        int waves;

        // Tells the rain where the character is and its color. It sends a wave when it lands from a jump and on each call.
        void TouchTheRain(float time)
        {
            float cycle = action == CharacterAction.Jump ? Mathf.Max(0.1f, jumpSeconds) : action == CharacterAction.Call ? Mathf.Max(0.8f, barkSeconds) : 0f;
            float moment = action == CharacterAction.Jump ? 0.75f : 0.1f;
            int now = cycle > 0f ? Mathf.FloorToInt(time / cycle + 1f - moment) : 0;
            if (now > waves) waveStart = Time.time;
            waves = now;

            Vector3 center = WallSphere.Bend(transform.position);
            Shader.SetGlobalVector(CenterId, new Vector4(center.x, center.y, center.z, Time.time - waveStart));
            Color c = ShownColor.linear;
            Shader.SetGlobalVector(TintId, new Vector4(c.r, c.g, c.b, 1f));
        }

        void OnDestroy()
        {
            if (!wild) Shader.SetGlobalVector(TintId, Vector4.zero);
        }

        // Where a pixel is at this moment of the action, looking right and standing in the middle.
        Vector3 Pose(Pixel pixel, float time)
        {
            Vector3 p = pixel.glyph.position;
            char part = pixel.part;
            bool leg = part >= '1' && part <= '4';
            bool head = hasHead && (part == 'h' || part == '+' || part == 'o' || part == 'n' || part == 'j');
            float legLength = hip - ground;

            bool walks = form.Moves == CharacterMoves.Walk;
            if (part == 't' && action != CharacterAction.Sleep)
            {
                // Water animals swing the tail slower; tentacles bend like a wave from top to tip.
                float a = clock * 2f * Mathf.PI / Mathf.Max(0.05f, walks ? wagSeconds : wagSeconds * 2.5f);
                if (form.Moves == CharacterMoves.Drift) a -= pixel.reach * 2.5f - p.x;
                float swing = Mathf.Sin(a) * wagWidth * pixel.reach;
                if (flatTail) p.y += swing;
                else p.x += swing;
            }
            if (!walks)
            {
                // Floating: the whole body goes up and down, and fish also wave from head to tail.
                float t = clock * 1.6f;
                p.y += Mathf.Sin(t) * 0.12f;
                if (form.Moves == CharacterMoves.Swim && action != CharacterAction.Sleep)
                    p.y += Mathf.Sin(t * 2f + p.x) * (action == CharacterAction.Walk ? 0.14f : 0.05f);
            }

            switch (action)
            {
                case CharacterAction.Walk:
                {
                    float a = time * 2f * Mathf.PI / Mathf.Max(0.05f, stepSeconds);
                    if (leg)
                    {
                        // Legs across from each other move together: 1 with 4, 2 with 3.
                        int n = part - '1';
                        bool other = legCount > 2 ? n == 1 || n == 2 : n == 1;
                        if (other) a += Mathf.PI;
                        p.x += Mathf.Sin(a) * pixel.reach * Mathf.Min(legLength * 0.6f, 0.45f);
                        p.y += Mathf.Max(0f, Mathf.Cos(a)) * pixel.reach * Mathf.Min(legLength * 0.35f, 0.3f);
                    }
                    else if (walks)
                    {
                        p.y += Mathf.Abs(Mathf.Sin(a)) * 0.07f;
                        if (head) p.y += Mathf.Sin(a * 2f) * 0.05f;
                    }
                    break;
                }
                case CharacterAction.Jump:
                {
                    float c = Mathf.Repeat(time / Mathf.Max(0.1f, jumpSeconds), 1f);
                    if (c > TakeOff && c < Landing)
                    {
                        float u = (c - TakeOff) / (Landing - TakeOff);
                        if (leg) p.y = Mathf.Lerp(p.y, hip, 0.5f * Mathf.Sin(u * Mathf.PI));
                        p.y += 4f * u * (1f - u) * jumpHeight;
                    }
                    else
                    {
                        // Bends down before the jump and after it.
                        float bend = c <= TakeOff ? Mathf.Sin(c / TakeOff * Mathf.PI)
                            : Mathf.Sin((c - Landing) / (1f - Landing) * Mathf.PI) * 0.7f;
                        p.y = ground + (p.y - ground) * (1f - 0.22f * bend);
                    }
                    break;
                }
                case CharacterAction.Call:
                {
                    float open = CallOpen(time);
                    if (head) p += new Vector3(0.12f, 0.14f, 0f) * open;
                    if (part == 'j') p.y -= open * step * 1.4f;
                    else if (!leg && !head) p.x -= open * 0.05f;
                    break;
                }
                case CharacterAction.Sleep:
                {
                    // Lies down: legs fold, the body rests on the ground and the head lies in front of it.
                    float drop = legLength * 0.8f;
                    float headForward = hasHead ? Mathf.Max(0f, bodyRight + step - headLeft) : 0f;
                    if (leg) p.y = hip + (p.y - hip) * 0.2f;
                    p.y -= drop;
                    if (head)
                    {
                        p.x += headForward;
                        p.y -= Mathf.Max(0f, headBottom - drop - (ground + step * 0.2f));
                    }
                    else p.y = ground + (p.y - ground) * (1f + 0.06f * Mathf.Sin(time * 1.8f)); // breathing
                    // A long tail or trunk lies along the ground instead of hanging below it.
                    if (walks && p.y < ground)
                    {
                        p.x += Mathf.Sign(p.x) * (ground - p.y);
                        p.y = ground;
                    }
                    p.x -= headForward * 0.5f;
                    break;
                }
            }
            return p;
        }

        // Two calls, then a pause. 0 = mouth closed, 1 = open.
        float CallOpen(float time)
        {
            float c = Mathf.Repeat(time, Mathf.Max(0.8f, barkSeconds));
            return Pulse(c, 0.1f) + Pulse(c, 0.45f);
        }

        static float Pulse(float c, float start)
        {
            float u = (c - start) / 0.25f;
            return u <= 0f || u >= 1f ? 0f : Mathf.Sin(u * Mathf.PI);
        }

        GlyphInstance[] WithSound(GlyphInstance[] body, float time)
        {
            var all = new GlyphInstance[body.Length + SoundBits];
            body.CopyTo(all, 0);
            float u = (Mathf.Repeat(time, Mathf.Max(0.8f, barkSeconds)) - 0.15f) / 0.75f;
            for (int i = 0; i < SoundBits; i++)
            {
                Vector3 way = Quaternion.Euler(0f, 0f, (i - 1) * 28f) * Vector3.right;
                Vector3 p = mouth + way * (0.3f + 1.1f * Mathf.Clamp01(u));
                p.x *= facing;
                all[body.Length + i] = new GlyphInstance
                {
                    position = p,
                    size = 0.26f,
                    glyph = i % 2,
                    brightness = u > 0f && u < 1f ? 1.2f * (1f - u) : 0f,
                    phase = 0.3f * i,
                };
            }
            return all;
        }

        // Bits on their way from the orb to the middle of the body.
        GlyphInstance[] WithFlyingBits(GlyphInstance[] body)
        {
            flying.RemoveAll(start => Time.time - start >= flySeconds);
            var all = new GlyphInstance[body.Length + flying.Count];
            body.CopyTo(all, 0);
            Vector3 from = transform.InverseTransformPoint(orb.transform.position);
            from.x = WallSphere.Wrap(from.x); // the short way
            for (int i = 0; i < flying.Count; i++)
            {
                float u = (Time.time - flying[i]) / flySeconds;
                all[body.Length + i] = new GlyphInstance
                {
                    position = Vector3.Lerp(from, Vector3.zero, Mathf.SmoothStep(0f, 1f, u)),
                    size = 0.35f,
                    glyph = 1f,
                    brightness = 2f,
                };
            }
            return all;
        }

        void Build()
        {
            string[] rows = picture.Rows;
            bool sideView = false; // it has a head drawn in front of the body
            int cols = 0;
            foreach (string row in rows) cols = Mathf.Max(cols, row.Length);
            step = Mathf.Min(maxPixelStep * Mathf.Sqrt(room), fitWidth / cols, fitSize.y * room / rows.Length);
            step = Mathf.Min(step, maxStep);
            // Only some sizes, so the wall is not built again for every small change.
            step = maxPixelStep * Mathf.Pow(0.93f, Mathf.Ceil(Mathf.Log(step / maxPixelStep, 0.93f) - 0.001f));
            DrawnSize = new Vector2(cols, rows.Length) * step;

            int legTop = int.MaxValue;
            legCount = 0;
            for (int r = 0; r < rows.Length; r++)
            {
                foreach (char mark in rows[r])
                {
                    if (CharacterDrawing.IsEmpty(mark)) continue;
                    char p = PartOf(mark);
                    if (p == 'h') sideView = true;
                    if (p < '1' || p > '4') continue;
                    legTop = Mathf.Min(legTop, r);
                    legCount = Mathf.Max(legCount, p - '0');
                }
            }

            hasHead = sideView && form.Moves == CharacterMoves.Walk;

            float Y(float row) => ((rows.Length - 1) * 0.5f - row) * step;
            ground = Y(rows.Length - 1);
            hip = legCount > 0 ? Y(legTop - 1) : ground;
            bodyRight = float.MinValue;
            headLeft = headBottom = float.MaxValue;
            mouth = new Vector3(float.MinValue, 0f, 0f);

            var rng = new System.Random(7); // same seed = the same 0s and 1s every time
            var list = new List<Pixel>();
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                {
                    char mark = rows[r][c];
                    if (CharacterDrawing.IsEmpty(mark)) continue;
                    char part = PartOf(mark);

                    var position = new Vector3((c - (cols - 1) * 0.5f) * step, Y(r), 0f);
                    float reach = 0f;
                    if (part >= '1' && part <= '4') reach = (r - legTop + 1f) / (rows.Length - legTop);
                    else if (part == '#' || part == 't' || !sideView) bodyRight = Mathf.Max(bodyRight, position.x);
                    else
                    {
                        headLeft = Mathf.Min(headLeft, position.x);
                        headBottom = Mathf.Min(headBottom, position.y);
                        if (position.x >= mouth.x) mouth = position; // the lowest of the pixels furthest in front
                    }

                    list.Add(new Pixel
                    {
                        mark = mark,
                        part = part,
                        reach = reach,
                        glyph = new GlyphInstance
                        {
                            position = position,
                            size = step * 1.15f,
                            glyph = rng.Next(2),
                            brightness = Brightness(mark),
                            phase = (float)rng.NextDouble(),
                            flicker = (float)rng.NextDouble(),
                        },
                    });
                }
            }

            SetTailReach(list);
            if (!sideView)
            {
                headLeft = bodyRight;
                headBottom = ground;
                mouth = Vector3.zero;
            }

            list.Sort(FromTheMiddle);
            pixels = list.ToArray();
            BuildFrames();
        }

        // From the middle outward, so an incomplete character grows like Bit does.
        static int FromTheMiddle(Pixel a, Pixel b)
        {
            Vector3 p = a.glyph.position, q = b.glyph.position;
            int order = p.sqrMagnitude.CompareTo(q.sqrMagnitude);
            if (order == 0) order = p.y.CompareTo(q.y);
            return order != 0 ? order : p.x.CompareTo(q.x);
        }

        void BuildFrames()
        {
            frames = null;
            if (picture == null || !picture.Pictures.TryGetValue(action, out var pictures) || pictures.Count == 0) return;
            frames = new Pixel[pictures.Count][];
            for (int i = 0; i < frames.Length; i++) frames[i] = BuildFrame(pictures[i]);
        }

        Pixel[] BuildFrame(string[] rows)
        {
            int cols = 0;
            foreach (string row in rows) cols = Mathf.Max(cols, row.Length);
            var list = new List<Pixel>();
            for (int r = 0; r < rows.Length; r++)
            {
                for (int c = 0; c < rows[r].Length; c++)
                {
                    char mark = rows[r][c];
                    if (CharacterDrawing.IsEmpty(mark)) continue;
                    int seed = (r * 73856093 ^ c * 19349663) & 0xFFFF; // the same place always looks the same
                    list.Add(new Pixel
                    {
                        mark = mark,
                        part = PartOf(mark),
                        glyph = new GlyphInstance
                        {
                            position = new Vector3((c - (cols - 1) * 0.5f) * step, ((rows.Length - 1) * 0.5f - r) * step, 0f),
                            size = step * 1.15f,
                            glyph = (seed >> 3) & 1,
                            brightness = Brightness(mark),
                            phase = seed % 997 / 997f,
                            flicker = seed % 991 / 991f,
                        },
                    });
                }
            }
            list.Sort(FromTheMiddle);
            return list.ToArray();
        }

        // Seconds for one round of an action. Its pictures are spread over it.
        float CycleSeconds(CharacterAction which)
        {
            switch (which)
            {
                case CharacterAction.Walk: return Mathf.Max(0.05f, stepSeconds);
                case CharacterAction.Jump: return Mathf.Max(0.1f, jumpSeconds);
                case CharacterAction.Call: return Mathf.Max(0.8f, barkSeconds);
                case CharacterAction.Sleep: return 2f * Mathf.PI / 1.8f;
                default: return Mathf.Max(0.05f, form.Moves == CharacterMoves.Walk ? wagSeconds : wagSeconds * 2.5f);
            }
        }

        // Turns the movement made by code into pictures, so they can be changed by hand in the drawing editor.
        // Every picture keeps all the bits: one that lands on another moves to the nearest free cell.
        public static List<string[]> MakePictures(CharacterForm form, CharacterDrawing drawing, CharacterAction action, int count)
        {
            var temporary = new GameObject("MakePictures") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var c = temporary.AddComponent<Character>();
                c.wild = true;
                c.form = form;
                c.picture = drawing;
                c.action = action;
                c.fitWidth = c.fitSize.x;
                c.Build();

                int rows = drawing.Rows.Length, cols = 0;
                foreach (string row in drawing.Rows) cols = Mathf.Max(cols, row.Length);
                float cycle = c.CycleSeconds(action), wag = c.CycleSeconds(CharacterAction.Idle);
                float wags = Mathf.Max(1f, Mathf.Round(cycle / wag)); // whole swings, so the last picture leads to the first

                var cells = new Vector2[count][];
                int addX = 0, addY = 0; // extra cells, the same on both sides so the middle stays in place
                for (int f = 0; f < count; f++)
                {
                    c.clock = wag * wags * f / count;
                    cells[f] = new Vector2[c.pixels.Length];
                    for (int i = 0; i < c.pixels.Length; i++)
                    {
                        Vector3 p = c.Pose(c.pixels[i], cycle * f / count) / c.step;
                        Vector2 cell = cells[f][i] = new Vector2(p.x + (cols - 1) * 0.5f, (rows - 1) * 0.5f - p.y);
                        addX = Mathf.Max(addX, Mathf.CeilToInt(Mathf.Max(-cell.x, cell.x - (cols - 1)) - 0.5f));
                        addY = Mathf.Max(addY, Mathf.CeilToInt(Mathf.Max(-cell.y, cell.y - (rows - 1)) - 0.5f));
                    }
                }

                var pictures = new List<string[]>();
                bool full = false;
                for (int f = 0; f < count; f++)
                {
                    if (full)
                    {
                        // No free cell for a bit: start again with more space.
                        full = false;
                        pictures.Clear();
                        addX++;
                        addY++;
                        f = 0;
                    }
                    var grid = new char[rows + addY * 2][];
                    for (int r = 0; r < grid.Length; r++) grid[r] = new string('.', cols + addX * 2).ToCharArray();
                    for (int i = 0; i < c.pixels.Length; i++)
                    {
                        Vector2 exact = cells[f][i] + new Vector2(addX, addY);
                        int bestR = -1, bestC = -1;
                        float best = float.MaxValue;
                        for (int reach = 0; reach < Mathf.Max(grid.Length, grid[0].Length) && bestR < 0; reach = reach * 2 + 1)
                            for (int r = Mathf.Max(0, Mathf.RoundToInt(exact.y) - reach); r <= Mathf.Min(grid.Length - 1, Mathf.RoundToInt(exact.y) + reach); r++)
                                for (int k = Mathf.Max(0, Mathf.RoundToInt(exact.x) - reach); k <= Mathf.Min(grid[0].Length - 1, Mathf.RoundToInt(exact.x) + reach); k++)
                                {
                                    float far = (new Vector2(k, r) - exact).sqrMagnitude;
                                    if (grid[r][k] != '.' || far >= best) continue;
                                    best = far;
                                    bestR = r;
                                    bestC = k;
                                }
                        if (bestR >= 0) grid[bestR][bestC] = c.pixels[i].mark;
                        else full = true;
                    }
                    pictures.Add(System.Array.ConvertAll(grid, row => new string(row)));
                    if (full && f == count - 1) f--; // so the last picture is made again too
                }
                return pictures;
            }
            finally { DestroyImmediate(temporary); }
        }

        // Some marks are only a darker or brighter version of a part.
        static char PartOf(char mark)
        {
            if (mark == 'd' || mark == 'b') return '#';
            return mark >= '5' && mark <= '8' ? (char)(mark - 4) : mark;
        }

        static float Brightness(char mark)
        {
            switch (mark)
            {
                case 'o': return 0f;
                case 'n': return 1.8f;
                case 'b': return 1.5f;
                case '+': case 'd': case '5': case '6': case '7': case '8': return 0.35f;
                default: return 0.9f;
            }
        }

        // A tail or tentacle swings more the further it is from the body, whatever way it points.
        void SetTailReach(List<Pixel> list)
        {
            float far = 0f, left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].part != 't') continue;
                Pixel tail = list[i];
                Vector3 p = tail.glyph.position;
                float near = float.MaxValue;
                foreach (var other in list)
                    if (other.part != 't') near = Mathf.Min(near, (other.glyph.position - p).sqrMagnitude);
                tail.reach = near < float.MaxValue ? Mathf.Sqrt(near) : 0f;
                list[i] = tail;
                far = Mathf.Max(far, tail.reach);
                left = Mathf.Min(left, p.x);
                right = Mathf.Max(right, p.x);
                low = Mathf.Min(low, p.y);
                high = Mathf.Max(high, p.y);
            }
            if (far <= 0f) return;

            flatTail = form.Moves == CharacterMoves.Swim ||
                       form.Moves == CharacterMoves.Walk && right - left > 2f * (high - low);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].part != 't') continue;
                Pixel tail = list[i];
                tail.reach /= far;
                list[i] = tail;
            }
        }
    }
}
