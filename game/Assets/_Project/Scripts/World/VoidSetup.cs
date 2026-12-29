using Bit.Creature;
using Bit.Soul;
using Bit.UI;
using UnityEngine;

namespace Bit.World
{
    // Fills the void when the game starts: the character, the orb and the orbit camera. No scene setup is needed.
    // Anything already placed in the scene by hand is kept and not created again.
    public static class VoidSetup
    {
        // The character lives in the wall (z = 0). The orb floats in front of it, to one side.
        static readonly Vector3 CharacterPosition = new Vector3(0f, -0.8f, 0f);
        static readonly Vector3 OrbPosition = new Vector3(1.3f, 3.7f, -1f);

        // The player's character. In a fight there is another one.
        public static Character Main { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Object.FindAnyObjectByType<SoulKeeper>() == null) return; // not a scene where the character lives

            var orb = Object.FindAnyObjectByType<Orb>();
            if (DesktopWindow.On) { if (orb != null) orb.gameObject.SetActive(false); }
            else if (orb == null)
                new GameObject("Orb", typeof(Orb)).transform.position = OrbPosition;

            Main = Object.FindAnyObjectByType<Character>();
            if (Main == null)
            {
                Main = new GameObject("Character", typeof(Character)).GetComponent<Character>();
                Main.transform.position = CharacterPosition;
            }

            if (Object.FindAnyObjectByType<CareScreen>() == null)
                new GameObject("GameScreens", typeof(CareScreen), typeof(PlayScreen), typeof(FightScreen), typeof(EditScreen), typeof(MapScreen));

            if (DesktopWindow.On)
            {
                new GameObject("DesktopWindow", typeof(DesktopWindow));
                return; // only the character
            }

            if (Object.FindAnyObjectByType<Flashlight>() == null)
                new GameObject("Flashlight", typeof(Flashlight));

            if (Object.FindAnyObjectByType<FormPicker>() == null)
                new GameObject("FormPicker", typeof(FormPicker)); // opens by itself until a form is chosen

            if (Object.FindAnyObjectByType<EvolutionStory>() == null)
                new GameObject("EvolutionStory", typeof(EvolutionStory)); // plays after the choice

            if (Debug.isDebugBuild && Object.FindAnyObjectByType<BitTestBar>() == null)
                new GameObject("BitTestBar", typeof(BitTestBar)); // not in the final game

            var cam = Camera.main;
            if (cam != null && cam.GetComponent<OrbitCamera>() == null)
                cam.gameObject.AddComponent<OrbitCamera>(); // also adds DepthParallax if it is missing
        }
    }
}
