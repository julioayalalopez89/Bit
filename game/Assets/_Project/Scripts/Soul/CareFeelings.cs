using System;

namespace Bit.Soul
{
    // What a character does by itself at home.
    public enum Act { Rest, Walk, Jump, Call, LieDown, TurnAway }

    // Where it goes when it walks.
    public enum Goal { Wander, Orb, Player, Away }

    // The player never sees energy or mood as numbers: the character shows them by what it does.
    // A hungry one calls more, a sad one turns away, a happy one jumps, a tired one lies down. But any of them can do
    // anything, so the player gets to know it with time and is never completely sure.
    // Pure logic, no UnityEngine.
    public static class CareFeelings
    {
        public static float Hunger(SoulData soul) => Part((0.45f - soul.Needs.Energy) / 0.45f);
        public static float Sadness(SoulData soul) => Part((0.45f - soul.Needs.Mood) / 0.45f);
        public static float Joy(SoulData soul) => Part((soul.Needs.Mood - 0.5f) / 0.5f);

        public static Act NextAct(SoulData soul, Random rng)
        {
            float hunger = Hunger(soul), sadness = Sadness(soul), joy = Joy(soul);
            bool tired = CareRules.IsTired(soul);
            var weights = new float[6];
            weights[(int)Act.Rest] = tired ? 1f : 3f;
            weights[(int)Act.Walk] = tired ? 0f : 2.5f - 0.5f * hunger;
            weights[(int)Act.Jump] = tired ? 0f : 0.2f + 5f * joy * (1f - hunger) * soul.Traits.Playfulness;
            weights[(int)Act.Call] = 0.4f + 7f * hunger;
            weights[(int)Act.LieDown] = tired ? 8f : 0.12f + 1.5f * sadness;
            weights[(int)Act.TurnAway] = 0.2f + 4f * sadness;

            return (Act)Pick(weights, rng);
        }

        // A hungry one looks for the orb, a happy one comes to the player, a sad one goes away. Most of the time it just explores.
        public static Goal NextGoal(SoulData soul, Random rng)
        {
            var weights = new float[4];
            weights[(int)Goal.Wander] = 3f;
            weights[(int)Goal.Orb] = 0.3f + 6f * Hunger(soul);
            weights[(int)Goal.Player] = 0.6f + 2f * Joy(soul);
            weights[(int)Goal.Away] = 0.2f + 4f * Sadness(soul);
            return (Goal)Pick(weights, rng);
        }

        static int Pick(float[] weights, Random rng)
        {
            float total = 0f;
            foreach (float w in weights) total += w;
            float pick = (float)rng.NextDouble() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                pick -= weights[i];
                if (pick < 0f) return i;
            }
            return 0;
        }

        // How long it does it, in seconds.
        public static float Seconds(Act act, Random rng)
        {
            float u = (float)rng.NextDouble();
            switch (act)
            {
                case Act.Walk: return 9f;          // or until it arrives
                case Act.Jump: return 1.6f * (1 + (int)(u * 2.99f));
                case Act.Call: return 1.5f * (1 + (int)(u * 2.99f));
                case Act.LieDown: return 7f + 12f * u;
                case Act.TurnAway: return 4f + 7f * u;
                default: return 3f + 6f * u;
            }
        }

        // It does not always want to play or fight, above all when it is sad.
        public static bool Wants(SoulData soul, Random rng) => rng.NextDouble() < 0.95 - 0.55 * Sadness(soul);

        // Hunger does not come at a fixed hour: every 10 to 40 minutes it gets faster or slower.
        // The mood can also get better by itself for a while (a pace below 0).
        public static void NextPace(Random rng, out float energy, out float mood, out float seconds)
        {
            energy = 0.4f + 1.8f * (float)rng.NextDouble();
            mood = -1f + 4f * (float)rng.NextDouble();
            seconds = 600f + 1800f * (float)rng.NextDouble();
        }

        static float Part(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
