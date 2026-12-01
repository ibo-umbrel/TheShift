# The Shift: development log

A first-person voxel climbing game about a world of floating sky islands at sunset. Built in one day,
1 December 2026, with Unity 6 (6000.6.2f1, URP) and Blender 5.2. Every texture, sound, model, font and interface
element is made in code or in a Blender script; the game has no imported art or audio.

Version 1.0.0 shipped for the web (WebGL) and Windows. Version 1.1.0 (2 December 2026) adds LAN multiplayer, a
torch and a calmer sound mix; 1.1.1 is the first release of those changes with downloads. Version 1.1.2 adds a
Linux version.

## Version 1.1.2

- **Linux version.** Releases now include a 64-bit Linux build, with the same game and LAN multiplayer as Windows,
  so Windows and Linux players can join each other's worlds.
- Release downloads no longer include Unity's Burst debug folder, which is not meant to be shipped.

## Version 1.1.1

The same game as 1.1.0. The automated release builds ran out of disk space while downloading the Unity editor image,
so 1.1.0 was never published; the workflow now frees about 30 GB on the build machine first.

## Version 1.1.0

**New**

- **LAN multiplayer (Windows).** Up to five players on one local network climb the same world, like Minecraft's
  "Open to LAN". The host opens the world from the pause menu; others pick it from **Join a LAN game** on the title
  screen, or type its address in **Direct connect** (`192.168.1.20:47820`, port optional). Block edits, the time of
  day and the sky whale stay in step, late arrivals receive every edit made so far, and other climbers appear as
  blocky figures in their own colour with name tags and lit torches. TCP port 47820 (next free up to 47829), UDP
  47821 for discovery; no extra packages, only .NET sockets.
- **Torch.** F lights a torch in the left hand: warm, flickering light about 13 m around the player. The voxel,
  model and water shaders gained a small torch-light array, so every player's torch lights the world.
- **Run with Ctrl** on Windows (double-tap W still works; the web build keeps double-tap only, since Ctrl+W closes
  the browser tab).

**Sound**

- Quieter overall, with separate levels for effects, ambience and music.
- A calm, slowly breathing drone under the world, and new wind: noise through a steep low-pass whose tone rises with
  slow, uneven gusts. Nothing above 2 kHz, so it no longer sounds like static.
- The whale sings a new song with a voice-like timbre and rising cries in the range small speakers can play, and it
  carries across the whole sky instead of fading out at 520 m.
- Sounds no longer drop out: 64 voices instead of 32, the ambience, music and whale outrank effects, silent loops
  release their voice, and effects take a free or nearly finished slot instead of cutting off the next one in turn.

**Tools**

- `-lantest host` and `-lantest join` / `-lantest direct` run an automated two-player LAN check on Windows.
- **The Shift > Export sounds** writes every synthesised sound to WAV.

## Timeline

| Time (UTC+5) | Work |
| --- | --- |
| 18:20 | Read the brief, `QUALITY.md` and the ten concept paintings. Chose an all-code architecture in Unity. |
| 18:30 to 19:15 | Wrote the voxel engine, island generator, shaders, player, audio synthesis, interface and test bridge. |
| 19:15 | First compile in batch mode: no errors. First Windows build: black screen (see problems below). |
| 19:20 to 20:15 | Screenshot tours, look development, and a scripted autopilot that plays the whole climb. |
| 20:15 | First complete run in headless Chromium: summit reached, ending played, all checks green. |
| 20:20 to 21:15 | Playtest feedback: broken whale model, inverted vertical mouse. Gameplay review against `QUALITY.md`. |
| 21:55 | Block selection outline misaligned with blocks: fixed. |
| 22:05 to 22:45 | Press renders, app icon, store cover, README, GitHub Actions, version 1.0.0 release. |

## Design

The brief asked for a climb from a small low island to the highest island in the sky, taking a newcomer five to
ten minutes, with a sky whale, a creature that reacts, a sunset turning into night, and a fall that goes
wonderfully wrong. The concept art set the palette: golden backlight, warm strata, violet shadows, a sea of clouds.

The climb is hand-laid; the shapes come from deterministic noise.

1. **The meadow** (start, 52 m): flowers, two trees, a spring, three tufts. A three-block gap teaches mining and
   building outward.
2. **Ochre steps**: terraces two blocks high, so one placed block makes a stair. Teach safely.
3. **The old bridge**: planks with two broken stretches to fill.
4. **The falls**: a two-tier waterfall pouring into the clouds and seven-block cliffs that need stairs or a
   pillar. Test.
5. **Skyglass hollow**: a gap to bridge to a lantern-lit cave mouth, then a dark spiral tunnel lit by pale crystals,
   with windows to the sky. A change of pace: no building, just walking in the dark.
6. **Drift stones**: small floating rocks to hop and build between. Twist.
7. **The hanging garden**: a big tree and more tufts, halfway to the sky.
8. **The grand stair and the summit** (146 m): a ruined two-flight stair with collapsed steps, then a plaza, ruined
   towers and a column of light that has been visible from the very first frame.

The column of light is the goal marker; the compass ribbon and altitude gauge reinforce it without words.
Island names appear the first time you land on each one.

## Architecture

The scene contains two objects; `GameDirector` builds everything else at runtime.

- **World:** one 224 x 192 x 224 voxel volume in 32-block chunks. The mesher emits only visible faces. Each vertex
  carries ambient occlusion from its three neighbours, sky visibility (13 rays per open cell, cached, so caves are
  dark and overhangs shaded) and glow light from crystals and lanterns with a line-of-sight test. About 164,000
  vertices for the whole world. Edits remesh only the touched chunks.
- **Textures:** 25 block textures painted per pixel in code into a texture array: strata bands, bark rings, planks
  with nails, crystal facets, lanterns, plants. Per-block tone shifts and a slow world-space variation in the shader
  stop repetition.
- **Shaders (hand-written URP HLSL):** blocks and plants (wind sway) with cascaded soft shadows, water with
  fresnel sky reflection, waterfalls, a sky with sun, moon, stars, a galactic band, aurora and sunset clouds, a cloud
  sea, the beacon, particles. Fog samples the same sky function, so distant islands melt into exactly the sky
  behind them.
- **Day and night:** golden sunset to starry night over seven minutes; the main light hands over from sun to moon
  at its dimmest moment. Lanterns and fireflies take over after dark.
- **Models (Blender):** `Tools/blender/make_models.py` builds the whale (with a small garden on its back), the tuft
  and the pickaxe as voxel meshes with baked colours and corner shading, and exports FBX.
- **Audio:** every clip is synthesised at startup: footsteps per material, mining and breaking, placing, the
  whale's song (frequency glides through a reverb), creature chirps, wind, waterfalls, crickets, birds, and gentle
  generative music. On the web build Unity plays these through the Web Audio API.
- **Interface:** a hand-drawn pixel typeface (upper and lower case, digits, punctuation) and panels painted at the
  exact size they are shown: parchment, carved stone, wooden plaques with brass nails, brass-and-glass hotbar cases,
  isometric block icons rendered from the block textures. The title is built from blocks in the same lettering.
- **Feel:** coyote time and jump buffering, automatic one-block step-ups, sneaking that stops at edges, a bridging
  helper (look down past an edge to build outward) and a pillar helper (look straight down mid-jump), wind-up,
  impact and recovery on every swing, cracks, chips and dust, landing dips and shake.

## Problems found and fixed

Found by screenshot tours, the autopilot, the browser playtest and playtest feedback.

- **Black screen on the first Windows build.** A disabled screen-space ambient occlusion feature was still
  constructed in the player and its shaders had been stripped. Removed the feature; ambient occlusion is baked into
  the voxels anyway.
- **Interface panels tiled with seams.** Nine-slice tiling of small pixel sprites. Panels are now painted at the
  exact pixel size they are displayed.
- **Bold text merged letters** such as m and w. Bold now thickens strokes without closing one-pixel gaps.
- **Everything looked beige.** Fog too dense and exposure too high against ACES tone mapping. Thinned the fog,
  lowered exposure, raised contrast and saturation, and gave the cloud sea more relief and violet shadows.
- **Cave glow flooded every wall teal.** Glow light now falls off quadratically over a shorter radius.
- **A tree blocked the first view, and the pickaxe filled half the screen.** Moved trees out of the spawn's sight
  line; rescaled and re-posed the pickaxe.
- **Respawning inside a block.** After a fall the player returned to remembered ground where a block had since been
  placed. Respawn points are now validated, and the player is pushed out of any block as a general safety net.
- **The diagonal bridge and stair were easy to fall off.** Widened the old bridge to three blocks and rebuilt the
  summit stair as two straight flights with a landing.
- **Particle velocity errors** (3,263 log lines): one axis set in a different curve mode. Fixed.
- **Pause did not stop time,** so you kept falling while paused. Pausing now freezes the game.
- **Returning to the title** would have unloaded code-made textures, sounds and materials. They are kept alive
  across scene reloads; the browser test clicks the real button to prove it.
- **The whale's tail, flukes and fins floated off at odd angles** (and the tuft's sprout hung off its face). The
  FBX exporter's apply-transform option mangles nested objects. Every part now exports as a top-level object with
  its origin at its joint, and `ModelRig` rebuilds the joint chain in Unity.
- **The whale path clipped islands.** A new editor check measures clearance along the real generated world; the
  paths now keep at least 17 m from every block.
- **Vertical mouse look was inverted.** A sign error; the browser test now checks that moving the mouse up looks up.
- **Ctrl to run closed the browser tab** (Ctrl+W). Running is now a double-tap of W.
- **Model colours looked bleached.** Vertex colours are sRGB but the project renders in linear space; the model
  shader now converts them.
- **Debris chips rendered black.** Mesh particles were not receiving the particle colour; debris is now spinning
  coloured chips.
- **The block selection outline was skewed.** It was attached to the player and inherited the view's rotation;
  the outline and crack overlay now live in world space.

## Testing

- **Scripted browser playtest** (`Tools/playtest/playtest.js`, Playwright with headless Chromium on the real GPU).
  It clicks "Begin the climb", then checks walking, jumping, mouse look in both axes, mining, choosing a slot and
  placing with real keyboard and mouse input. An in-game autopilot then drives the same input layer through the
  whole climb: gathers blocks, falls off an island on purpose, bridges gaps, builds stairs and pillars, walks the
  cave and reaches the summit. Finally it clicks "Back to the title". Final run: 17 of 17 checks passed, summit in
  271 s of game time, no rescue teleports, no console errors.
- **Frame rate** (Intel Arc 140V laptop GPU, 1920 x 1080): about 120 fps in the browser and on Windows, the
  display's refresh cap, with a 5th percentile of 120 fps. A dynamic resolution step exists as a safety net and
  did not trigger in the final runs.
- **Windows autopilot** (`TheShift.exe -autoplay -timescale 3`): summit reached with no rescues and no errors.
- **Screenshot tours** of the title and ten spots, used for look development against the concept art.
- **Editor tools:** model preview renders, and a world check for whale clearance.

## Known limitations

- The autopilot steps over obstacles in code rather than double-tapping W, so running is covered by code review,
  not by a test.
- A new player's time to the summit is estimated from the autopilot's five minutes, not measured.
- The GitHub Actions build needs Unity licence secrets; without them only the checks job runs.
- The web version must be served over HTTP (itch.io or a local server); browsers will not run it from a file.
