using Bit.World;
using UnityEngine;

namespace Bit.UI
{
    public enum Screens { Home, Play, Fight, Edit, Map }

    // Which screen the game is on. The orb and the camera only listen to the player at home.
    public static class GameScreen
    {
        static int changedFrame = -1;

        public static Screens Current { get; private set; }

        // False also in the frame the screen changes, so one tap never presses something on both screens.
        public static bool Is(Screens screen) => Current == screen && changedFrame != Time.frameCount && !FormPicker.IsOpen;

        // Playing, fighting or choosing a character: they happen in front, where the world starts.
        public static bool InGame => Current == Screens.Play || Current == Screens.Fight || FormPicker.IsOpen;

        public static void Go(Screens screen)
        {
            Current = screen;
            changedFrame = Time.frameCount;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Restart() => Go(DesktopWindow.StartsAtMap ? Screens.Map : Screens.Home); // the editor can keep static values between plays
    }
}
