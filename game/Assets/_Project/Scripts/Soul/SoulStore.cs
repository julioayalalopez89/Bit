using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace Bit.Soul
{
    // Saves and loads the soul on this computer, with automatic backups.
    // A lost save means a lost AI, so this class is careful:
    //  - writes go to a temp file first, then replace the real file (no half-written saves)
    //  - the previous version is copied to backups/ (at most every BackupInterval, or when forced)
    //  - if soul.json is corrupt, it is kept aside and the newest good backup is loaded
    public class SoulStore
    {
        public const string FileName = "soul.json";
        public const string BackupFolderName = "backups";
        public int MaxBackups = 10;
        public TimeSpan BackupInterval = TimeSpan.FromMinutes(10);

        public enum LoadSource { None, Main, Backup }

        public class LoadResult
        {
            public SoulData Soul;          // null when there is no soul yet (first launch)
            public LoadSource Source;
            public string Error;           // set when something went wrong
        }

        static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            DateTimeZoneHandling = DateTimeZoneHandling.Utc,
            NullValueHandling = NullValueHandling.Ignore
        };

        readonly string folder;
        string MainPath => Path.Combine(folder, FileName);
        string BackupFolder => Path.Combine(folder, BackupFolderName);

        // In Unity: new SoulStore(Path.Combine(Application.persistentDataPath, "soul"))
        public SoulStore(string folder)
        {
            this.folder = folder;
        }

        public static string ToJson(SoulData soul) => JsonConvert.SerializeObject(soul, Settings);
        public static SoulData FromJson(string json) => JsonConvert.DeserializeObject<SoulData>(json, Settings);

        public void Save(SoulData soul, DateTime nowUtc, bool forceBackup = false)
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(MainPath) && (forceBackup || BackupIsDue(nowUtc)))
                MakeBackup(nowUtc);

            string tmp = MainPath + ".tmp";
            File.WriteAllText(tmp, ToJson(soul));
            if (File.Exists(MainPath)) ReplaceFile(tmp, MainPath);
            else File.Move(tmp, MainPath);
        }

        // File.Replace is atomic on desktop, but some platforms (the web build) do not support it.
        // There we delete and move instead; the temp file still means no half-written soul.json.
        static void ReplaceFile(string source, string destination)
        {
            try
            {
                File.Replace(source, destination, null);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is NotSupportedException || e is NotImplementedException)
            {
                File.Delete(destination);
                File.Move(source, destination);
            }
        }

        public LoadResult Load(DateTime nowUtc)
        {
            if (!File.Exists(MainPath) && !Directory.Exists(BackupFolder))
                return new LoadResult { Source = LoadSource.None };

            string mainError = null;
            if (File.Exists(MainPath))
            {
                var soul = TryRead(MainPath, out mainError);
                if (soul != null) return new LoadResult { Soul = soul, Source = LoadSource.Main };
                if (mainError.StartsWith("newer")) return new LoadResult { Source = LoadSource.None, Error = mainError };

                // Keep the broken file for inspection; never delete a soul.
                File.Move(MainPath, Path.Combine(folder, "soul.corrupt-" + Stamp(nowUtc) + ".json"));
            }

            foreach (var path in BackupsNewestFirst())
            {
                var soul = TryRead(path, out _);
                if (soul != null)
                    return new LoadResult { Soul = soul, Source = LoadSource.Backup, Error = mainError ?? "soul.json missing" };
            }
            return new LoadResult { Source = LoadSource.None, Error = mainError ?? "no readable soul or backup" };
        }

        public string[] BackupsNewestFirst()
        {
            if (!Directory.Exists(BackupFolder)) return new string[0];
            return Directory.GetFiles(BackupFolder, "soul-*.json").OrderByDescending(p => p, StringComparer.Ordinal).ToArray();
        }

        bool BackupIsDue(DateTime nowUtc)
        {
            var newest = BackupsNewestFirst().FirstOrDefault();
            if (newest == null) return true;
            return nowUtc - File.GetLastWriteTimeUtc(newest) >= BackupInterval;
        }

        void MakeBackup(DateTime nowUtc)
        {
            Directory.CreateDirectory(BackupFolder);
            string path = Path.Combine(BackupFolder, "soul-" + Stamp(nowUtc) + ".json");
            File.Copy(MainPath, path, true);
            File.SetLastWriteTimeUtc(path, nowUtc);
            foreach (var old in BackupsNewestFirst().Skip(MaxBackups)) File.Delete(old);
        }

        static SoulData TryRead(string path, out string error)
        {
            error = null;
            try
            {
                var soul = FromJson(File.ReadAllText(path));
                if (soul == null) { error = "empty file"; return null; }
                if (soul.SchemaVersion > SoulData.CurrentSchemaVersion)
                {
                    error = "newer schema version " + soul.SchemaVersion + " (update the game)";
                    return null;
                }
                return soul;
            }
            catch (Exception e)
            {
                error = "unreadable: " + e.Message;
                return null;
            }
        }

        static string Stamp(DateTime t) => t.ToString("yyyyMMdd-HHmmss-fff");
    }
}
