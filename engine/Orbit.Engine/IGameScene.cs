namespace Orbit.Engine;

/// <summary>
/// A loadable scene. Implement IDrawable.Draw for presentation, or derive from GameScene for lighting and viewport support.
/// </summary>
public interface IGameScene : IDrawable, IGameObjectContainer
{
}
