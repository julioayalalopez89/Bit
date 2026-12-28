using System;

namespace Bit.Soul
{
    // How an ability is learned.
    public enum AbilityWay { Practice, Time, Riddle }
    public enum AbilityState { Locked, Open, Learned }

    public class Ability
    {
        public string Id, Name, Does, How;
        public string Needs;  // the ability before it, or null
        public AbilityWay Way;
        public float Hours;   // Time: with the game open
        public int Level;     // Riddle: 1 = easy
    }

    // The map of what a character can learn: three paths, and each ability opens the next one of its path.
    // Practice: the player asks for it with the light (TrickRules). Time: it learns alone while they are together.
    // Riddle: the player solves some riddles in a row (Riddle.cs).
    // What it learned is saved in the soul's tricks, whatever the way. Pure logic, no UnityEngine.
    public static class AbilityMap
    {
        public const string Spin = "spin", HighJump = "high_jump", Flip = "flip";
        public const string Hello = "hello", Loyal = "loyal", Endurance = "endurance";
        public const string Count = "count", Instinct = "instinct", Clever = "clever";

        public static readonly Ability[] All =
        {
            new Ability { Id = Spin, Name = "Spin", Way = AbilityWay.Practice, Does = "Turns around itself", How = "Draw a circle with the light" },
            new Ability { Id = HighJump, Name = "High jump", Needs = Spin, Way = AbilityWay.Practice, Does = "Jumps twice as high", How = "Move the light straight up and stop" },
            new Ability { Id = Flip, Name = "Flip", Needs = HighJump, Way = AbilityWay.Practice, Does = "Turns over in the air", How = "Shake the light from side to side" },
            new Ability { Id = Hello, Name = "Hello", Way = AbilityWay.Time, Hours = 0.15f, Does = "Says hello when you open the game", How = "Spend time together" },
            new Ability { Id = Loyal, Name = "Loyal", Needs = Hello, Way = AbilityWay.Time, Hours = 1f, Does = "Comes back when you lose sight of it", How = "Spend time together" },
            new Ability { Id = Endurance, Name = "Endurance", Needs = Loyal, Way = AbilityWay.Time, Hours = 3f, Does = "Its energy lasts 50% longer", How = "Spend time together" },
            new Ability { Id = Count, Name = "Count", Way = AbilityWay.Riddle, Level = 1, Does = "Tells you how many bits it has", How = "Solve 2 riddles in a row" },
            new Ability { Id = Instinct, Name = "Instinct", Needs = Count, Way = AbilityWay.Riddle, Level = 2, Does = "Reads its opponents better in a fight", How = "Solve 3 riddles in a row" },
            new Ability { Id = Clever, Name = "Clever", Needs = Instinct, Way = AbilityWay.Riddle, Level = 3, Does = "Learns new tricks faster", How = "Solve 4 riddles in a row" },
        };

        public static Ability Find(string id) => Array.Find(All, a => a.Id == id);
        public static int RiddlesFor(Ability ability) => ability.Level + 1;

        public static AbilityState StateOf(SoulData soul, Ability ability) =>
            TrickRules.Knows(soul, ability.Id) ? AbilityState.Learned
            : ability.Needs == null || TrickRules.Knows(soul, ability.Needs) ? AbilityState.Open : AbilityState.Locked;

        public static bool IsOpen(SoulData soul, string id) => StateOf(soul, Find(id)) != AbilityState.Locked;

        // 0..1
        public static float Progress(SoulData soul, Ability ability) =>
            StateOf(soul, ability) == AbilityState.Learned ? 1f
            : Math.Min(1f, (TrickRules.Find(soul, ability.Id)?.Skill ?? 0f) / (ability.Way == AbilityWay.Practice ? TrickRules.KnownSkill : 1f));

        // While the game is open. Returns the ability it has just learned, or null.
        public static Ability PassTime(SoulData soul, double seconds, DateTime nowUtc)
        {
            foreach (var ability in All)
            {
                if (ability.Way != AbilityWay.Time || StateOf(soul, ability) != AbilityState.Open) continue;
                var it = TrickRules.FindOrAdd(soul, ability.Id);
                it.Skill = Math.Min(1f, it.Skill + (float)(Math.Max(0, seconds) / 3600 / ability.Hours));
                if (it.Skill < 0.9999f) return null; // only one at a time
                TrickRules.Learn(soul, ability.Id, nowUtc);
                return ability;
            }
            return null;
        }

        // Call when the player has solved enough riddles. Returns false if it is not possible yet.
        public static bool SolveRiddles(SoulData soul, Ability ability, int solved, DateTime nowUtc)
        {
            if (ability.Way != AbilityWay.Riddle || StateOf(soul, ability) != AbilityState.Open || solved < RiddlesFor(ability)) return false;
            TrickRules.Learn(soul, ability.Id, nowUtc);
            return true;
        }
    }
}
