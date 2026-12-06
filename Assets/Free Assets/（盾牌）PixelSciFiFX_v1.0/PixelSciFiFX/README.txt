================================================================
 PIXEL SCI-FI FX  (v1.0)
 PIXEL FX SERIES - Pack A5 - tech, energy and space effects for ANY pixel game
================================================================
Lasers & beams (continuous beams + tileable beam pieces, pulse lasers with 8 directions, railgun, ion cannon, laser
sight, laser hits), shields (hex bubble hit / raise / idle / break, energy walls), teleports (beam-in / beam-out incl.
16x32 sizes for the 16x16 Pixel series heroes), warp portals, hyperspace streaks, blink dash, holograms (globe, UI
panel, figure, power-on), electric (arcs, tesla coil, spark showers, short circuit), charge-ups, plasma muzzles and
orbs, thrusters, hover pads, booster ignition, tractor beams, radar / scanner cone, target lock, glitch bursts, code
rain, de-rez and energy blade slashes. Same FX64 palette, rules, database columns and engine layout as Packs A1-A4.

----------------------------------------------------------------
HONEST COUNT
----------------------------------------------------------------
79 original animations - 694 original frames (counted by code: global md5 dedupe over every frame cell in the
pack, empty cells skipped; a frame that appears twice counts once). The up-right diagonal pulse laser is drawn natively
at 45 degrees, so it is an original.
NOT counted in those numbers (listed for transparency):
  colour variants (Recolors/: red / green / violet / amber / magenta / cyan) ...... 23 animations, 210 frames
  8-direction sheet rows that are exact rotations/mirrors of the 2 drawn rows ..... 35 frames
  rotations / shifts <= 3 px / mirrors found among originals ........................ 0 frames (checked by code)
Per category (originals):
  01_Lasers_Beams           13 animations    100 frames
  02_Shields                11 animations    110 frames
  03_Teleport_Warp          12 animations    104 frames
  04_Holograms               7 animations     54 frames
  05_Electric                7 animations     58 frames
  06_Charge_Muzzle           7 animations     66 frames
  07_Thrusters               5 animations     41 frames
  08_Tractor_Scanner         7 animations     64 frames
  09_Glitch_Digital          7 animations     71 frames
  10_Energy_Blade            3 animations     26 frames

----------------------------------------------------------------
HOW THE FX ARE BUILT
----------------------------------------------------------------
Energy has no outline: glow is drawn as hard pixel bands (dark -> bright, hue-shifted), never semi-transparent.
Machines (nozzles, emitters, coils, projectors) are K-outlined solids so they sit on any background.
One-shots: anticipation frame (glint / charge / pad light) -> 1-2 bright peak frames -> ease-out break-up.
Loops are seamless and every frame changes; electric arcs are re-drawn every frame on purpose.
Each size is its own design (hex size, ring count, line widths), nothing is scaled.

----------------------------------------------------------------
FOLDERS
----------------------------------------------------------------
  01_Lasers_Beams ... 10_Energy_Blade   horizontal strips: name_WxH_Nf.png (N frames of W x H, left -> right)
  Spritesheets/                         grid sheets (column count in the file name) + Spritesheets/8_Directions/
  Recolors/                             colour variants (tagged, not in the headline count)
  Data/fx_database.json + .csv          name, file, sheet, cell size, frames, fps, duration, loop/once, anchor + anchor_px,
                                        hit_frame, directions, blend tip, tag, tileable
  Engine/Godot4/  Engine/Unity/         SpriteFrames .tres per category, Unity import notes
  Example_Scenes/  Previews/  Palette/  6 example screens, overview pages + GIFs, FX64 palette files

----------------------------------------------------------------
USING THEM
----------------------------------------------------------------
  - Long beams: plasma_beam_loop (emitter + end flare) or emitter + N x plasma_beam_tile (32 px period, seamless).
  - Shields: shield_up -> shield_idle_loop -> shield_hit on every hit (rotate / flip the sprite to put the contact point
    where the bullet hit) -> shield_break when it is depleted.
  - Teleport: hide the character on teleport_out hit_frame; show it on teleport_in hit_frame.
  - Charge shots: play charge_up, fire on its hit_frame (= full charge), add plasma_muzzle at the barrel.
  - Ships: booster_ignite once, then thruster_loop (amber recolor matches the ignition).
  - Tileable rows (beam tiles, code rain, hyperspace) have tileable=true in the database.

----------------------------------------------------------------
ENGINE SETUP (short)
----------------------------------------------------------------
  Godot 4: Engine/Godot4/README_GODOT.txt (Nearest filter, load the .tres, offset = -anchor_px).
  Unity: Engine/Unity/UNITY_IMPORT_NOTES.txt (PPU 16, Point, Grid By Cell Size, pivot from anchor_px).
  GameMaker: 'Import Strip Image' with frames = N from the file name, origin = anchor_px.

----------------------------------------------------------------
PALETTE - FX64 (shared with the whole PIXEL FX series)
----------------------------------------------------------------
Same 66-colour FX64 palette as Packs A1-A4 (files in Palette/). Solid machine parts use the series outline K #2b1e2f.

----------------------------------------------------------------
HOW A5 FITS THE SERIES
----------------------------------------------------------------
  A1  Super Pixel Effects        impacts, slashes, dust, smoke, fire, sparkles, rings, auras, portals, electric, water, liquids, light, pickups, deaths
  A2  Projectiles                bullets, arrows, fireballs, orbs, missiles, trails, muzzle flashes
  A3  Explosions                 small to huge blasts, debris, mushroom clouds, chain explosions
  A4  Elemental Magic            fire / ice / earth / wind / water / nature / holy / void spells
  A5  Sci-Fi FX                  lasers, shields, warp, holograms, tech sparks
  A6  Status & Buff FX           poison, burn, freeze, stun, shield, haste, sleep icons + overlays
  A7  Weather & Environment FX   rain, snow, fog, leaves, fireflies, lightning
  A8  UI & Pickup FX             button pops, rarity glows, number pops, reward bursts
  A2 has generic bullets/lasers, A3 sci-fi explosions (plasma, EMP, implosion); A5 adds the tech around them.
  Sister series (same palette + rules): PIXEL BESTIARY (monsters, bosses) and PIXEL ARSENAL (heroes, weapons, ships).
  The example scenes use art from the free 16x16 Pixel series.

----------------------------------------------------------------
MADE WITH
----------------------------------------------------------------
Made with AI assistance - programmatically generated pixel art (Python + Pillow), reviewed and curated. Cleanup pass
(no orphan pixels, no speckle, pixel-perfect lines, palette enforced) + a verifier that checks every frame.
