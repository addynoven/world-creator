<p align="center">
  <a href="https://addynoven.github.io/world-creator/"><img src="docs/media/banner.jpg" alt="World Creator. Drag to build a city. Then drop in. A small city with red roofs and a tall tower at dusk."></a>
</p>

<p align="center">
  <b>Drag your mouse and a city grows under it. Then jump in and walk its streets.</b><br>
  No money. No missions. Just build.
</p>

<p align="center">
  <a href="https://addynoven.github.io/world-creator/"><b>▶ Watch the gameplay video</b> (63 s, with sound)</a> ·
  <a href="#play-it">Play it</a> ·
  <a href="#controls">Controls</a>
</p>

<p align="center">
  <img src="docs/media/trailer.webp" width="800" alt="Rows of houses growing under the brush, towers rising, a walk down the street and a flight over the roofs">
</p>

## One stroke, a whole street

Drag along the ground and you get houses with doors, windows, balconies, stairs, roof gardens and
bridges, each one a little different. Drag on a roof to build higher, on a wall to build outwards, or
hold **Shift** and pull up a tower.

![A row of houses growing under the brush](docs/media/building.jpg)

## Then drop in

Press **Space** and you are down in the street you just drew. Walk, leap over the rooftops, or spread
your arms and fly. Go back up, add a house, and return to the same spot.

| | |
|---|---|
| ![Walking down a street](docs/media/street.jpg) | ![Flying over the roofs](docs/media/flying.jpg) |

## Small town or big city

- **Room to grow:** a city of 1,182 houses ran at about 250 frames per second on a laptop RTX 3060.
- **On the ground or in the sky:** press **G** and your town floats.
- **Calm by design:** one long dusk, slow birds, soft music and a gentle plop for every house.

![A tower with lit windows above the red roofs](docs/media/roofs.jpg)

## Play it

World Creator is an early version, made and tested on Linux. For now you build it yourself:

1. Install [Unity](https://unity.com/download) **6000.7.1f1** with Linux build support.
2. Clone this repository and open the folder in Unity.
3. Choose **World Creator > Build Linux** in the menu, then start `Builds/calm/WorldCreator.x86_64`.

Your town saves itself.

## Controls

| Building | |
|---|---|
| Drag | Build on what you point at: ground, roof or wall |
| Shift + drag | Pull a tower up or down |
| Alt + drag | Straight line, for streets |
| `[` `]` | Brush size |
| E | Erase on or off |
| G | Ground on or off |
| R | Same shape, new houses |
| Right-drag, middle-drag, wheel | Turn, slide, zoom |
| Ctrl+Z, Ctrl+Y | Undo, redo |
| **Space** | Drop in, or go back to where you were |
| Shift+Space | Drop in at the pointer |

| Exploring | |
|---|---|
| WASD, mouse | Walk, look |
| Space, Shift+Space | Jump, very high jump |
| Space in the air, or F | Fly: Space up, C down, Shift faster, F to stop |
| Tab | Back to building |

| Any time | |
|---|---|
| M, `-`, `=` | Sound on or off, quieter, louder |
| H | Hide the help line |

## Tell me what you think

Would you play this? [Open an issue](https://github.com/addynoven/world-creator/issues) and say so.
If you like it, a ⭐ helps other people find it.

It has a sibling, too: [Wildbrush](https://github.com/addynoven/wildbrush), where you paint a foggy forest instead.

## For developers

The same strokes and seed always give the same city. How it is built, and the options for speed tests
and recording: [docs/DEVELOPING.md](docs/DEVELOPING.md).

## Licence

Free for everyone to use, change and share, also in things you sell: [MIT](LICENSE).
The sound recordings are CC0, and the ideas behind the town have their thanks too: [CREDITS.md](CREDITS.md).
