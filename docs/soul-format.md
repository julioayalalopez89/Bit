# Soul file format (schema v1)

One JSON file, `soul.json`. Any "body" (this game, RoboWar, the Raspberry Pi robot) must be able to read it. Source of truth in code: `game/Assets/_Project/Scripts/Soul/SoulData.cs`.

```json
{
  "schemaVersion": 1,
  "name": "Bit",
  "born": "2026-12-01T21:40:00Z",
  "lastSeen": "2026-12-02T18:10:00Z",
  "stage": "Nibble",
  "bits": 12,
  "form": "Lion",
  "traits": { "curiosity": 0.7, "playfulness": 0.6, "obedience": 0.4, "courage": 0.5 },
  "needs": { "energy": 0.8, "mood": 0.9 },
  "knowledge": [
    { "word": "orb", "target": "orb", "strength": 0.58, "timesTaught": 2, "learnedOn": "2026-12-01T21:41:00Z" }
  ],
  "tricks": [
    { "name": "spin", "skill": 0.63, "timesPracticed": 8, "learnedOn": "2026-12-02T18:05:00Z" }
  ],
  "behaviorWeights": { "wander": 0.5, "look_at_orb": 0.6, "ask_question": 0.3, "sleep": 0.2 },
  "memories": [
    { "date": "2026-12-01T21:40:00Z", "event": "born", "detail": "Bit" },
    { "date": "2026-12-01T21:41:00Z", "event": "first_word", "detail": "orb" }
  ]
}
```

## Fields

| Field | Meaning |
|---|---|
| `schemaVersion` | Format version. A program must refuse (and never overwrite) a soul with a higher version than it knows. |
| `born`, `lastSeen` | UTC, ISO 8601. |
| `stage` | `Bit`, `Nibble`, `Byte` or `Kilobyte`. Only goes up. |
| `bits` | How many pixels (0s and 1s) its body has. Starts at 1; if missing, use 1. |
| `form` | What it looks like, chosen by the player. Missing until then. A program that does not know the name uses its own default. |
| `traits` | 0..1. Personality; changes slowly. |
| `needs` | 0..1. Current state. |
| `knowledge` | Word ↔ target associations. `target` is an object id (`orb`, `ball`, `self`...). A word is **known** when `strength >= 0.5`. |
| `tricks` | The abilities it has or is learning, by practice, time or riddles (`spin`, `high_jump`, `flip`, `hello`, `loyal`, `endurance`, `count`, `instinct`, `clever`). Missing until the first one starts. `skill` is 0..1 and grows with practice; `learnedOn` is missing while it is still learning. A program that does not know a trick ignores it. |
| `behaviorWeights` | Action name → 0.05..1. Higher = more likely to be chosen. |
| `memories` | Important events: `born`, `first_word`, `stage_up`, `player_absent`, `learned_trick`, ... |

## Rules (v1)
- New word: strength 0.35. Each repeat: `strength += (1 - strength) * 0.35`.
- Stages by known words: Nibble 5, Byte 20, Kilobyte 50 (+ at least 10 memories).
- Praise: weight +0.1, mood +0.1. Correct: weight −0.1, mood −0.05.
- Tricks: the first try never works. Each try adds about 12% of the missing `skill`, a good one more. The first good try from `skill` 0.6 on sets `learnedOn`.
- Abilities learned with time: `skill` is the part of the time that has passed. With riddles: added when they are solved.
- Away for 1+ days: a `player_absent` memory, mood drops (max −0.5).

## Storage
- Folder: `<persistentDataPath>/soul/` in Unity.
- Saves are atomic (temp file, then replace).
- `backups/soul-YYYYMMDD-HHMMSS-fff.json`: at most one every 10 minutes, plus one on every stage change. The last 10 are kept.
- If `soul.json` is corrupt it is renamed to `soul.corrupt-<time>.json` and the newest good backup is loaded.

## Reading it from Python (Raspberry Pi, later)
```python
import json
soul = json.load(open("soul.json", encoding="utf-8"))
assert soul["schemaVersion"] <= 1
known = [k["word"] for k in soul["knowledge"] if k["strength"] >= 0.5]
```
