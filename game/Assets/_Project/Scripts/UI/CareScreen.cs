using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // Home: shows the character and its bits, with buttons to feed it, play, fight and edit its drawing.
    // Its energy and mood are never shown: the player has to read them in what it does (see CareFeelings).
    // Only the test bar shows the numbers.
    // How it plays with the light and learns tricks: CareLight.cs.
    public partial class CareScreen : MonoBehaviour
    {
        static readonly Color EnergyColor = new Color(0.3f, 0.85f, 0.45f);
        static readonly Color MoodColor = new Color(1f, 0.45f, 0.7f);
        static readonly Color LostColor = new Color(1f, 0.35f, 0.3f);

        static CareScreen instance;

        Character character;
        Speech speech;
        float actUntil, refusesUntil;
        readonly System.Random rng = new System.Random();

        // Where it is on the wall. It is smaller than on other screens, so it has space to walk.
        const float HomeRoom = 0.7f, WalkSpeed = 1.1f, Lowest = -2.6f, Highest = 3.2f;
        static readonly Vector2 NearOrb = new Vector2(0.4f, 2f); // a little below it
        Vector2 spot, target;
        float heading = 1f;    // it usually keeps walking the same way
        bool elsewhere = true; // it was playing, fighting or being chosen, so it starts again in front of the player

        // The last change in bits, shown big when it happens or when the player comes back home.
        const float ChangeSeconds = 2.2f;
        int seenBits = -1, change;
        float changeStart = -100f;

        static float ButtonsTop => GameUi.Bottom - GameUi.Unit * 1.5f;
        static Rect FeedButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 0, 4);
        static Rect PlayButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 1, 4);
        static Rect FightButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 2, 4);
        static Rect EditButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 3, 4);

        static Rect SmallButton(int i) => GameUi.Cell(ButtonsTop - GameUi.Unit * 2f, GameUi.Unit * 0.9f, i, DesktopWindow.CanOpen ? 4 : 3);
        static Rect DesktopButton => SmallButton(3); // only in the built Windows game
        static Rect MapButton => SmallButton(1);
        static Rect CenterButton => SmallButton(2);

        static Rect LightButton => SmallButton(0);

        // True if a press here (screen pixels, y up) belongs to the buttons, not to the camera or the orb.
        public static bool Covers(Vector2 p)
        {
            p.y = Screen.height - p.y;
            return GameScreen.Current == Screens.Home && (p.y >= ButtonsTop || CenterButton.Contains(p) || LightButton.Contains(p) || MapButton.Contains(p) || DesktopWindow.CanOpen && DesktopButton.Contains(p));
        }

        void Awake()
        {
            instance = this;
            speech = Speech.Create(transform);
        }

        // The orb feeds the character too. Returns false if it did not eat.
        public static bool FeedFromOrb() => instance != null && GameScreen.Is(Screens.Home) && instance.Feed();

        bool Feed()
        {
            var keeper = SoulKeeper.Instance;
            if (keeper == null || keeper.Soul == null) return false;
            if (!keeper.Feed(out int bits)) { Refuse("I won't eat"); return false; }
            Do(Act.Jump, 1.6f);
            busyUntil = Time.time + 1.6f;
            Say(bits > 0 ? "Yum!  +1 bit" : "Yum!  No more bits offline");
            return true;
        }

        float Between(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        // Where it walks now. It can go all around the world; how it feels decides (see CareFeelings.NextGoal).
        Vector2 NextPlace()
        {
            if (rng.NextDouble() < 0.25) heading = -heading;
            float far = Between(2f, 7f);
            float x = spot.x + heading * far, y = spot.y + far * Between(-0.4f, 0.4f);
            switch (CareFeelings.NextGoal(SoulKeeper.Instance.Soul, rng))
            {
                case Goal.Orb: Toward(NearOrb, ref x, ref y); break;
                case Goal.Player: Toward(OrbitCamera.LooksAt + new Vector2(Between(-1f, 1f), Between(-1f, 1f)), ref x, ref y); break;
                case Goal.Away:
                    float side = WallSphere.Wrap(spot.x - OrbitCamera.LooksAt.x);
                    heading = side >= 0f ? 1f : -1f;
                    x = spot.x + heading * Between(7f, 12f);
                    break;
            }
            return new Vector2(x, Mathf.Clamp(y, Lowest, Highest));
        }

        // The short way there, or a part of it if it is far. Already there: it keeps exploring.
        void Toward(Vector2 place, ref float x, ref float y)
        {
            Vector2 way = new Vector2(WallSphere.Wrap(place.x - spot.x), place.y - spot.y);
            if (way.magnitude < 1.5f) return;
            way = Vector2.ClampMagnitude(way, 12f);
            heading = way.x >= 0f ? 1f : -1f;
            x = spot.x + way.x;
            y = spot.y + way.y;
        }

        void Roam()
        {
            character.Room = HomeRoom;
            character.OnTheSpot = true;
            if (elsewhere)
            {
                elsewhere = false;
                spot = target = new Vector2(rng.Next(2) == 0 ? -0.8f : 0.8f, -0.6f);
            }
            if (character.Action == CharacterAction.Walk && !BitTestBar.Active)
            {
                spot = Vector2.MoveTowards(spot, target, walkSpeed * Time.deltaTime);
                if (Mathf.Abs(target.x - spot.x) > 0.05f) character.LooksLeft = target.x < spot.x;
                if (spot == target) actUntil = 0f; // it has arrived
                float round = WallSphere.Wrap(spot.x) - spot.x; // it has walked past the back of the world
                spot.x += round;
                target.x += round;
            }
            character.Place = spot;
        }

        // It turns its back for a moment. It never says why.
        void Refuse(string text)
        {
            Do(Act.TurnAway, 2.5f);
            busyUntil = Time.time + 2.5f;
            Say(text);
        }

        // Asking again at once does not change its mind.
        bool Agrees(bool hasEnergy)
        {
            if (Time.time < refusesUntil) return false;
            if (hasEnergy && CareFeelings.Wants(SoulKeeper.Instance.Soul, rng)) return true;
            refusesUntil = Time.time + 15f;
            return false;
        }

        void Do(Act act, float seconds)
        {
            actUntil = Time.time + seconds;
            walkSpeed = WalkSpeed;
            if (character == null) return;
            character.Hurry = 1f;
            character.LooksLeft = act == Act.TurnAway;
            character.Action = ActionOf(act);
            if (act != Act.Walk) return;
            target = NextPlace();
            actUntil = Time.time + 20f; // until it arrives, see Roam
        }

        static CharacterAction ActionOf(Act act)
        {
            switch (act)
            {
                case Act.Walk: return CharacterAction.Walk;
                case Act.Jump: return CharacterAction.Jump;
                case Act.Call: return CharacterAction.Call;
                case Act.LieDown: return CharacterAction.Sleep;
                default: return CharacterAction.Idle;
            }
        }

        void Say(string text, float seconds = 3f)
        {
            if (character != null) speech.Say(character, text, seconds);
        }

        void Update()
        {
            if (character == null) character = VoidSetup.Main;
            var keeper = SoulKeeper.Instance;
            if (GameScreen.InGame) elsewhere = true;
            if (!GameScreen.Is(Screens.Home) || keeper == null || keeper.Soul == null || character == null) return;
            if (DesktopWindow.On) { OnDesktop(keeper); return; }
            SeeChange(keeper.Soul.Bits);
            Roam();
            if (BitTestBar.Active) return; // the test bar chooses the action

            if (EvolutionStory.TakeEnded()) Say("Help me grow", 4f);
            Greet(keeper);
            if (!WithLight(keeper) && !ComesBack(keeper) && Time.time >= actUntil && !ShowsOff(keeper))
            {
                Act next = CareFeelings.NextAct(keeper.Soul, rng);
                Do(next, CareFeelings.Seconds(next, rng));
            }

            if (!GameUi.PointerDown(out Vector2 p)) return;
            bool asks = FeedButton.Contains(p) || PlayButton.Contains(p) || FightButton.Contains(p);
            if (CenterButton.Contains(p) || asks && !OrbitCamera.SeesCharacter) OrbitCamera.Center(); // so the player sees what it answers
            if (LightButton.Contains(p)) Flashlight.Toggle();
            else if (MapButton.Contains(p)) Leave(Screens.Map);
            else if (DesktopWindow.CanOpen && DesktopButton.Contains(p)) DesktopWindow.Open();
            else if (FeedButton.Contains(p)) Feed();
            else if (EditButton.Contains(p)) Leave(Screens.Edit);
            else if (PlayButton.Contains(p))
            {
                if (Agrees(CareRules.CanPlay(keeper.Soul)) && keeper.StartPlay()) Leave(Screens.Play);
                else Refuse("I won't play");
            }
            else if (FightButton.Contains(p))
            {
                if (Agrees(CareRules.CanFight(keeper.Soul)) && keeper.StartFight()) Leave(Screens.Fight);
                else Refuse("I won't fight");
            }
        }

        void Leave(Screens to)
        {
            StopTrick();
            Do(Act.Rest, 0f); // so it chooses something new when it comes back
            GameScreen.Go(to);
        }

        void SeeChange(int bits)
        {
            if (bits == seenBits) return;
            if (seenBits >= 0)
            {
                // A change that comes while another is still shown is added to it.
                bool showing = Time.time - changeStart < ChangeSeconds;
                change = bits - seenBits + (showing ? change : 0);
                changeStart = Time.time;
            }
            seenBits = bits;
        }

        void DrawChange(float u)
        {
            float t = (Time.time - changeStart) / ChangeSeconds;
            if (t >= 1f || change == 0) return;
            Color color = change > 0 ? EnergyColor : LostColor;
            color.a = Mathf.Clamp01((1f - t) * 3f);
            float pop = 1.3f + 0.5f * Mathf.Clamp01(1f - t * 6f); // starts bigger
            string text = (change > 0 ? "+" : "-") + Mathf.Abs(change) + (Mathf.Abs(change) == 1 ? " bit" : " bits");
            GameUi.Text(new Rect(GameUi.Left, Screen.height * (0.33f - 0.06f * t), GameUi.Width, u * 2f), text, color, pop);
        }

        void OnGUI()
        {
            var keeper = SoulKeeper.Instance;
            if (!GameUi.Drawing || GameScreen.Current != Screens.Home || FormPicker.IsOpen) return;
            if (keeper == null || keeper.Soul == null || character == null) return;
            if (DesktopWindow.On) { DrawDesktop(); return; }

            var soul = keeper.Soul;
            Color color = GameUi.ColorOf(character.Form);
            float u = GameUi.Unit, y = GameUi.Top;
            // The counter runs to the new number, in green or red.
            float age = Time.time - changeStart;
            int shown = soul.Bits - Mathf.RoundToInt(change * (1f - Mathf.Clamp01(age / 0.8f)));
            Color counter = age < ChangeSeconds && change != 0 ? change > 0 ? EnergyColor : LostColor : color;
            if (!speech.Speaking) DrawChange(u); // the words are there, and they say it too
            GameUi.Text(new Rect(GameUi.Left, y, GameUi.Width * 0.75f, u * 0.7f),
                character.Form.Name + "   " + shown + " / " + Mathf.Max(soul.Bits, keeper.OfflineBitLimit) + " bits", counter, 0.5f, TextAnchor.MiddleLeft);
            y += u * 0.75f;
            if (BitTestBar.Active)
            {
                GameUi.Bar(GameUi.Cell(y, u * 0.45f, 0, 3), "Energy", soul.Needs.Energy, EnergyColor);
                GameUi.Bar(GameUi.Cell(y, u * 0.45f, 1, 3), "Mood", soul.Needs.Mood, MoodColor);
                GameUi.Bar(GameUi.Cell(y, u * 0.45f, 2, 3), "Spin", TrickRules.Find(soul, AbilityMap.Spin)?.Skill ?? 0f, EnergyColor);
                return;
            }

            string center = OrbitCamera.SeesCharacter ? "Center" : OrbitCamera.CharacterSide < 0f ? "<  Center" : "Center  >";
            GameUi.Button(CenterButton, center, null, color, on: !OrbitCamera.SeesCharacter);
            GameUi.Button(LightButton, "Light", null, color, on: Flashlight.Lit);
            GameUi.Button(MapButton, keeper.NewAbility != null ? "New!" : "Map", null, color, on: keeper.NewAbility != null);
            if (DesktopWindow.CanOpen) GameUi.Button(DesktopButton, "Desktop", null, color, on: false);
            GameUi.Button(FeedButton, "Feed", "offer it food", color);
            GameUi.Button(PlayButton, "Play", "catch falling bits", color);
            GameUi.Button(FightButton, "Fight", "win more bits", color);
            GameUi.Button(EditButton, "Edit", "change its look", color);
        }
    }
}
