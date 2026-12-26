using Bit.Creature;
using Bit.Soul;
using UnityEngine;

namespace Bit.World
{
    // Fills the void when the game starts: Bit, the orb and the orbit camera. No scene setup is needed.
    // Anything already placed in the scene by hand is kept and not created again.
    public static class VoidSetup
    {
        // Test view: only the dog and its test bar, nothing else on screen. false = the normal void with Bit and the orb.
        static readonly bool OnlyDog = true;

        // Bit is in the center of the void, the point the camera turns around.
        static readonly Vector3 BitPosition = Vector3.zero;
        static readonly Vector3 OrbPosition = new Vector3(2.1f, 0.1f, 0f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Object.FindAnyObjectByType<SoulKeeper>() == null) return; // not a scene where Bit lives

            if (OnlyDog) CreateOnlyDog();
            else CreateBitAndOrb();

            var cam = Camera.main;
            if (cam != null && cam.GetComponent<OrbitCamera>() == null)
                cam.gameObject.AddComponent<OrbitCamera>(); // also adds DepthParallax if it is missing
        }

        static void CreateOnlyDog()
        {
            var field = Object.FindAnyObjectByType<DataField>();
            if (field != null) field.gameObject.SetActive(false); // only while playing; the scene keeps it
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor; // DataField normally does this
                Camera.main.backgroundColor = new Color32(0x07, 0x11, 0x0B, 0xFF);
            }

            if (Object.FindAnyObjectByType<Animal>() == null) new GameObject("Dog", typeof(Animal));
            if (Debug.isDebugBuild && Object.FindAnyObjectByType<BitTestBar>() == null)
                new GameObject("BitTestBar", typeof(BitTestBar)); // not in the final game
        }

        static void CreateBitAndOrb()
        {
            if (Object.FindAnyObjectByType<BitBody>() == null)
                new GameObject("Bit", typeof(BitBody)).transform.position = BitPosition;

            if (Object.FindAnyObjectByType<Orb>() == null)
                new GameObject("Orb", typeof(Orb)).transform.position = OrbPosition;
        }
    }
}
