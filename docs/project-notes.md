# Bit — Project notes

Last updated: 2026-12-26

## What Bit is
A Tamagotchi-style AI that learns only from what the player teaches it. It lives in a 3D world made of 0s and 1s, is born in an empty void, and the world builds itself as Bit learns. Its **soul** (knowledge, personality, memories) is a local JSON file that is independent of any game, so it can later move into:
1. **Stage 1 — Bit** (this game)
2. **Stage 2 — RoboWar**, the Unity arena game (repo AutoMataArenaV2, folder `game/`)
3. **Stage 3 — a real Raspberry Pi robot** (Python reads the same soul file)

## Where things are
- **Repo:** https://github.com/julioayalalopez89/Bit (public, branch `main`)
- **Local copy:** `D:\GITHUB\activos\Bit`
- **Design doc:** `docs/design.md` (v0.3)
- **Soul file format:** `docs/soul-format.md`
- **Step checklist:** `README.md`
- **Unity setup steps:** `game/README.md`

## Key decisions (and why)
| Decision | Why |
|---|---|
| Start simple: one Tamagotchi game first, then RoboWar, then the real robot | Small enough to finish as a solo developer |
| The soul file is independent of any game ("each game is just a body") | So the same AI can move between games and the real robot |
| No AI model (LLM) in v1; learning = weighted word associations + trait/behavior weights | Local, simple, explainable, easy to save. An LLM can be added later that *reads* the soul |
| Bit never dies; absence becomes a memory | The soul must survive to travel to future games |
| There is no main animal: a character can be anything (robot, dog, ghost...), up to about 500 bits. Each form is one text file in `Resources/Characters`, with drawings from few bits to many; the largest drawing that fits the soul's `bits` is shown, always flat and facing the camera. Bits come from food, playing and fighting; teaching can give bits from Step 5. Words still decide the stage | Julio's decision (2026-12-26): no fixed character, biggest about 500 bits. A new form needs no code |
| The player chooses the form on a screen with arrows (`World/FormPicker.cs`) that opens while the soul has no form. Saved as the optional `form` in `soul.json`; `schemaVersion` stays 1 because old souls still load and other programs can ignore it | Julio wants the player to choose (2026-12-26) |
| 19 animals: Lion, Wolf, Tiger, Fox, Elephant, Bear, Panda, Deer, Horse, Gorilla, Shark, Dolphin, Orca, Whale, Octopus, Sea Turtle, Jellyfish, Crocodile, Clownfish (plus Dog, Robot, Ghost). Drawn as simple shapes in `tools/characters/land.py` and `sea.py`; `python tools/characters/make.py` turns them into about 11 sizes each. `moves` in the file = walk, swim or drift | Julio's list; one shape gives every size, and a change is easy to redo |
| The offline game is a Tamagotchi loop: food gives energy and 1 bit, playing and fighting spend energy and give more bits. Energy lasts about 8 hours; after an absence it is hungry, never empty. Rules in `Soul/CareRules.cs`, using the `needs` that `soul.json` already had, so the format does not change | Julio asked for feed, play and fight, offline first (2026-12-26) |
| Fights are turn-based: Strike beats Smash, Smash beats Guard, Guard beats Strike. The opponent shows its plan, true 60% of the time (reading it wins about 9 of 10 fights, random moves about half). Wild opponents have about the same bits. Losing costs no bits. Rules in `Battle/Battle.cs`, without UnityEngine | Works with one finger, simple for a solo dev, and an online server can reuse the same rules. "Losing costs nothing" is Claude's proposal |
| Tapping the orb now feeds the character instead of giving free bits | Free bits would make feeding, playing and fighting pointless |
| Drawings are edited by hand in Unity with **Bit > Drawing Editor** (`Scripts/Editor/`): every form, size and action, bit by bit. Actions are still moved by code until "Make pictures" turns one into pictures for that size (`== Name @Walk` in the form's .txt, `.` = empty cell); from then on the game plays those. `tools/characters/make.py` does not overwrite a file edited by hand | Julio wants to edit all the bits of each animation picture (2026-12-27) |
| A change in bits shows as a big "+5 bits" or "-5 bits" at home and the counter runs to the new number | Julio did not notice the bits he had won |
| Every bit can be seen: bits that are not enough for the next drawing make the drawing itself grow (`Creature/DrawingGrowth.cs`): whole rows and columns are repeated, spread over the body, and the last few bits lie on its back. Ghost also got drawings of 10 and 16 bits | Between two drawings nothing changed on screen: Julio went from 7 to 20 bits as a Ghost and saw no difference. First they circled around the character; Julio did not want loose bits. Then they were a darker layer behind the body, which looked like an ugly circle (2026-12-27) |
| The game has its own drawing editor for players (`UI/EditScreen.cs`, the Edit button at home): any size the character has reached and any action. It must use exactly the bits the drawing has, so a new look never gives free bits. Saved in `persistentDataPath/drawings/<Form>.txt`, never in the soul or in the original files; "Original" deletes it. In development builds every size is open | Julio wants an editor inside the game too (2026-12-27). Keeping it out of `soul.json` keeps the soul independent of this game |
| Energy and mood are never shown to the player: the character shows them by what it does (`Soul/CareFeelings.cs`: hungry calls, sad turns away, happy jumps, tired lies down, but anything can happen). Hunger comes faster or slower by chance, meals fill more or less, and it can refuse food, a game or a fight without saying why. The numbers are only in the test bar. No change in `soul.json` | Julio wants a Tamagotchi that is not so predictable (2026-12-27) |
| The background is digital rain, like in Matrix: green columns of 0s and 1s all around, with light falling down each one (`DataField.cs`, moved by `Glyph.shader`). The columns are farther than the camera, so none passes in front of the character. The orb stays gold | Julio chose a Matrix look for the whole world (2026-12-27) |
| The character is part of the rain: the falling light goes through its body, the rain around it takes its color, and a wave of its light runs through the rain when it lands from a jump or calls (`Character.TouchTheRain`, `Glyph.shader`). Still no floor | Julio wants the animal to feel connected to the background (2026-12-27) |
| The world is one wall of 0s and 1s and the character is made by lighting up the wall's own digits (`DataField.cs`, `Character.IntoTheWall`). This replaces the columns all around. One cell = one bit, so a character with more bits really is bigger; the cells only get smaller when it would not fit. It walks around the wall, mostly to the sides. The camera only turns a little, in front of the wall | Julio did not want the character centered, and wanted the animal to be part of the background (2026-12-27) |
| The wall is the inside of a sphere with the camera in the middle (`WallSphere.cs`), so the world has no end and the player can look all around. Scripts still work on a flat wall; the shader bends it. The wall and the orb are much dimmer than the character | Julio saw the end of the wall, and wants the world to feel infinite and the character to stand out (2026-12-27) |
| The character walks all around the sphere by itself. `CareFeelings.NextGoal` decides where: it explores, looks for the orb when hungry, comes to the player when happy, goes away when sad. The camera always moves very slowly and follows it softly; a drag stops that until the Center button is pressed. Play, Fight and choosing happen in front, where the world starts | Julio wants the animal to have its own behavior and move in the real world, a way to center it, and a slow camera (2026-12-27) |
| The player sees the world like with a flashlight: a round light in the middle of the screen, and dark borders (`beam` on DataField, done in `Glyph.shader`). The wall and the background are darker. The dark covers the characters and the orb too. The Center button lights up when the animal is in the dark. Only the falling bits in Play keep 35% of their light (`LeastLight` on GlyphRenderer) | Julio wants a darker background and a view that does not see the borders well (2026-12-27); the dark covers the animal because Julio asked for it, and the falling bits stay visible so Play is still fair |
| Columns of big, dim 0s and 1s stand in front of the wall (`BuildBig` in `DataField.cs`), each at its own distance and with its own size. They look like the wall: the digits stay in line and light falls down each column, as fast as on the wall, so in the nearer ones it looks faster. They move more than the wall when the camera swings, and also when the player looks around (`Pass Faster` on DataField). They pass in front of the animal, but there they are darker. The nearest ones keep their light at the dark borders (`Nearest Keep Light`, 0 = off) | Julio wants more depth (2026-12-27), the big digits in falling rows like the background, and to feel that they are closer than the small ones. Before they were behind the wall |
| At home the animal's words are formed by the wall: its own digits light up in green, in the same cells, from top to bottom (`Speech` + `BitFont`, capital letters 5 rows high). They are above the animal, or below it when there is no space, and the dark borders do not cover them. If the wall's digits are too big for the words (an animal of few bits on a phone), they use half cells. The texts are short ("I won't eat") because a phone shows only about 40 columns. The big "+1 bit" is hidden while the words say it. Buttons, counters and the texts of Play, Fight and Edit are still normal text | Julio wants what it says to be made of bits, with the same background and not as something separate |
| At home the player plays with the light (`World/Flashlight.cs`, `UI/CareLight.cs`). It is off until the player turns it on with the Light button or a quick click or tap on the world; the same turns it off, and so does leaving home. While it is on, it follows the mouse, or one finger on a phone. The animal chases it, hides from it or ignores it, by its mood and personality, and gets bored after a while (`CareFeelings.NextLightMood`). Catching it gives mood, no bits. Dragging with the mouse still turns the camera; on a phone one finger does while the light is off, and two fingers, or the light held at the side of the screen, while it is on. The Play button stays for now | Julio wants to play with it without that button and such a common game, and wants the light only after a button or a click, not always (2026-12-27) |
| A circle drawn with the light teaches it to spin (`World/CircleGesture.cs`, `Soul/TrickRules.cs`). It fails at first and learns with about 4 to 13 circles; then it also spins by itself sometimes. Saved as the optional `tricks` in `soul.json`; `schemaVersion` stays 1 because old souls still load and other programs can ignore it, like `form` | Julio wants it to learn specific things (2026-12-27). Next: more tricks, talking, throwing numbers, hide and seek |
| A map of abilities (`Soul/AbilityMap.cs`, `UI/MapScreen.cs`, the Map button at home) with three paths, and each ability opens the next one. Practice, with signs of the light: Spin (circle), High jump (line up), Flip (shake). Time with the game open: Hello (9 min), Loyal (1 h), Endurance (3 h). Riddles solved by the player, 2, 3 and 4 in a row (`Soul/Riddle.cs`, made by chance): Count, Instinct, Clever. Every ability changes something in the game. All of them are saved in `tricks`, so `schemaVersion` stays 1 | Julio wants a map of abilities learned with time, practice or after an intelligence riddle (2026-12-28). Which abilities, their order and their times are Claude's proposal |
| Test: the character on the Windows desktop, without a background and over the other programs (`World/DesktopWindow.cs`, `UI/CareDesktop.cs`, the Desktop button at home, only in the built Windows game). The game opens again with Direct3D 11 for it, because a see-through window does not work with Direct3D 12. It uses the same soul | Julio wants to try it; if they do not like it, it is taken out again (2026-12-28) |
| On the Windows desktop only the character is visible (and its words when it talks): no digital rain around it and no green light through its body | Julio likes the desktop mode, but the background did not blend in with the desktop (2026-12-28) |
| On the Windows desktop every character and its menu are Matrix green (`Character.ShownColor`). Only the look changes: at home it has its own color, and nothing is saved | Julio wants it green like Matrix there (2026-12-28) |
| The desktop mode stays, with the green animal. It is not a test anymore | Julio's decision (2026-12-29) |
| A story of about five seconds after the player chooses a character (`World/EvolutionStory.cs`, `Character.Break`): it grows from 1 bit to all the bits its form can have, calls, breaks into bits and only one stays. Then the game starts and it says "Help me grow". A tap or a key skips it. It never touches the soul. The Story button in the test bar shows it again | Julio wants the player to see what the animal can become and then lose it and start from nothing (2026-12-29). The words are Claude's proposal |
| Offline limit: 200 bits for now (`offlineBitLimit` on SoulKeeper). A soul that already has more keeps them | Proposed by Claude, Julio has not confirmed the number; it leaves the drawings from 200 to 500 bits for the online world |
| The orb floats above the character, on the axis the camera turns around | Beside it, it passed in front of the character as the camera turned |
| The main idea is the character's development through its number of bits. Offline first, with a bit limit; past it, players enter a bigger online world on the web, meet and fight to win more bits; later the characters evolve into 3D, maybe as another game | Julio's vision (2026-12-26); the limit gives players a reason to go online. Details and open points in `design.md` |
| Growth is based on knowledge, not time (Bit → Nibble → Byte → Kilobyte at 5/20/50 words) | Rewards teaching |
| Visual style: everything drawn with 0s and 1s | Strong identity, Bit is literally made of data, simple for a solo dev |
| 3D world with depth, camera orbit, drag to rotate, 3D transitions | Gives depth to the binary world |
| Signature effect: evolution morph (glyphs explode and reassemble) | The memorable moment of the game |
| Bit is born in a void: no floor, nothing ordinary. Only the data field, Bit and one orb | The start must feel strange and special; the world is a visible reward for teaching |
| The floor assembles from falling bits at Nibble; more objects at Byte and Kilobyte | The world grows with Bit's knowledge |
| Game logic stays 2D and grid-based; only the renderer is 3D | Keeps Stage 1 small and the logic reusable |
| Glyphs = GPU-instanced billboard quads with a 2-glyph atlas, not TextMeshPro objects | Thousands of TextMeshPro objects would be too slow |
| Safe saves: atomic writes, last 10 backups, recovery from corrupt files, refuse newer schema | A lost save means a lost AI |
| Soul code has no UnityEngine dependency (except SoulKeeper.cs) | So it can be tested with `dotnet` and reused in other programs |
| Unity 6 (6000.5.4f1) URP, C# 9 max, same folder layout as RoboWar (`game/Assets/_Project/...`) | Consistency between projects; Unity compatibility |
| Bit ships on three targets: Windows PC, Web (WebGL2) and Android APK | Julio wants it playable on PC, in a browser and on a phone |
| Glyphs are baked into one mesh (4 vertices per glyph, glyph data in the UVs) drawn with `Graphics.RenderMesh`; billboard, drift, flip and depth fade happen in the shader. Replaces the first StructuredBuffer version | WebGL2 has no storage buffers, and many Mali GPUs on Android GLES3 allow 0 storage buffers in the vertex shader. A mesh works on every target with the same look and one draw call |
| Web saves: a small `.jslib` calls `FS.syncfs` after each save, and the page saves when the tab is hidden; SoulStore falls back from `File.Replace` to delete + move if the platform lacks it | On the web `persistentDataPath` lives in IndexedDB and only persists after a sync; `autoSyncPersistentDataPath` has a known startup bug on Unity 6. `OnApplicationQuit` does not fire when a tab closes |
| Glyph atlas (0 and 1, 5x7 pixels, point filter) is generated in code (`GlyphAtlas.cs`) | No image file to import or keep in sync; crisp pixel look |
| Glyphs use additive blending (no depth write) | They glow on the dark background and need no sorting |
| Depth effect: `DepthParallax` on the camera swings it a few degrees around the focus, following the mouse (PC/Web) or phone tilt from the accelerometer (Android), smoothed (up to 20° by 12°). It adds itself to the Main Camera on scene load. `QuitOnEscape` (also self-created) quits on Esc. The orbit camera (Step 4) will feed it a rest pose with `SetRestPose` | Shows the void's depth with almost no code; tilt is measured against a slowly re-centering rest so any holding angle works |
| The data field is blue, violet and purple instead of dim green: base color #522890, and each glyph gets its own random hue around it (`Hue Variation` on `GlyphRenderer`, default 0.1), computed in the shader from the glyph's phase | Julio wants blue, violet and purple; the color is stable per glyph, with no extra mesh data |
| A 3D robot head made of 0s and 1s floats in the middle of the void: `GlyphImage` + its own `GlyphRenderer` (drift 0). It draws a text shape from `Art/Shapes/*.txt` (`+` wall from front to back, `#` sticks out in front, `.` sunk in, `*` and `\|` middle of the depth, space empty) or any imported picture (brighter = closer), and turns slowly from side to side | Julio wants to start with a robot face that is not flat and add more images over time; a new one is just a text file or picture, no code. Removed from the Void scene in Step 4: Julio wants it gone now that Bit is there. `GlyphImage.cs` and `RobotFace.txt` stay in the repo for later images |

## Status
- [x] **Step 1: soul core** — `SoulData.cs`, `SoulRules.cs`, `SoulStore.cs`, `SoulKeeper.cs` + 24 tests (87 now, all passing). Committed and pushed.
- [x] **Step 2: Unity project + SoulKeeper in a scene** — Unity 6000.5.4f1 URP project in `game/`, Newtonsoft JSON 3.2.2. SoulKeeper loads and saves the soul in Play mode. Product Name is `Bit` and Company Name is `JutCode`; changing them later moves the save folder and starts a new soul.
- [x] **Step 3: glyph renderer** — `Scripts/World/GlyphRenderer.cs`, `GlyphAtlas.cs`, `DataField.cs`, `Art/Shaders/Glyph.shader`. Tested by Julio in Unity: DataField object in Void shows the flickering 0/1 field.
- [ ] **Step 3b: multi-platform builds** — code written (mesh-based `GlyphRenderer`, `Plugins/WebGL/BitWebSave.jslib`, web sync in `SoulKeeper`, `File.Replace` fallback in `SoulStore`); waiting for Julio's test builds on PC, Web and Android. Julio installs the Hub modules: Web Build Support (installed), Android Build Support with OpenJDK and Android SDK & NDK Tools. Windows Build Support (Mono) is installed.
- [ ] **Step 4: the character + the orb in the void, orbit camera** — `Creature/Character.cs`, `Creature/CharacterDrawings.cs`, `World/Orb.cs`, `World/OrbitCamera.cs`, `World/VoidSetup.cs` (creates them on Play, no scene setup). Tap the orb = feed the character. 22 forms, chosen by the player. `World/BitTestBar.cs` (editor and development builds only) shows any size, action and form without touching the soul. Tested in a Windows build on 2026-12-26 with simulated taps and drags: choosing, orb taps, dragging and the saved choice work. Waiting for Julio's own test, also on a phone.
- [ ] **Step 4b: feed, play and fight, offline** — `Soul/CareRules.cs`, `Battle/Battle.cs`, and the screens in `UI/` (`CareScreen`, `PlayScreen`, `FightScreen`). The test bar opens with the "Test" button in development builds. Tested in a Windows build on 2026-12-26 with simulated taps, upright and wide. Waiting for Julio's test, also on a phone.
- [ ] Step 5: teaching UI (click + type), praise/correct
- [ ] Step 6: action loop
- [ ] Step 7: Bit → Nibble morph + floor assembling

## How to test Step 1 and Step 2
**Logic tests (no Unity):**
```
winget install Microsoft.DotNet.SDK.8     (only if dotnet --version fails)
cd D:\GITHUB\activos\Bit\tests\SoulCore.Tests
dotnet run                                 → expect "87 passed, 0 failed"
```
**Soul in Unity:**
1. Set up the project (`game/README.md`), install `com.unity.nuget.newtonsoft-json`, no red errors in the Console.
2. Empty GameObject `SoulKeeper` + SoulKeeper component → Play → Console: `[Soul] Bit (Bit) loaded from ...`
3. `soul.json` exists in `AppData\LocalLow\...\soul\` with a `born` memory.
4. Play again → same `born` date (same soul).
5. Recovery: play twice, close Unity, break `soul.json`, play → warning, `soul.corrupt-*.json` kept, Bit loaded from backup.

## Pending / open questions
- Julio's list says 10 aquatic animals but names 9: which is the tenth?
- Can the player change the form later? For now it is chosen once; only the test bar can choose again
- Should losing a fight take bits away? Now it costs none; 1 to 3 was suggested
- Is 200 the right offline limit? Are the prices and prizes in `CareRules.cs` right?
- If the first build after a fresh clone shows only the buttons and an error about `ScreenSpaceAmbientOcclusion`, build again: Unity left out render resources during the first import (seen once in a test copy)
- Online: `soul.json` can be edited by hand, so the server must keep its own count of the bits won online and not trust the file
- Add labels `claude-ready` and `needs-julio` to the Bit repo, create issues for Steps 2–7 on project board #10, add Bit to `PROYECTOS.md`
- Later: name for the orb? What Bit says at the Bit stage (beeps/binary)?

## Visual references
- Palette: background #07110B, dim #1D4A2C, medium #3F8F5A, bright #9DFFBD
- Stage masks (`#` = body, space = gap):
```
Bit:       #

Nibble:     ###
           #####
           #####
            ###

Byte:        #####
            #######
           ##  #  ##
           #########
            #######
             #   #

Kilobyte:      #
               #
            #######
           #  # #  #
           #########
           ## ### ##
            #######
             ## ##
             #   #
```
