using Orbit.Engine;
using Orbit.GameObjects;

namespace Orbit;

public class MainScene : GameScene
{
    public MainScene(
        Ship ship,
        Sun sun,
        Planet planet,
        BatteryLevelIndicator batteryLevelIndicator,
        PlanetHealthIndicator planetHealthIndicator,
        AsteroidLauncher asteroidLauncher,
        VersionOverlay versionOverlay,
        ScoreDisplay scoreDisplay)
    {
        Add(sun);
        Add(ship);
        Add(asteroidLauncher);
        Add(planet);
        Add(batteryLevelIndicator);
        Add(planetHealthIndicator);
        Add(versionOverlay);
        Add(scoreDisplay);
    }

    private RectF viewport;
    private readonly HashSet<IGameObject> removed = new();

    public override void Render(ICanvas canvas, RectF dimensions)
    {
        viewport = dimensions;
        base.Render(canvas, dimensions);
    }

    public override void Update(double millisecondsSinceLastUpdate)
    {
        base.Update(millisecondsSinceLastUpdate);
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        var objects = GameObjectsSnapshot;
        foreach (var item in objects)
        {
            switch (item)
            {
                case Ship ship: ship.Layout(viewport); break;
                case Planet planet: planet.Layout(viewport); break;
                case Pulse pulse: pulse.Layout(viewport); break;
                case Asteroid rock: rock.Layout(viewport); break;
            }
        }

        removed.Clear();
        foreach (var item in objects)
            if (item is Asteroid rock && !removed.Contains(rock))
                rock.ResolveCollision(objects, removed);
    }
}
