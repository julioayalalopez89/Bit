using Bit.Battle;
using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // A fight against a wild animal of about the same size. The rules are in Battle.cs; this only shows them.
    // The player reads what the opponent seems to be planning and answers with the move that beats it.
    public class FightScreen : MonoBehaviour
    {
        const float TurnSeconds = 1.3f, HitAt = 0.4f; // when the hit lands inside the turn
        static readonly Move[] Moves = { Move.Strike, Move.Guard, Move.Smash };
        static readonly string[] Beats = { "beats Smash", "beats Strike", "beats Guard" };
        static readonly string[] Plans = { "is about to strike", "is ready to guard", "is preparing a smash" };
        static readonly Color HealthColor = new Color(0.3f, 0.85f, 0.45f), HurtColor = new Color(1f, 0.35f, 0.3f);

        readonly System.Random rng = new System.Random();
        Character mine, theirs;
        Fight fight;
        Turn turn;
        string story;
        float turnStart = -100f, shownMine, shownTheirs;
        bool running, playing, hitShown, finished;
        int won;

        public Fight Current => fight;
        public bool Waiting => running && !playing && !finished;
        public bool Finished => finished;

        static float ButtonsTop => GameUi.Bottom - GameUi.Unit * 1.5f;
        public static Rect MoveButton(int i) => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, i, 3);
        static Rect DoneButton => GameUi.Cell(ButtonsTop, GameUi.Unit * 1.5f, 0, 1);

        void Begin()
        {
            mine = VoidSetup.Main;
            var soul = SoulKeeper.Instance.Soul;
            var forms = CharacterForm.All;
            CharacterForm other;
            do other = forms[rng.Next(forms.Length)]; while (other == mine.Form && forms.Length > 1);
            int bits = Mathf.Min(Fight.OpponentBits(soul.Bits, rng), other.MaxBits);

            theirs = Character.CreateWild(other, bits, mine.Home);
            theirs.LooksLeft = true;
            theirs.OnTheSpot = mine.OnTheSpot = true;
            mine.LooksLeft = false;
            theirs.Room = mine.Room = 0.6f;
            Character.SameStep(mine, theirs);
            mine.Action = CharacterAction.Idle;

            fight = new Fight(soul.Bits, soul.Needs.Mood, bits, rng, TrickRules.Knows(soul, AbilityMap.Instinct) ? Fight.GoodHintIsTrue : Fight.HintIsTrue);
            shownMine = fight.MyHealth;
            shownTheirs = fight.TheirHealth;
            story = null;
            running = true;
            playing = finished = false;
            won = 0;
            SetPlaces(0f, 0f);
        }

        // The opponent stands up and to the right, the player's character down and to the left.
        void SetPlaces(float myLunge, float theirLunge)
        {
            float side = Mathf.Min(mine.VisibleWidth * 0.2f, 2.6f);
            Vector3 me = new Vector3(-side, -1.5f, 0f), them = new Vector3(side, 1.9f, 0f);
            mine.Place = Vector3.Lerp(me, them, myLunge);
            theirs.Place = Vector3.Lerp(them, me, theirLunge);
        }

        void Choose(Move move)
        {
            turn = fight.Play(move);
            turnStart = Time.time;
            playing = true;
            hitShown = false;
            story = null;
        }

        void Update()
        {
            if (!GameScreen.Is(Screens.Fight)) return;
            if (!running) { Begin(); return; }

            shownMine = Mathf.MoveTowards(shownMine, hitShown || !playing ? fight.MyHealth : shownMine, Time.deltaTime * fight.MyMaxHealth);
            shownTheirs = Mathf.MoveTowards(shownTheirs, hitShown || !playing ? fight.TheirHealth : shownTheirs, Time.deltaTime * fight.TheirMaxHealth);

            if (playing) { ShowTurn(); return; }
            SetPlaces(0f, 0f);
            if (!GameUi.PointerDown(out Vector2 p)) return;
            if (finished)
            {
                if (DoneButton.Contains(p)) End();
                return;
            }
            for (int i = 0; i < Moves.Length; i++)
                if (MoveButton(i).Contains(p)) { Choose(Moves[i]); return; }
        }

        void ShowTurn()
        {
            float t = (Time.time - turnStart) / TurnSeconds;
            float lunge = Mathf.Sin(Mathf.Clamp01(t / (HitAt * 2f)) * Mathf.PI) * 0.4f;
            SetPlaces(turn.Mine == Move.Guard ? 0f : lunge, turn.Theirs == Move.Guard ? 0f : lunge);
            if (!hitShown && t >= HitAt)
            {
                hitShown = true;
                if (turn.DamageToMe > 0) mine.Flash(-0.9f);
                if (turn.DamageToThem > 0) theirs.Flash(1.5f);
                story = Describe();
            }
            if (t < 1f) return;

            playing = false;
            if (!fight.IsOver) return;
            finished = true;
            won = SoulKeeper.Instance.FinishFight(fight.Won, theirs.Form.Name, theirs.Bits);
            mine.Action = fight.Won ? CharacterAction.Jump : CharacterAction.Sleep;
            theirs.Action = fight.Won ? CharacterAction.Sleep : CharacterAction.Jump;
        }

        string Describe()
        {
            string foe = theirs.Form.Name;
            if (turn.Mine == Move.Guard && turn.Theirs == Move.Guard) return "Both guard. Nothing happens";
            if (turn.Mine == turn.Theirs) return "Both " + turn.Mine.ToString().ToLowerInvariant() + "!  Both are hurt";
            return Fight.Beats(turn.Mine, turn.Theirs)
                ? "Your " + turn.Mine + " beats its " + turn.Theirs + "!"
                : foe + "'s " + turn.Theirs + " beats your " + turn.Mine;
        }

        void End()
        {
            running = false;
            Destroy(theirs.gameObject);
            mine.ResetPlace();
            GameScreen.Go(Screens.Home);
        }

        void OnGUI()
        {
            if (!GameUi.Drawing || !running || GameScreen.Current != Screens.Fight) return;
            float u = GameUi.Unit;
            Color color = GameUi.ColorOf(mine.Form);
            Health(GameUi.Top, theirs, shownTheirs, fight.TheirMaxHealth, "Wild ");
            Health(ButtonsTop - u * 2.3f, mine, shownMine, fight.MyMaxHealth, "");

            if (playing && hitShown)
            {
                Damage(theirs, turn.DamageToThem);
                Damage(mine, turn.DamageToMe);
            }

            var line = new Rect(GameUi.Left, ButtonsTop - u * 0.95f, GameUi.Width, u * 0.85f);
            if (finished)
            {
                string text = !fight.Won ? "You lost, but you keep your bits"
                    : won > 0 ? "You won!  +" + won + (won == 1 ? " bit" : " bits")
                    : "You won!  It has the most bits it can get offline";
                GameUi.Text(line, text, Color.white, 0.5f);
                GameUi.Button(DoneButton, "Go back", null, color);
                return;
            }
            GameUi.Text(line, playing ? story ?? "" : "The " + theirs.Form.Name + " " + Plans[(int)fight.Hint] + "...", Color.white, 0.42f);
            for (int i = 0; i < Moves.Length; i++)
                GameUi.Button(MoveButton(i), Moves[i].ToString(), Beats[i], color, !playing);
        }

        static void Health(float y, Character who, float health, int most, string before)
        {
            float u = GameUi.Unit;
            GameUi.Text(new Rect(GameUi.Left, y, GameUi.Width, u * 0.6f), before + who.Form.Name + "   " + who.Bits + " bits", GameUi.ColorOf(who.Form), 0.42f, TextAnchor.MiddleLeft);
            GameUi.Bar(new Rect(GameUi.Left, y + u * 0.62f, GameUi.Width, u * 0.42f), Mathf.CeilToInt(health) + " / " + most, health / most, health > most * 0.3f ? HealthColor : HurtColor);
        }

        void Damage(Character who, int damage)
        {
            if (damage <= 0 || Camera.main == null) return;
            Vector3 p = Camera.main.WorldToScreenPoint(WallSphere.Bend(who.transform.position));
            float u = GameUi.Unit, rise = (Time.time - turnStart) / TurnSeconds;
            GameUi.Text(new Rect(p.x - u * 2f, Screen.height - p.y - u * (1f + rise * 2f), u * 4f, u * 1.2f), "-" + damage, HurtColor, 1f);
        }
    }
}
