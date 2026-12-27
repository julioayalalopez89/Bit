using System;
using System.Collections.Generic;

namespace Bit.UI
{
    // The letters for words made of bits. Each one is 7 rows high and up to 5 columns wide.
    public static class BitFont
    {
        public const int Rows = 7, LineRows = 9;
        const int Space = 3, Gap = 2;

        // Space to ~, two hex digits per column. In a column the lowest bit is the top row.
        const string Letters =
            "0000000000" + "00005F0000" + "0007000700" + "147F147F14" + "242A7F2A12" + "2313086462" + "3649552250" + "0005030000" + // space ! " # $ % & '
            "001C224100" + "0041221C00" + "14083E0814" + "08083E0808" + "0050300000" + "0808080808" + "0060600000" + "2010080402" + // ( ) * + , - . /
            "3E5149453E" + "00427F4000" + "4261514946" + "2141454B31" + "1814127F10" + "2745454539" + "3C4A494930" + "0171090503" + "3649494936" + "064949291E" + // 0-9
            "0036360000" + "0056360000" + "0814224100" + "1414141414" + "0041221408" + "0201510906" + "324979413E" + // : ; < = > ? @
            "7E1111117E" + "7F49494936" + "3E41414122" + "7F4141221C" + "7F49494941" + "7F09090901" + "3E4149497A" + "7F0808087F" + "00417F4100" + // A-I
            "2040413F01" + "7F08142241" + "7F40404040" + "7F020C027F" + "7F0408107F" + "3E4141413E" + "7F09090906" + "3E4151215E" + "7F09192946" + // J-R
            "4649494931" + "01017F0101" + "3F4040403F" + "1F2040201F" + "3F4038403F" + "6314081463" + "0708700807" + "6151494543" + // S-Z
            "007F414100" + "0204081020" + "0041417F00" + "0402010204" + "4040404040" + "0001020400" + // [ \ ] ^ _ `
            "2054545478" + "7F48444438" + "3844444420" + "384444487F" + "3854545418" + "087E090102" + "0C5252523E" + "7F08040478" + "00447D4000" + // a-i
            "2040443D00" + "7F10284400" + "00417F4000" + "7C04180478" + "7C08040478" + "3844444438" + "7C14141408" + "081414187C" + "7C08040408" + // j-r
            "4854545420" + "043F444020" + "3C4040207C" + "1C2040201C" + "3C4030403C" + "4428102844" + "0C5050503C" + "4464544C44" + // s-z
            "0008364100" + "00007F0000" + "0041360800" + "0804081008"; // { | } ~

        // The columns of a character without the empty ones at its sides. An unknown character is a question mark.
        static byte[] Columns(char c)
        {
            int at = (c < ' ' || c > '~' ? '?' : c) - ' ';
            var columns = new List<byte>();
            for (int i = 0; i < 5; i++) columns.Add(Convert.ToByte(Letters.Substring(at * 10 + i * 2, 2), 16));
            while (columns.Count > 0 && columns[columns.Count - 1] == 0) columns.RemoveAt(columns.Count - 1);
            while (columns.Count > 0 && columns[0] == 0) columns.RemoveAt(0);
            return columns.Count == 0 ? new byte[Space] : columns.ToArray();
        }

        public static int Width(string text)
        {
            int width = 0;
            foreach (char c in text) width += Columns(c).Length + Gap;
            return Math.Max(0, width - Gap);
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
                byte[] columns = Columns(c);
                for (int i = 0; i < columns.Length; i++)
                    for (int row = 0; row < Rows; row++)
                        if ((columns[i] >> row & 1) != 0) put(x + i, row);
                x += columns.Length + Gap;
            }
        }
    }
}
