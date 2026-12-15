# Level playbook

How to make level N of The Shift: one continuous climb in which every level starts on the summit of the level before
it. The levels are planned in `docs/level-plan.md`; this file is the process. Everything in the game is made in code
and Blender; outside images are used only as references while designing, never shipped.

## 0. The look we are aiming for

Each level should look like a good **Minecraft-style build**: the kind of hand-built fantasy place people share as
"Minecraft builds". Old fantasy towns, towers, arches, tree houses, gardens and ruins, made of readable blocks with
clear shapes, layered detail (trims, roofs, overhangs, hanging lanterns, vines, banners) and a strong silhouette.
A level that is only noise-shaped lumps with a few posts on top is not good enough: the old Rime Spindle level was
removed for that reason.

- **Big terrain, not only small islands.** A level can be a whole valley, a town on a cliff, a giant arch over a
  forest or a tower in a field of blossoms. Floating islands are one option, not the rule.
- **Both directions.** Every level has stretches of travel across the ground (paths, streets, bridges, rooftops,
  meadows) and stretches of climbing (stairs, towers, cliffs, ladders, vines). Aim for at least a third of the route
  length on each.
- **One landmark you can see from the start** and climb towards the whole time: the summit sits on or in it.
- **Detail where the player walks.** Doorways, windows with frames, fences, flower boxes, lamps, signs. Far parts can
  be simpler; near parts cannot.

## 1. Find reference images first

Before drawing or coding anything, search the web for Minecraft builds that fit the level's theme, and collect the
best ones. Do this for every new level, even when the user has already given references.

1. **Search** with several phrasings, mixing the theme with build words, for example:
   - `minecraft build <theme>`, `minecraft builds <theme>`, `<theme> minecraft build ideas`
   - `minecraft <theme> tower`, `minecraft <theme> village`, `minecraft <theme> castle`, `minecraft fantasy <theme>`
   - `minecraft medieval build`, `minecraft fantasy build`, `minecraft cottagecore build`, `minecraft mega build`
   - Good sources: Planet Minecraft, Reddit r/Minecraftbuilds and r/DetailCraft, Pinterest boards, YouTube build
     tutorials (their thumbnails and stills), and builder portfolios.
2. **Pick 6 to 12 images** that each show something you will use: the main landmark shape, a roof or wall style, a
   path or bridge, the palette, the lighting, a small detail worth copying in spirit.
3. **Save them** into `reference/concept/levels/NNN/refs/` as `NNN-rII-what.jpg` (or `.png`), and list each one in
   `reference/concept/levels/NNN/refs/sources.md`: file name, page URL, builder if shown, and one line on what to take
   from it.
4. **References the user gives** go in `reference/concept/builds/` (shared by every level) with descriptive names;
   `docs/level-plan.md` says which level uses which.

Rules for references:

- They are for designing only. Do not ship them in the game, the press kit or the store page; many carry
  watermarks and belong to their builders.
- Take ideas, shapes, palettes and moods; do not rebuild one person's build block for block. Combine several
  references and fit them to the game's own blocks and route.
- If the search turns up nothing good, say so and try other phrasings before settling.

## 2. Concept boards

Folder: `reference/concept/levels/NNN/` with the level number in three digits (`001` to `999`). Rendered boards are
named `NNN-II-what.png` with a two-digit index, so they sort in reading order; web references sit beside them in
`refs/`:

| File | What it shows |
| --- | --- |
| `NNN-01-overview.png` | The whole level from the approach, in its sky and light |
| `NNN-02-silhouette.png` | The level's outline in black against every earlier level in grey |
| `NNN-03-palette.png` | The block colours with hex values, and the sky preset |
| `NNN-04-maneuvers.png` | Top-down plan of the route with every jump, gap, climb and height step labelled |
| `NNN-05-landmark.png` | The landmark close up: the shape a player should remember the level by |
| `NNN-06-...` and on | Extra details if needed (a street, a bridge, an interior) |
| `refs/` | The web references and `sources.md` (section 1) |

Put the references next to each board while drawing it, and compare: the board should look like it belongs with
them. **Why PNG** for boards: lossless, so thin lines, labels and exact palette colours stay exact; Blender writes it
directly; and it keeps an alpha channel. All boards are 1600 x 900.

Render the boards with `Tools/blender/make_level_concepts.py` (command in `COMMANDS.md`). Add the level's `PALETTES`
entry, a `draw_lN` silhouette, a maneuver plan branch and overview and landmark renders there. Build the maneuver
plan from the same numbers the generator uses (copy the layout maths), so the plan and the game cannot drift apart.

## 3. How levels fit together

- Every level is an entry in `Assets/TheShift/Resources/Levels/LevelCatalog.json`, with the fields `number`,
  `name`, `subtitle`, `generator`, `conceptFolder`, `regionSize`, `chunkSize`, `start`, `summit`, `finish`, `sky`,
  `dayLengthSeconds`, `startTimeOfDay` and `challenge`. Positions are local to the level's own region.
- Level 1's region sits at the world origin. Level N's region is placed so that its `start` lands exactly on level
  N-1's `finish`: `origin(N) = origin(N-1) + finish(N-1) - start(N)`. Give `start` the same fractional part as the
  previous `finish` (both `.5` in x and z, `.02` in y) so the origin is whole blocks.
- `summit` is the beacon block, the end of the level. `finish` is a standable spot next to it, outside the summit
  trigger. It is the checkpoint for the next level and the place the next level's climb resumes.
- In play only the current level and the one before it are loaded. At a summit the next level is generated and
  meshed in small steps (about 4 ms a frame) during the cutscene, hidden until it is complete; the level before the
  current one is unloaded only after that.
- A fall respawns at the checkpoint: the start of the current level.
- The generator is chosen by the `generator` name in `WorldGenerator.cs`; each one lives in its own partial file,
  `WorldGenerator.<Name>.cs`. A generator must write cells only through `Put`, which skips cells an earlier level
  already holds (`OccupiedByEarlierLevels`), so the new level never cuts into the old summit.
- **Big terrain and region size.** A level with a valley or a town needs a bigger region (up to about
  320 x 256 x 320). Bigger regions take longer to stream in, so keep generation stepwise (section 6) and watch the
  step times in the world check. Ground that reaches the region's edge should fall away into cliffs, cloud or
  distant scenery, so the player never sees a cut edge.

## 4. The level select

"Begin the climb" on the title opens the level select popup (`LevelSelectScreen` in `Screens.cs`). It shows
`GameConfig.PlannedLevelCount` slots (5):

- a level in the catalog that the player has reached: its number and name, and it can be started;
- a level in the catalog not reached yet: its name with "locked";
- a planned level not in the catalog yet: "Coming soon".

The highest level reached is saved on the machine (`Levels.RecordReached`, PlayerPrefs key `progress.highestLevel`)
when a summit cutscene moves the climb on. Starting level N loads level N and the level before it. A new level
appears in the popup as soon as it is in the catalog; raise `PlannedLevelCount` if the plan grows past five.

## 5. Keeping each level distinct

Before drawing, fill in the level's column in the table in `docs/level-plan.md` (theme, shapes, materials, palette,
sky, silhouette, layout, challenge), and make each row different from every earlier level. Draw the silhouette board
first: if the black outline could be mistaken for a grey one, change the shape before anything else. A new sky needs
a new preset in `DayNightCycle` (the `_presets` table).

Each level is built around one main skill. Used so far: **build** (level 1), **climbing** (level 2), **ice sliding** (level 3), **drops and chain climbing** (level 4), **timing with lifts** (level 5). The plan gives each later level its
own: tower climbing, sliding on ice, drops and rope crossings, timing with moving parts. A level may mix skills but
must have a different main one, and WorldCheck compares the mix of route legs (section 8).

The player's physics, so you can size gaps (from `GameConfig`): walk 4.6 m/s, sprint 6.6 m/s, jump 8.4 m/s,
gravity 26 m/s². WorldCheck's limits for a route jump: at most **3.4 m** across on the flat, **2.6 m** up across a
gap, **3.0 m** across when dropping. Keep the hardest jumps a little under these, and mark each jump leg in the
route as `Jump` (`RouteWaypoint.Jump`) so the checks and the autopilot treat it as one. Legs on slippery ice are
marked `Slide` (`RouteWaypoint.Slide`); a leg with both is a slide jump, made from an ice run-up, and its limits are
the ones above times `GameConfig.IceSpeedFactor` (1.35). A step down of 2 to 16 blocks onto a lower floor is
marked `Drop` (`RouteWaypoint.Drop`); its gap across must stay under the drop limit. A leg up a chain or rope is
marked `Climb` (`RouteWaypoint.Climb`): WorldCheck wants `Climbable` blocks within 1.6 m of the leg from its foot to
within 2 blocks of its top, and the autopilot holds jump on it. A leg on a lift is marked `Ride`
(`RouteWaypoint.Ride`) and needs a `LiftSpec` in `WorldLayout.Lifts` (corner, 3 by 3, its floor's bottom and top
heights): WorldCheck wants a lift within 2.5 m of the leg's start whose bottom and top meet the floors at each end,
with its shaft clear of blocks, and the autopilot waits for the lift at the bottom before stepping on. A new movement (ice
sliding, ladders, ropes, moving platforms) needs its code in the player controller, the autopilot and the world
check before the level that depends on it.

## 6. From concept to blocks in code

1. Add the catalog entry (section 3) with a new `generator` name, and a `case` for it in `WorldGenerator.cs`.
2. Create `WorldGenerator.<Name>.cs` with a `Generate<Name>()` method. Take sizes, positions and counts from the
   maneuver plan's numbers, and keep all layout maths in one place (the Blender script copies it).
3. Build the terrain first (heightfield, cliffs, water), then the landmark, then the buildings and paths, then the
   small detail and planting. Write small builders for repeated parts (a roof, a window, a lamp post, a balcony,
   a stair) and reuse them, so detail is cheap to add everywhere.
4. Use only the level's palette. New block types go in `Blocks.cs` and `BlockTextureFactory.cs` (textures are made
   in code). Stairs, slabs, fences and panes are worth adding when a level needs them: they are most of what makes a
   build look like a good Minecraft build.
5. Make long work stepwise: yield from the generator every few dozen columns so streaming never stalls a frame.
6. Fill in the layout: `Spawn` (= catalog `start`), `SpawnYaw`, `Beacon` (summit), `Finish`, the named areas, the
   route waypoints in order (`AllowBuild` for build legs, `Jump` for jump legs), the whale loop (keep 6 m clear of
   every loaded level, including the one below), the title path and the views used by the screenshot tests.
7. Use Blender only for models (`Tools/blender/make_models.py`) and the concept boards; the level itself is
   generated voxels.

## 7. Placing the start and the summit

- `start` = the spot where the climb resumes. Put solid ground under it inside the new region, or rely on the
  previous summit's ground; WorldCheck requires it standable.
- Make the new level visible from the previous summit: the cutscene orbits the beacon and should show it growing.
- `summit` = the beacon block on the landmark's top; `finish` = a standable cell beside it, more than the trigger
  radius from the beacon. The finish becomes the next level's start.
- Make sure the region's box does not overlap the regions of the levels right before it apart from the shared
  summit area.

## 8. Similarity check

`TheShift.EditorTools.WorldCheck.Run` generates the levels in a chain and compares each level with every earlier
one on six measures:

| Measure | Counts as different when |
| --- | --- |
| Surface materials (top block of each column) | cosine similarity below 0.5 |
| All materials | cosine similarity below 0.5 |
| Palette (average block colour) | distance above 0.15 |
| Verticality (height / width) | ratio above 1.4 |
| Island size (average radius) | ratio above 1.5 |
| Maneuver mix (jump legs vs build legs on the route) | cosine similarity below 0.7 (**required**) |

A level passes when at least 4 of the 6 differ and the maneuver mix is one of them. The report prints every value,
so a near miss is visible. Also look at the silhouette board: the numbers do not see shape.

## 9. Testing and accepting a level

Run these (commands in `COMMANDS.md`) and accept the level only when all of them pass:

1. **World check** in the Editor: `WORLD CHECK PASSED`. It covers start = previous finish, spawn, beacon and finish,
   standable start and finish, route reachability and jump limits, whale clearance, overlap with earlier levels,
   generation step times and the similarity check.
2. **Desktop autopilot** through every level (`-autoplay`, and `-autoplay -streamtest` to see the level before
   unload): the `RESULT` line must show every level climbed, every fall test passed, no rescue teleports, no errors;
   each `TRANSITION` line must show `loadedDuringCutscene=True`, an offset under 0.6 m and `afterUnload` of just
   two levels.
3. **Web playtest** (`node Tools/playtest/playtest.js`): all checks pass, including 60 fps during the cutscenes.
4. **Screenshots** (`node Tools/playtest/screenshots.js`): look at the new level's views next to its web references
   and the concept overview. It should look like it belongs with the references, and it should be obvious at a
   glance which level a screenshot is from.
5. **Level select:** the new level shows as locked until its start is reached, then opens.
6. Update `docs/level-plan.md` (mark the level built), `COMMANDS.md`, `README.md` and `CHANGELOG.md`.
