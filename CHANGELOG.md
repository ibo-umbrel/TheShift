# Changelog

All notable changes to The Shift. The newest version is at the top.

## Version 1.4.0 (16 December 2026)

**New: levels 2 to 5, the blossom clock tower, Winterlight village, the giant archway and the glass garden, a level select and settings**

- **Level 2, the blossom clock tower.** From level 1's summit an arched bridge and three petal stones lead onto a
  wide floating valley of cherry blossom trees and flower meadows, with a stream that pours off its edge and the
  village of Rosewick. Climb the stair round the great blossom tree to its tree house, cross the sky bridge and wind
  up the pink clock tower's outside stair, jump the golden ledges past the clock and reach the beacon between the
  turrets on top. This level is about climbing, with a few short jumps; no building is needed. New blocks (petal
  turf, rosestone, blossom wood and leaves, pink and lilac plaster, white trim, slate, rose tiles, windows, two
  flowers) and a new pink and blue morning sky.
- **Level 3, Winterlight village.** From the top of the clock tower a lantern-lit bridge leads to a snowy plateau
  at dusk. Slide across the frozen lake and jump its three channels of open water, cross the village of Winterlight
  and its Christmas market, hop along a row of snowy roofs, climb the scaffold beside the giant snowman house, ride
  the ice chute down and follow the garland up the giant Christmas tree to the beacon under its star. New blocks
  (lake ice, spruce, timber, red and green cloth, string lights, gift boxes, candy canes, baubles, star gold).
- **Ice.** Lake ice is slippery: you speed up and slow down slowly on it and run a third faster, and a jump keeps
  that speed, so a run-up on the ice jumps further. Letting go of sprint in mid-air no longer slows a jump down.
- **Level 4, the giant archway.** From the Christmas tree's deck a bridge and two drops lead down into a sunny
  forested river valley. Walk up the tail of a giant stone beast standing in the river and along its back, drop to
  the far bank, climb the chains up the south leg of a huge red rock arch to the town of teal roofs on its top, drop
  down a shaft onto the houses hanging under the arch and from roof to roof, climb back up and up the summit tower
  to the beacon. New blocks (arch rock, carved stone, teal tiles, chains, rope) and a new clear afternoon sky.
- **Chains and ropes.** Hold jump (or walk into them) to climb chains and ropes; let go to slide slowly down, and
  hold sneak to stay put.
- **Level 5, the glass garden.** The last level. From the top of the arch's summit tower a bridge leads onto the
  walls of an old city of orange roofs on a misty golden morning. Jump the two breaks in the south wall, climb onto
  the arena's ring and walk round it, drop onto the market hall's roof and follow the east wall to a glass bridge
  into a great greenhouse dome full of jungle. Drop to the boardwalks over the ponds, ride a lift up to the giant
  tree's deck, climb the chain up its trunk and ride the second lift up through the dome's crown to the beacon in
  the cupola. New blocks (orange tiles, cream stone, marble, glass, dark iron, jungle leaves) and a new misty
  morning sky.
- **Lifts.** Lifts rise and fall on their own timetable, waiting a few seconds at the bottom and the top. Step on
  while one waits and it carries you up; you cannot be trapped under one.

- **Settings.** A new settings screen on the title and in the pause menu: master, music, effects and wind and
  water volume; fullscreen or windowed with a choice of resolution; VSync and a frame rate limit (30 to 240 fps, or
  none); mouse sensitivity, invert mouse and the field of view (60 to 100). Changes apply at once and are saved on
  your computer; "Reset to defaults" puts everything back.
- **Level select.** "Begin the climb" now opens a popup with the five planned levels. Levels you have reached can be
  started; later levels show as locked, and levels not built yet as "Coming soon". The highest level reached is
  saved on your computer. This replaces the "Continue at level N" button.
- **The Rime Spindle (level 2) is removed.** It did not reach the quality and look we want, and the blossom
  clock tower replaces it.
- **A plan for five levels** (`docs/level-plan.md`): Sunset meadows, the blossom clock tower, a Christmas village,
  the giant archway and the glass garden, each with its own look and main skill.
- **New level playbook:** levels are now designed as Minecraft-style fantasy builds on big terrain, with travel
  across the ground and climbing up, starting from web references (`reference/concept/levels/NNN/refs/`). The
  reference images for the plan are in `reference/concept/builds/`.
- Version 1.3.0 and this version cannot join each other's LAN worlds.

## Version 1.3.0 (7 December 2026)

**New: one continuous climb, level after level**

- **Level 2 starts on level 1's summit.** Reaching the column of light plays a short cutscene while the next level
  streams in around the summit, then the climb carries on from exactly where it stopped, with no loading screen.
  Only the level you are on and the one before it are kept loaded; the older one is let go once the next has loaded.
- **Level 2, the Rime Spindle:** a frozen climb of basalt pipes, rime shelves, copper harp frames and a fluted ice
  spindle under a cold white sky, built for jumping rather than building: beam gaps, a pipe comb, a ring of pipe
  tops and a ledge that spirals round the spindle with four gaps to jump.
- **Checkpoints.** Each level's start is a checkpoint: a fall puts you back there, not back on level 1.
- The title screen has "Begin the climb", and "Continue at level N" once you have reached a later level.
- Every level is described in `Assets/TheShift/Resources/Levels/LevelCatalog.json` (number, start, summit,
  generator, sky), with concept images in `reference/concept/levels/` and a guide to making new ones in
  `docs/level-playbook.md`.
- LAN worlds stay on level 1 and end at its summit as before. Versions 1.2.0 and 1.3.0 cannot join each
  other's worlds.

**Removed: the summit whale encounter**

- The fight with the Tenant on the whale's back, riding and flying the whale, and its music, models, shaders and
  subtitles are gone. Reaching the summit's column of light ends the climb again, as it did before 1.2.0.
- The sky whale stays, swimming between the islands. It can no longer be ridden.

**Fixed**

- **High drops onto blocks no longer start the fall into the clouds.** The fall now begins only at the fall line,
  4 blocks below the bottom of the world, where nothing is generated and nothing can be placed. Before, any drop
  faster than 9 m/s with open air under the middle of the player started it, even when the player was about to land
  on a block.
- **A fall starts again at the last checkpoint** (the start of the level you are on), facing the summit, with no
  speed, camera shake or fall effects left over. Before, it put the player back on ground they had stood on a few seconds earlier.
- **The sound no longer cuts out.** One of the whale's three songs was synthesised entirely as invalid samples
  (not-a-number), and whenever the whale sang it every sound in the game went silent for its 13 seconds. Any such
  sample is now reported as an error and silenced.

## Version 1.2.0 (4 December 2026)

**New: installers**

- **Windows installer.** `The-Shift-1.2.0-Windows-Setup.exe` installs the game for your user (no administrator
  rights needed), adds Start menu and desktop shortcuts, and uninstalls from Settings like any other program.
- **Linux AppImage and .deb.** The AppImage is a single file that runs on any distribution without installing; the
  .deb installs the game to `/opt/the-shift` with a menu entry and a `the-shift` command on Debian and Ubuntu.
- The zips are still there for every platform.

**New: the summit is not the end (single player)**

- **The sky whale arrives at the summit,** crusted with a dark blight, and parks its head at the edge. Jump onto it
  and it lifts away with you on its back.
- **Hollowmere, the Tenant.** A parasite rooted in the whale's back rises out of the crust in a short cutscene: a
  smug squatter with a crown of bone, nine eyes and a lot to say. Its name and health bar sit at the top of the
  screen, and its lines appear as subtitles over a murmuring, synthesised voice.
- **A fight in three phases.** Its eyes: tentacles rear up over a red ring and slam down, then stay pinned long
  enough to strike the eye at the wrist. Its brood: three brood sacs hatch Lodgers that rear before they lunge, while
  the Tenant charges a Glare that sweeps across the back (take cover behind a ridge or a sac). The whale: it forces
  the whale to roll (hold Shift to grip) and to dive (get behind a ridge out of the wind), then sags, spent, with
  its great eye in reach.
- **Falling off is a long drop into the clouds,** and the whale swoops under you: you wake on its back while the
  Tenant gloats and heals a little (never past the start of its phase).
- **Fly the freed whale.** When the Tenant dies its eyes burst, it crumbles, and the blight burns off the whale.
  Then the whale is yours: the mouse (or A and D) steers and climbs, W and S set the pace, Space climbs and Shift
  dives. Fly up through the summit's column of light for the ending. The ending's time now covers the fight and
  the flight as well as the climb.
- Boss music: a D minor piece that gains a layer each phase, and a D major theme for the flight. Every model,
  sound and note is made by the project's own tools (Blender script and the code synthesiser).
- A LAN world keeps the old summit ending, since the fight is built for one player.

**Fixes and changes**

- The camera's slow circle around the summit's beacon plays again when you reach the summit, before the whale
  arrives.
- Returning to the title screen in the middle of a fall clears the white fade and the falling wind, so they no
  longer carry over.
- The whole sound mix is 20% quieter.

**Testing**

- `-bosstest [folder]` plays the encounter from the summit to the ending with a bot using the real input, logs the
  frame rate per stage, and saves screenshots to the folder. `-uncapped` turns vertical sync off for the
  measurement. The web playtest continues from the summit into the fight.

## Version 1.1.2 (2 December 2026)

- **Linux version.** Releases now include a 64-bit Linux build, with the same game and LAN multiplayer as Windows,
  so Windows and Linux players can join each other's worlds.
- Release downloads no longer include Unity's Burst debug folder, which is not meant to be shipped.

## Version 1.1.1 (2 December 2026)

The same game as 1.1.0, and the first release of those changes with downloads. 1.1.0 was never published because
its release build failed.

## Version 1.1.0 (2 December 2026)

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

## Version 1.0.0 (1 December 2026)

First release, for the web (WebGL) and Windows.

- A first-person voxel climb across eight floating sky islands at sunset, from a small meadow to a summit marked by
  a column of light.
- Mining and building to bridge gaps and climb cliffs, with bridging and pillar helpers.
- A sky whale, tufts (small creatures that react to the player), and a sunset that turns into a starry night.
- All textures, sounds, models, fonts and interface art are generated in code or Blender scripts.

See [DEVLOG.md](DEVLOG.md) for how version 1.0.0 was designed, built and tested.
