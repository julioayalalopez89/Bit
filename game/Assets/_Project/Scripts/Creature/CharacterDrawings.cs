using System;
using System.Collections.Generic;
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

        public CharacterDrawing(string name, string[] rows, string standing)
        {
            Name = name;
            Rows = rows;
            Standing = standing;
            foreach (string row in rows)
                foreach (char c in row)
                    if (c != ' ') Bits++;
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

        // Every form, sorted by name.
        public static CharacterForm[] All
        {
            get
            {
                if (all != null) return all;
                var list = new List<CharacterForm>();
                foreach (var file in Resources.LoadAll<TextAsset>(Folder))
                {
                    var form = Parse(file.name, file.text);
                    if (form.Drawings.Length > 0) list.Add(form);
                    else Debug.LogError("[Character] No drawings in " + file.name + ".txt");
                }
                list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                return all = list.ToArray();
            }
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
            string title = null;

            void Finish()
            {
                if (title != null && rows.Count > 0)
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

            drawings.Sort((a, b) => a.Bits.CompareTo(b.Bits));
            form.Drawings = drawings.ToArray();
            return form;
        }
    }
}
