using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // Playing at home without buttons: the character chases the player's light, hides from it or does not care (see
    // CareFeelings.NextLightMood), and a circle drawn with the light asks it to spin (see TrickRules).
    public partial class CareScreen
    {
        const float ChaseSpeed = 3.4f, HideSpeed = 3.8f;
        const float LieSeconds = 1.3f; // on the ground after a failed spin

        float walkSpeed = WalkSpeed;
        float busyUntil;                 // it eats or refuses something and does not look at the light
        bool reacts;                     // to the light
        LightMood lightMood;
        float noticeAt, reactUntil, boredUntil, catchAfter;

        float trickUntil, fallAt = -1f, sayAt = -1f;
        string words;

        // Returns true while the light or a trick decides what it does.
        bool WithLight(SoulKeeper keeper)
        {
            float now = Time.time;
            bool asked = Flashlight.TakeCircle() && OrbitCamera.SeesCharacter && now >= busyUntil;
            if (trickUntil > 0f)
            {
                if (now < trickUntil) { DoTrick(now); return true; }
                StopTrick();
                character.Action = CharacterAction.Idle;
                actUntil = now + 2f;
            }
            if (asked) { Practice(keeper, now); return true; }

            if (!Flashlight.On)
            {
                noticeAt = 0f;
                if (reacts) Forget(now, 0f);
                return false;
            }
            if (now < busyUntil) return false;

            if (!reacts)
            {
                if (now < boredUntil || Flashlight.Still > 1f) { noticeAt = 0f; return false; }
                if (noticeAt <= 0f) noticeAt = now + Between(0.3f, 1f);
                if (now < noticeAt) return false;
                noticeAt = 0f;
                lightMood = CareFeelings.NextLightMood(keeper.Soul, rng);
                if (lightMood == LightMood.Ignore) { boredUntil = now + Between(6f, 14f); return false; }
                reacts = true;
                reactUntil = now + CareFeelings.LightSeconds(keeper.Soul, rng);
                catchAfter = 0f;
            }
            if (now >= reactUntil) { Forget(now, Between(8f, 20f)); return false; }

            Vector2 way = new Vector2(WallSphere.Wrap(Flashlight.Place.x - spot.x), Mathf.Clamp(Flashlight.Place.y, Lowest, Highest) - spot.y);
            if (lightMood == LightMood.Chase) Chase(keeper, way, now);
            else Hide(way);
            return true;
        }

        void Forget(float now, float boredSeconds)
        {
            reacts = false;
            boredUntil = now + boredSeconds;
            actUntil = 0f;
        }

        void Chase(SoulKeeper keeper, Vector2 way, float now)
        {
            if (character.Action == CharacterAction.Jump && now < actUntil) return; // it is catching it
            bool runs = character.Action == CharacterAction.Walk;
            if (way.magnitude > (runs ? 0.5f : 1.1f)) { Run(way, ChaseSpeed); return; }

            if (Flashlight.Still < 1.5f && now >= catchAfter)
            {
                Do(Act.Jump, 1.6f);
                character.LooksLeft = way.x < 0f;
                catchAfter = now + Between(3f, 6f);
                keeper.CatchLight();
                return;
            }
            Wait(way);
            if (Flashlight.Still > 4f) reactUntil = 0f; // a light that does not move is boring
        }

        // It runs until it is far from the light, and then looks back at it.
        void Hide(Vector2 way)
        {
            bool runs = character.Action == CharacterAction.Walk;
            if (way.magnitude < (runs ? 6f : 4f)) Run(new Vector2(way.x >= 0f ? -6f : 6f, -0.3f * way.y), HideSpeed);
            else Wait(way);
        }

        void Run(Vector2 way, float speed)
        {
            target = new Vector2(spot.x + way.x, Mathf.Clamp(spot.y + way.y, Lowest, Highest));
            walkSpeed = speed;
            character.Hurry = 1.8f;
            character.Action = CharacterAction.Walk;
        }

        void Wait(Vector2 way)
        {
            character.Action = CharacterAction.Idle;
            if (Mathf.Abs(way.x) > 0.3f) character.LooksLeft = way.x < 0f;
        }

        // The player drew a circle.
        void Practice(SoulKeeper keeper, float now)
        {
            if (CareRules.IsTired(keeper.Soul) || !CareFeelings.Wants(keeper.Soul, rng)) { Refuse("Not now"); return; }
            bool knew = TrickRules.Knows(keeper.Soul, TrickRules.Spin);
            switch (keeper.Practice(TrickRules.Spin, out bool learned))
            {
                case TrickTry.Puzzled: StartTrick(now, 0.5f, false, "Huh?"); break;
                case TrickTry.Fails: StartTrick(now, 0.5f, true, "Oops!"); break;
                case TrickTry.Almost: StartTrick(now, 1.5f, true, "Almost!"); break;
                default: StartTrick(now, 2f, false, learned ? "I can spin!" : knew ? "Wow!" : "Yes!"); break;
            }
        }

        // At a quiet moment it may do a trick it knows, without being asked.
        bool ShowsOff(SoulKeeper keeper)
        {
            if (!TrickRules.ShowsOff(keeper.Soul, TrickRules.Spin, rng)) return false;
            StartTrick(Time.time, 2f, false, null);
            return true;
        }

        void StartTrick(float now, float turns, bool falls, string says)
        {
            reacts = false;
            float seconds = character.Spin(turns, falls);
            fallAt = falls ? now + seconds : -1f;
            sayAt = now + seconds;
            words = says;
            trickUntil = now + seconds + (falls ? LieSeconds : 0.3f);
            boredUntil = trickUntil + 5f; // it waits for the next circle instead of chasing the light
        }

        void DoTrick(float now)
        {
            if (fallAt >= 0f && now >= fallAt) { fallAt = -1f; character.Action = CharacterAction.Sleep; }
            if (sayAt >= 0f && now >= sayAt) { sayAt = -1f; if (words != null) Say(words, 2f); }
        }

        void StopTrick()
        {
            trickUntil = 0f;
            fallAt = sayAt = -1f;
        }
    }
}
