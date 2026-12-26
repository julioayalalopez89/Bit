using System;
using System.IO;
using System.Linq;
using Bit.Soul;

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
