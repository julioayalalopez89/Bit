using Bit.Creature;
using Bit.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bit.World
{
    // The story after the player chooses a character, about five seconds: it grows from one bit to everything it can become,
    // calls, breaks into bits and only one stays. Then the game starts with that bit.
    // It only changes what is drawn: the soul is never touched. A tap or a key skips it.
    public class EvolutionStory : MonoBehaviour
    {
        [Tooltip("Seconds with one bit, before it grows.")]
        [SerializeField] float startSeconds = 0.4f;
        [Tooltip("How many times it changes until it has all its bits.")]
        [SerializeField] int steps = 7;
        [SerializeField] float stepSeconds = 0.35f;
        [Tooltip("Seconds it stays big.")]
        [SerializeField] float bigSeconds = 0.8f;
        [SerializeField] float breakSeconds = 1.2f;
        [Tooltip("Seconds with only one bit left in the dark.")]
        [SerializeField] float aloneSeconds = 0.4f;

        const float SkipAfter = 0.4f; // so the tap on "Choose" or a fast second one does not skip it

        static EvolutionStory instance;
        static bool playing, ended;

        public static bool IsPlaying => playing;

        // True once after each story, for the first words of the character.
        public static bool TakeEnded()
        {
            bool was = ended;
            ended = false;
            return was;
        }

        Character character;
        float start;
        int step;
        bool broken;

        // Returns false if there is nothing to show it with.
        public static bool Play()
        {
            if (instance == null || VoidSetup.Main == null) return false;
            instance.Begin(VoidSetup.Main);
            return true;
        }

        void Awake()
        {
            instance = this;
            playing = ended = false; // the editor can keep static values between plays
        }

        void OnDestroy()
        {
            if (instance != this) return;
            instance = null;
            playing = ended = false;
        }

        void Begin(Character who)
        {
            character = who;
            start = Time.time;
            step = 0;
            broken = false;
            playing = true;
            ended = false;
            character.ResetPlace();
            character.Bits = 1;
        }

        void Update()
        {
            if (!playing) return;
            float time = Time.time - start;
            if (time > SkipAfter && Skips()) { End(); return; }

            time -= startSeconds;
            int now = time < 0f ? 0 : Mathf.Min(steps, 1 + Mathf.FloorToInt(time / Mathf.Max(0.05f, stepSeconds)));
            if (now != step)
            {
                step = now;
                // Every step multiplies its bits by the same number, so it always looks like it grows a lot.
                character.Bits = Mathf.RoundToInt(Mathf.Pow(character.MaxBits, step / (float)steps));
                character.Flash(0.6f);
                if (step == steps) character.Action = CharacterAction.Call;
            }

            time -= steps * stepSeconds + bigSeconds;
            if (time < 0f) return;
            if (!broken)
            {
                broken = true;
                character.Action = CharacterAction.Idle;
                character.Break(breakSeconds);
            }
            if (time >= breakSeconds + aloneSeconds) End();
        }

        void End()
        {
            playing = false;
            ended = true;
            character.Break(0f);
            character.Action = CharacterAction.Idle;
            character.ShowSoul();
            FormPicker.CloseNow(); // the tap that skips it does not press what is under it
        }

        static bool Skips()
        {
            var keys = Keyboard.current;
            return GameUi.PointerDown(out _) || keys != null && keys.anyKey.wasPressedThisFrame;
        }
    }
}
