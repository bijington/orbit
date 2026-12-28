# Orbit

Investigation into building both a game and underlying engine.

## Running Orbit

Use the .NET 11 SDK and MAUI workload for your platform. From the repository root on an Apple silicon Mac, run

```sh
dotnet build games/Orbit/Orbit/Orbit.csproj -f net11.0-maccatalyst -c Release -r maccatalyst-arm64 -t:Run
```

The game also targets iOS 15+, Android API 24+ and Windows 10 build 19041+ (build on Windows). Mac Catalyst requires 17+.

For a gameplay check, start a round, pause after scoring, and resume. The score should carry over. Pulse hits earn 25 points and planet impacts cost 25. After game over, select OK and start a new round to check that the score resets.

Orbit still uses its original artwork and shadows. This version provides the gameplay baseline for testing the engine lighting later.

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
