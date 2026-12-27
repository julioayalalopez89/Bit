using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // Home: shows the character's bits, energy and mood, with buttons to feed it, play, fight and edit its drawing.
    // It lies down when it is tired and jumps when it eats.
    public class CareScreen : MonoBehaviour
    {
        static readonly Color EnergyColor = new Color(0.3f, 0.85f, 0.45f);
        static readonly Color MoodColor = new Color(1f, 0.45f, 0.7f);
        static readonly Color LostColor = new Color(1f, 0.35f, 0.3f);

        static CareScreen instance;

        Character character;
        string message;
        float messageUntil, jumpUntil;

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
            if (!keeper.Feed(out int bits)) { Say("It is full"); return false; }
            if (character != null) character.Action = CharacterAction.Jump;
            jumpUntil = Time.time + 1.6f;
            Say(bits > 0 ? "Yum!  +1 bit" : "Yum!  It already has the most bits it can get offline");
            return true;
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
            if (BitTestBar.Active) return; // the test bar chooses the action

            if (Time.time >= jumpUntil)
                character.Action = CareRules.IsTired(keeper.Soul) ? CharacterAction.Sleep : CharacterAction.Idle;

            if (!GameUi.PointerDown(out Vector2 p)) return;
            if (FeedButton.Contains(p)) Feed();
            else if (EditButton.Contains(p)) GameScreen.Go(Screens.Edit);
            else if (PlayButton.Contains(p))
            {
                if (keeper.StartPlay()) GameScreen.Go(Screens.Play);
                else Say("Too tired to play. Feed it first");
            }
            else if (FightButton.Contains(p))
            {
                if (keeper.StartFight()) GameScreen.Go(Screens.Fight);
                else Say("Too tired to fight. Feed it first");
            }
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
            GameUi.Bar(GameUi.Cell(y, u * 0.45f, 0, 2), "Energy", soul.Needs.Energy, EnergyColor);
            GameUi.Bar(GameUi.Cell(y, u * 0.45f, 1, 2), "Mood", soul.Needs.Mood, MoodColor);
            if (BitTestBar.Active) return;

            string text = Time.time < messageUntil ? message : CareRules.IsTired(soul) ? "It is hungry and tired" : null;
            if (text != null) GameUi.Text(new Rect(GameUi.Left, ButtonsTop - u * 0.9f, GameUi.Width, u * 0.8f), text, Color.white, 0.42f);
            GameUi.Button(FeedButton, "Feed", "+ energy, + 1 bit", color, !CareRules.IsFull(soul));
            GameUi.Button(PlayButton, "Play", "catch falling bits", color, CareRules.CanPlay(soul));
            GameUi.Button(FightButton, "Fight", "win more bits", color, CareRules.CanFight(soul));
            GameUi.Button(EditButton, "Edit", "change its look", color);
        }
    }
}
