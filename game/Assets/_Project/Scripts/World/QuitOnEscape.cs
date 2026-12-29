using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // Esc (or the Android back button) quits the game. In the Editor it stops Play mode.
    // Creates itself when the game starts, so no setup is needed. Does nothing on the Web,
    // where a page can't close itself.
    public class QuitOnEscape : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<QuitOnEscape>() != null) return;
            var go = new GameObject("QuitOnEscape");
            DontDestroyOnLoad(go);
            go.AddComponent<QuitOnEscape>();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame || DesktopWindow.On) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
