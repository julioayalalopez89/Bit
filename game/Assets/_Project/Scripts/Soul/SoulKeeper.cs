using System;
using System.IO;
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

        public SoulData Soul { get; private set; }
        public SoulStore Store { get; private set; }
        public event Action<Stage> StageChanged;

        float sinceSave;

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
            SoulRules.OnPlayerReturn(Soul, now);
            Save(forceBackup: result.Source == SoulStore.LoadSource.Backup);
            Debug.Log("[Soul] " + Soul.Name + " (" + Soul.Stage + ") loaded from " + Application.persistentDataPath);
        }

        void Update()
        {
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

        public void Praise(string action) { SoulRules.Praise(Soul, action); Save(); }
        public void Correct(string action) { SoulRules.Correct(Soul, action); Save(); }

        public void Save(bool forceBackup = false)
        {
            if (Soul == null || !enabled) return;
            Soul.LastSeen = DateTime.UtcNow;
            Store.Save(Soul, DateTime.UtcNow, forceBackup);
            sinceSave = 0f;
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() { Save(); }
    }
}
