using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Bit.Creature
{
    // One drawing of a character, with its parts marked so every action works on it.
    // One character = one bit. The letters are explained at the top of each file in Resources/Characters.
    public class CharacterDrawing
    {
        public readonly string Name;
        public readonly string[] Rows;
        public readonly string Standing; // drawing to use for actions that need standing legs; null = this one
        public readonly int Bits;

        // Pictures drawn by hand for an action, played one after another. An action without pictures is moved by code.
        // The middle of a picture is the middle of this drawing.
        public readonly Dictionary<CharacterAction, List<string[]>> Pictures = new Dictionary<CharacterAction, List<string[]>>();

        // An empty cell. The dot keeps the size of a picture when a whole row or side is empty.
        public static bool IsEmpty(char mark) => mark == ' ' || mark == '.';

        public CharacterDrawing(string name, string[] rows, string standing)
        {
            Name = name;
            Rows = rows;
            Standing = standing;
            foreach (string row in rows)
                foreach (char c in row)
                    if (!IsEmpty(c)) Bits++;
        }
    }

    // How a form gets around. Walk = on legs. Swim = like a fish, the whole body waves.
    // Drift = floats upright and its tentacles sway.
    public enum CharacterMoves { Walk, Swim, Drift }

    // A form a character can take (robot, dog, ghost...): its color and its drawings, from fewer bits to more.
    // Each .txt file in Resources/Characters is one form, so adding a new one needs no code.
    public class CharacterForm
    {
        const string Folder = "Characters";
        static CharacterForm[] all;

        public string Name;
        public Color Color = Color.white;
        public CharacterMoves Moves = CharacterMoves.Walk;
        public CharacterDrawing[] Drawings;

        public int MaxBits => Drawings[Drawings.Length - 1].Bits;

        // Reads the files again the next time. The drawing editor calls it after saving.
        public static void Reload() => all = null;

        // Every form, sorted by name.
        public static CharacterForm[] All
        {
            get
            {
                if (all != null) return all;
                var list = new List<CharacterForm>();
                foreach (var file in Resources.LoadAll<TextAsset>(Folder))
                {
                    CharacterForm form = null;
                    try { if (File.Exists(OwnPath(file.name))) form = Parse(file.name, File.ReadAllText(OwnPath(file.name))); }
                    catch (IOException e) { Debug.LogWarning("[Character] " + e.Message); }
                    if (form == null || form.Drawings.Length == 0) form = Parse(file.name, file.text);
                    if (form.Drawings.Length > 0) list.Add(form);
                    else Debug.LogError("[Character] No drawings in " + file.name + ".txt");
                }
                list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                return all = list.ToArray();
            }
        }

        // The player's own version of a form, made with the editor inside the game. It is used instead of the original.
        // It is not part of the soul: the soul only knows the name of the form.
        public static string OwnPath(string name) => Path.Combine(Application.persistentDataPath, "drawings", name + ".txt");

        // The text the game uses now for a form.
        public static string TextOf(string name)
        {
            if (File.Exists(OwnPath(name)))
            {
                string own = File.ReadAllText(OwnPath(name));
                if (Parse(name, own).Drawings.Length > 0) return own;
            }
            return Resources.Load<TextAsset>(Folder + "/" + name).text;
        }

        public static void SaveOwn(string name, string text)
        {
            string path = OwnPath(name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path + ".part", text); // written whole first, so a crash never leaves half a file
            File.Copy(path + ".part", path, true);
            File.Delete(path + ".part");
        }

        public static void DeleteOwn(string name)
        {
            if (File.Exists(OwnPath(name))) File.Delete(OwnPath(name));
        }

        public static CharacterForm Find(string name)
        {
            foreach (var form in All)
                if (form.Name == name) return form;
            return All.Length > 0 ? All[0] : null;
        }

        static CharacterForm Parse(string name, string text)
        {
            var form = new CharacterForm { Name = name };
            var drawings = new List<CharacterDrawing>();
            var rows = new List<string>();
            var pictures = new List<(string name, CharacterAction action, string[] rows)>();
            string title = null;

            void Finish()
            {
                // "Name @Walk" is a picture of the drawing Name while it walks; more of them follow in order.
                int at = title != null ? title.IndexOf('@') : -1;
                if (at >= 0)
                {
                    if (rows.Count > 0 && Enum.TryParse(title.Substring(at + 1).Trim(), true, out CharacterAction action))
                        pictures.Add((title.Substring(0, at).Trim(), action, rows.ToArray()));
                }
                else if (title != null && rows.Count > 0)
                {
                    string[] parts = title.Split('|');
                    var drawing = new CharacterDrawing(parts[0].Trim(), rows.ToArray(),
                        parts.Length > 1 ? parts[1].Trim() : null);
                    if (drawing.Bits > 0) drawings.Add(drawing);
                }
                rows.Clear();
            }

            foreach (string raw in text.Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.StartsWith("==", StringComparison.Ordinal))
                {
                    Finish();
                    title = line.Substring(2);
                }
                else if (title != null)
                {
                    if (line.Length > 0) rows.Add(line);
                }
                else if (line.StartsWith("color ", StringComparison.Ordinal) &&
                         ColorUtility.TryParseHtmlString("#" + line.Substring(6).Trim(), out Color color))
                {
                    form.Color = color;
                }
                else if (line.StartsWith("moves ", StringComparison.Ordinal) &&
                         Enum.TryParse(line.Substring(6).Trim(), true, out CharacterMoves moves))
                {
                    form.Moves = moves;
                }
            }
            Finish();

            foreach (var picture in pictures)
            {
                var drawing = drawings.Find(d => d.Name == picture.name);
                if (drawing == null) { Debug.LogWarning("[Character] " + name + ".txt has pictures for a missing drawing: " + picture.name); continue; }
                if (!drawing.Pictures.TryGetValue(picture.action, out var list)) drawing.Pictures[picture.action] = list = new List<string[]>();
                list.Add(picture.rows);
            }

            drawings.Sort((a, b) => a.Bits.CompareTo(b.Bits));
            form.Drawings = drawings.ToArray();
            return form;
        }
    }
}
