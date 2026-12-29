# Bit — Stage 1 Design Doc (v0.4)

Copy of the design doc in the Claude MAIN project (`claude/bit-stage1-design.md`).

A Tamagotchi-style game where a small AI ("Bit") learns only from what the player teaches it. Its "soul" (knowledge, personality, memories) is stored locally and is portable: later it can be installed into the RoboWar Unity game (Stage 2) and finally into a real Raspberry Pi robot (Stage 3).

## Vision across stages
1. **Stage 1 — Bit (this doc):** Tamagotchi in a binary world. The player teaches it.
2. **Stage 2 — RoboWar game:** the same soul file loads into a robot in the Unity arena; its traits shape how it fights.
3. **Stage 3 — Real robot:** a Python program on the Raspberry Pi loads the same soul file.

### Main idea: the character develops through its bits (Julio, 2026-12-26)
The number of bits is the heart of the game: more bits = a bigger, more detailed character, up to about 500 bits. There is no main animal: a character can be anything. The player chooses its form at the start.
1. **Offline game (now):** the player raises the character alone. It can grow only up to a **bit limit**.
2. **Online world (web, later):** to pass the limit, the player enters a bigger world on the web, where characters meet and can fight each other to win more bits.
3. **3D evolution (later, maybe a separate game):** with enough bits, the character evolves into 3D.

Still open: the offline limit (200 bits for now), how bits are earned offline, whether the loser of a fight loses bits, and whether the online world and the 3D game are new stages or part of RoboWar (Stage 2).

**Core rule:** the soul file is independent of any game. Each game is just a "body".

## Art direction: a 3D world made of 0s and 1s
- Everything is drawn with the characters `0` and `1` on a dark background.
- **The world is 3D:** every 0/1 is a glyph placed in 3D space, seen in perspective. Glyphs always face the camera (billboards), so they stay readable while the world rotates.
- **Depth layers:**
  - Background: the inside of an endless sphere of dim green 0s and 1s, with light falling down its columns (digital rain). The character is made of digits of this wall. Farther glyphs are smaller and darker (depth fade). The player sees it like with a flashlight: the borders of the screen are dark.
  - World structures (floor, objects): medium brightness. **They do not exist at the start.**
  - Bit: the brightest layer. Its body is made of 1s that sometimes flip to 0 (shimmer).
- **Creature shapes:** each stage is a 2D text mask (`#` = body, space = gap, e.g. eyes), extruded into a few depth layers so it has volume when rotating.
- **Speech:** the wall's own 0s and 1s light up and form the words next to the creature.
- **Palette (v1):** background #020503, dim #1D4A2C, medium #3F8F5A, bright #9DFFBD.

### Camera and rotations
- Slow automatic orbit around the creature, with a slight downward tilt.
- The player can drag to rotate the world.
- Camera reacts to events: leans in when Bit asks a question, pulls back when it plays.

### 3D transitions
- **Evolution morph (signature effect):** on growth, the creature's glyphs explode into a sphere, swirl, and reassemble into the new stage's shape.
- **World assembly:** new structures form from bits that fall or fly in from the data field (the floor forms from falling 0s that settle into a grid).
- **Scene / menu transitions:** the camera dives through the data field, or the world rotates like a cube face.
- **Bit-flip wave:** a ripple of 0→1 flips across the world for important moments (first word, new stage, player returns after a long absence).

### Design rule
Game logic stays simple and grid-based (2D). Only the renderer is 3D.

## The world builds itself
**Opening story:** after the player chooses a character, it grows in about five seconds to everything it can become, breaks into bits and only one stays. That one bit is where the game starts.

Bit is born in a **void**: no floor, no room, nothing ordinary. Only the floating data field, Bit, and one glowing **orb**.

| Bit stage | World |
|---|---|
| Bit | void + data field + one floating orb |
| Nibble | the floor assembles from falling bits; first objects appear (ball, battery) |
| Byte | more objects (lamp, box); the space starts to feel like a place |
| Kilobyte | a full space; new things can appear when the player teaches new concepts |

## Teaching mechanics
1. **Naming:** click something, type a word. Repetition makes the association stronger. First lessons: the orb and Bit itself.
2. **Praise / Correct:** two buttons that adjust behavior weights and traits.
3. **Tricks:** the player draws a shape with the light and the animal tries a trick. It fails at first and learns with practice. A circle = a spin, a line up = a high jump, shaking = a flip. The map of abilities shows what it can learn by practice, with time together and by solving riddles.
4. **It asks:** when curiosity is high, it points at an unknown thing and shows `?`.
5. **Quizzes (puzzle element):** it tests itself; later it gives the player simple logic puzzles.

## Needs
- **Energy:** recharge (from the orb at first, the battery later).
- **Curiosity:** drops if nothing new is taught.
- **Mood:** affected by praise, attention and absence.
- **It never dies.** Absence is recorded as a memory.

## Growth (based on knowledge, not time)
| Stage | Unlocks at | Abilities | Look |
|---|---|---|---|
| Bit | start | beeps, blinks, moves | 1 blinking pixel |
| Nibble | 5 words | single words | small blob |
| Byte | 20 words | two-word phrases, notices habits | creature with eyes |
| Kilobyte | 50 words + memories | asks questions, recalls events, starts quizzes | small robot with antenna |

## How it "thinks" (no AI model in v1)
Every few seconds it picks an action, weighted by needs and traits. Praise/correct adjusts the weights.

## Soul file
See [`soul-format.md`](soul-format.md).

## Out of scope for v1
Voice, LLM, multiple rooms, online features (the online world comes after the offline game).

## Tech
- Unity (URP), C#. 3D scene with a perspective camera.
- **Glyph rendering:** GPU-instanced quads with a 2-glyph texture atlas ("0", "1"); a shader picks glyph, brightness and fade per instance and billboards toward the camera.
- **Morphs and world assembly:** each glyph lerps to a target position.
- **Camera:** orbit script + DOTween or Cinemachine.
- **Optional:** light bloom on the bright layer.
