using System;
using System.Collections.Generic;
using System.Linq;

namespace Bit.Soul
{
    // The rules for how a soul changes: teaching, praise/correct, growth, absence.
    // Pure logic, no UnityEngine, so it can be tested and reused in other games.
    public static class SoulRules
    {
        public const float NewWordStrength = 0.35f;
        public const float RepeatGain = 0.35f;        // each repeat closes 35% of the gap to 1
        public const float KnownThreshold = 0.5f;     // a word counts as "known" from here
        public const int MaxWordLength = 24;

        public static readonly Dictionary<Stage, int> WordsForStage = new Dictionary<Stage, int>
        {
            { Stage.Bit, 0 },
            { Stage.Nibble, 5 },
            { Stage.Byte, 20 },
            { Stage.Kilobyte, 50 }
        };
        public const int MemoriesForKilobyte = 10;

        public static SoulData CreateNew(string name, DateTime nowUtc)
        {
            var soul = new SoulData
            {
                Name = string.IsNullOrWhiteSpace(name) ? "Bit" : name.Trim(),
                Born = nowUtc,
                LastSeen = nowUtc
            };
            soul.BehaviorWeights["wander"] = 0.5f;
            soul.BehaviorWeights["look_at_orb"] = 0.5f;
            soul.BehaviorWeights["ask_question"] = 0.3f;
            soul.BehaviorWeights["sleep"] = 0.2f;
            AddMemory(soul, nowUtc, "born", soul.Name);
            return soul;
        }

        public static int KnownWordCount(SoulData soul) =>
            soul.Knowledge.Count(k => k.Strength >= KnownThreshold);

        public static string NormalizeWord(string word)
        {
            if (word == null) return null;
            var w = word.Trim().ToLowerInvariant();
            return w.Length == 0 || w.Length > MaxWordLength ? null : w;
        }

        public class TeachResult
        {
            public bool Accepted;
            public bool IsNewWord;
            public bool BecameKnown;
            public float Strength;
            public bool StageChanged;
            public Stage Stage;
        }

        // The player names something: "this (target) is called (word)".
        public static TeachResult Teach(SoulData soul, string word, string target, DateTime nowUtc)
        {
            var result = new TeachResult { Stage = soul.Stage };
            var w = NormalizeWord(word);
            if (w == null || string.IsNullOrWhiteSpace(target)) return result;
            result.Accepted = true;

            var entry = soul.Knowledge.FirstOrDefault(k => k.Word == w && k.Target == target);
            bool wasKnown = entry != null && entry.Strength >= KnownThreshold;
            if (entry == null)
            {
                entry = new KnowledgeEntry { Word = w, Target = target, Strength = NewWordStrength, TimesTaught = 1, LearnedOn = nowUtc };
                soul.Knowledge.Add(entry);
                result.IsNewWord = true;
            }
            else
            {
                entry.Strength = Clamp01(entry.Strength + (1f - entry.Strength) * RepeatGain);
                entry.TimesTaught++;
            }
            result.Strength = entry.Strength;

            if (!wasKnown && entry.Strength >= KnownThreshold)
            {
                result.BecameKnown = true;
                if (KnownWordCount(soul) == 1) AddMemory(soul, nowUtc, "first_word", w);
            }

            // Learning feeds curiosity a little and lifts the mood.
            soul.Traits.Curiosity = Clamp01(soul.Traits.Curiosity + 0.01f);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.05f);

            result.StageChanged = UpdateStage(soul, nowUtc);
            result.Stage = soul.Stage;
            return result;
        }

        // Player reaction to the last thing Bit did.
        public static void Praise(SoulData soul, string action)
        {
            AdjustWeight(soul, action, +0.1f);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood + 0.1f);
            soul.Traits.Obedience = Clamp01(soul.Traits.Obedience + 0.01f);
        }

        public static void Correct(SoulData soul, string action)
        {
            AdjustWeight(soul, action, -0.1f);
            soul.Needs.Mood = Clamp01(soul.Needs.Mood - 0.05f);
            soul.Traits.Obedience = Clamp01(soul.Traits.Obedience + 0.02f);
        }

        // Call when the game opens. Records long absences as memories.
        public static void OnPlayerReturn(SoulData soul, DateTime nowUtc)
        {
            var away = nowUtc - soul.LastSeen;
            if (away.TotalDays >= 1)
            {
                int days = (int)away.TotalDays;
                AddMemory(soul, nowUtc, "player_absent", days + (days == 1 ? " day" : " days"));
                soul.Needs.Mood = Clamp01(soul.Needs.Mood - Math.Min(0.5f, days * 0.1f));
            }
            soul.LastSeen = nowUtc;
        }

        // Stages only go up. Returns true if the stage changed.
        public static bool UpdateStage(SoulData soul, DateTime nowUtc)
        {
            int known = KnownWordCount(soul);
            var next = soul.Stage;
            if (known >= WordsForStage[Stage.Nibble]) next = Max(next, Stage.Nibble);
            if (known >= WordsForStage[Stage.Byte]) next = Max(next, Stage.Byte);
            if (known >= WordsForStage[Stage.Kilobyte] && soul.Memories.Count >= MemoriesForKilobyte) next = Max(next, Stage.Kilobyte);
            if (next == soul.Stage) return false;
            soul.Stage = next;
            AddMemory(soul, nowUtc, "stage_up", next.ToString());
            return true;
        }

        // Gives bits up to a limit chosen by the game. Returns how many were really added.
        // A soul that already has more than the limit keeps them all.
        public static int AddBits(SoulData soul, int amount, int limit)
        {
            int added = Math.Max(0, Math.Min(amount, limit - soul.Bits));
            soul.Bits += added;
            return added;
        }

        public static void AddMemory(SoulData soul, DateTime nowUtc, string evt, string detail)
        {
            soul.Memories.Add(new Memory { Date = nowUtc, Event = evt, Detail = detail });
        }

        static void AdjustWeight(SoulData soul, string action, float delta)
        {
            if (string.IsNullOrWhiteSpace(action)) return;
            soul.BehaviorWeights.TryGetValue(action, out var w);
            soul.BehaviorWeights[action] = Math.Max(0.05f, Math.Min(1f, (w == 0 ? 0.5f : w) + delta));
        }

        static Stage Max(Stage a, Stage b) => a >= b ? a : b;
        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
