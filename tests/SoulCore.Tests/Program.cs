using System;
using System.IO;
using System.Linq;
using Bit.Battle;
using Bit.Soul;
using Bit.World;

// Tiny test runner for the soul core. Run: dotnet run
static class Program
{
    static int failed, passed;

    static void Check(bool ok, string name)
    {
        if (ok) { passed++; Console.WriteLine("  ok   " + name); }
        else { failed++; Console.WriteLine("  FAIL " + name); }
    }

    static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "bit-soul-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    static int Main()
    {
        var t0 = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

        Console.WriteLine("Rules");
        var soul = SoulRules.CreateNew("Bit", t0);
        Check(soul.Stage == Stage.Bit, "new soul starts as Bit");
        Check(soul.Memories.Count == 1 && soul.Memories[0].Event == "born", "new soul remembers being born");

        var r = SoulRules.Teach(soul, "  Orb ", "orb", t0);
        Check(r.Accepted && r.IsNewWord && !r.BecameKnown, "first teaching adds a word that is not known yet");
        Check(soul.Knowledge[0].Word == "orb", "words are trimmed and lowercased");
        r = SoulRules.Teach(soul, "orb", "orb", t0);
        Check(r.BecameKnown && SoulRules.KnownWordCount(soul) == 1, "second teaching makes the word known");
        Check(soul.Memories.Any(m => m.Event == "first_word" && m.Detail == "orb"), "first known word becomes a memory");
        Check(!SoulRules.Teach(soul, "   ", "orb", t0).Accepted, "empty words are rejected");
        Check(!SoulRules.Teach(soul, new string('a', 30), "orb", t0).Accepted, "too-long words are rejected");

        foreach (var w in new[] { "me", "light", "up", "down" })
        {
            SoulRules.Teach(soul, w, "self", t0);
            r = SoulRules.Teach(soul, w, "self", t0);
        }
        Check(r.StageChanged && soul.Stage == Stage.Nibble, "5 known words -> Nibble");
        Check(soul.Memories.Any(m => m.Event == "stage_up" && m.Detail == "Nibble"), "stage up is remembered");

        float before = soul.BehaviorWeights["wander"];
        SoulRules.Praise(soul, "wander");
        Check(soul.BehaviorWeights["wander"] > before, "praise raises the action weight");
        for (int i = 0; i < 20; i++) SoulRules.Correct(soul, "wander");
        Check(soul.BehaviorWeights["wander"] >= 0.05f, "weights never go below 0.05");

        SoulRules.OnPlayerReturn(soul, t0.AddDays(3));
        Check(soul.Memories.Last().Event == "player_absent" && soul.Memories.Last().Detail == "3 days", "absence of 3 days is remembered");

        Console.WriteLine("Store");
        var grown = SoulRules.CreateNew("Bit", t0);
        Check(grown.Bits == 1 && SoulRules.AddBits(grown, 5, 10) == 5 && grown.Bits == 6, "bits are added below the limit");
        Check(SoulRules.AddBits(grown, 9, 10) == 4 && grown.Bits == 10, "bits stop at the limit");
        Check(SoulRules.AddBits(grown, 1, 10) == 0 && SoulRules.AddBits(grown, -3, 20) == 0 && grown.Bits == 10, "no bits are added at the limit or taken away");
        grown.Bits = 300;
        Check(SoulRules.AddBits(grown, 1, 200) == 0 && grown.Bits == 300, "a soul above the limit keeps its bits");

        Console.WriteLine("Care");
        var pet = SoulRules.CreateNew("Bit", t0);
        Check(!CareRules.Feed(pet, 200, out int fed) && fed == 0 && pet.Bits == 1, "a full character does not eat");
        CareRules.PassTime(pet, 4 * 3600);
        Check(Math.Abs(pet.Needs.Energy - 0.5f) < 0.001f, "half of the energy is gone after 4 hours");
        Check(CareRules.Feed(pet, 200, out fed) && fed == 1 && pet.Bits == 2 && pet.Needs.Energy > 0.69f, "food gives energy and one bit");
        CareRules.PassAbsence(pet, t0.AddDays(30));
        Check(Math.Abs(pet.Needs.Energy - CareRules.LowestAfterAbsence) < 0.001f, "after a long absence it is hungry, not empty");
        Check(!CareRules.StartFight(pet) && CareRules.StartPlay(pet) && !CareRules.StartPlay(pet), "playing and fighting need energy");
        Check(CareRules.FinishPlay(pet, 9, 200) == 2 && CareRules.FinishPlay(pet, 100, 200) == 5 && CareRules.FinishPlay(pet, -5, 200) == 0, "catching bits gives bits, up to 5");
        int petBits = pet.Bits;
        Check(CareRules.FinishFight(pet, false, "Wolf", 100, 200, t0) == 0 && pet.Bits == petBits, "losing a fight costs no bits");
        Check(CareRules.FinishFight(pet, true, "Wolf", 100, 200, t0) == 8 && CareRules.FinishFight(pet, true, "Bear", 5, 200, t0) == 3
              && pet.Memories.Count(m => m.Event == "first_win") == 1, "winning gives bits and the first win is remembered");
        pet.Bits = 199;
        Check(CareRules.FinishFight(pet, true, "Wolf", 100, 200, t0) == 1 && pet.Bits == 200, "fights respect the offline limit");

        Console.WriteLine("Feelings");
        int[] Acts(float energy, float mood)
        {
            var one = SoulRules.CreateNew("Bit", t0);
            one.Needs.Energy = energy;
            one.Needs.Mood = mood;
            var chance = new Random(5);
            var counts = new int[6];
            for (int i = 0; i < 6000; i++) counts[(int)CareFeelings.NextAct(one, chance)]++;
            return counts;
        }
        int[] fine = Acts(0.8f, 0.6f), hungry = Acts(0.2f, 0.6f), sad = Acts(0.8f, 0.1f), happy = Acts(0.8f, 1f), tired = Acts(0.05f, 0.6f);
        Check(hungry[(int)Act.Call] > fine[(int)Act.Call] * 3, "a hungry character calls much more");
        Check(sad[(int)Act.TurnAway] > fine[(int)Act.TurnAway] * 5 && happy[(int)Act.Jump] > sad[(int)Act.Jump] * 5, "a sad one turns away, a happy one jumps");
        Check(tired[(int)Act.LieDown] > 3000 && tired[(int)Act.Walk] == 0, "a tired one mostly lies down");
        Check(fine.All(c => c > 0) && hungry.All(c => c > 0) && sad.All(c => c > 0) && happy.All(c => c > 0), "it can always do something unexpected");
        int[] Goals(float energy, float mood)
        {
            var one = SoulRules.CreateNew("Bit", t0);
            one.Needs.Energy = energy;
            one.Needs.Mood = mood;
            var chance = new Random(5);
            var counts = new int[4];
            for (int i = 0; i < 6000; i++) counts[(int)CareFeelings.NextGoal(one, chance)]++;
            return counts;
        }
        int[] calm = Goals(0.8f, 0.5f), starving = Goals(0.1f, 0.5f), lonely = Goals(0.8f, 0.05f), glad = Goals(0.8f, 1f);
        Check(calm[(int)Goal.Wander] > 3000 && starving[(int)Goal.Orb] > calm[(int)Goal.Orb] * 4, "a calm one explores, a hungry one looks for the orb");
        Check(lonely[(int)Goal.Away] > calm[(int)Goal.Away] * 5 && glad[(int)Goal.Player] > calm[(int)Goal.Player] * 2, "a sad one goes away, a happy one comes to the player");
        Check(calm.All(c => c > 0) && starving.All(c => c > 0) && lonely.All(c => c > 0) && glad.All(c => c > 0), "it can always go somewhere unexpected");
        double Share(int[] acts, Act act)
        {
            var chance = new Random(9);
            double all = 0, its = 0;
            for (int a = 0; a < acts.Length; a++)
                for (int i = 0; i < acts[a]; i++) { float s = CareFeelings.Seconds((Act)a, chance); all += s; if (a == (int)act) its += s; }
            return its / all;
        }
        Console.WriteLine($"       of the time: fine lies down {Share(fine, Act.LieDown):P0}, happy jumps {Share(happy, Act.Jump):P0} and lies down {Share(happy, Act.LieDown):P0}, hungry calls {Share(hungry, Act.Call):P0}, sad turns away {Share(sad, Act.TurnAway):P0}, tired lies down {Share(tired, Act.LieDown):P0}");
        Check(Share(happy, Act.LieDown) < 0.1 && Share(fine, Act.LieDown) < 0.1 && Share(tired, Act.LieDown) > 0.6, "only a tired one lies down most of the time");
        double shortest = 99, longest = 0;
        for (int seed = 0; seed < 300; seed++)
        {
            var one = SoulRules.CreateNew("Bit", t0);
            var chance = new Random(seed);
            double hours = 0;
            while (one.Needs.Energy > 0.3f)
            {
                CareFeelings.NextPace(chance, out float energyPace, out float moodPace, out float seconds);
                for (int m = 0; m < seconds / 60 && one.Needs.Energy > 0.3f; m++) { CareRules.PassTime(one, 60, energyPace, moodPace); hours += 1 / 60.0; }
            }
            shortest = Math.Min(shortest, hours);
            longest = Math.Max(longest, hours);
        }
        Console.WriteLine("       hungry after " + shortest.ToString("0.0") + " to " + longest.ToString("0.0") + " hours");
        Check(shortest > 2.5 && longest < 12 && longest > shortest * 1.4, "hunger comes at a different time every day");
        var picky = SoulRules.CreateNew("Bit", t0);
        int ate = 0, ateHungry = 0;
        var luck = new Random(3);
        for (int i = 0; i < 1000; i++)
        {
            picky.Needs.Energy = 0.8f;
            if (CareRules.Feed(picky, 200, out _, luck)) ate++;
            picky.Needs.Energy = 0.3f;
            if (CareRules.Feed(picky, 200, out _, luck)) ateHungry++;
        }
        Check(ate > 300 && ate < 700 && ateHungry == 1000, "it may refuse food when it is not hungry, never when it is");

        Console.WriteLine("Light and tricks");
        int[] Lights(float energy, float mood)
        {
            var one = SoulRules.CreateNew("Bit", t0);
            one.Needs.Energy = energy;
            one.Needs.Mood = mood;
            var chance = new Random(5);
            var counts = new int[3];
            for (int i = 0; i < 3000; i++) counts[(int)CareFeelings.NextLightMood(one, chance)]++;
            return counts;
        }
        int[] glowing = Lights(0.8f, 1f), afraid = Lights(0.8f, 0.05f), sleepy = Lights(0.1f, 0.6f);
        Check(glowing[(int)LightMood.Chase] > 2000 && glowing.All(c => c > 0), "a happy one mostly chases the light, but not always");
        Check(afraid[(int)LightMood.Hide] > 1500 && sleepy[(int)LightMood.Ignore] == 3000, "a sad one mostly hides from it, a tired one does not care");
        Check(SoulRules.CreateNew("Bit", t0).Tricks == null && !SoulStore.ToJson(SoulRules.CreateNew("Bit", t0)).Contains("tricks"), "no tricks are saved before the first practice");

        int fewest = 999, most = 0, tries = 0, rightFirst = 0, puzzled = 0, forgets = 0, knownGood = 0;
        for (int seed = 0; seed < 500; seed++)
        {
            var one = SoulRules.CreateNew("Bit", t0);
            var chance = new Random(seed);
            int n = 0;
            bool learned = false;
            while (!learned && n < 200)
            {
                var result = TrickRules.Practice(one, AbilityMap.Spin, chance, t0, out learned);
                if (n == 0) { if (result == TrickTry.Puzzled) puzzled++; if (result == TrickTry.Does) rightFirst++; }
                n++;
            }
            fewest = Math.Min(fewest, n);
            most = Math.Max(most, n);
            tries += n;
            if (!TrickRules.Knows(SoulStore.FromJson(SoulStore.ToJson(one)), AbilityMap.Spin) || one.Memories.Count(m => m.Event == "learned_trick") != 1) forgets++;
            if (TrickRules.Practice(one, AbilityMap.Spin, chance, t0, out learned) == TrickTry.Does && !learned) knownGood++;
        }
        Console.WriteLine("       learns to spin with " + fewest + " to " + most + " circles, " + (tries / 500f).ToString("0.0") + " on average");
        Check(puzzled == 500 && rightFirst == 0, "it never understands a new trick the first time");
        Check(fewest >= 3 && most <= 40 && tries / 500f > 5 && tries / 500f < 15, "it learns with practice");
        Check(forgets == 0, "a learned trick is saved in the soul and remembered once");
        Check(knownGood > 430 && knownGood < 500, "it does a trick it knows almost every time");

        bool Draws(Func<float, (float x, float y)> line, float seconds, int points)
        {
            var gesture = new CircleGesture();
            bool found = false;
            for (int i = 0; i <= points; i++) { var p = line(i / (float)points); found |= gesture.Add(p.x, p.y, seconds * i / points); }
            return found;
        }
        const float Round = 2f * MathF.PI;
        Check(Draws(u => (0.4f * MathF.Cos(u * Round), 0.4f * MathF.Sin(u * Round)), 1f, 40) && Draws(u => (0.3f - 0.4f * MathF.Cos(u * Round), 0.4f * MathF.Sin(u * Round)), 0.5f, 15), "a circle is seen in both directions, also a fast one");
        var shake = new Random(4);
        Check(Draws(u => (0.5f * MathF.Cos(u * Round) + 0.03f * (float)shake.NextDouble(), 0.3f * MathF.Sin(u * Round) + 0.03f * (float)shake.NextDouble()), 1.5f, 60), "a bad circle is seen too");
        Check(!Draws(u => (2f * u - 1f, 0.1f * MathF.Sin(u * 9f)), 1f, 60) && !Draws(u => (0.6f * MathF.Sin(u * Round * 2f), 0.02f * u), 1.5f, 80), "a line, or going from side to side, is not a circle");
        Check(!Draws(u => (0.4f * MathF.Cos(u * Round * 0.6f), 0.4f * MathF.Sin(u * Round * 0.6f)), 1f, 40) && !Draws(u => (0.4f * MathF.Cos(u * Round), 0.4f * MathF.Sin(u * Round)), 8f, 100)
              && !Draws(u => (0.08f * MathF.Cos(u * Round), 0.08f * MathF.Sin(u * Round)), 1f, 40), "half a circle, a very slow one or a tiny one does not count");

        (bool up, bool shake, bool circle) Signs(Func<float, (float x, float y)> line, float seconds, int points)
        {
            var lines = new LineGesture();
            var circles = new CircleGesture();
            bool up = false, shake = false, circle = false;
            for (int i = 0; i <= points + 30; i++) // then it stays still for a moment
            {
                var p = line(Math.Min(1f, i / (float)points));
                lines.Add(p.x, p.y, seconds * i / points, out bool u, out bool s);
                up |= u;
                shake |= s;
                circle |= circles.Add(p.x, p.y, seconds * i / points);
            }
            return (up, shake, circle);
        }
        Check(Signs(u => (0.05f * u, 0.9f * u - 0.4f), 0.4f, 24) == (true, false, false), "a line up is seen, and nothing else");
        Check(Signs(u => (0.4f * MathF.Sin(u * Round * 2.7f), 0.05f * u), 1.2f, 72) == (false, true, false), "shaking from side to side is seen, and nothing else");
        Check(Signs(u => (0.45f * MathF.Cos(u * Round), 0.45f * MathF.Sin(u * Round)), 0.9f, 54) == (false, false, true), "a circle is not a line or shaking");
        Check(Signs(u => (0.9f * u, 0.3f * u), 0.4f, 24) == (false, false, false) && Signs(u => (0f, 0.4f - 0.9f * u), 0.4f, 24) == (false, false, false), "a line to the side or down is nothing");

        Console.WriteLine("Map of abilities");
        var student = SoulRules.CreateNew("Bit", t0);
        Check(AbilityMap.All.All(a => a.Needs == null || AbilityMap.Find(a.Needs) != null) && AbilityMap.All.Select(a => a.Id).Distinct().Count() == AbilityMap.All.Length, "the map has no broken ways");
        Check(AbilityMap.All.Count(a => AbilityMap.StateOf(student, a) == AbilityState.Open) == 3, "at the start one ability of each path is open");
        Ability got = null;
        double together = 0;
        while (got == null && together < 7200) { got = AbilityMap.PassTime(student, 1, t0); together++; }
        Check(got?.Id == AbilityMap.Hello && Math.Abs(together - 540) < 15, "it learns to say hello after 9 minutes together, second by second");
        for (int i = 0; i < 5 * 3600; i++) AbilityMap.PassTime(student, 1, t0);
        Check(TrickRules.Knows(student, AbilityMap.Loyal) && TrickRules.Knows(student, AbilityMap.Endurance), "time together teaches the whole path");
        student.Needs.Energy = 1f;
        CareRules.PassTime(student, 4 * 3600);
        Check(Math.Abs(student.Needs.Energy - 2f / 3f) < 0.001f, "with endurance its energy lasts 50% longer");
        Ability count = AbilityMap.Find(AbilityMap.Count), instinct = AbilityMap.Find(AbilityMap.Instinct);
        Check(!AbilityMap.SolveRiddles(student, instinct, 9, t0) && !AbilityMap.SolveRiddles(student, count, 1, t0) && AbilityMap.SolveRiddles(student, count, 2, t0)
              && AbilityMap.StateOf(student, instinct) == AbilityState.Open, "riddles open the next ability only in order and when enough are solved");
        Check(TrickRules.Knows(SoulStore.FromJson(SoulStore.ToJson(student)), AbilityMap.Count), "what it learned is saved");
        int Circles(bool clever)
        {
            int all = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var one = SoulRules.CreateNew("Bit", t0);
                if (clever) TrickRules.Learn(one, AbilityMap.Clever, t0);
                var chance = new Random(seed);
                bool learned = false;
                while (!learned) { TrickRules.Practice(one, AbilityMap.Spin, chance, t0, out learned); all++; }
            }
            return all;
        }
        Check(Circles(true) < Circles(false) * 0.85, "a clever one learns tricks faster");
        int trueHints = 0;
        for (int i = 0; i < 4000; i++) { var f = new Fight(100, 0.5f, 100, new Random(i), Fight.GoodHintIsTrue); var hint = f.Hint; if (f.Play(Move.Guard).Theirs == hint) trueHints++; }
        Check(trueHints > 2850 && trueHints < 3150, "with instinct the plan it reads is true 75% of the time");

        Console.WriteLine("Riddles");
        for (int level = 1; level <= 3; level++)
            for (int kind = 0; kind < 3; kind++)
            {
                bool fine4 = true;
                Riddle example = null;
                var places = new int[4];
                for (int seed = 0; seed < 3000; seed++)
                {
                    example = Riddle.Make(level, kind, new Random(seed));
                    fine4 &= example.Answers.Length == 4 && example.Answers.Distinct().Count() == 4 && example.Right >= 0 && example.Right < 4;
                    places[example.Right]++;
                }
                Console.WriteLine("       " + string.Join(" | ", example.Shown) + "   " + example.Question + "  " + string.Join(", ", example.Answers) + "  (" + example.Answers[example.Right] + ")");
                Check(fine4 && places.All(n => n > 400), "level " + level + " kind " + (kind + 1) + ": four different answers, one is right, in any place");
            }

        Console.WriteLine("Fight");
        Check(Fight.Beats(Move.Strike, Move.Smash) && Fight.Beats(Move.Smash, Move.Guard) && Fight.Beats(Move.Guard, Move.Strike)
              && !Fight.Beats(Move.Strike, Move.Guard) && !Fight.Beats(Move.Strike, Move.Strike), "each move beats one other");
        foreach (int size in new[] { 1, 50, 200, 500 })
        {
            int smart = 0, random = 0, mostTurns = 0;
            var rng = new Random(size);
            for (int i = 0; i < 1000; i++)
            {
                foreach (bool readsHint in new[] { true, false })
                {
                    var fight = new Fight(size, 0.5f, Fight.OpponentBits(size, rng), rng);
                    int turns = 0;
                    while (!fight.IsOver && turns < 200)
                    {
                        var answer = fight.Hint == Move.Strike ? Move.Guard : fight.Hint == Move.Guard ? Move.Smash : Move.Strike;
                        fight.Play(readsHint ? answer : (Move)rng.Next(3));
                        turns++;
                    }
                    mostTurns = Math.Max(mostTurns, turns);
                    if (fight.Won) { if (readsHint) smart++; else random++; }
                }
            }
            Check(smart > 800 && random > 350 && random < 750 && mostTurns < 60,
                  size + " bits: reading the opponent wins " + smart / 10 + "%, random moves " + random / 10 + "%, longest " + mostTurns + " turns");
        }

        Console.WriteLine("Files");
        var dir = TempDir();
        var store = new SoulStore(dir);
        Check(store.Load(t0).Source == SoulStore.LoadSource.None, "first launch: no soul");

        store.Save(soul, t0);
        var loaded = store.Load(t0);
        Check(loaded.Source == SoulStore.LoadSource.Main && loaded.Soul.Name == "Bit"
              && loaded.Soul.Stage == Stage.Nibble && loaded.Soul.Knowledge.Count == soul.Knowledge.Count,
              "save then load gives the same soul");
        Check(loaded.Soul.Form == null && !File.ReadAllText(Path.Combine(dir, "soul.json")).Contains("\"form\""), "no form is saved until the player chooses one");
        var formDir = TempDir();
        soul.Form = "Sea Turtle";
        new SoulStore(formDir).Save(soul, t0);
        Check(new SoulStore(formDir).Load(t0).Soul.Form == "Sea Turtle", "the chosen form is saved");
        soul.Form = null;
        Directory.Delete(formDir, true);
        Check(loaded.Soul.Born == t0 && loaded.Soul.Born.Kind == DateTimeKind.Utc, "dates survive as UTC");
        Check(File.ReadAllText(Path.Combine(dir, "soul.json")).Contains("\"stage\": \"Nibble\""), "stage is saved as text, readable from Python");

        store.Save(soul, t0.AddMinutes(1));
        Check(store.BackupsNewestFirst().Length == 1, "a backup is made on the first save over an existing soul");
        store.Save(soul, t0.AddMinutes(2));
        Check(store.BackupsNewestFirst().Length == 1, "no new backup before the interval");
        store.Save(soul, t0.AddMinutes(20), forceBackup: false);
        Check(store.BackupsNewestFirst().Length == 2, "new backup after the interval");
        for (int i = 0; i < 15; i++) store.Save(soul, t0.AddHours(1 + i), forceBackup: true);
        Check(store.BackupsNewestFirst().Length == 10, "only the last 10 backups are kept");

        File.WriteAllText(Path.Combine(dir, "soul.json"), "{ broken json");
        var recovered = store.Load(t0.AddDays(1));
        Check(recovered.Source == SoulStore.LoadSource.Backup && recovered.Soul != null && recovered.Soul.Name == "Bit", "corrupt soul.json -> loads newest backup");
        Check(Directory.GetFiles(dir, "soul.corrupt-*.json").Length == 1, "corrupt file is kept aside, not deleted");

        var dir2 = TempDir();
        File.WriteAllText(Path.Combine(dir2, "soul.json"), "{ \"schemaVersion\": 99, \"name\": \"Future\" }");
        var future = new SoulStore(dir2).Load(t0);
        Check(future.Soul == null && future.Error.StartsWith("newer") && File.Exists(Path.Combine(dir2, "soul.json")),
              "soul from a newer game version is refused and left untouched");

        Directory.Delete(dir, true);
        Directory.Delete(dir2, true);

        Console.WriteLine();
        Console.WriteLine(passed + " passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }
}
