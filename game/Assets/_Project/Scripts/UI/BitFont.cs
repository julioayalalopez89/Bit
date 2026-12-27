using System;
using System.Collections.Generic;

namespace Bit.UI
{
    // Capital letters for words made of bits, as small as they can be read: 5 rows high and mostly 3 columns wide.
    // Small, because the wall's digits are big and a phone shows only about 40 columns of them.
    public static class BitFont
    {
        public const int Rows = 5, LineRows = 7;
        const int Space = 2;

        // The rows of each character from top to bottom, separated by /. # = a bit.
        static readonly Dictionary<char, string[]> Letters = Read(
            "A .#./#.#/###/#.#/#.#", "B ##./#.#/##./#.#/##.", "C .##/#../#../#../.##", "D ##./#.#/#.#/#.#/##.",
            "E ###/#../##./#../###", "F ###/#../##./#../#..", "G .###/#.../#.##/#..#/.###", "H #.#/#.#/###/#.#/#.#",
            "I ###/.#./.#./.#./###", "J ..#/..#/..#/#.#/.#.", "K #.#/#.#/##./#.#/#.#", "L #../#../#../#../###",
            "M #...#/##.##/#.#.#/#...#/#...#", "N #..#/##.#/#.##/#..#/#..#", "O ###/#.#/#.#/#.#/###", "P ###/#.#/###/#../#..",
            "Q ###/#.#/#.#/###/..#", "R ##./#.#/##./#.#/#.#", "S ###/#../###/..#/###", "T ###/.#./.#./.#./.#.",
            "U #.#/#.#/#.#/#.#/###", "V #.#/#.#/#.#/#.#/.#.", "W #...#/#...#/#.#.#/##.##/#...#", "X #.#/#.#/.#./#.#/#.#",
            "Y #.#/#.#/.#./.#./.#.", "Z ###/..#/.#./#../###",
            "0 ###/#.#/#.#/#.#/###", "1 .#./##./.#./.#./###", "2 ###/..#/###/#../###", "3 ###/..#/###/..#/###", "4 #.#/#.#/###/..#/..#",
            "5 ###/#../###/..#/###", "6 ###/#../###/#.#/###", "7 ###/..#/..#/..#/..#", "8 ###/#.#/###/#.#/###", "9 ###/#.#/###/..#/###",
            "! #/#/#/./#", "? ###/..#/.#./.../.#.", ". ././././#", ", ../../../.#/#.", ": ./#/./#/.", "' #/#/./././", "+ .../.#./###/.#./...", "- .../.../###/.../...");

        static Dictionary<char, string[]> Read(params string[] all)
        {
            var letters = new Dictionary<char, string[]>();
            foreach (string one in all) letters[one[0]] = one.Substring(2).Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            return letters;
        }

        // An unknown character is a question mark. Null = a space.
        static string[] Picture(char c)
        {
            if (c == ' ') return null;
            return Letters.TryGetValue(char.ToUpperInvariant(c), out var rows) ? rows : Letters['?'];
        }

        static int Columns(char c) => Picture(c)?[0].Length ?? Space;

        public static int Width(string text)
        {
            int width = 0;
            foreach (char c in text) width += Columns(c) + 1;
            return Math.Max(0, width - 1);
        }

        // Breaks a text between words, so no line is wider than this. A longer word gets its own line.
        // The lines are about as wide as each other, so no word is left alone at the end.
        public static List<string> Lines(string text, int mostColumns)
        {
            var best = Break(text, mostColumns);
            for (int columns = mostColumns - 1; columns > 0; columns--)
            {
                var narrower = Break(text, columns);
                if (narrower.Count > best.Count) break;
                best = narrower;
            }
            return best;
        }

        static List<string> Break(string text, int mostColumns)
        {
            var lines = new List<string>();
            string line = "";
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && Width(longer) > mostColumns) { lines.Add(line); longer = word; }
                line = longer;
            }
            if (line.Length > 0) lines.Add(line);
            return lines;
        }

        // Calls put(column, row) for each bit of a line. Row 0 is the top.
        public static void Draw(string line, Action<int, int> put)
        {
            int x = 0;
            foreach (char c in line)
            {
                string[] rows = Picture(c);
                if (rows != null)
                    for (int row = 0; row < Rows; row++)
                        for (int i = 0; i < rows[row].Length; i++)
                            if (rows[row][i] == '#') put(x + i, row);
                x += Columns(c) + 1;
            }
        }
    }
}
