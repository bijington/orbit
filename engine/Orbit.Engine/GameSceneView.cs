#nullable enable
namespace Orbit.Engine;

/// <summary>
/// A <see cref="View"/> that can be added to your applications UI and enables the ability to render
/// a <see cref="GameScene"/>.
/// Provides full touch/mouse support through use of the <see cref="GraphicsView"/> interaction events.
/// </summary>
public class GameSceneView : GraphicsView
{
    /// <summary>
    /// Creates a new instance of <see cref="GameSceneView"/>.
    /// </summary>
    public GameSceneView()
    {
        BackgroundColor = Colors.Transparent;
        Loaded += (_, _) => AttachWindow(Window);
        Unloaded += (_, _) => AttachWindow(null);
    }

    /// <summary>
    /// Elapsed draw time for lit, fixed-size or custom-rendered scenes on the UI thread.
    /// Includes CPU submission and synchronous waits, excludes asynchronous GPU completion.
    /// </summary>
    public event Action<TimeSpan>? FrameDrawn;

    internal Action<TimeSpan>? FrameObserver => FrameDrawn;

    private Window? observedWindow;
    internal bool RenderingSuspended { get; private set; }
    internal RenderCounters Counters { get; } = new();

    /// <summary>Lifetime totals for backed world frames, across scenes and resizes. Read on the UI thread.</summary>
    public RenderStatistics RenderStatistics => Counters.Snapshot();

    private void AttachWindow(Window? window)
    {
        if (observedWindow != null)
        {
            observedWindow.Stopped -= Suspend;
            observedWindow.Resumed -= Resume;
        }
        observedWindow = window;
        if (window == null)
        {
            Suspend(this, EventArgs.Empty);
            return;
        }
        window.Stopped += Suspend;
        window.Resumed += Resume;
        Resume(this, EventArgs.Empty);
    }

    private void Suspend(object? sender, EventArgs args)
    {
        RenderingSuspended = true;
        renderer?.Dispose();
    }

    private void Resume(object? sender, EventArgs args)
    {
        RenderingSuspended = false;
        Invalidate();
    }

    /// <summary>
    /// Optional custom lighting pass. Return a new instance per surface, or null for CPU.
    /// Setting this overrides the environment selection and releases the previous surface.
    /// </summary>
    public Func<LightingSurfaceInfo, ILightingBackend?>? LightingBackendFactory
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            renderer?.Dispose();
            Invalidate();
        }
    }

    private Func<LightingSurfaceInfo, IWorldRenderer>? defaultFactory;
    private Func<LightingSurfaceInfo, IWorldRenderer>? localFactory;

    /// <summary>True while the view follows the application renderer on each scene load.</summary>
    public bool UsesDefaultRenderer { get; private set; } = true;

    /// <summary>
    /// Effective world renderer. Assigning a factory or null (native MAUI Graphics)
    /// overrides the application choice across scene loads. Use <see cref="UseDefaultRenderer"/>
    /// to inherit again. Return a fresh renderer per surface.
    /// </summary>
    public Func<LightingSurfaceInfo, IWorldRenderer>? WorldRendererFactory
    {
        get => UsesDefaultRenderer ? defaultFactory : localFactory;
        set
        {
            var previous = WorldRendererFactory;
            UsesDefaultRenderer = false;
            localFactory = value;
            if (previous != value) UpdateDrawable();
        }
    }

    /// <summary>Keep this view on native MAUI Graphics, even when Skia is registered.</summary>
    public void UseMauiGraphics() => WorldRendererFactory = null;

    /// <summary>Clear any local override and immediately restore the application's renderer.</summary>
    public void UseDefaultRenderer()
    {
        if (UsesDefaultRenderer) return;
        UsesDefaultRenderer = true;
        localFactory = null;
        UpdateDrawable();
    }

    /// <summary>
    /// Converts a view-local touch to scene coordinates. Returns false before layout
    /// or inside the margins of an aspect-fitted world.
    /// </summary>
    public bool TryGetWorldPoint(PointF point, out PointF world)
    {
        world = default;
        if (!(Width > 0 && Height > 0)) return false;
        var logical = (Scene as GameScene)?.EffectiveSize;
        if (logical == null)
        {
            if (!(point.X >= 0 && point.X < Width && point.Y >= 0 && point.Y < Height)) return false;
            world = point;
            return true;
        }
        return LightingViewport.Fit(new SizeF((float)Width, (float)Height), logical).TryMap(point, out world);
    }

    internal void AttachScene(IGameScene? next, Func<LightingSurfaceInfo, IWorldRenderer>? factory)
    {
        defaultFactory = factory;
        Scene = next;
    }

    private IGameScene? scene;
    private SceneRenderer? renderer;

    /// <summary>Result of the latest lighting pass on this view.</summary>
    public LightingStatus LightingStatus => renderer?.Status ?? LightingStatus.Inactive;

    /// <summary>
    /// Gets the loaded scene, or null when the view is detached.
    /// </summary>
    public IGameScene? Scene
    {
        get => scene;
        internal set
        {
            if (scene is GameScene previous)
            {
                previous.RenderingChanged -= UpdateDrawable;
            }

            scene = value;
            if (scene is GameScene current)
            {
                current.RenderingChanged += UpdateDrawable;
            }

            UpdateDrawable();
        }
    }

    private void UpdateDrawable()
    {
        renderer?.Dispose();
        var game = scene as GameScene;
        bool needsRenderer = game?.Lighting != null || game?.LogicalSize != null || WorldRendererFactory != null;
        renderer = needsRenderer && scene != null
            ? new SceneRenderer(this, scene)
            : null;
        Drawable = renderer is null ? scene : renderer;
        Invalidate();
    }
}
