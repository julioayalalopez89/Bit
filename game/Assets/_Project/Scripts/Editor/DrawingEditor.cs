using System;
using System.Collections.Generic;
using System.IO;
using Bit.Creature;
using Bit.World;
using UnityEditor;
using UnityEngine;

namespace Bit.EditorTools
{
    // Bit > Drawing Editor: change every bit of every drawing, and of every picture of an action, by hand.
    // Left click or drag paints with the chosen part, right click erases, Alt + click takes the part under the mouse.
    // Saving changes the .txt file of the form; if the game is playing, the character changes at once.
    public class DrawingEditor : EditorWindow
    {
        const string Folder = "Assets/_Project/Resources/Characters";
        const float SideWidth = 190f;

        static readonly string[] ActionNames = { "Base drawing", "Idle", "Walk", "Jump", "Call", "Sleep" };

        [SerializeField] string formName = "Dog", drawingName, unsavedText;
        [SerializeField] int action;       // 0 = the base drawing, 1 = the first CharacterAction...
        [SerializeField] int frame, part = 1, pictureCount = 6;

        CharacterFile file;
        readonly List<string> undo = new List<string>();
        string[] names = new string[0];
        Vector2 scroll;
        bool playing, painting;
        char paint;

        [MenuItem("Bit/Drawing Editor")]
        public static void Open()
        {
            var window = GetWindow<DrawingEditor>("Drawing Editor");
            window.minSize = new Vector2(620f, 460f);
        }

        CharacterAction Action => (CharacterAction)(action - 1);
        string PathOf(string form) => Folder + "/" + form + ".txt";

        void OnEnable()
        {
            saveChangesMessage = "Save the changes to this drawing?";
            names = Array.ConvertAll(Directory.GetFiles(Folder, "*.txt"), Path.GetFileNameWithoutExtension);
            Array.Sort(names, string.CompareOrdinal);
            if (Array.IndexOf(names, formName) < 0 && names.Length > 0) formName = names[0];
            // Changes that were not saved survive when Unity compiles.
            if (!string.IsNullOrEmpty(unsavedText)) { file = CharacterFile.Parse(PathOf(formName), unsavedText); hasUnsavedChanges = true; }
            else Load(formName);
        }

        public void Load(string form)
        {
            formName = form;
            unsavedText = null;
            undo.Clear();
            hasUnsavedChanges = false;
            file = File.Exists(PathOf(form)) ? CharacterFile.Load(PathOf(form)) : null;
            frame = 0;
        }

        public void Show(string drawing, int whichAction, int whichFrame)
        {
            drawingName = drawing;
            action = whichAction;
            frame = whichFrame;
            Repaint();
        }

        public override void SaveChanges()
        {
            file.Save();
            unsavedText = null;
            AssetDatabase.ImportAsset(PathOf(formName));
            CharacterForm.Reload();
            if (Application.isPlaying && VoidSetup.Main != null && VoidSetup.Main.Form.Name == formName)
                VoidSetup.Main.Form = CharacterForm.Find(formName);
            base.SaveChanges();
        }

        public override void DiscardChanges()
        {
            Load(formName);
            base.DiscardChanges();
        }

        // Call before every change.
        void Remember()
        {
            undo.Add(file.ToText());
            if (undo.Count > 100) undo.RemoveAt(0);
        }

        void Changed()
        {
            unsavedText = file.ToText();
            hasUnsavedChanges = true;
            Repaint();
        }

        void Undo()
        {
            if (undo.Count == 0) return;
            file = CharacterFile.Parse(file.Path, undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            Changed();
        }

        // False if the player still has to decide what to do with unsaved changes.
        bool CanLeave()
        {
            if (!hasUnsavedChanges) return true;
            int answer = EditorUtility.DisplayDialogComplex("Drawing Editor", "Save the changes to " + formName + "?", "Save", "Cancel", "Don't save");
            if (answer == 0) SaveChanges();
            return answer != 1;
        }

        void Update()
        {
            if (playing) Repaint();
        }

        void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && (e.control || e.command) && (e.keyCode == KeyCode.Z || e.keyCode == KeyCode.S))
            {
                if (e.keyCode == KeyCode.Z) Undo();
                else if (hasUnsavedChanges) SaveChanges();
                e.Use();
            }

            Toolbar();
            if (file == null || file.Drawings().Count == 0) { EditorGUILayout.HelpBox("This file has no drawings.", MessageType.Warning); return; }

            if (File.Exists(CharacterForm.OwnPath(formName))) OwnVersion();
            var drawing = file.Drawing(drawingName) ?? file.Drawings()[0];
            drawingName = drawing.Name;
            var pictures = action == 0 ? new List<CharacterFile.Block> { drawing } : file.Pictures(drawing.Name, Action);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(SideWidth))) Palette();
                using (new EditorGUILayout.VerticalScope())
                {
                    if (pictures.Count == 0) { NoPictures(drawing); return; }
                    if (playing && pictures.Count > 1) frame = (int)(EditorApplication.timeSinceStartup * 8) % pictures.Count;
                    frame = Mathf.Clamp(frame, 0, pictures.Count - 1);
                    if (PictureBar(drawing, pictures)) return; // the list changed
                    Canvas(pictures[frame]);
                }
            }
        }

        // The editor inside the game saves the player's version on this computer, and the game shows that one.
        void OwnVersion()
        {
            EditorGUILayout.HelpBox("You changed " + formName + " inside the game. On this computer the game shows that version, not this file.", MessageType.Warning);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Use the game's version here", GUILayout.Width(200f)))
                {
                    Remember();
                    file = CharacterFile.Parse(PathOf(formName), File.ReadAllText(CharacterForm.OwnPath(formName)));
                    Changed();
                    SaveChanges();
                    CharacterForm.DeleteOwn(formName);
                }
                if (GUILayout.Button("Delete the game's version", GUILayout.Width(200f)) &&
                    EditorUtility.DisplayDialog("Drawing Editor", "Delete the changes you made to " + formName + " inside the game?", "Delete", "Cancel"))
                {
                    CharacterForm.DeleteOwn(formName);
                    CharacterForm.Reload();
                }
            }
        }

        void Toolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                int old = Array.IndexOf(names, formName);
                int chosen = EditorGUILayout.Popup(old, names, EditorStyles.toolbarPopup, GUILayout.Width(110f));
                if (chosen != old && CanLeave()) Load(names[chosen]);

                if (file != null)
                {
                    var drawings = file.Drawings();
                    drawings.Sort((a, b) => a.Bits.CompareTo(b.Bits));
                    var labels = drawings.ConvertAll(d => d.Bits + " bits" + (d.Name.EndsWith(" bits", StringComparison.Ordinal) ? "" : " - " + d.Name)).ToArray();
                    int index = Mathf.Max(0, drawings.FindIndex(d => d.Name == drawingName));
                    int next = EditorGUILayout.Popup(index, labels, EditorStyles.toolbarPopup, GUILayout.Width(150f));
                    if (next < drawings.Count) drawingName = drawings[next].Name;
                }
                int nextAction = EditorGUILayout.Popup(action, ActionNames, EditorStyles.toolbarPopup, GUILayout.Width(110f));
                if (nextAction != action) { action = nextAction; frame = 0; }

                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(undo.Count == 0))
                    if (GUILayout.Button("Undo", EditorStyles.toolbarButton, GUILayout.Width(50f))) Undo();
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                {
                    if (GUILayout.Button("Discard", EditorStyles.toolbarButton, GUILayout.Width(60f)) &&
                        EditorUtility.DisplayDialog("Drawing Editor", "Throw away the changes to " + formName + " since the last save?", "Throw away", "Cancel")) DiscardChanges();
                    if (GUILayout.Button("Save", EditorStyles.toolbarButton, GUILayout.Width(50f))) SaveChanges();
                }
            }
        }

        void Palette()
        {
            GUILayout.Label("Paint with", EditorStyles.boldLabel);
            for (int i = 0; i < DrawingParts.All.Length; i++)
            {
                Rect row = GUILayoutUtility.GetRect(SideWidth - 10f, 19f);
                if (i == part) EditorGUI.DrawRect(row, new Color(0.25f, 0.45f, 0.75f, 0.6f));
                EditorGUI.DrawRect(new Rect(row.x + 4f, row.y + 3f, 13f, 13f), DrawingParts.ColorOf(DrawingParts.All[i].mark));
                GUI.Label(new Rect(row.x + 24f, row.y, row.width - 24f, row.height), DrawingParts.All[i].name);
                if (Event.current.type == EventType.MouseDown && row.Contains(Event.current.mousePosition)) { part = i; Event.current.Use(); Repaint(); }
            }
            GUILayout.Space(6f);
            GUILayout.Label("Left click: paint\nRight click: erase\nAlt + click: take this part\nCtrl + Z: undo", EditorStyles.miniLabel);
        }

        void NoPictures(CharacterFile.Block drawing)
        {
            bool needsLegs = Action == CharacterAction.Walk || Action == CharacterAction.Jump || Action == CharacterAction.Sleep;
            if (needsLegs && drawing.Standing != null && file.Drawing(drawing.Standing) != null)
            {
                EditorGUILayout.HelpBox("For this action, this drawing stands up and uses \"" + drawing.Standing + "\".", MessageType.Info);
                if (GUILayout.Button("Go to " + drawing.Standing, GUILayout.Width(200f))) drawingName = drawing.Standing;
                return;
            }
            EditorGUILayout.HelpBox("The game makes this movement by code, so it has no pictures yet. You can turn it into pictures and change every bit. " +
                "From then on the game plays your pictures for this size.", MessageType.Info);
            pictureCount = EditorGUILayout.IntSlider("Pictures", pictureCount, 2, 12);
            if (GUILayout.Button("Make pictures", GUILayout.Width(200f))) MakePictures(drawing);
        }

        public void MakePictures(CharacterFile.Block drawing)
        {
            var form = CharacterForm.Find(formName); // for the way it moves
            var made = Character.MakePictures(form, new CharacterDrawing(drawing.Name, drawing.Rows, drawing.Standing), Action, pictureCount);
            Remember();
            foreach (var rows in made) file.AddPicture(drawing.Name, Action, CharacterFile.ToGrid(rows));
            frame = 0;
            Changed();
        }

        bool PictureBar(CharacterFile.Block drawing, List<CharacterFile.Block> pictures)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (action != 0)
                {
                    if (GUILayout.Button("<", GUILayout.Width(26f))) { playing = false; frame = (frame + pictures.Count - 1) % pictures.Count; }
                    GUILayout.Label("Picture " + (frame + 1) + " / " + pictures.Count, GUILayout.Width(90f));
                    if (GUILayout.Button(">", GUILayout.Width(26f))) { playing = false; frame = (frame + 1) % pictures.Count; }
                    playing = GUILayout.Toggle(playing, "Play", "Button", GUILayout.Width(46f));
                    if (GUILayout.Button("Copy", GUILayout.Width(46f)))
                    {
                        Remember();
                        file.AddPicture(drawing.Name, Action, Array.ConvertAll(pictures[frame].Grid, row => (char[])row.Clone()), pictures[frame]);
                        frame++;
                        Changed();
                        return true;
                    }
                    if (GUILayout.Button(pictures.Count > 1 ? "Delete" : "Back to code", GUILayout.Width(pictures.Count > 1 ? 52f : 90f)))
                    {
                        Remember();
                        file.Blocks.Remove(pictures[frame]);
                        Changed();
                        return true;
                    }
                }
                if (GUILayout.Button("More space", GUILayout.Width(80f))) { Remember(); CharacterFile.Grow(pictures[frame]); Changed(); }
                GUILayout.FlexibleSpace();
                GUILayout.Label(pictures[frame].Bits + " bits", EditorStyles.boldLabel);
            }
            if (action == 0) GUILayout.Label("The game shows this drawing from " + drawing.Bits + " bits on, until the next one.", EditorStyles.miniLabel);
            return false;
        }

        void Canvas(CharacterFile.Block block)
        {
            Rect area = GUILayoutUtility.GetRect(100f, 10000f, 100f, 10000f);
            int rows = block.Grid.Length, cols = block.Grid[0].Length;
            float size = Mathf.Floor(Mathf.Clamp(Mathf.Min((area.width - 16f) / cols, (area.height - 16f) / rows), 9f, 34f));
            var content = new Rect(0f, 0f, Mathf.Max(cols * size, area.width - 16f), Mathf.Max(rows * size, area.height - 16f));
            scroll = GUI.BeginScrollView(area, scroll, content);
            var origin = new Vector2(Mathf.Floor((content.width - cols * size) * 0.5f), Mathf.Floor((content.height - rows * size) * 0.5f));

            if (Event.current.type == EventType.Repaint)
            {
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        EditorGUI.DrawRect(new Rect(origin.x + c * size, origin.y + r * size, size - 1f, size - 1f), DrawingParts.ColorOf(block.Grid[r][c]));
            }
            Paint(block, origin, size);
            GUI.EndScrollView();
        }

        void Paint(CharacterFile.Block block, Vector2 origin, float size)
        {
            Event e = Event.current;
            if (e.rawType == EventType.MouseUp) painting = false;
            bool press = e.type == EventType.MouseDown && e.button <= 1;
            if (!press && !(e.type == EventType.MouseDrag && painting)) return;

            int c = Mathf.FloorToInt((e.mousePosition.x - origin.x) / size), r = Mathf.FloorToInt((e.mousePosition.y - origin.y) / size);
            if (r < 0 || c < 0 || r >= block.Grid.Length || c >= block.Grid[0].Length) return;
            if (press && e.alt)
            {
                part = Mathf.Max(0, Array.FindIndex(DrawingParts.All, p => p.mark == block.Grid[r][c]));
                Repaint();
            }
            else
            {
                if (press)
                {
                    Remember();
                    playing = false;
                    painting = true;
                    paint = e.button == 1 ? ' ' : DrawingParts.All[part].mark;
                }
                if (block.Grid[r][c] != paint) { block.Grid[r][c] = paint; block.Changed = true; Changed(); }
            }
            e.Use();
        }
    }
}
