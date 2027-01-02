# O0 — Dynamic lighting feasibility

Audited commit `7de8f9ba83d9f5a35fd2c985b3a72feaa8905926` on Apple Silicon with Xcode 27.2. The initial audit preceded the project upgrades below.

## Original .NET 9 baseline

Choose Platformer for the first desktop demo. It references Orbit.Engine and Orbit.Input directly and targets .NET 9 Mac Catalyst, iOS and Android, plus Windows on Windows. The engine also targets plain net9.0 for tests. The Orbit sample still targets .NET 8.

The default SDK 11.0.101 rejected the mobile targets during test restore (NETSDK1202). SDK 9.0.100 with MAUI 9.0.0 is installed separately. Select it from a temporary working directory to leave repository settings alone. From the repository root run

```sh
root="$PWD"
(
  cd "$(mktemp -d)" || exit 1
  echo '{"sdk":{"version":"9.0.100"}}' > global.json
  dotnet workload list
  dotnet test "$root/engine/Orbit.Engine.Tests"
  dotnet build "$root/games/Platformer/Platformer.csproj" -f net9.0-maccatalyst
)
```

Both NUnit tests passed. GameSceneManagerTests covers initial state and scene loading only. No pixel or timing assertions exist.

## Rendering and ownership

- [GameSceneManager](../engine/Orbit.Engine/GameSceneManager.cs) is registered as a singleton. LoadScene disposes the previous DI scope, resolves the scene and assigns it to GameSceneView.Drawable via Scene. Start updates immediately, then schedules dispatcher callbacks. Updates receive elapsed milliseconds and invalidate the view. Drawing happens separately. Stop changes state without releasing the scope.
- [GameScene](../engine/Orbit.Engine/GameScene.cs) forwards IDrawable.Draw to virtual Render. GameObjectContainer draws the snapshot in order. Each GameObject saves and restores canvas state. Wrap the entire virtual scene render when enabled. Wrapping only the container misses the tiled background in [FirstScene](../games/Platformer/GameScenes/FirstScene.cs). Its debug text would also be lit. Put demo UI in the MAUI grid above the view. MainPage already handles keyboard, touch and buttons outside the renderer.
- No engine camera, fixed logical viewport or automatic bounds translation was found. Sprite draws a whole IImage into Bounds. Image loading uses PlatformImage on Mac and Win2D on Windows. Orbit exposes no source crop, sampling control, colour conversion or explicit alpha policy. Existing drawing relies on canvas defaults.
- Start with identity world coordinates in view units. For a configured logical size, use one uniform scale and centred offsets for presentation and invert that mapping for pointer input. Keep lights and geometry in the same logical space. A dirty rectangle may represent partial damage. Size reusable surfaces from the full viewport and account for display density separately.

## Proposed feasibility test for O2

Orbit has no render target or pixel readback abstraction. The restored MAUI 9 Catalyst graphics assembly exposes ICanvas.BlendMode and contains PlatformBitmapExportContext and PlatformCanvas. Their presence alone does not establish correct blending or cheap readback.

1. Probe a Catalyst-only adapter using a reusable Core Graphics bitmap context and MAUI platform canvas. Check orientation, image drawing, transparent edges and nearest-neighbour presentation with a tiny checkerboard before committing to this backend. Avoid encoding or copying images through streams per frame.
2. Prefer direct access to owned bitmap storage if feasible. Accumulate ambient and bounded quadratic point contributions before clamping. Multiply world RGB, add emission and preserve coverage. Test half-transparent pixels against a known backdrop, including premultiplication and colour space. Compare linear-light output with a documented sRGB approximation and measure frame time and allocations before choosing. Native multiply/add passes are an alternative only if overlap, alpha and saturation match reference pixels.
3. Keep resources on the view dispatcher. Reuse buffers, release them on resize, scene replacement and view teardown, and never dispose the host canvas. Bypass the adapter entirely for unlit scenes. Expose unsupported status and retain ordinary rendering if the probe fails. No new dependency proposed.
4. O1 can proceed independently with validation, finite inputs, radius boundaries, overlapping lights, enablement and runtime mutation tests. O2 must also check unlit draw order and unchanged UI, followed by the O3 interactive sample. No backend has yet demonstrated lighting.

## Original .NET 9 startup failure

The default SDK sample build was stopped during restore. Under SDK 9 the Debug arm64 build succeeded with one existing XC0023 warning (GameControllerPage.xaml line 15). The app signature verified. From the repository root reproduce with

```sh
app=games/Platformer/bin/Debug/net9.0-maccatalyst/maccatalyst-arm64/Platformer.app
open "$app"
# For the exit code, launch directly
"$app/Contents/MacOS/Platformer"
```

The unmodified app exited 133 (SIGTRAP). The crash report starts in UIKit at `___UIApplicationEvaluateRuntimeIssueForNoSceneLifecycleAdoption_block_invoke`. Investigate the Mac Catalyst host's UIScene configuration before changing rendering. UIKit scene lifecycle is separate from Orbit's GameScene. See the .NET 11 retest below. After resolving startup, verify the tiled background, A/D movement, Space jump, resizing and host controls before and after lighting. No other platforms were run.

## O0.2 and O0.3 — Current .NET 11 baseline

Commit `830ccdb` moves Engine, Input, engine tests and Platformer to .NET 11. The Catalyst minimum is 17.0 and Android API 24 follows the installed SDK minimum. iOS remains at 15.0. Platformer drops the unused MAUI compatibility package and updates debug logging. Older projects referencing these libraries directly must retarget or use a compatible earlier dependency. AirHockey, BuildingGames, ChooseYourOwnAdventure, DrawingGame and Orbit were left untouched.

The upgrade alone produced MT7199. Commit `c03ebad` registers a single-window UIKit scene and a shared MauiUISceneDelegate on Catalyst and iOS. Orbit's game loop and rendering are unchanged.

From the repository root with SDK 11.0.101, MAUI 11.0.0 and Xcode 27.2 run

```sh
dotnet test engine/Orbit.Engine.Tests
dotnet build games/Platformer/Platformer.csproj -f net11.0-maccatalyst
open games/Platformer/bin/Debug/net11.0-maccatalyst/maccatalyst-arm64/Platformer.app
```

Both engine tests passed. The Catalyst build succeeded with 15 warnings about deprecated Xamarin settings, obsolete controls in styles and event handler nullability. The new app process remained alive for over 80 seconds. The interactive retest confirmed A/D movement, cherry animation and collection, and window zoom from 1024×768 to 2560×1410 and back. No other platform was run. Recheck graphics capabilities against MAUI 11 before implementing the proposed adapter.

### Jump check before the sample fix

A temporary build of the same gameplay code logged rendered bounds during a Space press. The player reached Y 579.46 and returned to ground level at Y 779. The jumping flag remained true for several seconds after landing. FloorTile initializes its bounds at (0, 0, 64, 64) while drawing across the bottom of the view. PinkMan checks those bounds to end the jump. Both files are unchanged since the original baseline. The visible jump worked, but the internal landing state did not reset.

### Landing fix and retest

Platformer now tracks height above its flat floor and ends the jump at zero height. Floor bounds follow the rendered row. A new press is required for another jump. Run `dotnet test games/Platformer.Tests` for the three passing motion regression cases. Both engine tests also passed. The Catalyst build succeeded with 15 warnings. In an isolated diagnostic build, a tap, a hold and another jump after moving right each returned to Y 779 with the airborne flag cleared and exactly one idle sprite. No logging was added to the checkout.
