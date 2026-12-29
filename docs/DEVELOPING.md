# Developing World Creator

Engine: Unity 6000.7.1f1 (URP).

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
