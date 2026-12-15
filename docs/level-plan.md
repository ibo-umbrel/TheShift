# Level plan

The climb is planned as five levels, each starting on the summit of the one before. How to build a level is in
`docs/level-playbook.md`; this file says what each level is. The user's reference images are in
`reference/concept/builds/`; each level also gets its own web references in `reference/concept/levels/NNN/refs/`
(playbook section 1) before it is built.

| Level | Name (working) | Status |
| --- | --- | --- |
| 1 | Sunset meadows | Built |
| 2 | The blossom clock tower | Built |
| 3 | Winterlight village (Christmas) | Built |
| 4 | The giant archway | Built |
| 5 | The glass garden | Built |

All five are built and in the level catalog; the level select popup shows them all. A level that is planned but
not yet in the catalog reads "Coming soon" there.

## Reference images

| File in `reference/concept/builds/` | What it shows | Used for |
| --- | --- | --- |
| `01-pumpkin-snow-golem-tower.jpg` | A giant snow golem as a house, aurora night, snowy hill | Level 3: a snowman house landmark, the aurora night sky |
| `02-giant-archway-hanging-houses.jpg` | A huge rock arch with houses on top and houses hanging under it | Level 4: the whole level's shape |
| `03-treehouse-spiral-stair.jpg` | A house in a giant tree, reached by a spiral stair round the trunk | Level 2 (a blossom tree house on the way), level 4 (forest stretch) |
| `04-walled-city-colosseum.jpg` | A dense walled city of orange roofs around a great arena | Level 5: the city and its walls |
| `05-patchwork-colour-tower.jpg` | A stacked tower of bright colours, balconies, vines | Level 2: the colourful cottages and balconies in the blossom village |
| `06-dinosaur-caravan.jpg` | A giant long-necked beast carrying a tent house | Level 4: a giant stone beast with a house on its back, part of the route |
| `07-glass-dome-jungle.jpg` | A glass greenhouse hall with a jungle, ponds and boardwalks | Level 5: the landmark, climbed inside up to the dome |
| `08-pink-clock-tower-blossoms.jpg` | A tall pink clock tower above cherry blossom trees | Level 2: the landmark |

## Level 1: Sunset meadows (built)

Floating meadow islands at sunset, ruins on the summit. Main skill: **building** (bridges and stairs from mined
blocks). Unchanged.

## Level 2: The blossom clock tower (built)

**Idea.** A soft, pretty level: a wide valley of cherry blossom trees and flower fields in pastel pinks, with a tall
pink clock tower in the middle. The climb is across the valley, then up the tower.

- **References:** `08` (the tower, its clock faces and dark spire), `05` (colourful stacked cottages and balconies),
  `03` (a tree house in a giant blossom tree).
- **Terrain (horizontal):** a big rolling valley, not islands: flower meadows (pink, white, lilac, yellow), a stream
  with little arched bridges, a cobbled path, blossom trees with pink leaf blocks and falling petals, a small village
  of colourful cottages with flower boxes. One giant blossom tree with a tree house on the way.
- **Landmark (vertical):** the pink clock tower, square, with white trims, clock faces on four sides, balconies at
  each floor and a dark slate spire with a weather vane. It is seen from the start the whole time.
- **Route:** walk and hop through the valley and village → up the giant tree's spiral stair to the tree house → a
  rope or branch bridge to the tower's lower roof → climb the tower: outside stairs, balconies, vines on trellises,
  window ledges, into the clock room behind a clock face → out onto the spire's walkway → the summit at the top.
- **Main skill: climbing** (stairs, vines, ledges and balcony hops up a tall tower), with short jumps.
- **Materials:** pink plaster, white trim, pale stone, dark slate roof, pink and white blossom leaves, flowers,
  cobbles, light wood. New blocks: pink plaster, blossom leaves, slate, flower kinds, petals.
- **Palette:** pastel pink, cream, lilac, fresh green, slate grey.
- **Sky:** new `Blossom` preset: a bright soft morning with a pink and blue sky, warm light, light haze.
- **Life:** butterflies and drifting petals instead of fireflies; the tufts can be pink.

**As built** (`WorldGenerator.BlossomClockTower.cs`, concept boards in `reference/concept/levels/002/`, web
references in `reference/concept/levels/002/refs/sources.md`):

- An arched gate and a railed bridge lead east off level 1's summit, then three petal stones (2 m gaps, +1 each) to
  the valley's west cliff.
- The valley is one floating landmass about 130 blocks across: petal turf with patches of grass over rosestone, gentle
  hills, flower meadows, about 40 blossom trees, a stream from a mossy spring that pours off the south cliff, and
  the village of Rosewick: painted cottages (pink, lilac, white) with stepped rose-tile or slate roofs round a square
  with a fountain.
- The great blossom tree: a 5x5 trunk, a stair two blocks wide winding once round it (20 blocks up), a deck with a
  small tree house and a huge crown with hanging blossom.
- A plank sky bridge from the deck to the clock tower's stair. The tower is 11 blocks square and 62 high, with a clock
  on each face. Its outside stair climbs the south, east and north sides (33 blocks), then three golden ledges are
  jumped past the west clock, and a last flight reaches the terrace with four slate-spired turrets and the beacon.
- New blocks: petal turf, rosestone, blossom log and leaves, pink and lilac plaster, white trim, slate, rose tile,
  window, rose tulip and lilac bell flowers. New sky: `Blossom`.
- Not built from the plan yet: vines and trellises, a clock room inside the tower, the weather vane, butterflies and
  falling petals, pink tufts.

## Level 3: Winterlight village (Christmas) (built)

**Idea.** A snowy Christmas night: a village in the snow lit with warm windows and string lights, a frozen lake, and
a huge decorated Christmas tree as the summit, under an aurora.

- **References:** `01` (a giant snowman house, the aurora night), plus web references for Christmas villages,
  gingerbread houses and giant Christmas trees.
- **Terrain (horizontal):** snowy hills, a frozen lake to slide across, a spruce forest, a village square with a
  market of stalls, houses with snowy roofs and glowing windows, chimneys with smoke.
- **Landmarks:** a giant snowman house on a hill (seen first), and the giant Christmas tree, with garland ledges,
  baubles and lights, and a star on top where the summit beacon is.
- **Route:** across the frozen lake (ice sliding) → through the village over roofs and chimneys → up the snowman
  house's stairs → a sleigh path or rope line to the tree → climb the tree's garland spiral to the star.
- **Main skill: ice** (slippery ice that keeps momentum: slide to cross, stop on snow), with roof hopping. Needs
  slippery-ice movement in the player controller, the autopilot and the world check first.
- **Materials:** snow, packed ice, icicles, spruce wood and leaves, red and green cloth, gold, string light blocks,
  gift box blocks, candy cane stripes. Snow, packed ice and icicles already exist.
- **Palette:** white and ice blue, deep green, Christmas red, warm gold light.
- **Sky:** new `Aurora` preset: clear night from the start, stars, green aurora; or the existing `Frost` dusk turning
  to night.
- **Life:** falling snow, glowing windows, chimney smoke, sleigh bells in the sound.

**As built** (`WorldGenerator.WinterlightVillage.cs`, concept boards in `reference/concept/levels/003/`, web
references in `reference/concept/levels/003/refs/sources.md`):

- A plank bridge with string-lit rails runs east from the clock tower's top balcony to a snowy plateau about 150
  blocks across: snow over basalt with ice seams, drifts, spruce woods and lantern posts.
- The mirror lake: slippery lake ice crossed south to north, with three channels of open water 4 blocks wide. A
  run-up on the ice clears them; from snow they are further than a safe jump. Falling in means a swim to the edge.
- The village of Winterlight: timber, pale brick and stone houses with snowy roofs and lit windows, a square with a
  decorated fir, lanterns, candy-cane posts and four market stalls. A stair climbs onto a row of four houses whose
  ridges step up a block each, crossed by 2 m hops.
- A lit sky walk leads to the timber scaffold beside the snowman house on its hill (three balls of snow, coal eyes
  and buttons, a carrot nose, stick arms, a top hat, a door and windows). Three switchback flights climb to a
  walkway, and an ice chute slides back down to a platform at the foot of the Christmas tree.
- The Christmas tree: a spruce cone 47 blocks high hung with baubles and string lights, with parcels round its
  foot. A red and green garland ribbon winds up round it nearly twice, a block higher every twelfth of a turn, to the
  deck on its cut top with the beacon. A glowing gold star floats above.
- Ice is a new movement for the whole game: on lake ice (`Slippery` blocks) the player speeds up and slows down
  slowly and reaches 1.35 times the normal speed, and a jump keeps that speed in the air. Route legs on ice are
  marked `Slide`; WorldCheck gives slide jumps limits 1.35 times the normal ones, and the autopilot sprints them.
- New blocks: lake ice, spruce log and leaves, timber, red and green cloth, string lights, gift box, candy cane,
  bauble, star gold. Sky: the existing `Frost` preset, starting at dusk (0.42) and turning to an aurora night.
- Not built from the plan yet: a new `Aurora` sky preset, falling snow, chimney smoke, sleigh bells, a sleigh path
  or rope line to the tree (a chute and a garland do that part).

## Level 4: The giant archway (built)

**Idea.** A huge rock arch standing over a forested valley, with a fantasy town built on its top and houses hanging
under it on chains. The climb goes up one leg of the arch, along the top, and across the hanging houses.

- **References:** `02` (the arch and the hanging houses), `03` (tree houses in the forest below), `06` (a giant
  stone beast carrying a house, standing by the arch's foot as part of the route).
- **Terrain (horizontal):** a wide forested valley with a river, a path to the foot of the arch, the town along the
  top of the arch (streets, stairs, towers).
- **Landmark:** the arch itself; the summit is the tallest tower on top of the arch.
- **Route:** through the forest and over the beast's back → up the arch's leg on carved stairs and ledges → along the
  town on top → down onto the hanging houses and back up on ropes and chains → the tower at the top.
- **Main skill: drops and rope crossings** (drop onto hanging platforms, climb chains and ladders back up).
- **Materials:** red-brown rock, mossy stone, dark wood, green roof tiles, copper, chain, lanterns.
- **Palette:** terracotta and rust rock, moss green, teal roofs, warm lantern light.
- **Sky:** new `Highsun` preset: a clear warm afternoon with big clouds.

**As built** (`WorldGenerator.GiantArchway.cs`, concept boards in `reference/concept/levels/004/`, web references in
`reference/concept/levels/004/refs/sources.md`):

- A plank bridge with lantern posts runs east from the Christmas tree's deck. Two drops lead down from it, onto a
  red rock pillar and then a grassy spur, into a forested river valley about 130 blocks across: grass over red rock
  in beds, rolling hills, round-crowned trees and a river two blocks deep in a sandy bed.
- The stone beast: a giant long-necked creature of mossy stone standing in the river on four legs. Its tail is a
  ramp up from the west bank to its flat back, where a striped cloth tent stands; its neck rises east to its head.
  A drop off its flank lands on a rock outcrop on the east bank, with carved steps down to the valley floor.
- The giant archway: red rock 15 blocks wide spanning 145 blocks north to south, with a round underside 106
  blocks up at its highest and a flat top 86 blocks above the valley. Four chains climb its south leg's west face
  between carved ledges and switchback stairs, the last one to a balcony on the top.
- The town on top: a carved stone street with lantern posts and sixteen small houses with teal tiled roofs.
- A shaft through the street drops 16 blocks onto the first of four houses hanging under the arch on chains, each
  5 blocks lower than the last. From the last house's balcony a chain climbs up a second shaft to the street.
- The summit tower at the street's north end: carved stone with red rock bands, climbed by a 31-block chain up its
  south face to a crenellated platform with the beacon.
- Two new movements for the whole game: chains and ropes (`Climbable` blocks) are climbed by holding jump or
  forward against them, the player slides slowly down them otherwise and holds still with sneak. Drops are marked
  `Drop` on the route (WorldCheck allows 2 to 16 blocks), chain climbs `Climb` (WorldCheck checks the chain reaches
  from the leg's bottom to its top).
- New blocks: arch rock, carved stone, teal tile, chain, rope. Sky: the new `Highsun` preset, starting in the
  early afternoon (0.1).
- Not built from the plan yet: ladders (chains do that part), rope walkways between the hanging houses (drops do
  that part), tree houses in the forest.

## Level 5: The glass garden (built)

**Idea.** The final level: a walled old city of orange roofs around a great arena, and beyond it a giant glass
greenhouse with a jungle inside. The summit is the top of the glass dome.

- **References:** `04` (the walled city and the arena), `07` (the glass hall with the jungle, ponds and boardwalks).
- **Terrain (horizontal):** the city's streets and rooftops, the city walls, the arena's ring, the greenhouse floor
  with ponds, streams and boardwalks.
- **Landmark:** the glass greenhouse, with iron ribs, hanging vines and tall trees inside.
- **Route:** over the city's rooftops and along its walls → round the arena's upper ring → into the greenhouse →
  up boardwalks, tree platforms and lifts → out onto the iron ribs of the dome → the summit at the very top.
- **Main skill: timing with moving parts** (lifts, water wheels, opening glass panels), with a mix of everything
  before it as a finale.
- **Materials:** orange roof tiles, cream stone, white marble, glass, dark iron, jungle leaves, vines, water.
- **Palette:** orange and cream outside, glass blue and deep jungle green inside.
- **Sky:** new `Mist` preset: a golden morning with soft fog in the streets.

**As built** (`WorldGenerator.GlassGarden.cs`, concept boards in `reference/concept/levels/005/`, web references in
`reference/concept/levels/005/refs/sources.md`):

- A cream stone bridge with lanterns runs east from the top of level 4's summit tower onto the west wall of a city
  about 90 by 110 blocks: cream stone walls 10 blocks high with crenels and a wall walk, towers with orange roofs at
  three corners, streets of cream paving and cottages of cream stone, pale brick and white trim with orange roofs.
- Along the south wall, two jumps over places where the wall has broken away, then a stair north onto the arena's
  ring: marble seats rising in tiers round a sand field, an outer wall with two rows of arched recesses, and a walk
  round the top behind a crenelled parapet, open over the stair and on the east side. Gates at ground level lead out.
- From the ring's east side a drop onto the flat roof of the market hall (arched openings, stalls inside), a plank
  walk to the east wall, and along it to a marble bridge with glass rails into the greenhouse.
- The greenhouse: a glass dome 30 blocks in radius on a cream stone base, with dark iron ribs every 30 degrees and
  two iron rings. Inside, a balcony by the door, a drop to plank boardwalks on iron posts over two ponds, jungle
  trees with vines, ferns and flowers, and a giant jungle tree with two round decks.
- Two lifts (the new moving parts): the tree lift carries you from the boardwalk up 13 blocks to the tree's low
  deck, a chain climbs the trunk through the high deck, and the crown lift rises 10 blocks through an opening in
  the dome's crown to the cupola: a marble floor, four pillars and a glass cap, with the beacon's dais beside it.
- Lifts are `LiftSpec`s in the layout, built by `GameDirector` as `Lift` objects: a 3 by 3 plank deck with an iron
  rim that waits at the bottom, rises, waits at the top and comes back down on its own timetable (`GameConfig`
  `LiftSpeed`, `LiftWait`). The player rides it, can step onto it from the side and is pushed out from under it.
  A ride is marked `Ride` on the route; WorldCheck checks the lift's bottom and top meet the floors at each end of
  the leg and that its shaft is clear, and the autopilot waits for it at the bottom.
- New blocks: orange tile, cream stone, marble, glass (the first see-through solid block; drawn in the cutout
  layer), dark iron, jungle leaves. Sky: the new `Mist` preset, starting just after sunrise (0.04).
- Not built from the plan yet: water wheels and opening glass panels (lifts do the timing part), walking on the
  dome's ribs (the route goes up inside it).

## Keeping the levels distinct

| Aspect | 1 Sunset meadows | 2 Blossom clock tower | 3 Winterlight village | 4 Giant archway | 5 Glass garden |
| --- | --- | --- | --- | --- | --- |
| Theme | Meadows, ruins | Blossom valley, pink tower | Christmas village at night | Rock arch, hanging town | Walled city, greenhouse |
| Shapes | Round islands, cliffs | Square tower, round tree crowns | Pitched roofs, a cone tree | One huge curve, hanging boxes | Domes, walls, a ring |
| Materials | Grass, dirt, stone, wood | Pink plaster, blossom, slate | Snow, ice, spruce, lights | Red rock, moss, dark wood | Roof tile, glass, iron |
| Palette | Warm green and gold | Pastel pink and cream | White, red, green, gold | Rust and teal | Orange, glass blue, jungle green |
| Sky | `Sunset` | `Blossom` | `Frost` | `Highsun` | `Mist` |
| Silhouette | Islands in a rough line | One tall thin tower | A cone tree and a snowman | A wide arch | A low city and a dome |
| Layout | Island to island | Valley, then straight up | Lake, village, tree spiral | Up, across, down, up | Rooftops, then inside up |
| Challenge | Build | Climb | Ice sliding | Drops and ropes | Timing, moving parts |

## Order of work

1. Level 2: web references, concept boards, new blocks (pink plaster, blossom leaves, slate, flowers), the `Blossom`
   sky, the generator, then the tests in the playbook (done).
2. Level 3: slippery ice movement first, then the level as above (done).
3. Level 4: ropes and chains first, then the level (done).
4. Level 5: moving parts (lifts) first, then the level (done).
