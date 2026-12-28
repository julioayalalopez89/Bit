using System;
using System.Collections.Generic;

namespace Bit.Soul
{
    // How a try of a trick goes.
    public enum TrickTry { Puzzled, Fails, Almost, Does }

    // Learning tricks. The first time it only wonders what the player wants. Then each try makes it a little better, and
    // a good one more than a bad one. It has learned the trick with the first good try from KnownSkill on.
    // What it learned is in the soul (tricks), so it is still there after closing the game.
    // Pure logic, no UnityEngine.
    public static class TrickRules
    {
        public const string Spin = "spin";
        public const float KnownSkill = 0.6f;
        const float KnownChance = 0.93f; // nobody is perfect
        const float TryEnergy = 0.01f;

        public static TrickData Find(SoulData soul, string trick) => soul.Tricks?.Find(t => t.Name == trick);
        public static bool Knows(SoulData soul, string trick) => Find(soul, trick)?.LearnedOn != null;

        // learned = true only this one time.
        public static TrickTry Practice(SoulData soul, string trick, Random rng, DateTime nowUtc, out bool learned)
        {
            learned = false;
            if (soul.Tricks == null) soul.Tricks = new List<TrickData>();
            var it = Find(soul, trick);
            if (it == null) soul.Tricks.Add(it = new TrickData { Name = trick });

            bool first = it.TimesPracticed == 0, known = it.LearnedOn != null;
            bool does = !first && rng.NextDouble() < (known ? KnownChance : it.Skill);
            bool almost = it.Skill > 0.35f;

            // A curious and obedient one learns faster.
            float gain = 0.06f + 0.06f * (soul.Traits.Curiosity + soul.Traits.Obedience);
            gain *= (0.7f + 0.6f * (float)rng.NextDouble()) * (does ? 1.5f : 1f);
            it.Skill = Clamp01(it.Skill + (1f - it.Skill) * gain);
            it.TimesPracticed++;
            soul.Needs.Energy = Clamp01(soul.Needs.Energy - TryEnergy);
            if (does) soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.03f);

            if (does && !known && it.Skill >= KnownSkill)
            {
                learned = true;
                it.LearnedOn = nowUtc;
                soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.1f);
                SoulRules.AddMemory(soul, nowUtc, "learned_trick", trick);
            }
            return does ? TrickTry.Does : first ? TrickTry.Puzzled : almost ? TrickTry.Almost : TrickTry.Fails;
        }

        // Sometimes it does a trick it knows by itself, above all when it is happy.
        public static bool ShowsOff(SoulData soul, string trick, Random rng) =>
            Knows(soul, trick) && !CareRules.IsTired(soul) && rng.NextDouble() < 0.03 + 0.15 * CareFeelings.Joy(soul);

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
