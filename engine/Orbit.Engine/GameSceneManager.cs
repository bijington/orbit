#nullable enable
namespace Orbit.Engine;

/// <summary>
/// Implementation of the <see cref="IGameSceneManager"/> interface, enabling support for the management of the life of a <see cref="GameScene"/>.
/// </summary>
public class GameSceneManager : IGameSceneManager, IDisposable
{
    /// <summary>
    /// Creates a new instance of <see cref="GameSceneManager"/>.
    /// </summary>
    /// <param name="dispatcher">The <see cref="IDispatcher"/> implementation, responsible for managing the game engine looping mechanism.</param>
    /// <param name="serviceScopeFactory">The <see cref="IServiceScopeFactory"/> implementation, responsible for enabling the ability to manage scoped service lifetimes.</param>
    public GameSceneManager(
        IDispatcher dispatcher,
        IServiceScopeFactory serviceScopeFactory)
    {
        createClock = (rate, tick) => new DisplayClock(dispatcher, rate, tick);
        this.serviceScopeFactory = serviceScopeFactory;
    }

    internal GameSceneManager(Func<double, Action<double>, IDisposable> clockFactory,
        IServiceScopeFactory serviceScopeFactory)
    {
        createClock = clockFactory;
        this.serviceScopeFactory = serviceScopeFactory;
    }

    private readonly Func<double, Action<double>, IDisposable> createClock;
    private IDisposable? clock;
    private int generation;
    private bool suspended;
    private readonly IServiceScopeFactory serviceScopeFactory;
    private IServiceScope? serviceScope;
    private double frameRate = 60;
    private GameState gameState;
    private GameSceneView? gameSceneView;

    /// <summary>
    /// Gets the current scene, or null when no scene is loaded.
    /// </summary>
    public IGameScene? CurrentScene { get; private set; }

    /// <summary>
    /// Target updates per second, default 60. Zero follows every display callback.
    /// </summary>
    public double FrameRate
    {
        get => frameRate;
        set
        {
            if (!double.IsFinite(value) || value < 0 || (value != 0 && !double.IsFinite(1000 / value)))
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            if (frameRate != value)
            {
                frameRate = value;
                ResetClock();
            }
        }
    }

    /// <inheritdoc />
    public GameState State
    {
        get => gameState;
        set
        {
            if (gameState == value && value == GameState.Started)
            {
                return;
            }
            gameState = value;
            ResetClock();
            StateChanged?.Invoke(this, new GameStateChangedEventArgs(value));
        }
    }

    /// <inheritdoc />
    public event EventHandler<GameStateChangedEventArgs>? StateChanged;

    /// <inheritdoc />
    public TScene LoadScene<TScene>(GameSceneView gameSceneView)
        where TScene : IGameScene =>
        (TScene)LoadScene(typeof(TScene), gameSceneView);

    /// <inheritdoc />
    public IGameScene LoadScene(Type sceneType, GameSceneView gameSceneView)
    {
        ArgumentNullException.ThrowIfNull(sceneType);
        ArgumentNullException.ThrowIfNull(gameSceneView);
        if (!typeof(IGameScene).IsAssignableFrom(sceneType))
            throw new ArgumentException("Expected a type implementing IGameScene.", nameof(sceneType));

        // Resolve every dependency before touching the running scene or its clock.
        var nextScope = serviceScopeFactory.CreateScope();
        IGameScene next;
        Func<LightingSurfaceInfo, IWorldRenderer>? factory;
        try
        {
            var provider = nextScope.ServiceProvider;
            next = (IGameScene)provider.GetRequiredService(sceneType);
            factory = provider.GetService<Func<LightingSurfaceInfo, IWorldRenderer>>();
        }
        catch
        {
            nextScope.Dispose();
            throw;
        }

        var previousScope = serviceScope;
        StopClock();
        DetachView();
        if (this.gameSceneView != null && this.gameSceneView != gameSceneView)
            this.gameSceneView.AttachScene(null, null);

        serviceScope = nextScope;
        CurrentScene = next;
        if (this.gameSceneView != gameSceneView) suspended = false;
        this.gameSceneView = gameSceneView;
        gameSceneView.Loaded += OnLoaded;
        gameSceneView.Unloaded += OnUnloaded;
        gameSceneView.AttachScene(next, factory);
        try
        {
            State = GameState.Loaded;
        }
        finally
        {
            previousScope?.Dispose();
        }
        return next;
    }

    /// <inheritdoc />
    public void Complete()
    {
        State = GameState.Completed;
    }

    /// <inheritdoc />
    public void GameOver()
    {
        State = GameState.GameOver;
    }

    /// <inheritdoc />
    public void Pause()
    {
        State = GameState.Paused;
    }

    /// <inheritdoc />
    public void Start()
    {
        State = GameState.Started;
    }

    /// <inheritdoc />
    public void Stop()
    {
        State = GameState.Loaded;
    }

    internal void OnLoaded(object? sender, EventArgs e)
    {
        if (suspended)
        {
            suspended = false;
            ResetClock();
        }
    }

    internal void OnUnloaded(object? sender, EventArgs e)
    {
        suspended = true;
        StopClock();
    }

    private void DetachView()
    {
        if (gameSceneView != null)
        {
            gameSceneView.Loaded -= OnLoaded;
            gameSceneView.Unloaded -= OnUnloaded;
        }
    }

    private void StopClock()
    {
        generation++;
        clock?.Dispose();
        clock = null;
    }

    private void ResetClock()
    {
        StopClock();
        if (gameState != GameState.Started || suspended || CurrentScene == null)
        {
            return;
        }

        var pacer = new FramePacer(frameRate);
        int active = generation;
        clock = createClock(frameRate, timestamp =>
        {
            if (active == generation && pacer.TryAdvance(timestamp, out double elapsed))
            {
                CurrentScene.Update(elapsed);
                if (active == generation)
                {
                    gameSceneView?.Invalidate();
                }
            }
        });
    }

    /// <summary>Releases the display subscription and the current scene scope.</summary>
    public void Dispose()
    {
        StopClock();
        DetachView();
        gameSceneView?.AttachScene(null, null);
        gameSceneView = null;
        CurrentScene = null;
        gameState = GameState.Empty;
        var previousScope = serviceScope;
        serviceScope = null;
        previousScope?.Dispose();
    }
}
