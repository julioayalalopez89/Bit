# Bit — Unity project

The Unity project lives in **this folder** (`game/`), so the `.gitignore` here applies to it. The soul scripts are already in `Assets/_Project/Scripts/Soul/`.

## Create the Unity project (one-time, on Julio's PC)

1. In Unity Hub: **New project → Universal 3D (URP)**, current **Unity 6 LTS** (or the same version you use for RoboWar). Name it `Bit` and choose a temporary location.
2. Close Unity. Move `Packages/` and `ProjectSettings/` from the new project into this `game/` folder. Move the contents of its `Assets/` into `game/Assets/` (keep our `_Project/` folder).
3. In Unity Hub: **Add → Add project from disk →** select `game/`.
4. Add Newtonsoft JSON: **Window → Package Manager → + → Install package by name →** `com.unity.nuget.newtonsoft-json`. (If it is already listed as installed, skip this.)
5. Check that the Console has no errors.

## Try the soul (step 2)

1. Create a scene `Assets/_Project/Scenes/Void.unity`.
2. Create an empty GameObject named `SoulKeeper` and add the **SoulKeeper** component.
3. Press Play. The Console shows `[Soul] Bit (Bit) loaded from ...`.
4. Stop and press Play again: the same soul loads (it is saved in `Application.persistentDataPath/soul/`).

On Windows the soul file is in `%USERPROFILE%\AppData\LocalLow\<CompanyName>\Bit\soul\soul.json`.

## Folder plan (inside `Assets/`)

```
Assets/
├── _Project/
│   ├── Scenes/        Void
│   ├── Scripts/
│   │   ├── Soul/      soul data, rules, save/load (no UnityEngine except SoulKeeper)
│   │   ├── World/     glyph renderer, data field, world assembly
│   │   ├── Creature/  Bit's shape masks, morphs, action loop
│   │   └── UI/        teaching input, praise/correct
│   ├── Art/           glyph atlas, materials, shaders
│   └── Data/          stage masks (.txt)
└── ThirdParty/
```

Commit only `Assets/`, `Packages/` and `ProjectSettings/`. The `.gitignore` excludes `Library/`, `Temp/`, `Logs/` and builds.
