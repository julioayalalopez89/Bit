namespace Bit.Creature
{
    // One drawing of an animal, with its body parts marked so every action works on it.
    // One character = one bit:
    //   # body    h head    + ear (dim)    o eye (dark, lights up when closed)    n nose (bright)
    //   j jaw (opens to bark)    t tail    1 2 3 4 legs, from back to front    space empty
    public class AnimalPicture
    {
        public readonly string Name;
        public readonly string[] Rows;
        public readonly string Standing; // drawing to use for actions that need standing legs; null = this one
        public readonly int Bits;

        public AnimalPicture(string name, string[] rows, string standing = null)
        {
            Name = name;
            Rows = rows;
            Standing = standing;
            foreach (string row in rows)
                foreach (char c in row)
                    if (c != ' ') Bits++;
        }
    }

    // The default drawings. Keep each list sorted from fewer bits to more.
    public static class AnimalPictures
    {
        public static readonly AnimalPicture[] Dog =
        {
            new AnimalPicture("Speck", new[] // 9 bits
            {
                "t  hh",
                "#### ",
                "1  2 ",
            }),
            new AnimalPicture("Mini", new[] // 13 bits
            {
                "t   h ",
                "t   hh",
                " #### ",
                " 1  2 ",
                " 1  2 ",
            }),
            new AnimalPicture("Tiny", new[] // 22 bits
            {
                "t     h  ",
                "t     hhh",
                " ######  ",
                " ######  ",
                " 1    2  ",
                " 1    2  ",
            }),
            new AnimalPicture("Lines", new[] // 27 bits
            {
                "          h    ",
                "t         hh   ",
                "t         hhhhh",
                " t        #    ",
                "  #########    ",
                "  1       2    ",
                "  1       2    ",
                "  1       2    ",
            }),
            new AnimalPicture("Puppy", new[] // 43 bits
            {
                "       hhh ",
                "      +hohh",
                "t     +hhhn",
                "t     +hjj ",
                " ########  ",
                " ########  ",
                " 1  2  3 4 ",
                " 1  2  3 4 ",
            }),
            new AnimalPicture("Playing", new[] // 53 bits
            {
                "  tt            ",
                "    t           ",
                "    ###         ",
                "    #####       ",
                "    ######  hh  ",
                "    ## ####+hhh ",
                "    #   ###+hohn",
                "    #    ##+jjjj",
                "   ##   #####   ",
            }, standing: "Puppy"),
            new AnimalPicture("Outline", new[] // 63 bits
            {
                "            hhhh    ",
                "           h    h   ",
                "t         hh o   hh ",
                "tt        hh      n ",
                " tt       hh jjjjj  ",
                "  #########  #      ",
                "  #          #      ",
                "  #          #      ",
                "  #  #####   #      ",
                "  1 1    2   2      ",
                "  1 1    2 2 2      ",
                "  111    222 2      ",
            }),
            new AnimalPicture("Sausage", new[] // 71 bits
            {
                "                 hh  ",
                "t               +hhhn",
                "t               +hjjj",
                " ###############+##  ",
                " ##################  ",
                " #################   ",
                "  1 2         3 4    ",
            }),
            new AnimalPicture("Sitting", new[] // 78 bits
            {
                "      hh    ",
                "     +hhhh  ",
                "     +hohhh ",
                "     +hhhhhn",
                "     +hjj   ",
                "     ####   ",
                "    #####   ",
                "    #####   ",
                "   ######   ",
                "  #######   ",
                "  #### ##   ",
                "  #### ##   ",
                "t ####  #   ",
                " ttt### ### ",
            }, standing: "Sausage"),
            new AnimalPicture("Hound", new[] // 90 bits
            {
                "              hhhh  ",
                "             +hohhh ",
                "t            +hhhhhn",
                "tt           +hjjj  ",
                " tt ############    ",
                "   #############    ",
                "   #############    ",
                "   ####    #####    ",
                "   1 2      3 4     ",
                "   1 2      3 4     ",
                "   11 22    33 44   ",
            }),
            new AnimalPicture("Big", new[] // 131 bits
            {
                "               hhhh    ",
                "              ++hohh   ",
                " t            ++hhhhhnn",
                " tt           ++hhjjjjj",
                "  tt          ++hhjj   ",
                "   tt         +hhhh    ",
                "    ###############    ",
                "    ###############    ",
                "    ###############    ",
                "    ######  #######    ",
                "    ####     #####     ",
                "    1 2      33 4      ",
                "    1 2      33 4      ",
                "    11 22    33 44     ",
            }),
            new AnimalPicture("Shepherd", new[] // 168 bits
            {
                "                h  h     ",
                "                hh hh    ",
                "                hhhhhh   ",
                " t             hhhohhhh  ",
                " tt            hhhhhhhhnn",
                " ttt           hhhhjjjjjj",
                "  ttt          hhhhjjj   ",
                "   ttt        hhhhhh     ",
                "    #################    ",
                "    #################    ",
                "    #################    ",
                "    ######  #########    ",
                "    #####    ######      ",
                "    11 2      33 4       ",
                "    11 2      33 4       ",
                "    11 2      33 4       ",
                "    11 22     33 44      ",
            }),
            new AnimalPicture("Detailed", new[] // 207 bits
            {
                "                 hhhhh     ",
                "                hhhhhhh    ",
                " tt            ++hhohhhh   ",
                " ttt          +++hhhhhhhhnn",
                "  ttt         +++hhhjjjjjjj",
                "   ttt        +++hhhjjjj   ",
                "    ttt       +++hhhhh     ",
                "     #################     ",
                "     #################     ",
                "     #################     ",
                "     #################     ",
                "     ######    #######     ",
                "     #####      ######     ",
                "     11 22      33 44      ",
                "     11 22      33 44      ",
                "     11 22      33 44      ",
                "     111 222    333 444    ",
            }),
        };
    }
}
