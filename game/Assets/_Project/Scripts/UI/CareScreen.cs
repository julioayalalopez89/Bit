using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // Home: shows the character and its bits, with buttons to feed it, play, fight and edit its drawing.
    // Its energy and mood are never shown: the player has to read them in what it does (see CareFeelings).
    // Only the test bar shows the numbers.
    public class CareScreen : MonoBehaviour
    {
        static readonly Color EnergyColor = new Color(0.3f, 0.85f, 0.45f);
        static readonly Color MoodColor = new Color(1f, 0.45f, 0.7f);
        static readonly Color LostColor = new Color(1f, 0.35f, 0.3f);

        static CareScreen instance;

        Character character;
        string message;
        float messageUntil, actUntil, refusesUntil;
        readonly System.Random rng = new System.Random();

        // Where it is on the wall. It is smaller than on other screens, so it has space to walk.
        const float HomeRoom = 0.7f, WalkSpeed = 1.1f;
        Vector2 spot, target;
        bool placed;

        // The last change in bits, shown big when it happens or when the player comes back home.
        const float ChangeSeconds = 2.2f;
        int seenBits = -1, change;
        float changeStart = -100f;

        static float ButtonsTop => GameUi.Bottom - GameUi.Unit * 1.5f;
        static Rect FeedButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 0, 4);
        static Rect PlayButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 1, 4);
        static Rect FightButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 2, 4);
        static Rect EditButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 3, 4);

        // True if a press here (screen pixels, y up) belongs to the buttons, not to the camera or the orb.
        public static bool Covers(Vector2 p) => GameScreen.Current == Screens.Home && Screen.height - p.y >= ButtonsTop;

        void Awake() => instance = this;

        // The orb feeds the character too. Returns false if it did not eat.
        public static bool FeedFromOrb() => instance != null && GameScreen.Is(Screens.Home) && instance.Feed();

        bool Feed()
        {
            var keeper = SoulKeeper.Instance;
            if (keeper == null || keeper.Soul == null) return false;
            if (!keeper.Feed(out int bits)) { Refuse("It doesn't want to eat"); return false; }
            Do(Act.Jump, 1.6f);
            Say(bits > 0 ? "Yum!  +1 bit" : "Yum!  It already has the most bits it can get offline");
            return true;
        }

        // A place on the wall, more often to one side than in the middle.
        Vector2 SomePlace()
        {
            float wide = Mathf.Max(0.2f, character.VisibleWidth * 0.5f - character.DrawnSize.x * 0.42f);
            wide = Mathf.Min(wide, 5f);
            float side = rng.Next(2) == 0 ? -1f : 1f;
            return new Vector2(side * wide * Mathf.Lerp(0.45f, 1f, (float)rng.NextDouble()), Mathf.Lerp(-2.4f, 0.8f, (float)rng.NextDouble()));
        }

        void Roam()
        {
            character.Room = HomeRoom;
            character.OnTheSpot = true;
            if (!placed) { spot = target = SomePlace(); placed = true; }
            if (character.Action == CharacterAction.Walk && !BitTestBar.Active)
            {
                spot = Vector2.MoveTowards(spot, target, WalkSpeed * Time.deltaTime);
                if (Mathf.Abs(target.x - spot.x) > 0.05f) character.LooksLeft = target.x < spot.x;
                if (spot == target) actUntil = 0f; // it has arrived
            }
            character.Place = spot;
        }

        // It turns its back for a moment. It never says why.
        void Refuse(string text)
        {
            Do(Act.TurnAway, 2.5f);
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
            if (character == null) return;
            character.LooksLeft = act == Act.TurnAway;
            character.Action = ActionOf(act);
            if (act != Act.Walk) return;
            target = SomePlace();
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

        void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 2.5f;
        }

        void Update()
        {
            if (character == null) character = VoidSetup.Main;
            var keeper = SoulKeeper.Instance;
            if (!GameScreen.Is(Screens.Home) || keeper == null || keeper.Soul == null || character == null) return;
            SeeChange(keeper.Soul.Bits);
            Roam();
            if (BitTestBar.Active) return; // the test bar chooses the action

            if (Time.time >= actUntil)
            {
                Act next = CareFeelings.NextAct(keeper.Soul, rng);
                Do(next, CareFeelings.Seconds(next, rng));
            }

            if (!GameUi.PointerDown(out Vector2 p)) return;
            if (FeedButton.Contains(p)) Feed();
            else if (EditButton.Contains(p)) Leave(Screens.Edit);
            else if (PlayButton.Contains(p))
            {
                if (Agrees(CareRules.CanPlay(keeper.Soul)) && keeper.StartPlay()) Leave(Screens.Play);
                else Refuse("It doesn't want to play now");
            }
            else if (FightButton.Contains(p))
            {
                if (Agrees(CareRules.CanFight(keeper.Soul)) && keeper.StartFight()) Leave(Screens.Fight);
                else Refuse("It doesn't want to fight now");
            }
        }

        void Leave(Screens to)
        {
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

            var soul = keeper.Soul;
            Color color = GameUi.ColorOf(character.Form);
            float u = GameUi.Unit, y = GameUi.Top;
            // The counter runs to the new number, in green or red.
            float age = Time.time - changeStart;
            int shown = soul.Bits - Mathf.RoundToInt(change * (1f - Mathf.Clamp01(age / 0.8f)));
            Color counter = age < ChangeSeconds && change != 0 ? change > 0 ? EnergyColor : LostColor : color;
            DrawChange(u);
            GameUi.Text(new Rect(GameUi.Left, y, GameUi.Width * 0.75f, u * 0.7f),
                character.Form.Name + "   " + shown + " / " + Mathf.Max(soul.Bits, keeper.OfflineBitLimit) + " bits", counter, 0.5f, TextAnchor.MiddleLeft);
            y += u * 0.75f;
            if (BitTestBar.Active)
            {
                GameUi.Bar(GameUi.Cell(y, u * 0.45f, 0, 2), "Energy", soul.Needs.Energy, EnergyColor);
                GameUi.Bar(GameUi.Cell(y, u * 0.45f, 1, 2), "Mood", soul.Needs.Mood, MoodColor);
                return;
            }

            if (Time.time < messageUntil) GameUi.Text(new Rect(GameUi.Left, ButtonsTop - u * 0.9f, GameUi.Width, u * 0.8f), message, Color.white, 0.42f);
            GameUi.Button(FeedButton, "Feed", "offer it food", color);
            GameUi.Button(PlayButton, "Play", "catch falling bits", color);
            GameUi.Button(FightButton, "Fight", "win more bits", color);
            GameUi.Button(EditButton, "Edit", "change its look", color);
        }
    }
}
