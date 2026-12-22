# Playable Area Expansion

<img src="icon.png" align="right" width="128" alt="Playable Area Expansion icon">

A Wobbly Life mod that moves the island's border far out, so planes stop exploding on it by accident.

In the vanilla game the island sits in an invisible box: the ceiling is at 495 m and the walls are about 1.5 km from the centre. Fly a plane into either hard enough and it explodes. This mod moves the box, separately for each world you switch it on in:

- the ceiling up, to 1500 m by default
- the four walls out over the open sea, to 3000 m from the centre by default

The border itself still works the vanilla way, just farther out. A hard hit explodes a plane or helicopter, a shallow one slides along, and the striped force field is drawn where the new border is.

Past the island's old edge, the game was never meant to be played, so the mod also:

- adds a seabed at the height of the sand you can see out there (without it, anything that sinks falls through the world)
- gives the three big ships out there solid hulls
- stops vehicles out there from freezing in mid-air or vanishing

The sea itself already works out there: boats float and you can swim.

## Screenshots

<a href="screenshots/01-above-the-island.jpg"><img src="screenshots/01-above-the-island.jpg" width="270" alt="Above the island" title="Above the island"></a>
<a href="screenshots/02-out-to-sea.jpg"><img src="screenshots/02-out-to-sea.jpg" width="270" alt="Out to sea" title="Out to sea"></a>
<a href="screenshots/03-the-new-wall.jpg"><img src="screenshots/03-the-new-wall.jpg" width="270" alt="The new wall" title="The new wall"></a>
<a href="screenshots/04-far-out-west.jpg"><img src="screenshots/04-far-out-west.jpg" width="270" alt="Far out west" title="Far out west"></a>
<a href="screenshots/05-ships-past-the-old-edge.jpg"><img src="screenshots/05-ships-past-the-old-edge.jpg" width="270" alt="Ships past the old edge" title="Ships past the old edge"></a>

## Install

Install it with [CWAN](https://github.com/Wobbly-CWAN/CWAN), the Wobbly Life mod manager. It brings BepInEx and [ModdingToolkit](https://github.com/Wobbly-CWAN/ModdingToolkit) along.

By hand: install BepInEx 5 and ModdingToolkit 0.4.8 or later, then unzip the release so you get `BepInEx/plugins/PlayableAreaExpansion/PlayableAreaExpansion.dll`.

## Settings

Each world has its own settings, and the mod is off in every world until you switch it on there. In the world, open pause > Mods > This world (player 1 on the host's PC):

| Setting | Default | Choices |
|---|---|---|
| Raise the ceiling | off | |
| Ceiling height | 1500 m | 1000, 1500, 2000, 3000, 5000 m (vanilla: 495) |
| Push the walls out | off | |
| Wall distance from the centre | 3000 m | 2000, 3000, 4000, 6000, 12000 m (vanilla: 1495) |

Apply asks you to confirm before it changes the area, so a stray press on a controller doesn't. A bigger area applies at once. A smaller one, or switching a part off, applies the next time the world loads, so nobody is left outside a wall that moved in. The values are saved with the world. Players who join with the mod get the host's live border automatically, even if the host lowered the setting without reloading.

## Limits

- For game 1.0 to 1.2. Tested in single player by an automated in-game test on 1.0.0.3 (it has only the Steam build), and on 1.1.0.0 and 1.2.0.0 (both the Steam and the Crossplay builds).
- Not for 0.9.x. There the striped force field is baked into the scene, so it would stay at the old edge while the real wall moves out.
- Only the main island changes. Space, the arcade worlds and the other maps keep their own borders.
- **Multiplayer (tested on two PCs):** Everyone in the game should have the mod. When all connected players have Playable Area Expansion 1.1.2+, the host automatically widens the game's network position range past the vanilla ±2000 m clamp and syncs its live border to late joiners. If a friend joins without the mod (or with an older version), the host keeps vanilla ±2000 m position compression so their game stays compatible, though they still see the old force field and positions past ±2000 m clamp on their screen. In a vanilla host's game, the host's border counts.
- The in-game map doesn't show anything past about 2000 m.

## Build

```
dotnet build PlayableAreaExpansion/PlayableAreaExpansion.csproj -c Release
```

It builds with [WobblyCWAN.Sdk](https://github.com/Wobbly-CWAN/WobblyCWAN.Sdk) for Steam (`bin/Release/net472/`) and PC Game Pass (`bin/Release/net6.0/`), against the `WobblyLife.GameLibs` and `WobblyLife.Interop` packages. To use your own game install instead, add `-p:WobblyLifeDir="<game folder>"`, and `-p:DeployToGame=true` to copy the Steam build into it.

Releases are built by CI: pushing a tag like `v1.0.0` publishes `PlayableAreaExpansion-1.0.0.zip`.

## License

[LGPL-3.0](LICENSE).
