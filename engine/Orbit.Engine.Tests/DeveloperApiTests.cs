using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Hosting;
using NUnit.Framework;
using Orbit.Engine.Tests.Mocks;

namespace Orbit.Engine.Tests;

public class DeveloperApiTests
{
    private sealed class Room : GameScene, IDisposable
    {
        public int Disposals { get; private set; }
        public int Ticks { get; private set; }
        public override void Update(double elapsed) => Ticks++;
        public void Dispose() => Disposals++;
    }

    private sealed class CustomScene : IGameScene
    {
        public void Draw(ICanvas canvas, RectF bounds) { }
        public void Render(ICanvas canvas, RectF bounds) { }
        public void Update(double elapsed) { }
        public void Add(GameObject obj) { }
        public void Remove(GameObject obj) { }
    }

    [Test]
    public void InterfaceOnlyScenesLoadThroughBothOverloads()
    {
        using var services = new ServiceCollection().AddTransient<CustomScene>().BuildServiceProvider();
        using var manager = new GameSceneManager(new MockDispatcher(), services.GetRequiredService<IServiceScopeFactory>());
        IGameSceneManager api = manager;
        var view = new GameSceneView();
        api.FrameRate = 30;
        Assert.That(manager.FrameRate, Is.EqualTo(30));
        var first = api.LoadScene<CustomScene>(view);
        Assert.That(view.Drawable, Is.SameAs(first));
        view.WorldRendererFactory = SkiaBuilderExtensions.CreateSkiaRenderer();
        var second = api.LoadScene(typeof(CustomScene), view);
        Assert.That(second, Is.Not.SameAs(first));
        Assert.That(api.CurrentScene, Is.SameAs(second));
        Assert.That(view.Scene, Is.SameAs(second));
        Assert.That(view.Drawable, Is.TypeOf<SceneRenderer>());
    }

    [Test]
    public void FailedResolutionPreservesClockAndDisposesOnlyCandidateScope()
    {
        Room? candidate = null;
        using var services = new ServiceCollection().AddScoped<Room>()
            .AddTransient<CustomScene>(provider =>
            {
                candidate = provider.GetRequiredService<Room>();
                throw new InvalidOperationException("Cannot create scene");
            }).BuildServiceProvider();
        Action<double>? tick = null;
        using var manager = new GameSceneManager((_, callback) =>
        {
            tick = callback;
            return new System.Threading.CancellationTokenSource();
        }, services.GetRequiredService<IServiceScopeFactory>());
        var view = new GameSceneView();
        var room = manager.LoadScene<Room>(view);
        manager.Start();
        Assert.Throws<InvalidOperationException>(() => manager.LoadScene<CustomScene>(view));
        Assert.That(candidate!.Disposals, Is.EqualTo(1));
        Assert.Throws<InvalidOperationException>(() => manager.LoadScene<MockGameScene>(new GameSceneView()));
        Assert.Throws<ArgumentException>(() => manager.LoadScene(typeof(string), view));
        Assert.That(room.Disposals, Is.Zero);
        Assert.That(view.Scene, Is.SameAs(room));
        Assert.That(manager.CurrentScene, Is.SameAs(room));
        Assert.That(manager.State, Is.EqualTo(GameState.Started));
        tick!(0);
        Assert.That(room.Ticks, Is.EqualTo(1));
        var nextView = new GameSceneView();
        var next = manager.LoadScene<Room>(nextView);
        Assert.That(room.Disposals, Is.EqualTo(1));
        Assert.That(view.Scene, Is.Null);
        manager.Dispose();
        Assert.That(next.Disposals, Is.EqualTo(1));
        Assert.That(nextView.Scene, Is.Null);
        Assert.That(manager.CurrentScene, Is.Null);
        Assert.That(manager.State, Is.EqualTo(GameState.Empty));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void OverrideSurvivesReloadAndCanReturnToConfiguredDefault(bool gpu)
    {
        var builder = MauiApp.CreateBuilder(false).UseOrbitEngine().UseOrbitSkia(o => o.UseGpu = gpu);
        builder.Services.AddTransient<Room>();
        using var services = builder.Services.BuildServiceProvider();
        using var manager = new GameSceneManager(new MockDispatcher(), services.GetRequiredService<IServiceScopeFactory>());
        var view = new GameSceneView();
        view.UseMauiGraphics();
        manager.LoadScene<Room>(view);
        Assert.That(view.WorldRendererFactory, Is.Null);
        Assert.That(view.UsesDefaultRenderer, Is.False);
        view.UseDefaultRenderer();
        var factory = view.WorldRendererFactory;
        using var renderer = factory!(new LightingSurfaceInfo(4, 4, LightingPixelFormat.Rgba8888));
        Assert.That(renderer is IFrameRenderer, Is.EqualTo(gpu));
        view.WorldRendererFactory = null;
        manager.LoadScene<Room>(view);
        Assert.That(view.WorldRendererFactory, Is.Null);
        view.UseDefaultRenderer();
        Assert.That(view.WorldRendererFactory, Is.SameAs(factory));
        Assert.That(view.UsesDefaultRenderer, Is.True);
    }

    [Test]
    public void WorldSizeWorksUnlitAndTakesPrecedenceOverLegacySize()
    {
        var room = new Room();
        var view = new GameSceneView { Scene = room };
        ((IView)view).Arrange(new Rect(0, 0, 400, 400));
        Assert.Throws<ArgumentOutOfRangeException>(() => room.LogicalSize = new SizeF(0.5f, 100));
        room.LogicalSize = new SizeF(200, 100);
        Assert.That(view.Drawable, Is.TypeOf<SceneRenderer>());
        Assert.That(view.TryGetWorldPoint(new PointF(200, 20), out _), Is.False);
        room.Lighting = new SceneLighting { LogicalSize = new SizeF(100, 100) };
        Assert.That(view.TryGetWorldPoint(new PointF(200, 200), out var center), Is.True);
        Assert.That(center, Is.EqualTo(new PointF(100, 50)));
        room.LogicalSize = null;
        Assert.That(view.TryGetWorldPoint(new PointF(200, 20), out _), Is.True);
        room.Lighting = null;
        Assert.That(view.Drawable, Is.SameAs(room));
    }
}
