using System.Collections.Generic;
using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.UI
{
    // The mini-game: bits fall for a few seconds and the character runs under the finger or mouse to catch them.
    // Gold 1s count, red 0s take one away.
    public class PlayScreen : MonoBehaviour
    {
        [SerializeField] float seconds = 20f;
        [Tooltip("Seconds between falling bits, at the start and at the end.")]
        [SerializeField] Vector2 every = new Vector2(0.65f, 0.35f);
        [Tooltip("Falling speed at the start and at the end.")]
        [SerializeField] Vector2 fallSpeed = new Vector2(3.5f, 6f);
        [SerializeField, Range(0f, 1f)] float redPart = 0.25f;
        [SerializeField] float runSpeed = 9f;

        const float FloorY = -2.6f, SkyY = 6.5f; // compared with the character's usual place

        struct Falling { public Vector3 position; public float speed; public bool red; }

        readonly List<Falling> falling = new List<Falling>();
        GlyphRenderer gold, red;
        Character character;
        bool running, finished;
        float started, nextFall, x, halfWidth;
        int caught, won;

        static Rect DoneButton => GameUi.Cell(GameUi.Bottom - GameUi.Unit * 1.5f, GameUi.Unit * 1.5f, 0, 1);

        public int Caught => caught;

        void Begin()
        {
            character = VoidSetup.Main;
            if (gold == null)
            {
                gold = MakeRenderer("FallingGold", new Color(1f, 0.75f, 0.25f));
                red = MakeRenderer("FallingRed", new Color(1f, 0.2f, 0.2f));
            }
            falling.Clear();
            running = true;
            finished = false;
            started = Time.time;
            nextFall = Time.time + 0.8f;
            caught = won = 0;
            x = 0f;
            character.Room = 0.5f;
            character.OnTheSpot = true;
        }

        GlyphRenderer MakeRenderer(string title, Color color)
        {
            var made = new GameObject(title, typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
            made.transform.SetParent(transform, false);
            made.OnSphere = true;
            made.LeastLight = 0.35f; // the player has to see what comes
            made.SetLook(color, hueVariation: 0f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: 0f);
            return made;
        }

        void Finish()
        {
            finished = true;
            falling.Clear();
            won = SoulKeeper.Instance.FinishPlay(caught);
            character.Action = caught > 0 ? CharacterAction.Jump : CharacterAction.Idle;
        }

        void End()
        {
            running = false;
            falling.Clear();
            Draw();
            character.ResetPlace();
            GameScreen.Go(Screens.Home);
        }

        void Update()
        {
            if (!GameScreen.Is(Screens.Play)) return;
            if (!running) { Begin(); return; }

            if (finished)
            {
                if (GameUi.PointerDown(out Vector2 p) && DoneButton.Contains(p)) End();
                Draw();
                return;
            }

            float progress = (Time.time - started) / Mathf.Max(1f, seconds);
            if (progress >= 1f) { Finish(); Draw(); return; }

            halfWidth = Mathf.Clamp(character.VisibleWidth * 0.5f - character.DrawnSize.x * 0.4f, 1f, 4f);
            Run();
            if (Time.time >= nextFall)
            {
                falling.Add(new Falling
                {
                    position = new Vector3(Random.Range(-halfWidth, halfWidth) * 0.92f, SkyY, 0f),
                    speed = Mathf.Lerp(fallSpeed.x, fallSpeed.y, progress) * Random.Range(0.85f, 1.15f),
                    red = Random.value < redPart,
                });
                nextFall = Time.time + Mathf.Lerp(every.x, every.y, progress);
            }

            float reach = Mathf.Clamp(character.DrawnSize.x * 0.5f, 0.6f, 1.2f);
            float top = FloorY + Mathf.Max(0.5f, character.DrawnSize.y);
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                Falling f = falling[i];
                f.position.y -= f.speed * Time.deltaTime;
                falling[i] = f;
                if (f.position.y <= top && f.position.y >= FloorY && Mathf.Abs(f.position.x - x) <= reach)
                {
                    caught = Mathf.Max(0, caught + (f.red ? -1 : 1));
                    character.Flash(f.red ? -0.7f : 0.8f);
                    falling.RemoveAt(i);
                }
                else if (f.position.y < FloorY - 1f) falling.RemoveAt(i);
            }
            Draw();
        }

        // Runs toward the pointer while it is pressed (finger), or wherever the mouse is; arrow keys work too.
        void Run()
        {
            float target = x;
            var pointer = Pointer.current;
            if (pointer != null && (pointer.press.isPressed || pointer is Mouse)) target = character.ScreenToPlace(pointer.position.ReadValue()).x;
            var keys = Keyboard.current;
            if (keys != null && keys.leftArrowKey.isPressed) target = -halfWidth;
            if (keys != null && keys.rightArrowKey.isPressed) target = halfWidth;

            float next = Mathf.MoveTowards(x, Mathf.Clamp(target, -halfWidth, halfWidth), runSpeed * Time.deltaTime);
            if (Mathf.Abs(target - x) > 0.15f) character.LooksLeft = target < x;
            bool moving = Mathf.Abs(next - x) > 0.001f;
            x = next;
            character.Action = moving ? CharacterAction.Walk : CharacterAction.Idle;
            character.Place = new Vector3(x, FloorY + character.DrawnSize.y * 0.5f, 0f);
        }

        void Draw()
        {
            Send(gold, false);
            Send(red, true);
        }

        void Send(GlyphRenderer target, bool isRed)
        {
            target.transform.SetPositionAndRotation(character.Home, character.transform.rotation);
            var glyphs = new List<GlyphInstance>();
            foreach (var f in falling)
                if (f.red == isRed)
                    glyphs.Add(new GlyphInstance { position = f.position, size = 0.6f, glyph = isRed ? 0f : 1f, brightness = 1.4f });
            target.SetGlyphs(glyphs.ToArray());
        }

        void OnGUI()
        {
            if (!GameUi.Drawing || !running || GameScreen.Current != Screens.Play) return;
            float u = GameUi.Unit, y = GameUi.Top;
            Color color = GameUi.ColorOf(character.Form);
            GameUi.Text(GameUi.Cell(y, u * 0.7f, 0, 2), "Caught  " + caught, color, 0.5f, TextAnchor.MiddleLeft);
            if (!finished)
            {
                int left = Mathf.CeilToInt(seconds - (Time.time - started));
                GameUi.Text(GameUi.Cell(y, u * 0.7f, 1, 2), left + " s", color, 0.5f, TextAnchor.MiddleRight);
                GameUi.Text(new Rect(GameUi.Left, GameUi.Bottom - u, GameUi.Width, u), "Catch the gold 1s, not the red 0s", Color.white, 0.4f);
                return;
            }
            GameUi.Text(new Rect(GameUi.Left, y + u * 1.2f, GameUi.Width, u * 1.2f), won > 0 ? "+" + won + (won == 1 ? " bit" : " bits") : "No new bits", color, 1f);
            string note = SoulKeeper.Instance.AtLimit ? "It has the most bits it can get offline" : "Every " + CareRules.CaughtPerBit + " caught give one bit, up to " + CareRules.MostPlayBits;
            GameUi.Text(new Rect(GameUi.Left, y + u * 2.4f, GameUi.Width, u * 0.7f), note, Color.white, 0.38f);
            GameUi.Button(DoneButton, "Go back", null, color);
        }
    }
}
