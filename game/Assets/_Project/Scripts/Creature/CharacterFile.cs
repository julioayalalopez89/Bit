using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Bit.Creature
{
    // The text of one form (a file of Resources/Characters, or the player's own version of it), open for changes.
    // It keeps the comments and the order. Both drawing editors use it.
    public class CharacterFile
    {
        public const string EditedLine = "; edited by hand"; // tools/characters/make.py does not overwrite a file with this line

        // A drawing, or one picture of a drawing during an action.
        public class Block
        {
            public string Name;
            public string Standing;         // drawing used for actions that need standing legs, or null
            public CharacterAction? Action; // null = the drawing itself
            public char[][] Grid;           // rows of the same width; ' ' = empty
            public bool Changed;            // since the file was read; the rest is written as it was

            public int Bits
            {
                get
                {
                    int bits = 0;
                    foreach (var row in Grid)
                        foreach (char c in row)
                            if (!CharacterDrawing.IsEmpty(c)) bits++;
                    return bits;
                }
            }

            public string[] Rows => Array.ConvertAll(Grid, row => new string(row));
        }

        public readonly string Path;
        public readonly List<Block> Blocks = new List<Block>();
        readonly List<string> header = new List<string>();

        CharacterFile(string path) => Path = path;

        public static CharacterFile Load(string path) => Parse(path, File.ReadAllText(path));

        public static CharacterFile Parse(string path, string text)
        {
            var file = new CharacterFile(path);
            var rows = new List<string>();
            Block block = null;

            void Finish()
            {
                if (block == null) return;
                block.Grid = ToGrid(rows);
                file.Blocks.Add(block);
                rows.Clear();
            }

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("==", StringComparison.Ordinal))
                {
                    Finish();
                    block = ReadTitle(line.Substring(2));
                }
                else if (line.Length == 0) continue;
                else if (block != null) rows.Add(line);
                else file.header.Add(line);
            }
            Finish();
            return file;
        }

        static Block ReadTitle(string title)
        {
            var block = new Block();
            int at = title.IndexOf('@');
            if (at >= 0 && Enum.TryParse(title.Substring(at + 1).Trim(), true, out CharacterAction action))
            {
                block.Action = action;
                title = title.Substring(0, at);
            }
            string[] parts = title.Split('|');
            block.Name = parts[0].Trim();
            if (parts.Length > 1) block.Standing = parts[1].Trim();
            return block;
        }

        public static char[][] ToGrid(IList<string> rows)
        {
            int cols = 1;
            foreach (string row in rows) cols = Math.Max(cols, row.Length);
            var grid = new char[Math.Max(1, rows.Count)][];
            for (int r = 0; r < grid.Length; r++)
                grid[r] = (r < rows.Count ? rows[r].Replace('.', ' ') : "").PadRight(cols).ToCharArray();
            return grid;
        }

        public Block Drawing(string name) => Blocks.Find(b => b.Action == null && b.Name == name);
        public List<Block> Drawings() => Blocks.FindAll(b => b.Action == null);
        public List<Block> Pictures(string name, CharacterAction action) => Blocks.FindAll(b => b.Action == action && b.Name == name);

        // Puts a picture after another one, or after everything that belongs to the drawing.
        public Block AddPicture(string name, CharacterAction action, char[][] grid, Block after = null)
        {
            var block = new Block { Name = name, Action = action, Grid = grid };
            int index = after != null ? Blocks.IndexOf(after) : Blocks.FindLastIndex(b => b.Name == name);
            Blocks.Insert(index + 1, block);
            return block;
        }

        // One more empty cell on every side, so the middle stays where it is.
        public static void Grow(Block block)
        {
            int cols = block.Grid[0].Length + 2;
            var grid = new char[block.Grid.Length + 2][];
            for (int r = 0; r < grid.Length; r++)
                grid[r] = r == 0 || r == grid.Length - 1
                    ? new string(' ', cols).ToCharArray()
                    : (" " + new string(block.Grid[r - 1]) + " ").ToCharArray();
            block.Grid = grid;
            block.Changed = true;
        }

        // Without the empty rows and columns around it.
        static char[][] Crop(char[][] grid)
        {
            int top = int.MaxValue, bottom = -1, left = int.MaxValue, right = -1;
            for (int r = 0; r < grid.Length; r++)
                for (int c = 0; c < grid[r].Length; c++)
                {
                    if (grid[r][c] == ' ') continue;
                    top = Math.Min(top, r);
                    bottom = Math.Max(bottom, r);
                    left = Math.Min(left, c);
                    right = Math.Max(right, c);
                }
            if (bottom < 0) return grid;
            var small = new char[bottom - top + 1][];
            for (int r = 0; r < small.Length; r++) small[r] = new string(grid[top + r], left, right - left + 1).ToCharArray();
            return small;
        }

        public string ToText()
        {
            var text = new StringBuilder();
            foreach (string line in header) text.Append(line).Append('\n');
            foreach (var block in Blocks)
            {
                text.Append("== ").Append(block.Name);
                if (block.Standing != null) text.Append(" | ").Append(block.Standing);
                if (block.Action != null) text.Append(" @").Append(block.Action);
                text.Append('\n');

                if (block.Action != null)
                {
                    foreach (var row in block.Grid) text.Append(new string(row).Replace(' ', '.')).Append('\n');
                    continue;
                }

                // Its pictures are placed from its middle, so its size only changes while it has none.
                bool free = block.Changed && !Blocks.Exists(b => b.Action != null && b.Name == block.Name);
                var grid = free ? Crop(block.Grid) : block.Grid;
                bool wide = Array.Exists(grid, row => row[row.Length - 1] != ' ');
                for (int r = 0; r < grid.Length; r++)
                {
                    string row = new string(grid[r]).TrimEnd();
                    if (r == 0 && !wide) row = row.PadRight(grid[0].Length - 1) + ".";
                    text.Append(row.Length == 0 ? "." : row).Append('\n');
                }
            }
            return text.ToString();
        }

        public void Save()
        {
            if (!header.Contains(EditedLine)) header.Insert(0, EditedLine);
            string part = Path + ".part"; // written whole first, so a crash never leaves half a file
            File.WriteAllText(part, ToText());
            File.Copy(part, Path, true);
            File.Delete(part);
        }
    }
}
