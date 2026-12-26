using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace Bit.Soul
{
    // The soul file: everything Bit is. Independent of any game or "body".
    // Keep this file free of UnityEngine so the same format can be read by
    // other programs (tests, the RoboWar game, Python on the Raspberry Pi).

    [JsonConverter(typeof(StringEnumConverter))]
    public enum Stage
    {
        Bit,
        Nibble,
        Byte,
        Kilobyte
    }

    public class SoulData
    {
        public const int CurrentSchemaVersion = 1;

        [JsonProperty("schemaVersion")] public int SchemaVersion = CurrentSchemaVersion;
        [JsonProperty("name")] public string Name = "Bit";
        [JsonProperty("born")] public DateTime Born;
        [JsonProperty("lastSeen")] public DateTime LastSeen;
        [JsonProperty("stage")] public Stage Stage = Stage.Bit;
        [JsonProperty("bits")] public int Bits = 1;           // pixels of its body; starts with one
        // What it looks like, chosen by the player ("Lion"). Missing until then. A body that doesn't know it uses its own default.
        [JsonProperty("form", NullValueHandling = NullValueHandling.Ignore)] public string Form;
        [JsonProperty("traits")] public Traits Traits = new Traits();
        [JsonProperty("needs")] public Needs Needs = new Needs();
        [JsonProperty("knowledge")] public List<KnowledgeEntry> Knowledge = new List<KnowledgeEntry>();
        [JsonProperty("behaviorWeights")] public Dictionary<string, float> BehaviorWeights = new Dictionary<string, float>();
        [JsonProperty("memories")] public List<Memory> Memories = new List<Memory>();
    }

    public class Traits
    {
        [JsonProperty("curiosity")] public float Curiosity = 0.5f;
        [JsonProperty("playfulness")] public float Playfulness = 0.5f;
        [JsonProperty("obedience")] public float Obedience = 0.5f;
        [JsonProperty("courage")] public float Courage = 0.5f;
    }

    public class Needs
    {
        [JsonProperty("energy")] public float Energy = 1f;
        [JsonProperty("mood")] public float Mood = 0.7f;
    }

    public class KnowledgeEntry
    {
        [JsonProperty("word")] public string Word;
        [JsonProperty("target")] public string Target;       // object id in the world, e.g. "orb", "ball", "self"
        [JsonProperty("strength")] public float Strength;     // 0..1, grows with repetition
        [JsonProperty("timesTaught")] public int TimesTaught;
        [JsonProperty("learnedOn")] public DateTime LearnedOn;
    }

    public class Memory
    {
        [JsonProperty("date")] public DateTime Date;
        [JsonProperty("event")] public string Event;          // e.g. "born", "first_word", "stage_up", "player_absent"
        [JsonProperty("detail")] public string Detail;
    }
}
