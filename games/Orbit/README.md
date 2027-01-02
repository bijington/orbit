# Orbit

Investigation into building both a game and underlying engine.

## Running Orbit

Use the .NET 11 SDK and MAUI workload for your platform. From the repository root on an Apple silicon Mac, run

```sh
dotnet build games/Orbit/Orbit/Orbit.csproj -f net11.0-maccatalyst -c Release -r maccatalyst-arm64 -t:Run
```

The game also targets iOS 15+, Android API 24+ and Windows 10 build 19041+ (build on Windows). Mac Catalyst requires 17+.

For a gameplay check, start a round, pause after scoring, and resume. The score should carry over. Pulse hits earn 25 points and planet impacts cost 25. After game over, select OK and start a new round to check that the score resets.

## Planetary lighting (O7)

Start a round and watch the sun travel around the planet. One circuit takes 36 seconds of play. The bright side faces the sun and the planet casts a parallel shadow across the starfield, passing ships and asteroids. Cool ambient light keeps the night side visible. The texture retains its original painted highlights as it rotates.

Pause and toggle **Lighting** to compare the same positions with the lighting pass on and off. The switch applies immediately and persists across rounds until the app closes. Score, health and battery indicators draw in a separate transparent view at display size. They stay readable in shadow. Lighting has no effect on battery recharge, collisions or scoring.

[OrbitalScene](Orbit/Scenes/OrbitalScene.cs) uses the [O6 lighting model](../../docs/lighting-model.md#directional-light-and-shadows-o6) for the menu and gameplay. Each draw aligns the light and disk with the current sprite bounds. The world preserves the view aspect ratio to whole-pixel precision and targets at most about 307,200 pixels. Larger windows trade texture detail for a lower CPU cost.

### Measuring draw intervals

See [O9 display pacing](../../docs/frame-pacing.md) for current timings and the [O8 CPU and Metal comparison](../../docs/lighting-performance.md) for high-detail mode and benchmark commands. The table below records the earlier O7 baseline.

After building Release, run the executable directly to enable diagnostic output on Apple silicon.

```sh
ORBIT_FRAME_TIMING=1 games/Orbit/Orbit/bin/Release/net11.0-maccatalyst/maccatalyst-arm64/Orbit.app/Contents/MacOS/Orbit
```

Each line reports the mean time between scene draws over 120 intervals. Starting or resuming play resets the sample. Compare uninterrupted windows at the same size. These timings include scheduling and gameplay and do not isolate compositor cost or measure display presentation.

| Mac Catalyst ARM64 Release | Lighting on | Lighting off |
| --- | --- | --- |
| 817 × 588 trial | 23.4–24.1 ms | 17.1–17.2 ms |
| 654 × 471 selected | 17.7–18.5 ms | 17.2–19.1 ms |

These are local observations with different asteroid patterns. The smaller buffer kept the moving shadow visible and improved cadence. Check on target hardware before choosing a resolution for another game.

## Acknowledgements

The most important part! Inspiration and help has come from:

### Artwork

This is a fantastic piece of open source art:

https://opengameart.org/content/space-game-art-pack-extended

### Trains .NET

David Wengier has been great at not only building this idea already but also open to answering any questions that I have thrown his way.

https://github.com/davidwengier/Trains.NET

### FlappyBird

Matthew Leibowitz created a Flappy Bird clone with SkiaSharp that has helped with plenty of inspiration.

https://github.com/mattleibow/FlappyBird

## Orbit.Engine

This will be aimed at providing a reusable engine to build other 2D games. The initial plan is to build the game Orbit first.

## Orbit Game

The premise of the game is as per this mockup.

![Game overview](game-overview.png)

With a rough idea of the gameplay here:

![Game sequence](game-sequence.gif)
