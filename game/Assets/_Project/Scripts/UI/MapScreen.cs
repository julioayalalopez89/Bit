using System.Collections.Generic;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // The map of abilities (see AbilityMap): three paths from top to bottom, joined by 0s and 1s that light up when the
    // way is open. Pressing one tells what it does and how to learn it. The riddles are solved here too.
    public class MapScreen : MonoBehaviour
    {
        static readonly string[] Paths = { "Practice", "Time", "Riddles" };
        static readonly Color Back = new Color(0.008f, 0.02f, 0.012f, 0.86f);
        static readonly Color Good = new Color(0.3f, 0.85f, 0.45f), Bad = new Color(1f, 0.35f, 0.3f), Quiet = new Color(0.55f, 0.9f, 0.65f);
        const int PerPath = 3;
        const float AnswerSeconds = 1.6f; // how long it shows if the answer was right

        readonly System.Random rng = new System.Random();
        Ability chosen;
        bool solving;
        Riddle riddle;
        int solved, answered = -1;
        float answeredAt;

        public Riddle Riddle => solving ? riddle : null;

        static float U => GameUi.Unit;
        static Rect Row(float y, float height) => new Rect(GameUi.Left, GameUi.Top + U * y, GameUi.Width, U * height);
        public static Rect Node(int i) => GameUi.Cell(GameUi.Top + U * (1.75f + 2.7f * (i % PerPath)), U * 1.55f, i / PerPath, Paths.Length);
        public static Rect Answer(int i) => GameUi.Cell(GameUi.Bottom - U * (5.2f - 1.6f * (i / 2)), U * 1.4f, i % 2, 2);
        public static Rect BackButton(bool two) => GameUi.Cell(GameUi.Bottom - U * 1.3f, U * 1.3f, 0, two ? 2 : 1);
        public static Rect SolveButton => GameUi.Cell(GameUi.Bottom - U * 1.3f, U * 1.3f, 1, 2);

        static SoulData Soul => SoulKeeper.Instance.Soul;
        static bool CanSolve(Ability a) => a.Way == AbilityWay.Riddle && AbilityMap.StateOf(Soul, a) == AbilityState.Open;

        void Update()
        {
            if (!GameScreen.Is(Screens.Map)) return;
            var keeper = SoulKeeper.Instance;
            if (chosen == null) chosen = keeper.NewAbility ?? AbilityMap.All[0];
            keeper.SeenAbilities();

            if (solving && answered >= 0 && Time.time - answeredAt > AnswerSeconds) AfterAnswer(keeper);
            if (!GameUi.PointerDown(out Vector2 p)) return;
            if (solving)
            {
                if (BackButton(false).Contains(p)) { solving = false; return; }
                for (int i = 0; i < 4 && answered < 0; i++)
                    if (Answer(i).Contains(p)) { answered = i; answeredAt = Time.time; }
                return;
            }
            for (int i = 0; i < AbilityMap.All.Length; i++)
                if (Node(i).Contains(p)) chosen = AbilityMap.All[i];
            if (CanSolve(chosen) && SolveButton.Contains(p))
            {
                solving = true;
                solved = 0;
                Next();
            }
            else if (BackButton(CanSolve(chosen)).Contains(p))
            {
                chosen = null;
                GameScreen.Go(Screens.Home);
            }
        }

        void Next()
        {
            riddle = Riddle.Make(chosen.Level, rng);
            answered = -1;
        }

        void AfterAnswer(SoulKeeper keeper)
        {
            solved = answered == riddle.Right ? solved + 1 : 0;
            if (keeper.SolveRiddles(chosen, solved)) solving = false;
            else Next();
        }

        void OnGUI()
        {
            if (!GameUi.Drawing || GameScreen.Current != Screens.Map || VoidSetup.Main == null || SoulKeeper.Instance == null || SoulKeeper.Instance.Soul == null || chosen == null) return;
            GameUi.Fill(new Rect(0f, 0f, Screen.width, Screen.height), Back);
            Color color = GameUi.ColorOf(VoidSetup.Main.Form);
            if (solving) DrawRiddle(color);
            else DrawMap(color);
        }

        void DrawMap(Color color)
        {
            int learned = 0;
            foreach (var a in AbilityMap.All)
                if (AbilityMap.StateOf(Soul, a) == AbilityState.Learned) learned++;
            GameUi.Text(Row(0f, 0.8f), VoidSetup.Main.Form.Name + "'s abilities   " + learned + " / " + AbilityMap.All.Length, color, 0.55f);

            for (int i = 0; i < Paths.Length; i++)
            {
                Rect top = Node(i * PerPath);
                GameUi.Text(new Rect(top.x, top.y - U * 0.65f, top.width, U * 0.55f), Paths[i], Quiet, 0.42f);
            }
            for (int i = 0; i < AbilityMap.All.Length; i++) DrawNode(i, AbilityMap.All[i], color);

            // The chosen one.
            var state = AbilityMap.StateOf(Soul, chosen);
            GameUi.Text(Row(9.4f, 0.8f), chosen.Name, color, 0.65f);
            GameUi.Text(Row(10.3f, 0.6f), chosen.Does, Color.white, 0.44f);
            string how = state == AbilityState.Learned ? "It has learned this"
                : state == AbilityState.Locked ? "First it has to learn: " + AbilityMap.Find(chosen.Needs).Name
                : chosen.Way == AbilityWay.Time ? chosen.How + ": " + TimeLeft() + " more" : chosen.How;
            GameUi.Text(Row(11f, 0.6f), how, state == AbilityState.Learned ? Good : Quiet, 0.44f);

            bool solve = CanSolve(chosen);
            GameUi.Button(BackButton(solve), "Go back", null, color);
            if (solve) GameUi.Button(SolveButton, "Solve riddles", null, color);
        }

        string TimeLeft()
        {
            int minutes = Mathf.Max(1, Mathf.CeilToInt((1f - AbilityMap.Progress(Soul, chosen)) * chosen.Hours * 60f));
            return minutes < 60 ? minutes + " min" : minutes / 60 + " h " + minutes % 60 + " min";
        }

        void DrawNode(int i, Ability ability, Color color)
        {
            Rect r = Node(i);
            var state = AbilityMap.StateOf(Soul, ability);
            if (i % PerPath > 0)
            {
                // The way from the one before it.
                float gap = r.y - Node(i - 1).yMax, size = gap / 3f;
                Color way = state == AbilityState.Locked ? Quiet * new Color(1f, 1f, 1f, 0.3f) : color;
                for (int k = 0; k < 3; k++)
                    GameUi.Text(new Rect(r.x, r.y - gap + size * k, r.width, size), DataField.DigitAt(i, k).ToString(), way, 0.36f);
            }

            if (ability == chosen)
            {
                float b = Mathf.Max(2f, U * 0.06f);
                GameUi.Fill(new Rect(r.x - b * 2f, r.y - b * 2f, r.width + b * 4f, b), Color.white);
                GameUi.Fill(new Rect(r.x - b * 2f, r.yMax + b, r.width + b * 4f, b), Color.white);
                GameUi.Fill(new Rect(r.x - b * 2f, r.y - b, b, r.height + b * 2f), Color.white);
                GameUi.Fill(new Rect(r.xMax + b, r.y - b, b, r.height + b * 2f), Color.white);
            }

            float progress = AbilityMap.Progress(Soul, ability);
            if (state == AbilityState.Learned) { GameUi.Button(r, ability.Name, "learned", color); return; }
            if (state == AbilityState.Locked) { GameUi.Button(r, ability.Name, "locked", Quiet * new Color(1f, 1f, 1f, 0.7f), on: false); return; }
            GameUi.Button(r, ability.Name, ability.Way == AbilityWay.Riddle ? "solve it" : Mathf.FloorToInt(progress * 100f) + "%", color, on: false);
            GameUi.Fill(new Rect(r.x, r.yMax - U * 0.12f, r.width * progress, U * 0.12f), color);
        }

        void DrawRiddle(Color color)
        {
            int needed = AbilityMap.RiddlesFor(chosen);
            GameUi.Text(Row(0f, 0.8f), chosen.Name, color, 0.65f);
            GameUi.Text(Row(0.85f, 0.6f), solved + " of " + needed + " in a row", Quiet, 0.42f);

            // In the middle between the title and the answers.
            float top = GameUi.Top + U * 1.6f, space = Answer(0).y - U * 1.9f - top, line = Mathf.Min(U * 1.15f, space / riddle.Shown.Length);
            float y = top + (space - line * riddle.Shown.Length) * 0.5f;
            foreach (string shown in riddle.Shown)
            {
                GameUi.Text(new Rect(GameUi.Left, y, GameUi.Width, line), shown, new Color(0.4f, 1f, 0.6f), Mathf.Min(0.9f, line / U * 0.8f));
                y += line;
            }

            bool right = answered == riddle.Right;
            string text = answered < 0 ? riddle.Question : right ? "Right!" : "No, it was " + riddle.Answers[riddle.Right];
            GameUi.Text(new Rect(GameUi.Left, Answer(0).y - U * 1.1f, GameUi.Width, U * 0.8f), text, answered < 0 ? Color.white : right ? Good : Bad, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                Color c = answered < 0 ? color : i == riddle.Right ? Good : i == answered ? Bad : color;
                GameUi.Button(Answer(i), riddle.Answers[i], null, c, answered < 0 || i == riddle.Right || i == answered);
            }
            GameUi.Button(BackButton(false), "Go back to the map", null, color, on: false);
        }
    }
}
