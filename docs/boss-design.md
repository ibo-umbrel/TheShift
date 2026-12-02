# The Tenant: boss encounter design

A short plan for the update that follows the summit. It extends the climb; nothing before the summit changes.

## Story in one breath

The sky whale you watched all climb arrives at the summit, and it is wrong: dark growths crust its back and rose
light pulses in cracks along its flanks. Something has moved in. You jump onto its back, the thing shows itself,
and you evict it. The whale, freed, lets you ride it across the islands, then carries you up into the night.

## The whale

- The same animal as in the climb: slate-blue back, cream belly, barnacles, moss and the little garden, now built at
  close-up scale (about 104 m long, a back 16 to 20 blocks wide) so a fight fits on it.
- New for both looks: rows of cyan light along the belly and flanks (from the concept art), and long pectoral fins.
- **Corrupted:** a separate "blight" layer of plum-black crust, rose-glowing veins and torn tissue over the back and
  flanks. It is a separate mesh so it can burn away voxel by voxel when the parasite dies.
- **Freed:** the blight is gone and the garden on its back is back in full.
- Its back is real ground: a moving voxel deck the player walks on, with low ridges of crust that give cover.

## The parasite: Hollowmere, the Tenant

- A squatter, not an ancient evil. It thinks of the whale as its house and the player as a trespasser who has not
  paid rent. Polite, smug, petty; it gets ruder as it loses.
- Shape (reads from its outline alone): a hunched trunk rooted into the whale's back like a tree stump, a wide
  head on a short neck, a crown of bone-coloured spines (not crystals), four long jointed tentacles, and a slack
  jaw full of uneven teeth.
- Face: one big central eye with a slit pupil, eight smaller eyes around it, cracks of rose light running across
  plum-black chitin. Every eye is its own part so it can blink, track the player and burst.
- Palette: near-black plum chitin, ivory bone, rose-magenta glow (the references' colour), amber pupils. Rose is
  the only glow colour of the boss, and it always means "this belongs to the parasite".
- **Lodgers** (minions): dog-sized ticks with six legs, one rose eye and a ridged back. They hatch from brood sacs,
  scuttle at the player, rear up, then lunge.

## Phases

The health bar has three marked sections.

1. **Eyes (100 to 70 %).** Each tentacle carries an eye at its wrist. *Slam:* a tentacle rears up over the
   player, a rose ring and a growing shadow mark where it will land (1.3 s, rising screech), then it smashes down.
   It stays pinned for about 2 s with its eye open: hit the eye to burst it. *Spit:* lobs of blight with landing
   rings. Four eyes end the phase.
2. **Lodgers (70 to 40 %).** The blinded tentacles curl away. Three brood sacs swell on the back and hatch lodgers
   (at most five at once). Burst the sacs to stop them. *Glare:* the central eye charges (pupil narrows, hum
   rises), a thin line sweeps across the deck a beat ahead of the beam. Jump it or duck behind a ridge.
3. **The whale (40 to 0 %).** The Tenant drives its roots into the whale's nerves. *Roll:* roots pulse along one
   flank, the whale groans, the horizon tilts. The deck becomes slippery; hold Shift to grip (sneak already stops at
   edges) or slide off. *Dive:* the head dips, wind rises, and a long dive pushes everything toward the tail; get
   behind a ridge or grip. After each manoeuvre the Tenant sags and lays its head on the deck: hit the big eye.

## Warnings the player can read

Every attack has a wind-up the player can see and hear, in the same language: rose light gathers where the danger
will be, a rising sound plays, and the parasite's body moves first (tentacle rears, pupil narrows, roots pulse).
The first time each manoeuvre happens, a short hint names the counter ("Hold Shift to grip").

## Danger without a health bar

The player has no hit points, as in the climb. Hits knock the player back hard; the real danger is being knocked
off the whale into the long drop. The clouds bring the player back onto the whale's back, the Tenant gets a line
and a small heal (never past the start of the current phase), and the fight continues. Nobody gets stuck.

## Feel

Hits on the boss: a short hit-stop, a white flash on the part, shards of chitin, a wet crack, camera shake, the
Tenant flinches and shrieks. Slams: shake scaled by distance, debris and dust, a deep thump. Lodgers burst into
chips. Landing on the whale: dust and a thud.

## Voice and music

- The Tenant speaks in subtitles with its name, voiced by a synthesised, warbling, formant-filtered babble.
- Its own music: a slow, heavy pulse in D minor with low drums, a bass ostinato and dissonant stabs, a layer added
  per phase. When the whale is freed, its song returns in D major under the ride.

## The ride and the ending

- After the death cutscene (the Tenant withers, the blight burns away, the whale sings), the player sits on the
  whale's head. Third-person camera; the mouse steers, W/S speed up and slow down, Space climbs, Shift dives. The
  whale banks into turns and eases away from islands on its own, so it never crashes.
- Flying through the column of light (or after a while) plays the closing cutscene: the whale rises past the summit
  into the stars, then the game's own ending screen.

## Engine assumptions

- The engine has no moving voxel ground. The player controller gains a "frame": while on the whale it simulates in
  the whale's local voxel grid (built from the whale's mesh at load) and applies the whale's tilt as gravity.
- The fight is single-player. In an open LAN world the summit keeps its original ending.
