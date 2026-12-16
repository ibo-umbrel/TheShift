<p align="center">
  <img src="docs/press/cover-630x500.png" alt="The Shift: a sky whale glides over the floating meadow and the block-built title" width="630">
</p>

# The Shift

**Climb from the lowest island to the highest, before the stars come out.**

| | |
| --- | --- |
| Version | 1.4.0 |
| Platforms | Web browser (WebGL 2), Windows 10/11 (64-bit), Linux (64-bit) |
| Genre | Exploration, building, climbing |
| Play time | About 5 to 10 minutes for a first climb of level 1, a few minutes more for each of levels 2 to 5 (the autopilot climbs each in under 4); five levels are planned in one continuous climb |
| Players | Single player, or up to 5 together over LAN (Windows and Linux) |
| Input | Mouse and keyboard |
| Engine | Unity 6, every texture, sound and model made in code and Blender |
| Downloads | [GitHub releases](https://github.com/ibo-umbrel/TheShift/releases) |

## Store page text (itch.io)

**Short description**

A voxel climb across floating sky islands at sunset. Mine, build bridges and stairs, and reach the summit.

**Full description**

A world of floating islands hangs over a sea of clouds, lit gold by a sun that is slowly setting. You start on a
small meadow far below. High above, a column of light rises from the ruins on the highest island.

Mine the islands for blocks, then build your way up: bridges across the gaps, stairs up the cliffs. Cross an old
plank bridge with broken stretches, climb past a two-tier waterfall pouring into the clouds, find the lantern-lit
cave that spirals up through Skyglass Hollow, hop the drift stones to the hanging garden, and rebuild the collapsed
stair to the summit.

The summit is not the end: every next level will grow out of the last one's summit while you watch, in one
continuous climb. Level 2 crosses a valley of cherry blossoms, past a village of painted cottages and up a giant
blossom tree, to climb the pink clock tower's winding outside stair. Level 3 is a snowy Christmas village at dusk:
slide across a frozen lake and jump its open water, hop along the snowy rooftops, climb the scaffold by a giant
snowman house, ride the ice chute and follow the garland up a huge Christmas tree to its star. Level 4 drops into a sunny river
valley: walk the back of a giant stone beast, climb chains up the leg of a huge rock arch with a town on top, drop
from roof to roof of the houses hanging under it and climb the summit tower. Level 5, the last, crosses the walls
of an old city of orange roofs and the ring of its arena into a glass greenhouse full of jungle, and rides its lifts
up through the dome to the cupola on top.

Watch your step. Falling off an island is a long way down.

On the way:

- **A sky whale,** enormous and harmless, rises out of the clouds and swims between the islands with a small garden
  growing on its back.
- **Tufts,** small moss creatures that watch you, come closer if you keep still, and scatter if you rush them.
- **Sunset into night.** The light shifts from gold to violet to a starry night with a moon and a faint aurora, and
  the lanterns light the way.
- **Blocks with soft light:** corner shading, real sun and moon shadows, dark caves lit by glowing crystals, water
  that moves and fog that melts the distant islands into the sky.
- **Every sound made in code:** footsteps, mining, the whale's song, wind, waterfalls, crickets and gentle music.

**Suggested itch.io settings**

| Setting | Value |
| --- | --- |
| Kind of project | HTML (upload `The-Shift-1.4.0-Web.zip`, tick "This file will be played in the browser") |
| Also upload | `The-Shift-1.4.0-Windows.zip`, platform Windows; `The-Shift-1.4.0-Linux.zip`, platform Linux |
| Embed size | 1280 x 720, fullscreen button on, mobile friendly off |
| Classification | Games |
| Genre | Adventure |
| Tags | voxel, building, exploration, atmospheric, relaxing, first-person, short, sandbox, procedural |
| Cover image | `docs/press/cover-630x500.png` (larger copy: `cover-1260x1000.png`) |
| Screenshots | `docs/screenshots/` |
| Icon | `docs/press/icon-512.png` |

## Install and play

**Windows installer**

1. Download `The-Shift-1.4.0-Windows-Setup.exe` from the release page and run it.
2. It installs for your user only (no administrator rights needed) into `%LOCALAPPDATA%\Programs\The Shift`, adds a
   Start menu shortcut and, if you keep it ticked, a desktop shortcut.
3. Uninstall it from **Settings > Apps > Installed apps**, like any other program.

**Windows zip**

1. Download `The-Shift-1.4.0-Windows.zip` from the release page.
2. Extract the whole folder anywhere.
3. Run `TheShift.exe`. No installer and no internet connection are needed.

Windows SmartScreen may warn about an unrecognised app because neither the installer nor the game is code-signed.
Choose **More info**, then **Run anyway**.

**Linux AppImage** (any distribution)

1. Download `The-Shift-1.4.0-Linux-x86_64.AppImage` from the release page.
2. Make it executable (`chmod +x The-Shift-1.4.0-Linux-x86_64.AppImage`, or tick "Allow executing" in the file's
   properties) and run it. Nothing is installed.
3. If it says FUSE is missing, install `libfuse2` (`libfuse2t64` on Ubuntu 24.04), or run it with
   `--appimage-extract-and-run`.

**Linux .deb** (Debian, Ubuntu, Mint, Pop!_OS)

1. Download `The-Shift-1.4.0-Linux-amd64.deb` from the release page.
2. Install it with `sudo apt install ./The-Shift-1.4.0-Linux-amd64.deb`. The game goes to `/opt/the-shift`, with a
   menu entry and a `the-shift` command.
3. Remove it with `sudo apt remove the-shift`.

**Linux zip**

1. Download `The-Shift-1.4.0-Linux.zip` from the release page.
2. Extract the whole folder anywhere.
3. Run `./TheShift.x86_64`. If your archive tool dropped the execute permission, run `chmod +x TheShift.x86_64`
   first.

**Web browser**

Play it on the itch.io page, or run it yourself offline:

1. Download and extract `The-Shift-1.4.0-Web.zip`.
2. Serve the extracted folder over HTTP, for example with Python:

   ```powershell
   python -m http.server 8000
   ```

3. Open `http://localhost:8000` in Chrome, Edge or Firefox.

Opening `index.html` directly from disk does not work: browsers refuse to load WebAssembly from `file://`.

**Requirements**

- A GPU with DirectX 11 (Windows), Vulkan or OpenGL (Linux), or WebGL 2 support. Integrated graphics are fine: it
  holds about 120 fps at 1920 x 1080 on an Intel Arc 140V laptop GPU.
- About 100 MB of disk space for the Windows or Linux version.

## Controls

| Action | Input |
| --- | --- |
| Look around | Mouse |
| Walk | W A S D |
| Run | Hold Ctrl (Windows and Linux), or double-tap W |
| Jump | Space |
| Mine a block | Hold left mouse button |
| Place a block | Right mouse button |
| Choose a block | 1 to 9, or the mouse wheel |
| Sneak (never walk off an edge) | Shift |
| Torch on or off | F |
| Pause | Esc |

Look down past an edge and right-click to build outward. To climb, look straight down, jump and place a block
beneath you.

In the web version Ctrl does not run, because Ctrl+W closes the browser tab; double-tap W instead.

**Settings** are on the title screen and in the pause menu: master, music, effects and wind and water volume;
fullscreen or windowed and the resolution; VSync and a frame rate limit; mouse sensitivity, invert mouse and the
field of view. Click a setting (or press Right) to step it on, right-click it (or press Left) to step it back. Changes
apply at once and are saved on your computer. In the browser, use the browser's own fullscreen button.

## LAN multiplayer (Windows and Linux)

Up to five players on the same local network can climb one world together, much like Minecraft's "Open to LAN".

1. One player starts a climb, presses **Esc** and chooses **Open to LAN**. Their world keeps running and is now
   announced on the network.
2. Everyone else chooses **Join a LAN game** on the title screen and picks that world from the list.
3. If the world does not show up (a firewall blocking discovery, another subnet, a VPN), choose **Direct connect**
   and type the address the host sees in the top-left corner, such as `192.168.1.20:47820`. The port is optional
   and defaults to 47820. The last address is remembered.

The list shows which level each world is on. Picking a world on the other level switches your game to that level
first and then joins.

Everyone shares the same islands: blocks mined or placed by anyone appear for all, and the sunset and the sky whale
stay in step. Players who join later see every change made so far. Each player keeps their own pockets, and the menu
no longer pauses the world while it is open to LAN. If the host leaves, the others return to the title screen.

The game uses TCP port 47820 (or the next free port up to 47829, so a second world can be opened on the same
computer) and UDP port 47821 for discovery. Windows Firewall asks the host to allow The Shift the
first time a world is opened; allow it on private networks. On Linux, open these ports in your firewall (for
example `ufw`) if it blocks them.

## Screenshots

| | |
| --- | --- |
| ![Title screen](docs/screenshots/01-title.png) | ![The sky whale](docs/screenshots/02-sky-whale.png) |
| ![The meadow](docs/screenshots/03-the-meadow.png) | ![Mining](docs/screenshots/04-mining.png) |
| ![The falls](docs/screenshots/05-the-falls.png) | ![Skyglass hollow](docs/screenshots/06-skyglass-hollow.png) |
| ![A tuft](docs/screenshots/07-a-tuft.png) | ![The long fall](docs/screenshots/08-the-long-fall.png) |
| ![The summit at night](docs/screenshots/09-night-summit.png) | <img src="docs/press/icon-512.png" alt="App icon" width="256"> |

All images are unedited renders from the game itself, scaled and cropped. The cover is the title scene with the
whale passing; the icon is a tuft from the hanging garden.

## Release notes

See [CHANGELOG.md](CHANGELOG.md) for what changed in each version, and [DEVLOG.md](DEVLOG.md) for how version 1.0.0
was designed, built and tested.

## Making levels

[docs/level-plan.md](docs/level-plan.md) plans the five levels of the climb, and
[docs/level-playbook.md](docs/level-playbook.md) is the process for building one: web references of Minecraft-style
builds first (`reference/concept/levels/NNN/refs/`), then concept boards, then the generator and the tests. The
reference images the levels are designed from are in `reference/concept/builds/`.
