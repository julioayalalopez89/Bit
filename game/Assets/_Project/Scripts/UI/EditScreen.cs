using System;
using System.Collections.Generic;
using Bit.Creature;
using Bit.Soul;
using Bit.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.UI
{
    // The drawing editor inside the game: the player moves the bits of their character, in every size it has reached
    // and in every picture of its actions. It has to use exactly the bits the drawing has: erasing one gives it back
    // to the hand, painting uses one. So a new look never gives free bits.
    // It saves on the player's device (see CharacterForm.OwnPath), never in the soul or in the original drawings.
    public class EditScreen : MonoBehaviour
    {
        const int Move = -1; // the tool that moves the view instead of painting
        const int PictureCount = 6, PaletteColumns = 8;
        static readonly string[] ActionNames = { "Shape", "Idle", "Walk", "Jump", "Call", "Sleep" };
        static readonly Color Back = new Color(0.03f, 0.07f, 0.05f), Line = new Color(0.03f, 0.05f, 0.04f);
        const int CellPixels = 8;

        CharacterForm form;
        CharacterFile file;
        readonly List<string> undo = new List<string>();
        readonly Dictionary<string, int> allowed = new Dictionary<string, int>(); // the bits each picture must have
        string drawingName, message, sure, beforeStroke;
        float messageUntil;
        int action, frame, tool = 1, zoom = 1;
        Vector2 pan, lastPointer;
        Vector2Int lastCell;
        bool running, changed, playing, pressing;
        char paint;
        Texture2D picture;
        Color32[] pixels;

        public CharacterFile File => file;
        public CharacterFile.Block Current => Block();
        public int InHand => Block() != null ? Allowed(Block()) - Block().Bits : 0;

        CharacterAction Action => (CharacterAction)(action - 1);

        // Rows of the screen, from the top and from the bottom.
        static float U => GameUi.Unit;
        static Rect SizeRow(int i) => GameUi.Cell(GameUi.Top, U * 0.9f, i, 5);
        static Rect ActionCell(int i) => GameUi.Cell(GameUi.Top + U * 1.05f, U * 0.8f, i, ActionNames.Length);
        static Rect PictureCell(int i) => GameUi.Cell(GameUi.Top + U * 2f, U * 0.8f, i, 6);
        static Rect BottomCell(int i) => GameUi.Cell(GameUi.Bottom - U * 1.1f, U * 1.1f, i, 4);
        static Rect ToolCell(int i) => GameUi.Cell(GameUi.Bottom - U * (3.05f - 0.9f * (i / PaletteColumns)), U * 0.8f, i % PaletteColumns, PaletteColumns);
        static Rect MessageRow => new Rect(GameUi.Left, GameUi.Bottom - U * 3.75f, GameUi.Width, U * 0.65f);
        static Rect CanvasArea
        {
            get
            {
                float top = GameUi.Top + U * 2.95f;
                return new Rect(Screen.width * 0.02f, top, Screen.width * 0.96f, MessageRow.y - top);
            }
        }
        public static Rect ActionButton(int i) => ActionCell(i);
        public static Rect PictureButton(int i) => PictureCell(i);
        public static Rect BottomButton(int i) => BottomCell(i);
        public static Rect ToolButton(int i) => ToolCell(i);

        // The first tool moves the view; the others are the body parts, without the dark legs.
        static int ToolCount => PaletteColumns * 2 - 1;
        static int PartOfTool(int i) => i - 1;

        void Begin()
        {
            form = VoidSetup.Main.Form;
            running = true;
            tool = 1;
            Load();
            var soul = SoulKeeper.Instance.Soul;
            foreach (var d in Drawings())
                if (d.Bits <= soul.Bits || drawingName == null) drawingName = d.Name;
            Say("Erase bits and put them where you want");
        }

        void Load()
        {
            file = CharacterFile.Parse(null, CharacterForm.TextOf(form.Name));
            undo.Clear();
            allowed.Clear();
            changed = false;
            drawingName = null;
            action = frame = 0;
            zoom = 1;
            pan = Vector2.zero;
        }

        // Only the sizes the character has reached; all of them in test builds.
        List<CharacterFile.Block> Drawings()
        {
            var all = file.Drawings();
            all.Sort((a, b) => Allowed(a).CompareTo(Allowed(b)));
            if (Debug.isDebugBuild) return all;
            int bits = SoulKeeper.Instance.Soul.Bits;
            var reached = all.FindAll(d => Allowed(d) <= bits);
            return reached.Count > 0 ? reached : all.GetRange(0, 1);
        }

        string Key(CharacterFile.Block block) =>
            block.Action == null ? block.Name : block.Name + "@" + block.Action + file.Pictures(block.Name, block.Action.Value).IndexOf(block);

        int Allowed(CharacterFile.Block block)
        {
            string key = Key(block);
            if (!allowed.TryGetValue(key, out int bits)) allowed[key] = bits = block.Bits;
            return bits;
        }

        CharacterFile.Block Drawing() => file.Drawing(drawingName);

        CharacterFile.Block Block()
        {
            if (file == null || drawingName == null) return null;
            if (action == 0) return Drawing();
            var pictures = file.Pictures(drawingName, Action);
            return pictures.Count == 0 ? null : pictures[Mathf.Clamp(frame, 0, pictures.Count - 1)];
        }

        void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 3f;
        }

        // True on the second press in a row, so nothing is lost by accident.
        bool Sure(string what, string question)
        {
            bool yes = sure == what && Time.time < messageUntil;
            sure = yes ? null : what;
            if (!yes) Say(question);
            return yes;
        }

        void Remember() => Remember(file.ToText());

        void Remember(string before)
        {
            undo.Add(before);
            if (undo.Count > 60) undo.RemoveAt(0);
            changed = true;
        }

        void Update()
        {
            if (!GameScreen.Is(Screens.Edit)) return;
            if (!running) { Begin(); return; }

            if (playing && action > 0) frame = (int)(Time.time * 7f) % Mathf.Max(1, file.Pictures(drawingName, Action).Count);
            if (GameUi.PointerDown(out Vector2 p))
            {
                if (CanvasArea.Contains(p) && Block() != null) StartStroke(p);
                else Press(p);
                return;
            }
            var pointer = Pointer.current;
            if (pointer == null || !pointer.press.isPressed) { pressing = false; return; }
            if (pressing) Stroke(p);
        }

        void Press(Vector2 p)
        {
            string wasSure = sure;
            var drawings = Drawings();
            int size = Mathf.Max(0, drawings.FindIndex(d => d.Name == drawingName));
            if (SizeRow(0).Contains(p)) GoTo(drawings[(size + drawings.Count - 1) % drawings.Count].Name);
            else if (SizeRow(4).Contains(p)) GoTo(drawings[(size + 1) % drawings.Count].Name);

            for (int i = 0; i < ActionNames.Length; i++)
                if (ActionCell(i).Contains(p)) { action = i; frame = 0; playing = false; pan = Vector2.zero; }

            for (int i = 0; i < ToolCount; i++)
                if (ToolCell(i).Contains(p)) tool = i == 0 ? Move : PartOfTool(i);

            if (Block() == null)
            {
                if (CanvasArea.Contains(p)) MakePictures();
            }
            else PressPicture(p);

            if (BottomCell(0).Contains(p)) Undo();
            else if (BottomCell(1).Contains(p)) Restore();
            else if (BottomCell(2).Contains(p)) Save();
            else if (BottomCell(3).Contains(p)) Leave();
            if (sure == wasSure) sure = null; // any other press cancels the question
        }

        void GoTo(string name)
        {
            drawingName = name;
            frame = 0;
            playing = false;
            pan = Vector2.zero;
        }

        void PressPicture(Vector2 p)
        {
            int count = action > 0 ? file.Pictures(drawingName, Action).Count : 1;
            if (action > 0)
            {
                if (PictureCell(0).Contains(p)) { playing = false; frame = (frame + count - 1) % count; }
                else if (PictureCell(2).Contains(p)) { playing = false; frame = (frame + 1) % count; }
                else if (PictureCell(3).Contains(p)) playing = !playing;
            }
            if (PictureCell(4).Contains(p)) { zoom = zoom >= 4 ? 1 : zoom * 2; pan = Vector2.zero; }
            else if (PictureCell(5).Contains(p)) { Remember(); CharacterFile.Grow(Block()); }
        }

        // The drawing this action really uses: some sit, and stand up first.
        string Standing()
        {
            bool needsLegs = action > 0 && (Action == CharacterAction.Walk || Action == CharacterAction.Jump || Action == CharacterAction.Sleep);
            string name = needsLegs ? Drawing().Standing : null;
            return name != null && file.Drawing(name) != null ? name : null;
        }

        void MakePictures()
        {
            if (Standing() != null) { GoTo(Standing()); return; }
            var drawing = Drawing();
            if (InHandOf(drawing) != 0) { action = 0; Say("First place all the bits of the shape"); return; }
            Remember();
            var made = Character.MakePictures(form, new CharacterDrawing(drawing.Name, drawing.Rows, drawing.Standing), Action, PictureCount);
            foreach (var rows in made)
            {
                var block = file.AddPicture(drawing.Name, Action, CharacterFile.ToGrid(rows));
                allowed[Key(block)] = Allowed(drawing);
            }
            frame = 0;
            Say("Now every picture of this movement can be changed");
        }

        int InHandOf(CharacterFile.Block block) => Allowed(block) - block.Bits;

        void Undo()
        {
            if (undo.Count == 0) return;
            file = CharacterFile.Parse(null, undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
        }

        void Restore()
        {
            if (!Sure("restore", "Tap Original again to undo all your changes to this " + form.Name)) return;
            CharacterForm.DeleteOwn(form.Name);
            Apply();
            string keep = drawingName;
            Load();
            drawingName = file.Drawing(keep) != null ? keep : file.Drawings()[0].Name;
            Say("The original " + form.Name + " is back");
        }

        void Save()
        {
            foreach (var block in file.Blocks)
            {
                int left = InHandOf(block);
                if (left == 0) continue;
                GoTo(block.Name);
                action = block.Action == null ? 0 : (int)block.Action.Value + 1;
                if (action > 0) frame = file.Pictures(block.Name, Action).IndexOf(block);
                Say(left > 0 ? "Place " + left + (left == 1 ? " more bit" : " more bits") + " before saving" : "It has " + -left + " bits too many");
                return;
            }
            try { CharacterForm.SaveOwn(form.Name, file.ToText()); }
            catch (Exception e) { Debug.LogError("[Character] " + e); Say("It could not be saved"); return; }
            changed = false;
            Apply();
            Say("Saved");
        }

        // Shows the drawings as they are on the device now.
        void Apply()
        {
            CharacterForm.Reload();
            form = CharacterForm.Find(form.Name);
            VoidSetup.Main.Form = form;
            SoulKeeper.Instance.Save(); // on the web this also keeps the new file
        }

        void Leave()
        {
            if (changed && !Sure("leave", "Not saved. Tap Back again to leave without saving")) return;
            running = playing = false;
            GameScreen.Go(Screens.Home);
        }

        // Where the drawing is on the screen, and how big a cell is.
        Rect GridRect(CharacterFile.Block block, out float size)
        {
            Rect area = CanvasArea;
            int rows = block.Grid.Length, cols = block.Grid[0].Length;
            size = Mathf.Min(Mathf.Min(area.width / cols, area.height / rows), U) * zoom;
            float w = cols * size, h = rows * size;
            // The view never leaves the drawing.
            float maxX = Mathf.Max(0f, (w - area.width) * 0.5f), maxY = Mathf.Max(0f, (h - area.height) * 0.5f);
            pan = new Vector2(Mathf.Clamp(pan.x, -maxX, maxX), Mathf.Clamp(pan.y, -maxY, maxY));
            return new Rect(area.center.x - w * 0.5f + pan.x, area.center.y - h * 0.5f + pan.y, w, h);
        }

        public Vector2 CellCenter(int row, int col)
        {
            Rect grid = GridRect(Block(), out float size);
            return new Vector2(grid.x + (col + 0.5f) * size, grid.y + (row + 0.5f) * size);
        }

        Vector2Int CellAt(Vector2 p)
        {
            Rect grid = GridRect(Block(), out float size);
            return new Vector2Int(Mathf.FloorToInt((p.x - grid.x) / size), Mathf.FloorToInt((p.y - grid.y) / size));
        }

        void StartStroke(Vector2 p)
        {
            playing = false;
            sure = null;
            pressing = true;
            lastPointer = p;
            lastCell = CellAt(p);
            if (tool == Move) return;
            paint = DrawingParts.All[tool].mark;
            beforeStroke = file.ToText();
            Paint(lastCell);
        }

        void Stroke(Vector2 p)
        {
            if (tool == Move) { pan += p - lastPointer; lastPointer = p; return; }
            Vector2Int cell = CellAt(p);
            if (cell == lastCell) return;
            // A fast finger skips cells, so paint the line between them.
            int steps = Mathf.Max(Mathf.Abs(cell.x - lastCell.x), Mathf.Abs(cell.y - lastCell.y));
            for (int i = 1; i <= steps; i++)
                Paint(new Vector2Int(Mathf.RoundToInt(Mathf.Lerp(lastCell.x, cell.x, i / (float)steps)), Mathf.RoundToInt(Mathf.Lerp(lastCell.y, cell.y, i / (float)steps))));
            lastCell = cell;
        }

        void Paint(Vector2Int cell)
        {
            var block = Block();
            if (cell.y < 0 || cell.x < 0 || cell.y >= block.Grid.Length || cell.x >= block.Grid[0].Length) return;
            char old = block.Grid[cell.y][cell.x];
            if (old == paint) return;
            if (old == ' ' && InHandOf(block) <= 0) { Say("No bits in your hand. Erase one first"); return; }
            // One whole stroke is one step to undo, from its first change on.
            if (beforeStroke != null) { Remember(beforeStroke); beforeStroke = null; }
            block.Grid[cell.y][cell.x] = paint;
            block.Changed = true;
        }

        void OnGUI()
        {
            if (!GameUi.Drawing || !running || GameScreen.Current != Screens.Edit) return;
            GameUi.Fill(new Rect(0f, 0f, Screen.width, Screen.height), Back);
            Color color = GameUi.ColorOf(form);

            GameUi.Button(SizeRow(0), "<", null, color, false);
            GameUi.Button(SizeRow(4), ">", null, color, false);
            Rect name = SizeRow(1);
            name.xMax = SizeRow(3).xMax;
            GameUi.Text(name, form.Name + "   " + Allowed(Drawing()) + " bits", color, 0.5f);
            for (int i = 0; i < ActionNames.Length; i++) GameUi.Button(ActionCell(i), ActionNames[i], null, color, action == i);

            var block = Block();
            if (block == null) DrawNoPictures(color);
            else
            {
                if (action > 0)
                {
                    GameUi.Button(PictureCell(0), "<", null, color, false);
                    GameUi.Text(PictureCell(1), frame + 1 + " / " + file.Pictures(drawingName, Action).Count, color, 0.42f);
                    GameUi.Button(PictureCell(2), ">", null, color, false);
                    GameUi.Button(PictureCell(3), "Play", null, color, playing);
                }
                GameUi.Button(PictureCell(4), "Zoom " + zoom, null, color, zoom > 1);
                GameUi.Button(PictureCell(5), "+ Space", null, color, false);
                DrawCanvas(block);
            }

            int hand = block != null ? InHandOf(block) : 0;
            string text = Time.time < messageUntil ? message : hand > 0 ? "In your hand: " + hand + (hand == 1 ? " bit" : " bits") : ToolName();
            GameUi.Text(MessageRow, text, hand > 0 ? new Color(1f, 0.75f, 0.25f) : Color.white, 0.42f);
            DrawTools(color);
            GameUi.Button(BottomCell(0), "Undo", null, color, undo.Count > 0);
            GameUi.Button(BottomCell(1), "Original", null, color, false);
            GameUi.Button(BottomCell(2), "Save", null, color, changed);
            GameUi.Button(BottomCell(3), "Back", null, color, false);
        }

        string ToolName() => tool == Move ? "Move the view" : tool == 0 ? "Erase" : "Paint: " + DrawingParts.All[tool].name;

        void DrawNoPictures(Color color)
        {
            Rect area = CanvasArea;
            bool stands = Standing() != null;
            GameUi.Text(new Rect(GameUi.Left, area.center.y - U * 1.9f, GameUi.Width, U * 0.8f),
                stands ? "This shape stands up for this movement" : "This movement is automatic", Color.white, 0.45f);
            GameUi.Button(new Rect(GameUi.Left + GameUi.Width * 0.15f, area.center.y - U * 0.8f, GameUi.Width * 0.7f, U * 1.4f),
                stands ? "Go to that shape" : "Edit it", stands ? null : "turns it into " + PictureCount + " pictures", color);
        }

        void DrawTools(Color color)
        {
            for (int i = 0; i < ToolCount; i++)
            {
                Rect cell = ToolCell(i);
                int part = i == 0 ? Move : PartOfTool(i);
                if (part == tool) GameUi.Fill(new Rect(cell.x - U * 0.07f, cell.y - U * 0.07f, cell.width + U * 0.14f, cell.height + U * 0.14f), Color.white);
                if (i == 0) { GameUi.Fill(cell, Back); GameUi.Button(cell, "Move", null, color, false); }
                else if (part == 0) { GameUi.Fill(cell, DrawingParts.ColorOf(' ')); GameUi.Text(cell, "Erase", Color.white, 0.32f); }
                else
                {
                    Color fill = DrawingParts.ColorOf(DrawingParts.All[part].mark);
                    GameUi.Fill(cell, fill);
                    GameUi.Text(cell, ShortName(DrawingParts.All[part].mark), fill.grayscale > 0.45f ? Color.black : Color.white, 0.3f);
                }
            }
        }

        static string ShortName(char mark)
        {
            switch (mark)
            {
                case '#': return "Body";
                case 'd': return "Dark";
                case 'b': return "Bright";
                case 'h': return "Head";
                case '+': return "Ear";
                case 'n': return "Nose";
                case 'o': return "Eye";
                case 'j': return "Jaw";
                case 't': return "Tail";
                default: return "Leg " + mark;
            }
        }

        // One texture for the whole drawing: hundreds of separate cells would be slow on a phone.
        void DrawCanvas(CharacterFile.Block block)
        {
            int rows = block.Grid.Length, cols = block.Grid[0].Length, w = cols * CellPixels, h = rows * CellPixels;
            if (picture == null) picture = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (picture.width != w || picture.height != h) picture.Reinitialize(w, h);
            if (pixels == null || pixels.Length != w * h) pixels = new Color32[w * h];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    Color32 fill = DrawingParts.ColorOf(block.Grid[r][c]), line = Line;
                    for (int y = 0; y < CellPixels; y++)
                        for (int x = 0; x < CellPixels; x++)
                            pixels[(h - 1 - r * CellPixels - y) * w + c * CellPixels + x] = x == 0 || y == 0 ? line : fill;
                }
            picture.SetPixels32(pixels);
            picture.Apply(false);

            Rect area = CanvasArea, grid = GridRect(block, out _);
            GUI.BeginGroup(area);
            GUI.DrawTexture(new Rect(grid.x - area.x, grid.y - area.y, grid.width, grid.height), picture, ScaleMode.StretchToFill, false);
            GUI.EndGroup();
        }

        void OnDestroy()
        {
            if (picture != null) Destroy(picture);
        }
    }
}
