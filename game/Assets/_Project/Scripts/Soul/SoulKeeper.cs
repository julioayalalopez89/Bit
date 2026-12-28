using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Bit.Soul
{
    // Unity side: owns the soul while the game runs.
    // Put it on one GameObject in the first scene. Other scripts use SoulKeeper.Instance.Soul.
    public class SoulKeeper : MonoBehaviour
    {
        public static SoulKeeper Instance { get; private set; }

        [SerializeField] string defaultName = "Bit";
        [SerializeField] float autosaveSeconds = 30f;
        [Tooltip("Most bits a character can get in the offline game. More will need the online world.")]
        [SerializeField] int offlineBitLimit = 200;

        public SoulData Soul { get; private set; }
        public SoulStore Store { get; private set; }
        public event Action<Stage> StageChanged;

        public int OfflineBitLimit => offlineBitLimit;
        public bool AtLimit => Soul != null && Soul.Bits >= offlineBitLimit;

        float sinceSave, sinceNeeds;

        // Chance in its needs, so the player cannot predict them. Not saved: every time the game opens it is different.
        readonly System.Random rng = new System.Random();
        float energyPace = 1f, moodPace = 1f, paceLeft;

#if UNITY_WEBGL && !UNITY_EDITOR
        // From Plugins/WebGL/BitWebSave.jslib. On the web, persistentDataPath is in IndexedDB
        // and a save only survives a page reload after it is synced.
        [DllImport("__Internal")] static extern void BitSyncFs();
        [DllImport("__Internal")] static extern void BitRegisterHideHandler(string gameObjectName, string methodName);
#endif

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Store = new SoulStore(Path.Combine(Application.persistentDataPath, "soul"));
            var now = DateTime.UtcNow;
            var result = Store.Load(now);
            if (result.Error != null) Debug.LogWarning("[Soul] " + result.Source + ": " + result.Error);

            if (result.Soul == null && result.Error != null && result.Error.StartsWith("newer"))
            {
                // Never overwrite a soul made by a newer version of the game.
                Debug.LogError("[Soul] Soul file is from a newer game version. Not loading or saving.");
                enabled = false;
                return;
            }

            Soul = result.Soul ?? SoulRules.CreateNew(defaultName, now);
            CareRules.PassAbsence(Soul, now, 0.6f + (float)rng.NextDouble());
            SoulRules.OnPlayerReturn(Soul, now);
            Save(forceBackup: result.Source == SoulStore.LoadSource.Backup);
#if UNITY_WEBGL && !UNITY_EDITOR
            // Closing a browser tab does not call OnApplicationQuit, so save when the page is hidden.
            BitRegisterHideHandler(gameObject.name, nameof(OnPageHidden));
#endif
            Debug.Log("[Soul] " + Soul.Name + " (" + Soul.Stage + ") loaded from " + Application.persistentDataPath);
        }

        void Update()
        {
            if (Soul == null) return;
            // Once a second: smaller steps would be lost in the rounding.
            sinceNeeds += Mathf.Min(Time.unscaledDeltaTime, 1f);
            if (sinceNeeds >= 1f)
            {
                paceLeft -= sinceNeeds;
                if (paceLeft <= 0f) CareFeelings.NextPace(rng, out energyPace, out moodPace, out paceLeft);
                CareRules.PassTime(Soul, sinceNeeds, energyPace, moodPace);
                Learned(AbilityMap.PassTime(Soul, sinceNeeds, DateTime.UtcNow));
                sinceNeeds = 0f;
            }

            sinceSave += Time.unscaledDeltaTime;
            if (sinceSave >= autosaveSeconds) Save();
        }

        public SoulRules.TeachResult Teach(string word, string target)
        {
            var r = SoulRules.Teach(Soul, word, target, DateTime.UtcNow);
            if (r.Accepted) Save(forceBackup: r.StageChanged);
            if (r.StageChanged) StageChanged?.Invoke(r.Stage);
            return r;
        }

        // Returns how many bits were added: 0 at the offline limit.
        // Saved by the autosave and on quit, not on every bit.
        public int AddBits(int amount) => Soul != null ? SoulRules.AddBits(Soul, amount, offlineBitLimit) : 0;

        // Taking care of the character (see CareRules). Each one is saved right away.
        public bool Feed(out int bits)
        {
            bits = 0;
            return Soul != null && Saved(CareRules.Feed(Soul, offlineBitLimit, out bits, rng));
        }

        public bool StartPlay() => Soul != null && Saved(CareRules.StartPlay(Soul));
        public bool StartFight() => Soul != null && Saved(CareRules.StartFight(Soul));

        // These return the bits won.
        public int FinishPlay(int caught)
        {
            int bits = CareRules.FinishPlay(Soul, caught, offlineBitLimit);
            Save();
            return bits;
        }

        public int FinishFight(bool won, string opponent, int opponentBits)
        {
            int bits = CareRules.FinishFight(Soul, won, opponent, opponentBits, offlineBitLimit, DateTime.UtcNow);
            Save();
            return bits;
        }

        // Playing with the light (see TrickRules).
        public void CatchLight() => CareRules.CatchLight(Soul);

        public TrickTry Practice(string trick, out bool learned)
        {
            var result = TrickRules.Practice(Soul, trick, rng, DateTime.UtcNow, out learned);
            if (learned) Learned(AbilityMap.Find(trick));
            else Save();
            return result;
        }

        // The last ability it learned, until the player has seen it on the map.
        public Ability NewAbility { get; private set; }
        public void SeenAbilities() => NewAbility = null;

        public bool SolveRiddles(Ability ability, int solved)
        {
            if (!AbilityMap.SolveRiddles(Soul, ability, solved, DateTime.UtcNow)) return false;
            Save(forceBackup: true);
            return true;
        }

        void Learned(Ability ability)
        {
            if (ability == null) return;
            NewAbility = ability;
            Save(forceBackup: true);
        }

        bool Saved(bool changed)
        {
            if (changed) Save();
            return changed;
        }

        // Saves the form the player chose.
        public void ChooseForm(string form)
        {
            if (Soul == null || string.IsNullOrWhiteSpace(form)) return;
            Soul.Form = form;
            Save();
        }

        public void Praise(string action) { SoulRules.Praise(Soul, action); Save(); }
        public void Correct(string action) { SoulRules.Correct(Soul, action); Save(); }

        public void Save(bool forceBackup = false)
        {
            if (Soul == null || !enabled) return;
            Soul.LastSeen = DateTime.UtcNow;
            Store.Save(Soul, DateTime.UtcNow, forceBackup);
            sinceSave = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
            BitSyncFs();
#endif
        }

        // Called from JavaScript when the browser tab is hidden or closed.
        void OnPageHidden() { Save(); }

        void OnApplicationPause(bool paused) 
        {
            if (Soul == null) return;
            if (paused) Save();
            else CareRules.PassAbsence(Soul, DateTime.UtcNow, 0.6f + (float)rng.NextDouble()); // back from another app on the phone
        }
        void OnApplicationQuit() { Save(); }
    }
}
