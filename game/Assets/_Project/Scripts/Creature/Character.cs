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
    // drawing yet make the body bigger and deeper, so every bit can be seen.
    // Each action is written once and moves the body parts marked in the drawing (see CharacterDrawing),
    // so it works for every drawing. It has as many bits as the soul; new bits fly in from the orb.
    [RequireComponent(typeof(GlyphRenderer))]
    public class Character : MonoBehaviour
    {
        const int SoundBits = 3; // little bits that fly out of the mouth when it calls

        [Tooltip("Most space it fills, in world units: width and height. On a narrow screen it uses less width.")]
        [SerializeField] Vector2 fitSize = new Vector2(7f, 4.4f);
        [Tooltip("Largest distance between pixels, so small drawings don't get huge.")]
        [SerializeField] float maxPixelStep = 0.45f;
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
        Transform cam;
        Pixel[] pixels;          // from the middle of the body outward
        Pixel[][] frames;        // the pictures of this action, or null when code moves it
        float clock;             // the time used for tails and floating
        GlyphInstance[] current; // what was drawn last
        Vector3[] morphFrom;     // where each pixel was before the last change
        float morphStart = -100f, actionStart;
        int bits, shown, legCount;
        CharacterDrawing picture;
        CharacterAction action;
        float facing = 1f;       // 1 = right, -1 = left

        // Measures of the drawing at rest.
        float growth = 1f; // how much bigger the extra bits make it
        float step, ground, hip, bodyRight, headLeft, headBottom;
        Vector3 mouth;

        public int MaxBits => form.MaxBits;

        // Where it usually is. The other screens move it from there.
        public Vector3 Home => home;
        // How far it is from home, on the plane that faces the camera: x = right, y = up.
        public Vector3 Place { get; set; }
        public bool LooksLeft { get; set; }
        // When it walks, it stays in its place instead of going to both sides.
        public bool OnTheSpot { get; set; }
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

        // Back to how it is at home.
        public void ResetPlace()
        {
            Place = Vector3.zero;
            LooksLeft = OnTheSpot = false;
            Room = 1f;
            Action = CharacterAction.Idle;
        }

        // Lights up (or goes dark, below 0) for a moment.
        public void Flash(float amount) => flash = amount;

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
            Ray ray = Camera.main.ScreenPointToRay(screenPoint);
            var plane = new Plane(transform.forward, home);
            return plane.Raycast(ray, out float far) ? Quaternion.Inverse(transform.rotation) * (ray.GetPoint(far) - home) : Vector3.zero;
        }

        public CharacterForm Form
        {
            get => form;
            set
            {
                if (value == null || value == form) return;
                form = value;
                glyphs.SetLook(form.Color, hueVariation: 0.02f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: 0.3f);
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
                actionStart = Time.time;
                ChoosePicture();
                BuildFrames();
                StartMorph();
            }
        }

        void Awake()
        {
            if (Camera.main != null) cam = Camera.main.transform;
            glyphs = GetComponent<GlyphRenderer>();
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
                float distance = Vector3.Distance(camera.transform.position, home);
                return 2f * distance * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * camera.aspect;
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

            bool changed = best != picture;
            picture = best;
            if (changed || !Mathf.Approximately(growth, Growth()))
            {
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

            if (cam != null) transform.rotation = Quaternion.Euler(0f, cam.eulerAngles.y, 0f);
            transform.position = home + transform.rotation * Place;
            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
            glyphs.Intensity = 1f + flash;

            float time = Time.time - actionStart;
            float turnTo = LooksLeft ? -1f : 1f, walkX = 0f;
            if (action == CharacterAction.Walk && !OnTheSpot)
            {
                float a = time * 2f * Mathf.PI / Mathf.Max(0.1f, walkSeconds);
                walkX = Mathf.Sin(a) * walkRange;
                turnTo = Mathf.Cos(a) >= 0f ? 1f : -1f;
            }
            facing = Mathf.MoveTowards(facing, turnTo, Time.deltaTime * 4f);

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
                p.x = p.x * facing + walkX;
                now[i].position = i < morphFrom.Length ? Vector3.Lerp(morphFrom[i], p, t) : p;
                if (source[i].part == 'o' && eyeClosed) now[i].brightness = 0.9f;
                if (asleep) now[i].brightness *= 0.6f;
            }
            current = now;
            if (bits > picture.Bits) now = WithDepth(now, source);
            if (action == CharacterAction.Call) now = WithSound(now, time);
            glyphs.SetGlyphs(flying.Count > 0 ? WithFlyingBits(now) : now);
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
                    const float takeOff = 0.25f, landing = 0.75f;
                    if (c > takeOff && c < landing)
                    {
                        float u = (c - takeOff) / (landing - takeOff);
                        if (leg) p.y = Mathf.Lerp(p.y, hip, 0.5f * Mathf.Sin(u * Mathf.PI));
                        p.y += 4f * u * (1f - u) * jumpHeight;
                    }
                    else
                    {
                        // Bends down before the jump and after it.
                        float bend = c <= takeOff ? Mathf.Sin(c / takeOff * Mathf.PI)
                            : Mathf.Sin((c - landing) / (1f - landing) * Mathf.PI) * 0.7f;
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

        // How many bits it has above what its drawing needs.
        public int ExtraBits => picture != null ? Mathf.Max(0, bits - picture.Bits) : 0;

        // The extra bits are the thickness of the body: darker bits behind the drawing, from the middle outward.
        // When a layer is full the next one starts further back. They go a bit up and to the left, because the
        // character always faces the camera and straight behind it nobody would see them.
        GlyphInstance[] WithDepth(GlyphInstance[] body, Pixel[] source)
        {
            int extra = ExtraBits, made = 0;
            var all = new GlyphInstance[body.Length + extra];
            for (int layer = 1; made < extra; layer++)
            {
                int before = made;
                for (int i = 0; i < body.Length && made < extra; i++)
                {
                    if (source[i].part == 'o') continue; // the eye stays a dark hole
                    GlyphInstance g = body[i];
                    g.position += new Vector3(-0.3f, 0.3f, 0.5f) * (step * layer);
                    g.brightness = Mathf.Clamp(g.brightness, 0.5f, 1f) * 0.32f;
                    all[made++] = g;
                }
                if (made == before) break;
            }
            body.CopyTo(all, extra); // last, so the drawing is in front
            return all;
        }

        // How much bigger the extra bits make the drawing: it grows little by little to the size of the next one.
        float Growth()
        {
            if (ExtraBits == 0) return 1f;
            CharacterDrawing next = null;
            foreach (var d in form.Drawings)
                if (d.Bits > bits && (next == null || d.Bits < next.Bits)) next = d;
            if (next == null || next.Bits <= picture.Bits) return 1f;
            float full = Mathf.Clamp(Mathf.Sqrt(Cells(next) / (float)Cells(picture)), 1f, 1.35f);
            return Mathf.Lerp(1f, full, ExtraBits / (float)(next.Bits - picture.Bits));
        }

        static int Cells(CharacterDrawing drawing)
        {
            int cols = 0;
            foreach (string row in drawing.Rows) cols = Mathf.Max(cols, row.Length);
            return Mathf.Max(1, cols * drawing.Rows.Length);
        }

        // Bits on their way from the orb to the middle of the body.
        GlyphInstance[] WithFlyingBits(GlyphInstance[] body)
        {
            flying.RemoveAll(start => Time.time - start >= flySeconds);
            var all = new GlyphInstance[body.Length + flying.Count];
            body.CopyTo(all, 0);
            Vector3 from = transform.InverseTransformPoint(orb.transform.position);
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
            growth = Growth();
            step = Mathf.Min(maxPixelStep * Mathf.Sqrt(room) * growth, fitWidth / cols, fitSize.y * room / rows.Length);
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
