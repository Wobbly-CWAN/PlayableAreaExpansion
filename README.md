# Playable Area Expansion

A Wobbly Life mod that moves the island's border far out, so planes stop exploding on it by accident.

In the vanilla game the island sits in an invisible box: the ceiling is at 495 m and the walls are about 1.5 km from the centre. Fly a plane into either hard enough and it explodes. This mod moves the box:

- the ceiling up to 1500 m
- the four walls out to 3000 m from the centre, over the open sea

The border itself still works the vanilla way, just farther out. A hard hit explodes a plane or helicopter, a shallow one slides along, and the striped force field is drawn where the new border is.

Past the island's old edge, the game was never meant to be played, so the mod also:

- adds a seabed at the height of the sand you can see out there (without it, anything that sinks falls through the world)
- gives the three big ships out there solid hulls
- stops vehicles out there from freezing in mid-air or vanishing

The sea itself already works out there: boats float and you can swim.

## Install

Install it with [CWAN](https://github.com/Wobbly-CWAN/CWAN), the Wobbly Life mod manager. It brings BepInEx and [ModdingToolkit](https://github.com/Wobbly-CWAN/ModdingToolkit) along.

By hand: install BepInEx 5 and ModdingToolkit, then unzip the release so you get `BepInEx/plugins/PlayableAreaExpansion/PlayableAreaExpansion.dll`.

## Settings

The settings are in `BepInEx/config/cwan.playableareaexpansion.cfg`, written the first time the game starts with the mod. They apply the next time the island loads.

| Setting | Default | What it does |
|---|---|---|
| `General` / `Enabled` | `true` | Off leaves the border as in the vanilla game. |
| `Border` / `CeilingHeight` | `1500` | Height of the ceiling in metres. Vanilla: 495. Up to 5000. |
| `Border` / `WallDistance` | `3000` | Distance of the walls from the island's centre in metres. Vanilla: 1495. Up to 12000. |

## Limits

- For game 1.0 to 1.2. Tested in single player by an automated in-game test on 1.0.0.3 (it has only the Steam build), and on 1.1.0.0 and 1.2.0.0 (both the Steam and the Crossplay builds).
- Not for 0.9.x. There the striped force field is baked into the scene, so it would stay at the old edge while the real wall moves out.
- Only the main island changes. Space, the arcade worlds and the other maps keep their own borders.
- Multiplayer isn't tested yet. Everyone in the game should have the mod. The host decides when something crashes, so the host's border counts: a player with the mod in a vanilla host's game sees the new border, but the old one still blows up their plane. A friend without the mod still sees the old force field, and their camera may stop at the old wall.
- The in-game map doesn't show anything past about 2000 m.

## Build

```
dotnet build PlayableAreaExpansion/PlayableAreaExpansion.csproj -c Release
```

It compiles against the `WobblyLife.GameLibs` package. To use your own game install instead, add `-p:WobblyLifeDir="<game folder>"`, and `-p:DeployToGame=true` to copy the build into it.

Releases are built by CI: pushing a tag like `v1.0.0` publishes `PlayableAreaExpansion-1.0.0.zip`.

## License

[LGPL-3.0](LICENSE).
