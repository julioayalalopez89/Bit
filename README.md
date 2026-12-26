# Bit

A Tamagotchi-style game where a small AI learns only from what you teach it. It lives in a 3D world made of 0s and 1s, born in an empty void, and the world builds itself as Bit learns.

Bit's **soul** (knowledge, personality, memories) is saved on your computer and is independent of any game. Later the same soul can move into the RoboWar game ([AutoMataArenaV2](../AutoMataArenaV2)) and into a real Raspberry Pi robot.

- **Design doc:** [`docs/design.md`](docs/design.md)
- **Soul file format:** [`docs/soul-format.md`](docs/soul-format.md)

## Folders

```
Bit/
├── docs/                 design doc, soul file format
├── game/                 the Unity project (see game/README.md)
│   └── Assets/_Project/Scripts/Soul/
│       ├── SoulData.cs   the soul file structure
│       ├── SoulRules.cs  teaching, praise/correct, growth, absence
│       ├── SoulStore.cs  save/load with backups and recovery
│       └── SoulKeeper.cs Unity component that owns the soul while playing
└── tests/SoulCore.Tests  runs the soul logic outside Unity
```

## Run the tests

Needs the .NET 8 SDK.

```
cd tests/SoulCore.Tests
dotnet run
```

## Status

- [x] Step 1: soul core (data, rules, save/load, backups) + tests
- [x] Step 2: Unity project + SoulKeeper in a scene
- [x] Step 3: glyph renderer (3D 0/1 billboards, data field)
- [ ] Step 4: Bit + the orb in the void, orbit camera
- [ ] Step 4b: feed, play and fight, offline
- [ ] Step 5: teaching UI (click + type), praise/correct
- [ ] Step 6: action loop
- [ ] Step 7: Bit → Nibble morph + floor assembling
