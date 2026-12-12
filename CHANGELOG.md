# Changelog

## 1.0.0

- Raises the ceiling to 1500 m (vanilla 495) and moves the walls out to 3000 m from the island's centre (vanilla 1495). The border keeps the vanilla rules: a hard hit explodes planes and helicopters. The force field is refitted to the new border.
- Keeps the border's colliders switched on. The game switches them on only near the old edge, which would have let planes through the moved walls.
- Past the island's edge (1500 m): a seabed at the visible sand's height (y -19), colliders on the three ships out there, and no more vehicles freezing in mid-air or despawning.
- Settings in `BepInEx/config/cwan.playableareaexpansion.cfg`: `Enabled`, `CeilingHeight`, `WallDistance`.
- For game 1.0 to 1.2. Tested in single player by an automated in-game test on 1.0.0.3 (Steam build only; it has no other) and on 1.1.0.0 and 1.2.0.0 (Steam and Crossplay builds). Not for 0.9.x, where the force field can't be moved.
