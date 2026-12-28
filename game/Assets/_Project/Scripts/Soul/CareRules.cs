using System;

namespace Bit.Soul
{
    // Taking care of the character: feeding, playing and fighting, and how they change its needs and bits.
    // The loop: food gives energy, playing and fighting spend it and give bits. It never dies.
    // The game passes chance (rng and paces) so nobody can predict it; without them the rules are exact.
    // How it shows what it feels: CareFeelings.
    // Pure logic, no UnityEngine.
    public static class CareRules
    {
        public const float FoodEnergy = 0.2f;
        public const float FullEnergy = 0.95f;    // from here it does not want food
        public const float AppetiteEnergy = 0.65f; // from here it may refuse food
        public const float PlayEnergy = 0.15f;
        public const float FightEnergy = 0.25f;
        public const float TiredEnergy = 0.15f;   // below this it lies down
        public const float HoursToEmpty = 8f;     // from full energy to none
        public const float LowestAfterAbsence = 0.2f; // it is hungry when the player returns, never empty
        public const int CaughtPerBit = 4;
        public const int MostPlayBits = 5;

        // One that learned endurance gets hungry slower.
        static float Hunger(SoulData soul) => TrickRules.Knows(soul, AbilityMap.Endurance) ? 1f / 1.5f : 1f;

        // While the game is open.
        public static void PassTime(SoulData soul, double seconds, float energyPace = 1f, float moodPace = 1f)
        {
            float hours = (float)(Math.Max(0, seconds) / 3600);
            soul.Needs.Energy = Clamp01(soul.Needs.Energy - energyPace * Hunger(soul) * hours / HoursToEmpty);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood - moodPace * hours / (HoursToEmpty * 2f));
        }

        // Call when the game opens, before SoulRules.OnPlayerReturn (which handles the mood).
        public static void PassAbsence(SoulData soul, DateTime nowUtc, float pace = 1f)
        {
            double hours = Math.Max(0, (nowUtc - soul.LastSeen).TotalHours);
            if (soul.Needs.Energy <= LowestAfterAbsence) return;
            soul.Needs.Energy = Math.Max(LowestAfterAbsence, soul.Needs.Energy - (float)Math.Min(1, pace * Hunger(soul) * hours / HoursToEmpty));
        }

        public static bool IsFull(SoulData soul) => soul.Needs.Energy >= FullEnergy;
        public static bool IsTired(SoulData soul) => soul.Needs.Energy < TiredEnergy;
        public static bool CanPlay(SoulData soul) => soul.Needs.Energy >= PlayEnergy;
        public static bool CanFight(SoulData soul) => soul.Needs.Energy >= FightEnergy;

        // Returns false if it does not want food. Each meal gives one bit.
        // With rng, a meal fills it more or less, it may refuse from AppetiteEnergy on, and insisting annoys it a little.
        public static bool Feed(SoulData soul, int bitLimit, out int bits, Random rng = null)
        {
            bits = 0;
            float food = FoodEnergy;
            bool refuses = IsFull(soul);
            if (rng != null)
            {
                food *= 0.6f + 0.8f * (float)rng.NextDouble();
                refuses |= rng.NextDouble() < (soul.Needs.Energy - AppetiteEnergy) / (FullEnergy - AppetiteEnergy);
                if (refuses) soul.Needs.Mood = Clamp01(soul.Needs.Mood - 0.03f);
            }
            if (refuses) return false;
            soul.Needs.Energy = Clamp01(soul.Needs.Energy + food);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.03f);
            bits = SoulRules.AddBits(soul, 1, bitLimit);
            return true;
        }

        // The energy is spent at the start, so closing the game does not give it back.
        public static bool StartPlay(SoulData soul) => Spend(soul, PlayEnergy);
        public static bool StartFight(SoulData soul) => Spend(soul, FightEnergy);

        // Returns the bits won.
        public static int FinishPlay(SoulData soul, int caught, int bitLimit)
        {
            caught = Math.Max(0, caught);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.1f + Math.Min(caught, 20) * 0.01f);
            return SoulRules.AddBits(soul, Math.Min(MostPlayBits, caught / CaughtPerBit), bitLimit);
        }

        // It caught the player's light. Only fun: no bits, or chasing it all day would be the best way to grow.
        public static void CatchLight(SoulData soul)
        {
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.02f);
            soul.Needs.Energy = Clamp01(soul.Needs.Energy - 0.005f);
        }

        // Winning gives more bits against bigger opponents. Losing costs no bits.
        public static int FinishFight(SoulData soul, bool won, string opponent, int opponentBits, int bitLimit, DateTime nowUtc)
        {
            if (!won)
            {
                soul.Needs.Mood = Clamp01(soul.Needs.Mood - 0.1f);
                return 0;
            }
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.15f);
            if (!soul.Memories.Exists(m => m.Event == "first_win"))
                SoulRules.AddMemory(soul, nowUtc, "first_win", opponent);
            return SoulRules.AddBits(soul, 3 + Math.Min(7, Math.Max(0, opponentBits) / 20), bitLimit);
        }

        static bool Spend(SoulData soul, float energy)
        {
            if (soul.Needs.Energy < energy) return false;
            soul.Needs.Energy = Clamp01(soul.Needs.Energy - energy);
            return true;
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
