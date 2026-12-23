# Changelog

## 1.2.0 (2026-12-23)

- Needs ModdingToolkit 0.4.8 or later. Nothing changes in game on Steam.
- Also builds for PC Game Pass (BepInEx 6, IL2CPP), from the same source. Not in the CWAN catalog for Game Pass yet.

## 1.1.2

- Online, the host's current border is sent to everyone who has the mod, so late joiners match it. When everyone connected has the mod and the area is large enough to need it, the network's position limit is widened to 12.5 km.

## 1.1.1

- Needs ModdingToolkit 0.4.0 or later. The toolkit now applies the mod's two patches all or nothing, and the mod reads that instead of checking the patched method names itself. Nothing should change in game: retested in single player by the automated in-game test.

## 1.1.0

- Per world: the mod is off in every world until you switch it on in pause > Mods > This world. Two checkboxes (raise the ceiling, push the walls out) and the two sizes as steps, saved with the world. Apply asks you to confirm.
- A bigger area applies at once. A smaller one applies the next time the world loads.
- Players who join with the mod get the host's values (not tested yet).
- The global settings in `cwan.playableareaexpansion.cfg` are gone. Worlds that had the bigger area with 1.0 are vanilla until you switch it on there.
- Needs ModdingToolkit 0.3.0 or later.
- Tested in single player by the automated in-game test on 1.0.0.3 (Steam build) and on 1.1.0.0 and 1.2.0.0 (Steam and Crossplay builds), with ModdingToolkit 0.3.0. The pause-menu page itself was not checked on screen.

## 1.0.0

- Raises the ceiling to 1500 m (vanilla 495) and moves the walls out to 3000 m from the island's centre (vanilla 1495). The border keeps the vanilla rules: a hard hit explodes planes and helicopters. The force field is refitted to the new border.
- Keeps the border's colliders switched on. The game switches them on only near the old edge, which would have let planes through the moved walls.
- Past the island's edge (1500 m): a seabed at the visible sand's height (y -19), colliders on the three ships out there, and no more vehicles freezing in mid-air or despawning.
- Settings in `BepInEx/config/cwan.playableareaexpansion.cfg`: `Enabled`, `CeilingHeight`, `WallDistance`.
- For game 1.0 to 1.2. Tested in single player by an automated in-game test on 1.0.0.3 (Steam build only; it has no other) and on 1.1.0.0 and 1.2.0.0 (Steam and Crossplay builds). Not for 0.9.x, where the force field can't be moved.
