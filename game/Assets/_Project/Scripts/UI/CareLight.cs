using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    // Playing at home without buttons: the character chases the player's light, hides from it or does not care (see
    // CareFeelings.NextLightMood), and what the player draws with the light asks for a trick (see
    // TrickRules). Also what it does with the other abilities it learned (see AbilityMap).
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
            string asked = TrickOf(Flashlight.TakeSign());
            if (asked != null && (now < busyUntil || !OrbitCamera.SeesCharacter || !AbilityMap.IsOpen(keeper.Soul, asked))) asked = null;
            if (trickUntil > 0f)
            {
                if (now < trickUntil) { DoTrick(now); return true; }
                StopTrick();
                character.Action = CharacterAction.Idle;
                actUntil = now + 2f;
            }
            if (asked != null) { Practice(keeper, asked, now); return true; }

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

        static string TrickOf(LightSign sign)
        {
            switch (sign)
            {
                case LightSign.Circle: return AbilityMap.Spin;
                case LightSign.Up: return AbilityMap.HighJump;
                case LightSign.Shake: return AbilityMap.Flip;
                default: return null;
            }
        }

        // The player asked for a trick.
        void Practice(SoulKeeper keeper, string trick, float now)
        {
            if (CareRules.IsTired(keeper.Soul) || !CareFeelings.Wants(keeper.Soul, rng)) { Refuse("Not now"); return; }
            bool knew = TrickRules.Knows(keeper.Soul, trick);
            var result = keeper.Practice(trick, out bool learned);
            StartTrick(now, trick, result, learned ? "I can " + AbilityMap.Find(trick).Name + "!"
                : result == TrickTry.Puzzled ? "Huh?" : result == TrickTry.Fails ? "Oops!" : result == TrickTry.Almost ? "Almost!" : knew ? "Wow!" : "Yes!");
        }

        // At a quiet moment it may do something it has learned, without being asked.
        bool ShowsOff(SoulKeeper keeper)
        {
            if (TrickRules.Knows(keeper.Soul, AbilityMap.Count) && rng.NextDouble() < 0.1)
            {
                Do(Act.Call, 1.5f);
                Say("I have " + keeper.Soul.Bits + (keeper.Soul.Bits == 1 ? " bit" : " bits"));
                return true;
            }
            string trick = TrickRules.ShowsOff(keeper.Soul, rng);
            if (trick == null) return false;
            StartTrick(Time.time, trick, TrickTry.Does, null);
            return true;
        }

        void StartTrick(float now, string trick, TrickTry result, string says)
        {
            reacts = returns = false;
            speech.Hush();
            bool falls = result == TrickTry.Fails || result == TrickTry.Almost;
            float seconds = Perform(trick, result, falls);
            fallAt = falls ? now + seconds : -1f;
            sayAt = now + seconds;
            words = says;
            trickUntil = now + seconds + (falls ? LieSeconds : 0.3f);
            boredUntil = trickUntil + 5f; // it waits for the next sign instead of chasing the light
        }

        // Returns the seconds it takes.
        float Perform(string trick, TrickTry result, bool falls)
        {
            bool does = result == TrickTry.Does, almost = result == TrickTry.Almost;
            if (result == TrickTry.Puzzled) return character.Spin(0.5f, false); // it looks around
            if (trick == AbilityMap.HighJump) return character.Leap(does ? 2.2f : almost ? 1.5f : 0.4f, 0f);
            if (trick == AbilityMap.Flip) return character.Leap(does ? 1.5f : 1f, does ? 1f : almost ? 0.6f : 0.2f);
            return character.Spin(does ? 2f : almost ? 1.5f : 0.5f, falls);
        }

        bool greeted;
        float greetAt, lostSince;
        bool returns;

        // Once, when the player opens the game.
        void Greet(SoulKeeper keeper)
        {
            if (greeted) return;
            if (greetAt <= 0f) greetAt = Time.time + 1.5f;
            if (Time.time < greetAt) return;
            greeted = true;
            if (!TrickRules.Knows(keeper.Soul, AbilityMap.Hello)) return;
            OrbitCamera.Center();
            Do(Act.Call, 1.5f);
            Say("Hello!");
        }

        // A loyal one runs to where the player looks when they have lost it. Returns true while it comes.
        bool ComesBack(SoulKeeper keeper)
        {
            float now = Time.time;
            if (Flashlight.Lit || CareRules.IsTired(keeper.Soul) || !TrickRules.Knows(keeper.Soul, AbilityMap.Loyal))
            {
                lostSince = 0f;
                returns = false;
                return false;
            }
            if (!returns)
            {
                if (OrbitCamera.SeesCharacter) lostSince = 0f;
                else if (lostSince <= 0f) lostSince = now;
                returns = lostSince > 0f && now >= lostSince + LostSeconds;
                if (!returns) return false;
            }

            Vector2 way = new Vector2(WallSphere.Wrap(OrbitCamera.LooksAt.x - spot.x), Mathf.Clamp(OrbitCamera.LooksAt.y, Lowest, Highest) - spot.y);
            if (way.magnitude > 1f) { Run(way, ChaseSpeed); return true; }
            returns = false;
            lostSince = 0f;
            Wait(way);
            actUntil = now + 5f; // it stays with the player for a moment
            return true;
        }

        const float LostSeconds = 4f;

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
