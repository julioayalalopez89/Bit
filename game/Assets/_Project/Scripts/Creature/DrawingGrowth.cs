using System.Collections.Generic;

namespace Bit.Creature
{
    // Makes a drawing bigger until it has exactly the bits asked for, so a character grows with every bit and not only
    // when it reaches the next drawing. It repeats whole rows and columns where the shape changes least, keeping
    // its proportions, and puts the last few bits on top of the body. The original drawing does not change.
    public static class DrawingGrowth
    {
        public static CharacterDrawing Grow(CharacterDrawing drawing, int bits)
        {
            if (bits <= drawing.Bits) return drawing;
            var grown = new CharacterDrawing(drawing.Name, Grow(new List<string[]> { drawing.Rows }, bits, false)[0], drawing.Standing);
            foreach (var pair in drawing.Pictures)
                if (pair.Value.Count > 0) grown.Pictures[pair.Key] = Grow(pair.Value, bits, true);
            return grown;
        }

        // The pictures of one action grow in the same places, so they still fit each other.
        // keepMiddle = a row added on top is also added below, because pictures are placed by their middle.
        static List<string[]> Grow(List<string[]> pictures, int bits, bool keepMiddle)
        {
            var grids = Square(pictures);
            int rows = grids[0].Count, cols = grids[0][0].Count;
            float shape = cols / (float)rows;
            var rowUses = new List<int>(new int[rows]);
            var colUses = new List<int>(new int[cols]);
            while (true)
            {
                int row = Cheapest(grids, true, rowUses, bits), col = Cheapest(grids, false, colUses, bits);
                if (row < 0 && col < 0) break;
                bool tooWide = grids[0][0].Count / (float)grids[0].Count > shape;
                if (col < 0 || row >= 0 && tooWide) Repeat(grids, true, rowUses, row);
                else Repeat(grids, false, colUses, col);
            }

            var made = new List<string[]>();
            foreach (var grid in grids)
            {
                AddOnTop(grid, bits, keepMiddle);
                made.Add(grid.ConvertAll(r => new string(r.ToArray())).ToArray());
            }
            return made;
        }

        // All with the same size, each one in the middle.
        static List<List<List<char>>> Square(List<string[]> pictures)
        {
            int rows = 0, cols = 0;
            foreach (var picture in pictures)
            {
                rows = System.Math.Max(rows, picture.Length);
                foreach (string r in picture) cols = System.Math.Max(cols, r.Length);
            }
            var grids = new List<List<List<char>>>();
            foreach (var picture in pictures)
            {
                int width = 0;
                foreach (string r in picture) width = System.Math.Max(width, r.Length);
                int top = (rows - picture.Length) / 2, left = (cols - width) / 2;
                var grid = new List<List<char>>();
                for (int r = 0; r < rows; r++)
                {
                    var line = new List<char>();
                    for (int c = 0; c < cols; c++) line.Add(At(picture, r - top, c - left));
                    grid.Add(line);
                }
                grids.Add(grid);
            }
            return grids;
        }

        static char At(string[] rows, int r, int c) =>
            r < 0 || r >= rows.Length || c < 0 || c >= rows[r].Length || CharacterDrawing.IsEmpty(rows[r][c]) ? '.' : rows[r][c];

        static int Count(List<List<char>> grid)
        {
            int count = 0;
            foreach (var row in grid)
                foreach (char c in row)
                    if (c != '.') count++;
            return count;
        }

        // The row or column that can be repeated without going over the bits and without spoiling the face. -1 = none.
        static int Cheapest(List<List<List<char>>> grids, bool row, List<int> uses, int bits)
        {
            int best = -1;
            float bestCost = float.MaxValue;
            for (int i = 0; i < uses.Count; i++)
            {
                float cost = uses[i] * 30f; // spread over the whole body, so no part gets too long
                bool fits = true, any = false;
                foreach (var grid in grids)
                {
                    int added = 0, length = row ? grid[0].Count : grid.Count;
                    for (int k = 0; k < length; k++)
                    {
                        char c = row ? grid[i][k] : grid[k][i];
                        if (c == '.') continue;
                        added++;
                        if (c == 'o') cost += 40f;
                        else if (c == 'n' || c == 'j') cost += 12f;
                        else if (!row && IsLeg(c)) cost += 2f;
                        // A straight edge can be repeated and nobody notices it.
                        if (Edge(grid, row, i, k, -1) || Edge(grid, row, i, k, 1)) cost += 0.3f;
                    }
                    if (added > 0) any = true;
                    cost += 8f * (1f - added / (float)length); // thin parts, like a fin or a tail, grow last
                    if (Count(grid) + added > bits) { fits = false; break; }
                }
                if (!fits || !any || cost >= bestCost) continue;
                best = i;
                bestCost = cost;
            }
            return best;
        }

        static bool Edge(List<List<char>> grid, bool row, int i, int k, int side)
        {
            int n = i + side;
            if (n < 0 || n >= (row ? grid.Count : grid[0].Count)) return true;
            return (row ? grid[n][k] : grid[k][n]) == '.';
        }

        static void Repeat(List<List<List<char>>> grids, bool row, List<int> uses, int i)
        {
            foreach (var grid in grids)
            {
                if (row) grid.Insert(i, new List<char>(grid[i]));
                else
                    foreach (var line in grid) line.Insert(i, line[i]);
            }
            uses[i]++;
            uses.Insert(i, uses[i]);
        }

        // The bits left over lie on the back, from one side to the other, until there are enough for a whole row.
        static void AddOnTop(List<List<char>> grid, int bits, bool keepMiddle)
        {
            int left = bits - Count(grid);
            for (; left > 0; left--)
            {
                int bestR = -1, bestC = -1;
                float best = float.MinValue;
                for (int r = -1; r < grid.Count - 1; r++)
                    for (int c = 0; c < grid[0].Count; c++)
                    {
                        if (r >= 0 && grid[r][c] != '.') continue;
                        char under = grid[r + 1][c];
                        if (under == '.') continue;
                        bool above = r > 0 && grid[r - 1][c] != '.';
                        bool before = r >= 0 && c > 0 && grid[r][c - 1] != '.';
                        bool after = r >= 0 && c < grid[0].Count - 1 && grid[r][c + 1] != '.';
                        float score = under == '#' || under == 'd' || under == 'b' ? 10f : IsLeg(under) || under == 'n' || under == 'o' || under == 'j' ? -20f : 0f;
                        if (before || after) score += 6f;
                        if (above) score -= 15f;           // a gap inside the shape
                        if (before && after) score -= 4f;  // a narrow gap, like the one between two ears
                        if (r < 0) score -= 3f;
                        score += r * 0.01f - c * 0.001f;
                        if (score <= best) continue;
                        best = score;
                        bestR = r;
                        bestC = c;
                    }
                if (bestC < 0) return;
                char mark = grid[bestR + 1][bestC];
                if (mark == 'o' || mark == 'n' || mark == 'j') mark = '#';
                if (bestR < 0)
                {
                    grid.Insert(0, new List<char>(new string('.', grid[0].Count)));
                    if (keepMiddle) grid.Add(new List<char>(new string('.', grid[0].Count)));
                    bestR = 0;
                }
                grid[bestR][bestC] = mark;
            }
        }

        static bool IsLeg(char c) => c >= '1' && c <= '8';
    }
}
