using System.Collections.Generic;
using UnityEngine;

namespace Bit.World
{
    // Draws a 3D image made of 0s and 1s, centered on this object, and turns it slowly from side to side.
    // Uses the picture if one is set (bright areas = bright glyphs, dark or transparent = empty),
    // otherwise the shape file. To add a new shape: make a .txt in Art/Shapes and drag it into Shape.
    // Needs its own GlyphRenderer, with Drift near 0 so the image stays sharp.
    [RequireComponent(typeof(GlyphRenderer))]
    public class GlyphImage : MonoBehaviour
    {
        [Tooltip("Optional. Any imported image; works best with a bright subject on a dark or transparent background.")]
        [SerializeField] Texture2D picture;
        [Tooltip("Use this when the picture has a dark subject on a light background.")]
        [SerializeField] bool invert = false;
        [Tooltip("How many glyphs tall the picture is. More = more detail.")]
        [SerializeField, Range(8, 120)] int pictureRows = 48;
        [Tooltip("Parts of the picture darker than this stay empty.")]
        [SerializeField, Range(0f, 1f)] float threshold = 0.15f;

        [Tooltip("Used when there is no picture. A .txt file from Art/Shapes:\n" +
                 "+ = wall, goes from front to back\n" +
                 "# = bright, sticks out of the front\n" +
                 ". = dim, sunk into the front\n" +
                 "* = bright, middle of the depth\n" +
                 "| = medium, middle of the depth\n" +
                 "space = empty")]
        [SerializeField] TextAsset shape;
        [Tooltip("Each character of the shape becomes a block of this many glyphs per side.")]
        [SerializeField, Range(1, 8)] int glyphsPerBlock = 1;

        [Tooltip("Height of the whole image in world units.")]
        [SerializeField] float height = 6f;
        [SerializeField] int seed = 2;

        [Header("3D")]
        [Tooltip("Thickness from front to back in world units. 0 = flat. On pictures, brighter parts stick out more.")]
        [SerializeField, Min(0f)] float depth = 2.2f;
        [Tooltip("Brightness of the back compared to the front.")]
        [SerializeField, Range(0f, 1f)] float backBrightness = 0.3f;
        [Tooltip("How far it turns to each side, in degrees. 0 = still.")]
        [SerializeField, Range(0f, 180f)] float turnAngle = 35f;
        [Tooltip("Seconds for one full turn left and right.")]
        [SerializeField, Min(0.1f)] float turnSeconds = 10f;

        // One character or pixel of the image. Depth goes from 0 (front) to 1 (back).
        struct Cell
        {
            public float brightness; // 0 = empty
            public float front, back;

            public Cell(float brightness, float front, float back)
            {
                this.brightness = brightness;
                this.front = front;
                this.back = back;
            }
        }

        Quaternion restRotation;

        void Start()
        {
            restRotation = transform.localRotation;
            if (picture == null && shape == null)
            {
                Debug.LogWarning("[GlyphImage] Set a Picture or a Shape file.", this);
                return;
            }
            Cell[,] cells = picture != null ? FromPicture() : FromShape();
            GetComponent<GlyphRenderer>().SetGlyphs(Build(cells));
        }

        void Update()
        {
            float yaw = turnAngle * Mathf.Sin(Time.time * 2f * Mathf.PI / turnSeconds);
            transform.localRotation = restRotation * Quaternion.Euler(0f, yaw, 0f);
        }

        // cells[row, column]; row 0 is the top. Deep cells become several glyphs, one behind the other.
        GlyphInstance[] Build(Cell[,] cells)
        {
            int rows = cells.GetLength(0), cols = cells.GetLength(1);
            float step = height / Mathf.Max(1, rows);
            var rng = new System.Random(seed);
            var glyphs = new List<GlyphInstance>();

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Cell cell = cells[r, c];
                    if (cell.brightness <= 0f) continue;

                    int layers = 1 + Mathf.RoundToInt((cell.back - cell.front) * depth / step);
                    for (int i = 0; i < layers; i++)
                    {
                        float d = layers == 1 ? cell.front : Mathf.Lerp(cell.front, cell.back, i / (layers - 1f));
                        glyphs.Add(new GlyphInstance
                        {
                            // The camera looks along +z, so the front is at -z.
                            position = new Vector3(
                                (c - (cols - 1) * 0.5f) * step,
                                ((rows - 1) * 0.5f - r) * step,
                                (d - 0.5f) * depth),
                            size = step,
                            glyph = rng.Next(2),
                            brightness = cell.brightness * Mathf.Lerp(1f, backBrightness, d),
                            phase = (float)rng.NextDouble(),
                            flicker = (float)rng.NextDouble(),
                        });
                    }
                }
            }
            return glyphs.ToArray();
        }

        Cell[,] FromShape()
        {
            string[] lines = shape.text.Replace("\r", "").TrimEnd('\n').Split('\n');
            int width = 0;
            foreach (string line in lines) width = Mathf.Max(width, line.Length);

            int n = glyphsPerBlock;
            var cells = new Cell[lines.Length * n, width * n];
            for (int r = 0; r < cells.GetLength(0); r++)
            {
                string line = lines[r / n];
                for (int c = 0; c < cells.GetLength(1); c++)
                    if (c / n < line.Length) cells[r, c] = FromChar(line[c / n]);
            }
            return cells;
        }

        static Cell FromChar(char c)
        {
            switch (c)
            {
                case '+': return new Cell(0.45f, 0f, 1f);
                case '#': return new Cell(1f, -0.12f, 0f);
                case '.': return new Cell(0.25f, 0.1f, 0.1f);
                case '*': return new Cell(1f, 0.4f, 0.6f);
                case '|': return new Cell(0.45f, 0.35f, 0.65f);
                default: return default;
            }
        }

        Cell[,] FromPicture()
        {
            int rows = pictureRows;
            int cols = Mathf.Clamp(Mathf.RoundToInt(rows * (float)picture.width / picture.height), 1, 240);
            Color32[] pixels = ReadScaled(picture, cols, rows);

            var cells = new Cell[rows, cols];
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Color p = pixels[(rows - 1 - r) * cols + c]; // pixel row 0 is the bottom
                    float light = invert ? 1f - p.grayscale : p.grayscale;
                    light *= p.a;
                    if (light >= threshold) cells[r, c] = new Cell(light, 1f - light, 1f - light);
                }
            }
            return cells;
        }

        // Shrinks the picture on the GPU, so it doesn't need "Read/Write" in its import settings.
        static Color32[] ReadScaled(Texture2D source, int width, int height)
        {
            RenderTexture previous = RenderTexture.active;
            int w = source.width, h = source.height;
            var current = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(source, current);

            // Halve until close to the target size: a single big jump would skip pixels.
            while (w != width || h != height)
            {
                w = Mathf.Max(width, w / 2);
                h = Mathf.Max(height, h / 2);
                var next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                next.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, next);
                RenderTexture.ReleaseTemporary(current);
                current = next;
            }

            RenderTexture.active = current;
            var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            Color32[] pixels = copy.GetPixels32();

            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(current);
            Destroy(copy);
            return pixels;
        }
    }
}
