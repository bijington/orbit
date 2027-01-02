# Orbit Engine

The Orbit engine is a game engine built on top of .NET MAUI Graphics. The objective is to firstly enjoy the journey of building a game engine and secondly providing a framework that allows us to utilise the best parts of a cross-platform framework while building a 'typical' game.

[![NuGet](https://buildstats.info/nuget/Bijington.Orbit.Engine?includePreReleases=true)](https://www.nuget.org/packages/Bijington.Orbit.Engine/)

## The game loop approach

The engine provides a 'typical' game loop approach where it will process input from the user (TBA), call update across the scene and game objects, perform a render cycle for the scene and game objects and then wait until the next loop of the previous is ready.

```mermaid
flowchart LR
    processInput([Process Input]) -->
    update([Update Game]) -->
    render([Render]) -->
    wait([Wait]) --> processInput
```

## Example usage

This section aims at explaining how to use the engine in your project.

### Registering with the `MauiAppBuilder`

The first step is to register the game engine in your `MauiProgram.cs` file using the `UseOrbitEngine` extension method:

```csharp
builder
    .UseMauiApp<App>()
    .UseOrbitEngine();

builder.Services.AddTransient<MainScene>();
builder.Services.AddTransient<MyPage>();
```

Register each scene before loading it. Orbit creates a dependency injection scope for each load and owns its lifetime. Use transient or scoped scenes. The default singleton manager controls one active view. For independent simultaneous games, register a separate manager per host.

**Upgrading an existing game?** See the [O21 migration guide](docs/developer-api.md) for changes to scene loading, renderer overrides and world sizing.

### Optional SkiaSharp rendering

MAUI Graphics is the default. To render game worlds with SkiaSharp, install
`Bijington.Orbit.Engine.Skia` and add one call during startup.

```csharp
using Orbit.Engine;

builder.UseMauiApp<App>()
       .UseOrbitEngine()
       .UseOrbitSkia();

builder.Services.AddTransient<MainScene>();
builder.Services.AddTransient<MyPage>();
```

The scene manager applies this to XAML and C# views when loading scenes.
Use `.UseOrbitSkia(options => options.UseGpu = true)` or `.UseOrbitSkia(useGpu: true)` to request GPU drawing and lighting with CPU fallback.
An existing per-view renderer takes precedence. Scenes keep using `ICanvas`
and the lighting pass is configured independently.

Try the [Lighting Playground](games/LightingPlayground/README.md) to compare renderers, tune shadows and copy lighting settings into your game.

### Creating your first `GameScene`

A `GameScene` represents a screen in your game and its associated state. This is typically your home screen, actual game screen or even individual levels.

```csharp
public class MainScene : GameScene
{
    public MainScene()
    {
        LogicalSize = new SizeF(640, 360);
        // Call Add(...) to add game objects.
    }

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        base.Render(canvas, dimensions);

        // Render the state of your scene.
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);

        // Update the state of your scene.
    }
}
```

### Creating your first `GameObject`

A `GameObject` represents a single object in your game. It is recommended that you keep this as simple as possible.

```csharp
public class Paddle : GameObject
{
    public override void Render(ICanvas canvas, RectF dimensions)
    {
        base.Render(canvas, dimensions);
    
        // Render the state of your object.
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);

        // Update the state of your scene.
    }
}
```

### Rendering your `GameScene`

The `GameSceneView` provides the surface on which your game will be rendered. The `IGameSceneManager` implementation allows you to load scenes into the `GameSceneView` and also then control the state of the scene (e.g. Pause, Stop, Start).

#### XAML

To render the `GameSceneView` in XAML first add the namespace:

```xaml
xmlns:engine="clr-namespace:Orbit.Engine;assembly=Orbit.Engine"
```

Then add the view to the page layout.

```xaml
<engine:GameSceneView x:Name="GameView" />
```

### Loading a scene

Resolve the page through dependency injection. For a C# page, create the view in the constructor. For XAML, call `InitializeComponent()` and pass the named `GameView` instead.

```csharp
public sealed class MyPage : ContentPage
{
    public MyPage(IGameSceneManager manager)
    {
        var view = new GameSceneView();
        Content = view;
        manager.FrameRate = 60;
        var scene = manager.LoadScene<MainScene>(view);
        manager.Start();
    }
}
```

Loading puts the manager in the `Loaded` state. Call `Start()` to begin updates. A failed dependency lookup leaves the current scene and clock intact. After a successful transition, release your references to the previous scene and its scoped dependencies.
