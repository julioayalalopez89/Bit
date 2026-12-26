using Bit.Creature;
using Bit.Soul;
using UnityEngine;

namespace Bit.World
{
    // Fills the void when the game starts: the character, the orb and the orbit camera. No scene setup is needed.
    // Anything already placed in the scene by hand is kept and not created again.
    public static class VoidSetup
    {
        // Both are on the axis the camera turns around, so the orb never passes in front of the character.
        static readonly Vector3 CharacterPosition = new Vector3(0f, -0.8f, 0f);
        static readonly Vector3 OrbPosition = new Vector3(0f, 3.9f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Object.FindAnyObjectByType<SoulKeeper>() == null) return; // not a scene where the character lives

            if (Object.FindAnyObjectByType<Orb>() == null)
                new GameObject("Orb", typeof(Orb)).transform.position = OrbPosition;

            if (Object.FindAnyObjectByType<Character>() == null)
                new GameObject("Character", typeof(Character)).transform.position = CharacterPosition;

            if (Object.FindAnyObjectByType<FormPicker>() == null)
                new GameObject("FormPicker", typeof(FormPicker)); // opens by itself until a form is chosen

            if (Debug.isDebugBuild && Object.FindAnyObjectByType<BitTestBar>() == null)
                new GameObject("BitTestBar", typeof(BitTestBar)); // not in the final game

            var cam = Camera.main;
            if (cam != null && cam.GetComponent<OrbitCamera>() == null)
                cam.gameObject.AddComponent<OrbitCamera>(); // also adds DepthParallax if it is missing
        }
    }
}
