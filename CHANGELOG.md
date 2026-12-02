# Changelog

All notable changes to The Shift. The newest version is at the top.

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
