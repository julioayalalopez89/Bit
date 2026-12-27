using UnityEngine;

namespace Bit.Creature
{
    // The parts a bit can belong to, with a name and a color for the drawing editors (in the game and in Unity).
    public static class DrawingParts
    {
        public static readonly (char mark, string name)[] All =
        {
            (' ', "Empty"), ('#', "Body"), ('d', "Body, dark"), ('b', "Body, bright"), ('h', "Head"), ('+', "Head or ear, dark"),
            ('n', "Nose"), ('o', "Eye"), ('j', "Jaw"), ('t', "Tail or tentacle"),
            ('1', "Leg 1 (back)"), ('2', "Leg 2"), ('3', "Leg 3"), ('4', "Leg 4 (front)"),
            ('5', "Leg 1, dark"), ('6', "Leg 2, dark"), ('7', "Leg 3, dark"), ('8', "Leg 4, dark"),
        };

        public static Color ColorOf(char mark)
        {
            switch (mark)
            {
                case '#': return new Color(0.85f, 0.6f, 0.3f);
                case 'd': return new Color(0.5f, 0.35f, 0.2f);
                case 'b': return new Color(1f, 0.85f, 0.6f);
                case 'h': return new Color(0.95f, 0.8f, 0.3f);
                case '+': return new Color(0.55f, 0.48f, 0.2f);
                case 'n': return Color.white;
                case 'o': return new Color(0.2f, 0.4f, 0.95f);
                case 'j': return new Color(0.95f, 0.4f, 0.45f);
                case 't': return new Color(0.75f, 0.45f, 0.95f);
                case '1': return new Color(0.3f, 0.8f, 0.45f);
                case '2': return new Color(0.3f, 0.75f, 0.75f);
                case '3': return new Color(0.5f, 0.85f, 0.3f);
                case '4': return new Color(0.35f, 0.65f, 0.95f);
                case '5': return new Color(0.15f, 0.42f, 0.23f);
                case '6': return new Color(0.15f, 0.4f, 0.4f);
                case '7': return new Color(0.27f, 0.45f, 0.16f);
                case '8': return new Color(0.18f, 0.34f, 0.5f);
                default: return new Color(0.13f, 0.15f, 0.14f);
            }
        }
    }
}
