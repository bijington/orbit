using Orbit.GameObjects;

namespace Orbit.Scenes;

public class HomeScene : OrbitalScene
{
    public HomeScene(
        Ship ship,
        Sun sun,
        Planet planet,
        VersionOverlay versionOverlay)
        : base(sun, planet, versionOverlay)
    {
        Add(ship);
        Add(planet);
    }
}
