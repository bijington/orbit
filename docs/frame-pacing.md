# Display pacing (O9)

The game loop listens for a display callback on the UI thread. Mac Catalyst and iOS use CADisplayLink, Android uses Choreographer and Windows uses CompositionTarget.Rendering. The platform-independent .NET target uses the dispatcher and a monotonic stopwatch.

The engine defaults to 60 updates per second. Set the concrete manager's FrameRate before starting a scene to choose a different target. A value of zero accepts every distinct display callback. Orbit requests up to 120 updates per second and opts in to high refresh rates in its iPhone manifest. Platformer keeps the default. The OS, active display, power settings and rendering workload determine the actual cadence.

```csharp
if (gameSceneManager is GameSceneManager engine)
{
    engine.FrameRate = 120;
}
```

## Simulation contract

- The first display tick after start, resume, rate change or view reattachment updates with zero elapsed time. Later updates use monotonic display timestamps in milliseconds.
- The scheduler skips duplicate or early timestamps and advances missed deadlines without replaying a queue of updates. Elapsed time is capped at 100 ms or one target period, whichever is longer, to limit jumps after a stall.
- Repeated Start calls keep one subscription. Pause, stop, completion, game over, unloading and scene replacement cancel it. Returning to a previously running view starts a fresh clock.
- Use elapsed time to drive motion. For example, advance a position by units per second multiplied by elapsed milliseconds divided by 1000. Orbit scales its original per-update constants from a 60 Hz reference. Its gun and asteroid launcher carry fractional time across updates. Paused time does not advance the spawn timer.

## Measuring Orbit

Use the [O8 launch commands](lighting-performance.md#running-the-comparison) with `ORBIT_FRAME_TIMING=1` and either the default CPU or `ORBIT_LIGHTING=metal`. Avoid comparison mode for live timing. Each log record summarizes 120 intervals between world draws. It includes the mean, 95th percentile, maximum interval and longest scene update. These are application timings. They do not measure physical screen presentation.

## Local Mac Catalyst results

Orbit Release ARM64, 654 × 471 world, lighting enabled. The O8 dispatcher runs averaged 17.00–17.08 ms between CPU draws and 16.89–17.50 ms with Metal. The table gives ranges across complete O9 windows after the first 120 intervals. Asteroid placements and system activity varied between runs.

| Renderer | Windows sampled | Mean interval | 95th percentile | Longest interval | Longest update |
| --- | ---: | ---: | ---: | ---: | ---: |
| CPU | 10 | 13.34–14.35 ms | 13.73–14.17 ms | 76.43 ms | 1.44 ms |
| Metal | 9 | 13.34–13.44 ms | 13.76–13.88 ms | 21.54 ms | 1.28 ms |

Most windows ran near 75 draws per second. The first window included a 55.13 ms CPU gap and a 57.91 ms Metal gap. The longest CPU gap occurred in the final window with a maximum update of 1.15 ms. Its cause remains unconfirmed.

An earlier Metal run with synchronous pulse playback showed 17.86–22.24 ms maximum update times per window. On Apple platforms a dedicated player now restarts the pulse effect on a worker. If the previous playback request is still pending, the next sound is skipped while the projectile still fires. Android and Windows retain their existing audio behavior.

The scheduler tests cover synthetic 60, 90 and 120 Hz callback streams. A physical 120 Hz display, Windows build and mobile device timing remain unverified.
