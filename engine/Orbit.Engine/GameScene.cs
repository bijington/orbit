namespace Orbit.Engine;

/// <summary>
/// Base class definition representing a scene or level in a game.
/// </summary>
public abstract class GameScene : GameObjectContainer, IGameScene
{
#nullable enable
    /// <summary>
    /// Optional whole-number world dimensions. The view aspect-fits this world and
    /// maps input through the same viewport, including when lighting is absent.
    /// Null uses the legacy lighting size, if set, or the view size.
    /// </summary>
    public SizeF? LogicalSize
    {
        get;
        set
        {
            LightingViewport.ValidateSize(value);
            if (field == value) return;
            field = value;
            RenderingChanged?.Invoke();
        }
    }

    internal SizeF? EffectiveSize => LogicalSize ?? Lighting?.LogicalSize;

    /// <summary>
    /// Optional lighting settings. Null (the default) leaves the scene unlit.
    /// Rendering support depends on the host.
    /// </summary>
    public SceneLighting? Lighting
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            RenderingChanged?.Invoke();
        }
    }

    internal event Action? RenderingChanged;
#nullable restore

    /// <inheritdoc />
    protected override void OnGameObjectAdded(GameObject gameObject)
    {
        gameObject.CurrentScene = this;
        base.OnGameObjectAdded(gameObject);
    }

    /// <inheritdoc />
    protected override void OnGameObjectRemoved(GameObject gameObject)
    {
        try { base.OnGameObjectRemoved(gameObject); }
        finally { gameObject.CurrentScene = null; }
    }

    /// <inheritdoc />
    void IDrawable.Draw(ICanvas canvas, RectF dirtyRect) => Render(canvas, dirtyRect);
}
