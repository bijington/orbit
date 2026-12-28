namespace Orbit.Engine;

/// <summary>
/// Base class definition representing a scene or level in a game.
/// </summary>
public abstract class GameScene : GameObjectContainer, IGameScene
{
#nullable enable
    /// <summary>
    /// Optional lighting settings. Null (the default) leaves the scene unlit.
    /// Rendering support depends on the host.
    /// </summary>
    public SceneLighting? Lighting
    {
        get;
        set
        {
            bool changePath = (field is null) != (value is null);
            field = value;
            if (changePath)
            {
                LightingPathChanged?.Invoke();
            }
        }
    }

    internal event Action? LightingPathChanged;
#nullable restore

    /// <inheritdoc />
    protected override void OnGameObjectAdded(GameObject gameObject)
    {
        base.OnGameObjectAdded(gameObject);

        gameObject.CurrentScene = this;
    }

    /// <inheritdoc />
    void IDrawable.Draw(ICanvas canvas, RectF dirtyRect) => Render(canvas, dirtyRect);
}
