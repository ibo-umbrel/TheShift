# Level playbook

How to add level N to The Shift: one continuous climb in which every level starts on the summit of the level before
it. Everything is made in code and Blender; no outside art.

## 1. How levels fit together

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
  current one is unloaded only after that. So for a moment during a cutscene three levels exist; while you play, at
  most two do.
- A fall respawns at the checkpoint: the start of the current level.
- The generator is chosen by the `generator` name in `WorldGenerator.cs`; each one lives in its own partial file,
  `WorldGenerator.<Name>.cs`. A generator must write cells only through `Put`, which skips cells an earlier level
  already holds (`OccupiedByEarlierLevels`), so the new level never cuts into the old summit.

## 2. Concept images

Folder: `reference/concept/levels/NNN/` with the level number in three digits (`001` to `999`). Files are named
`NNN-II-what.png` with a two-digit index, so they sort in reading order:

| File | What it shows |
| --- | --- |
| `NNN-01-overview.png` | The whole level from the approach, in its sky and light |
| `NNN-02-silhouette.png` | The level's outline in black against every earlier level in grey |
| `NNN-03-palette.png` | The block colours with hex values, and the sky preset |
| `NNN-04-maneuvers.png` | Top-down plan of the route with every jump, gap and height step labelled |
| `NNN-05-landmark.png` | The landmark close up: the shape a player should remember the level by |
| `NNN-06-...` and on | Extra details if needed |

**Why PNG:** it is lossless, so thin lines, labels and exact palette colours stay exact (JPEG smears them, and the
palette board is measured against the game's colours); Blender writes it directly; every tool, browser and Git
host shows it; and it keeps an alpha channel for silhouettes. All images are 1600 x 900.

Render them with `Tools/blender/make_level_concepts.py` (command in `COMMANDS.md`). Add a function per board for the
new level there. Build the maneuver plan from the same numbers the generator uses (copy the layout maths, as
`level2_layout()` does), so the plan and the game cannot drift apart.

## 3. Keeping each level distinct

Before drawing, write down for the new level one choice in each row, and make each one different from every
earlier level:

| Aspect | Level 1 | Level 2 |
| --- | --- | --- |
| Theme | Sunset meadows, ruins | Frozen basalt and old copper |
| Shapes | Round grassy islands, cliffs | Hexagonal pipes, a fluted spindle, thin frames |
| Materials | Grass, dirt, stone, wood | Basalt, snow, ice, copper (verdigris) |
| Palette | Warm greens and gold | Cold greys, white, teal |
| Sky | `Sunset` | `Frost` |
| Silhouette | Wide spread of islands climbing in a rough line | One tall spindle with a cluster of pipes |
| Layout | Long winding route across 10+ islands | Tight spiral around one centre |
| Challenge | Build | Jump |

Draw the silhouette board first: if the black outline could be mistaken for a grey one, change the shape before
anything else. A new sky needs a new preset in `DayNightCycle.Presets`.

## 4. Choosing the maneuver challenge

Each level is built around one main skill. Used so far: **build** (level 1) and **jump** (level 2). Ideas for later
levels: drop and land on narrow targets, climb water or ladders, timing with moving parts, mining through
(cave level), wind or slippery ice. A level may mix skills but must have a different main one, and WorldCheck
compares the mix of route legs (see section 7).

The player's physics, so you can size gaps (from `GameConfig`): walk 4.6 m/s, sprint 6.6 m/s, jump 8.4 m/s,
gravity 26 m/s². WorldCheck's limits for a route jump: at most **3.4 m** across on the flat, **2.6 m** up across a
gap, **3.0 m** across when dropping. Keep the hardest jumps a little under these, and mark each jump leg in the
route as `Jump` (`RouteWaypoint.Jump`) so the checks and the autopilot treat it as one.

## 5. From concept to islands in code

1. Add the catalog entry (section 6) with a new `generator` name, and a `case` for it in `WorldGenerator.cs`.
2. Create `WorldGenerator.<Name>.cs` with a `Generate<Name>()` method. Take sizes, positions and counts from the
   maneuver plan's numbers, and keep all layout maths in one place (the Blender script copies it).
3. Build shapes from columns and rings of blocks with `Put`, using only the level's palette. New block types go in
   `Blocks.cs` and `BlockTextureFactory.cs` (textures are made in code).
4. Make long work stepwise: yield from the generator every few dozen columns so streaming never stalls a frame.
5. Fill in the layout: `Spawn` (= catalog `start`), `SpawnYaw`, `Beacon` (summit), `Finish`, the named islands, the
   route waypoints in order (`AllowBuild` for build legs, `Jump` for jump legs), the whale loop (keep 6 m clear of
   every loaded level, including the one below), the title path and the views used by the screenshot tests.
6. Use Blender only for models (`Tools/blender/make_models.py`) and the concept boards; the islands themselves are
   generated voxels.

## 6. Placing the start and the summit

- `start` = the spot where the climb resumes. Put solid ground under it inside the new region, or rely on the
  previous summit's ground; WorldCheck requires it standable.
- Put the new level's first island so that it is visible from the previous summit: the cutscene orbits the beacon
  and should show it growing.
- `summit` = the beacon block on the highest platform; `finish` = a standable cell beside it, more than the trigger
  radius from the beacon. The finish becomes the next level's start.
- Choose `regionSize` to fit the level plus some margin, and make sure the region's box does not overlap the regions
  of the levels right before it apart from the shared summit area.

## 7. Similarity check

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

## 8. Testing and accepting a level

Run these (commands in `COMMANDS.md`) and accept the level only when all of them pass:

1. **World check** in the Editor: `WORLD CHECK PASSED`. It covers start = previous finish, spawn, beacon and finish,
   standable start and finish, route reachability and jump limits, whale clearance, overlap with earlier levels,
   generation step times and the similarity check.
2. **Desktop autopilot** through every level (`-autoplay`, and `-autoplay -streamtest` to see the level before
   unload): the `RESULT` line must show every level climbed, every fall test passed, no rescue teleports, no errors;
   each `TRANSITION` line must show `loadedDuringCutscene=True`, an offset under 0.6 m and `afterUnload` of just
   two levels.
3. **Web playtest** (`node Tools/playtest/playtest.js`): all checks pass, including 60 fps during the cutscenes.
4. **Screenshots** (`node Tools/playtest/screenshots.js`): look at the new level's views next to the earlier ones
   and the concept overview. It should be obvious at a glance which level a screenshot is from.
5. Update `COMMANDS.md`, `README.md` and `CHANGELOG.md`.
