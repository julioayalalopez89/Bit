using UnityEngine;

namespace Bit.World
{
    // Builds the tiny "0 | 1" texture in code, so there is no image file to import.
    // Two 8x8 cells side by side; each glyph is a 5x7 pixel bitmap. Point filtering keeps it crisp.
    public static class GlyphAtlas
    {
        const int Cell = 8;

        static readonly string[] Zero =
        {
            ".###.",
            "#...#",
            "#...#",
            "#...#",
            "#...#",
            "#...#",
            ".###.",
        };

        static readonly string[] One =
        {
            "..#..",
            ".##..",
            "..#..",
            "..#..",
            "..#..",
            "..#..",
            ".###.",
        };

        public static Texture2D Create()
        {
            var tex = new Texture2D(Cell * 2, Cell, TextureFormat.RGBA32, false)
            {
                name = "GlyphAtlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[Cell * 2 * Cell];
            Draw(pixels, Zero, 0);
            Draw(pixels, One, 1);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        static void Draw(Color32[] pixels, string[] rows, int cellIndex)
        {
            int width = Cell * 2;
            for (int r = 0; r < rows.Length; r++)
            {
                int y = Cell - 1 - r; // row 0 is the top; texture y=0 is the bottom
                for (int c = 0; c < rows[r].Length; c++)
                {
                    if (rows[r][c] != '#') continue;
                    int x = cellIndex * Cell + 1 + c;
                    pixels[y * width + x] = new Color32(255, 255, 255, 255);
                }
            }
        }
    }
}
