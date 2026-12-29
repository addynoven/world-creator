# World creator

Build a small world from above, then drop in and explore. Working title. Engine: Unity 6000.7.1f1 (URP).

Play: `Builds/calm/WorldCreator.x86_64` (double-click).

| Drawing | |
|---|---|
| drag | build on what you point at: along the ground, one level up on a roof, out from a wall |
| Shift while dragging | mouse up and down pulls a tower up or down |
| Alt while dragging | a straight line along x or z, for streets |
| [ / ] | smaller / bigger brush |
| G | ground on and off (off: the town floats) |
| right-drag / middle-drag / wheel | turn / slide / zoom |
| E | erase on and off |
| Ctrl+Z / Ctrl+Y | undo / redo |
| R | new seed |
| Space | drop in: the first time at the pointer, later where you left with Tab (same view, flying if you were) |
| Shift+Space | drop in at the pointer, somewhere new |
| M | sound off and on |
| - / = | quieter / louder (remembered; also while walking) |
| H | hide the help line |

| Walking | |
|---|---|
| WASD or arrows, mouse | walk, look |
| Space | jump |
| Shift+Space | very high jump |
| Space again in the air, or F | fly (F again, or touching ground, stops) |
| in flight: WASD | forward goes where you look, A/D sideways |
| in flight: Space / C or Left Ctrl / Shift | up / down / faster |
| Tab | back to drawing |

The town and your spot are kept by themselves (`town.txt` in Unity's persistent data folder) and are
there again next time.

The level is fixed when a drag begins, so a stroke never jumps between heights. With the ground off,
empty air builds on the level sheet through the middle of the view. Towns saved before there was
ground open floating, as they were.

## Code

```
Assets/WorldCreator/
  App/                start-up only
  Core/               hash, stroke, config (no Unity)
  Features/Clay/      strokes into a distance field, undo (no Unity)
  Features/Town/      lots, houses, roofs, bridges: the rules (no Unity)
  Features/Scenery/   chunk meshes, shaders, sky, light
  Features/Studio/    drawing screen, camera, help line, benchmark
  Features/Explore/   the walker
  Features/Sound/     mixer, music, wind, steps, birds (knows nothing of the town)
  Tests/EditMode/
```

The rules are ported from Cloud Town. Every decision is a hash of the seed and a name, so the same
strokes and seed give the same town, and drawing elsewhere changes nothing already there.

Film: run the build with `-film Films/town.mp4` (add `-batchmode` for no window); it records a scripted tour.

Build: menu `World Creator > Build Linux`. Frame times: run the build with `-benchmark <folder>`.
The scene is empty on purpose; everything is made in code.

## Licence

Free for everyone to use, change and share, also in things you sell: [MIT](LICENSE).
The sound recordings are CC0; see [CREDITS.md](CREDITS.md).
