using System;

namespace Bit.Battle
{
    public enum Move { Strike, Guard, Smash }

    public struct Turn
    {
        public Move Mine, Theirs;
        public int DamageToMe, DamageToThem;
    }

    // A turn-based fight between two characters. Both choose a move at the same time:
    // Strike beats Smash, Smash beats Guard, Guard beats Strike.
    // Before each turn the opponent shows what it seems to be planning, which is true more often than not.
    // Pure logic, no UnityEngine, so an online server can use the same rules later.
    public class Fight
    {
        public const double HintIsTrue = 0.6;

        public readonly int MyMaxHealth, TheirMaxHealth;
        public int MyHealth { get; private set; }
        public int TheirHealth { get; private set; }
        public Move Hint { get; private set; }

        readonly double hintIsTrue;
        readonly Random rng;
        readonly float myPower, theirPower;
        Move plan;

        public bool IsOver => MyHealth <= 0 || TheirHealth <= 0;
        public bool Won => TheirHealth <= 0; // if both fall, the player wins

        // A happy character hits harder. One with a good instinct reads the plan better.
        public const double GoodHintIsTrue = 0.75;

        public Fight(int myBits, float myMood, int theirBits, Random rng, double hintIsTrue = HintIsTrue)
        {
            this.hintIsTrue = hintIsTrue;
            this.rng = rng;
            MyHealth = MyMaxHealth = HealthFor(myBits);
            TheirHealth = TheirMaxHealth = HealthFor(theirBits);
            myPower = PowerFor(myBits) * (0.85f + 0.3f * Math.Max(0f, Math.Min(1f, myMood)));
            theirPower = PowerFor(theirBits);
            Prepare();
        }

        public static int HealthFor(int bits) => 20 + Math.Max(0, bits) / 5;
        static float PowerFor(int bits) => 5f + Math.Max(0, bits) / 25f;

        // A wild opponent of about the same size.
        public static int OpponentBits(int myBits, Random rng) =>
            Math.Max(5, (int)Math.Round(myBits * (0.8 + rng.NextDouble() * 0.35)));

        public static bool Beats(Move a, Move b) =>
            a == Move.Strike && b == Move.Smash || a == Move.Smash && b == Move.Guard || a == Move.Guard && b == Move.Strike;

        public Turn Play(Move mine)
        {
            var turn = new Turn { Mine = mine, Theirs = plan };
            if (IsOver) return turn;

            if (Beats(mine, plan)) turn.DamageToThem = Hit(myPower);
            else if (Beats(plan, mine)) turn.DamageToMe = Hit(theirPower);
            else if (mine != Move.Guard)
            {
                turn.DamageToThem = Math.Max(1, Hit(myPower) / 2);
                turn.DamageToMe = Math.Max(1, Hit(theirPower) / 2);
            }

            MyHealth = Math.Max(0, MyHealth - turn.DamageToMe);
            TheirHealth = Math.Max(0, TheirHealth - turn.DamageToThem);
            Prepare();
            return turn;
        }

        int Hit(float power) => (int)Math.Round(power + rng.NextDouble() * 2);

        void Prepare()
        {
            plan = (Move)rng.Next(3);
            Hint = rng.NextDouble() < hintIsTrue ? plan : (Move)(((int)plan + 1 + rng.Next(2)) % 3);
        }
    }
}
