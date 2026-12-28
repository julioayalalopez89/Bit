using System;
using System.Collections.Generic;
using System.Linq;

namespace Bit.Soul
{
    // A riddle for the player, made by chance: something to look at, a question and four answers. Only one is right.
    // Pure logic, no UnityEngine.
    public class Riddle
    {
        public string Question;
        public string[] Shown;   // the lines to look at
        public string[] Answers; // always 4, all different
        public int Right;

        const int Kinds = 3; // for each level

        // Level 1 = easy, 3 = hard.
        public static Riddle Make(int level, Random rng) => Make(level, rng.Next(Kinds), rng);

        public static Riddle Make(int level, int kind, Random rng)
        {
            switch ((Math.Max(1, Math.Min(3, level)) - 1) * Kinds + kind)
            {
                case 0: return Pattern(rng);
                case 1: return HowMany(rng);
                case 2: { int start = rng.Next(1, 10), add = rng.Next(2, 8); return Series(5, i => start + add * i, rng); }
                case 3: { int start = rng.Next(1, 6); return Series(5, i => start << i, rng); }
                case 4: { int start = rng.Next(1, 10), add = rng.Next(1, 4); return Series(5, i => start + add * i + i * (i - 1) / 2, rng); }
                case 5: return Counting(rng);
                case 6: return Sum(rng);
                case 7: return Change(rng);
                default: return TwoSeries(rng);
            }
        }

        static Riddle Pattern(Random rng)
        {
            // A piece of 3 or 4 digits that repeats. It has both digits, or it would be too easy.
            int length = rng.Next(3, 5);
            string piece;
            do piece = Digits(length, rng); while (!piece.Contains('0') || !piece.Contains('1') || piece == "0101" || piece == "1010");
            int shown = length * 2 + rng.Next(length);
            string all = string.Concat(Enumerable.Repeat(piece, 5));
            var answers = new List<string> { "00", "01", "10", "11" };
            return new Riddle
            {
                Question = "Which two come next?",
                Shown = new[] { Spaced(all.Substring(0, shown)) + "  ?  ?" },
                Answers = answers.ToArray(),
                Right = answers.IndexOf(all.Substring(shown, 2)),
            };
        }

        static Riddle HowMany(Random rng)
        {
            string a = Digits(9, rng), b = Digits(9, rng);
            return Number("How many 1s are there?", new[] { Spaced(a), Spaced(b) }, (a + b).Count(c => c == '1'), rng);
        }

        static Riddle Series(int shown, Func<int, int> at, Random rng) =>
            Number("Which number comes next?", new[] { string.Join("   ", Enumerable.Range(0, shown).Select(at)) + "   ?" }, at(shown), rng);

        // The player can find out how to count with 0 and 1 from the ones before it.
        static Riddle Counting(Random rng)
        {
            int last = rng.Next(5, 10);
            var lines = Enumerable.Range(last - 3, 4).Select(n => Binary(n) + "  =  " + n).ToList();
            lines.Add(Binary(last + 1) + "  =  ?");
            return Number("Which number is it?", lines.ToArray(), last + 1, rng);
        }

        // Each number is the sum of the two before it.
        static Riddle Sum(Random rng)
        {
            var all = new List<int> { rng.Next(1, 6), rng.Next(2, 8) };
            while (all.Count < 7) all.Add(all[all.Count - 1] + all[all.Count - 2]);
            return Series(6, i => all[i], rng);
        }

        // Every example is changed in the same way.
        static Riddle Change(Random rng)
        {
            Func<string, string> flip = s => new string(s.Select(c => c == '0' ? '1' : '0').ToArray()), turn = s => new string(s.Reverse().ToArray());
            var ways = new Func<string, string>[] { flip, turn, s => turn(flip(s)), s => s.Substring(1) + s[0] };
            var way = ways[rng.Next(ways.Length)];
            while (true)
            {
                // Only one of the ways may fit both examples, and each way has to give another answer.
                string a = Digits(4, rng), b = Digits(4, rng), c = Digits(4, rng);
                if (a == b || b == c || a == c || ways.Count(w => w(a) == way(a) && w(b) == way(b)) != 1) continue;
                var answers = ways.Select(w => w(c)).Distinct().ToArray();
                if (answers.Length < 4) continue;
                return Mixed("Which one comes out?", new[] { a + "  >  " + way(a), b + "  >  " + way(b), c + "  >  ?" }, answers, way(c), rng);
            }
        }

        // Two series that take turns.
        static Riddle TwoSeries(Random rng)
        {
            int a = rng.Next(1, 10), up = rng.Next(1, 5), b = rng.Next(30, 60), down = rng.Next(2, 7);
            return Series(7, i => i % 2 == 0 ? a + up * (i / 2) : b - down * (i / 2), rng);
        }

        static Riddle Number(string question, string[] shown, int right, Random rng)
        {
            var answers = new List<int> { right };
            int far = Math.Max(3, right / 8);
            while (answers.Count < 4)
            {
                int other = right + rng.Next(-far, far + 1);
                if (other >= 0 && !answers.Contains(other)) answers.Add(other);
            }
            return Mixed(question, shown, answers.Select(n => n.ToString()).ToArray(), right.ToString(), rng);
        }

        static Riddle Mixed(string question, string[] shown, string[] answers, string right, Random rng)
        {
            var mixed = answers.OrderBy(_ => rng.Next()).ToArray();
            return new Riddle { Question = question, Shown = shown, Answers = mixed, Right = Array.IndexOf(mixed, right) };
        }

        static string Digits(int count, Random rng) => new string(Enumerable.Range(0, count).Select(_ => rng.Next(2) == 0 ? '0' : '1').ToArray());
        static string Spaced(string digits) => string.Join(" ", digits.ToCharArray());
        static string Binary(int n) => Convert.ToString(n, 2);
    }
}
