using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // The character on the Windows desktop (see DesktopWindow): it walks along the bottom of the screen, the player can
    // pick it up and drop it, and a click on it opens a small menu. It has the same soul, feelings and tricks as at home.
    public partial class CareScreen
    {
        const float DragMove = 8f;      // pixels. A press that moves less is a click
        const float FallPull = 30f;
        const float MenuSeconds = 8f;   // it closes alone
        const float FloatsAt = 0.8f;    // fish and ghosts do not touch the ground
        static readonly string[] MenuTexts = { "Feed", "Map", "Go back" };

        bool onDesktop, mouseWasDown, held, dragged;
        Vector2 pressedAt, heldAt; // heldAt: from the mouse to its middle
        float fallSpeed, menuUntil;
        GlyphRenderer rain;

        bool MenuOpen => Time.time < menuUntil;

        static Vector2 ToWorld(Vector2 p) => Camera.main.ScreenToWorldPoint(new Vector3(p.x, Screen.height - p.y, 10f));

        // Where it is on the screen, y down.
        Rect Body()
        {
            Vector2 half = character.DrawnSize * 0.5f, middle = character.transform.position;
            Vector3 a = Camera.main.WorldToScreenPoint(middle - half), b = Camera.main.WorldToScreenPoint(middle + half);
            return Rect.MinMaxRect(a.x, Screen.height - b.y, b.x, Screen.height - a.y);
        }

        Rect MenuButton(int i)
        {
            float u = GameUi.Unit, width = u * 2.8f, row = u * 0.85f;
            Rect body = Body();
            float x = Mathf.Clamp(body.center.x - width * 0.5f, 0f, Screen.width - width);
            float top = Mathf.Max(0f, body.y - u * 0.3f - row * MenuTexts.Length);
            return new Rect(x, top + row * i, width, row * 0.9f);
        }

        void OnDesktop(SoulKeeper keeper)
        {
            float now = Time.time, dt = Mathf.Min(Time.deltaTime, 0.1f);
            var cam = Camera.main;
            character.Room = HomeRoom;
            character.OnTheSpot = true;
            float side = Mathf.Max(0f, cam.orthographicSize * cam.aspect - character.DrawnSize.x * 0.5f);
            float ground = -cam.orthographicSize + character.DrawnSize.y * 0.5f + (character.Form.Moves == CharacterMoves.Walk ? 0f : FloatsAt);
            if (!onDesktop)
            {
                onDesktop = true;
                spot = new Vector2(side * 0.5f, ground);
            }
            spot.x = Mathf.Clamp(spot.x, -side, side);

            Hold(now);
            if (held && dragged)
            {
                fallSpeed = 0f;
                StopTrick();
                character.Action = CharacterAction.Idle;
                actUntil = now + 1f;
            }
            else if (spot.y > ground + 0.01f)
            {
                fallSpeed += FallPull * dt;
                spot.y -= fallSpeed * dt;
                if (spot.y <= ground) Do(Act.Rest, 1.5f);
            }
            else Live(keeper, now, dt, side);
            if (!held || !dragged) spot.y = Mathf.Max(spot.y, ground);
            if (spot.y <= ground) fallSpeed = 0f;
            if (fallSpeed <= 0f && !dragged) spot.y = ground; // it can grow

            character.Place = (Vector3)spot - character.Home;
            Rain();
        }

        // The mouse.
        void Hold(float now)
        {
            DesktopWindow.Mouse(out Vector2 p, out bool down);
            int button = -1;
            for (int i = 0; i < MenuTexts.Length && MenuOpen; i++)
                if (MenuButton(i).Contains(p)) button = i;
            bool over = Body().Contains(p);

            if (down && !mouseWasDown)
            {
                bool mine = (over || button >= 0) && DesktopWindow.MouseIsOnTop();
                if (!mine) menuUntil = 0f;
                else if (button >= 0) Choose(button);
                else
                {
                    held = true;
                    dragged = false;
                    pressedAt = p;
                    heldAt = spot - ToWorld(p);
                }
            }
            if (held && down)
            {
                if ((p - pressedAt).magnitude > DragMove) dragged = true;
                if (dragged) { spot = ToWorld(p) + heldAt; menuUntil = 0f; }
            }
            if (held && !down)
            {
                if (!dragged) menuUntil = MenuOpen ? 0f : now + MenuSeconds;
                held = dragged = false;
            }
            mouseWasDown = down;
            DesktopWindow.TakesClicks = over || button >= 0 || held;
        }

        void Choose(int button)
        {
            menuUntil = 0f;
            if (button == 0) Feed();
            else DesktopWindow.GoBack(toMap: button == 1);
        }

        void Live(SoulKeeper keeper, float now, float dt, float side)
        {
            if (trickUntil > 0f)
            {
                if (now < trickUntil) { DoTrick(now); return; }
                StopTrick();
                character.Action = CharacterAction.Idle;
                actUntil = now + 2f;
            }
            Greet(keeper);
            if (MenuOpen && character.Action == CharacterAction.Walk) Do(Act.Rest, 1f); // it waits for the player
            if (character.Action == CharacterAction.Walk)
            {
                spot.x = Mathf.MoveTowards(spot.x, target.x, walkSpeed * dt);
                character.LooksLeft = target.x < spot.x;
                if (Mathf.Approximately(spot.x, target.x)) actUntil = 0f;
            }
            if (now < actUntil || MenuOpen || ShowsOff(keeper)) return;

            Act next = CareFeelings.NextAct(keeper.Soul, rng);
            Do(next, CareFeelings.Seconds(next, rng));
            if (next != Act.Walk) return;
            if (rng.NextDouble() < 0.25) heading = -heading;
            float far = Between(2f, 8f);
            if (Mathf.Abs(spot.x + heading * far) > side) heading = spot.x > 0f ? -1f : 1f;
            target = new Vector2(Mathf.Clamp(spot.x + heading * far, -side, side), spot.y);
        }

        // It brings a small piece of its world: a few columns of the digital rain around it.
        void Rain()
        {
            if (rain == null)
            {
                rain = new GameObject("Rain", typeof(GlyphRenderer)).GetComponent<GlyphRenderer>();
                rain.OnSphere = true;
                rain.SetLook(new Color(0.08f, 0.8f, 0.28f), hueVariation: 0f, fadeNear: 20f, fadeFar: 45f, drift: 0f, flipRate: DataField.FlipRate);
            }
            float step = character.Step;
            if (step <= 0f) return;
            Vector2 middle = character.transform.position, half = character.DrawnSize * 0.5f + new Vector2(0.9f, 1.4f);
            var all = new System.Collections.Generic.List<GlyphInstance>();
            for (int c = Mathf.CeilToInt((middle.x - half.x) / step); c * step < middle.x + half.x; c++)
            {
                if (c % 2 != 0) continue;
                for (int r = Mathf.CeilToInt((middle.y - half.y) / step); r * step < middle.y + half.y; r++)
                {
                    Vector2 from = (new Vector2(c, r) * step - middle) / half;
                    if (from.sqrMagnitude >= 1f) continue;
                    all.Add(new GlyphInstance
                    {
                        position = new Vector3(c * step, r * step, 0f),
                        size = step * 1.15f,
                        glyph = DataField.DigitAt(c, r),
                        brightness = 0.8f * (1f - from.sqrMagnitude),
                        phase = DataField.PhaseAt(c, r),
                        flicker = DataField.SpeedAt(c),
                        fall = 1f + DataField.PlaceAt(c, r, step),
                    });
                }
            }
            rain.SetGlyphs(all.ToArray());
        }

        void DrawDesktop()
        {
            if (!MenuOpen || character == null) return;
            Color color = GameUi.ColorOf(character.Form);
            bool news = SoulKeeper.Instance.NewAbility != null;
            for (int i = 0; i < MenuTexts.Length; i++)
                GameUi.Button(MenuButton(i), i == 1 && news ? "New!" : MenuTexts[i], null, color);
        }
    }
}
