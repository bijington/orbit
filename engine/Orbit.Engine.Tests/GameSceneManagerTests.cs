using FluentAssertions;
using NUnit.Framework;
using Orbit.Engine.Tests.Mocks;

namespace Orbit.Engine.Tests;

public class Tests
{
    [TestCase(false)]
    [TestCase(true)]
    public void LoadSceneUsesRegisteredRendererUnlessViewOverridesIt(bool custom)
    {
        System.Func<LightingSurfaceInfo, IWorldRenderer> registered = _ => throw new System.NotSupportedException();
        System.Func<LightingSurfaceInfo, IWorldRenderer> local = _ => throw new System.InvalidOperationException();
        var view = new GameSceneView();
        if (custom) view.WorldRendererFactory = local;

        using var manager = new GameSceneManager(new MockDispatcher(),
            MockServiceScopeFactory.ThatProvides(() => MockServiceScope.WithServiceProvider(
                MockServiceProvider.ThatProvides(
                    (typeof(MockGameScene), () => new MockGameScene()),
                    (registered.GetType(), () => registered)))));

        manager.LoadScene<MockGameScene>(view);
        Assert.That(view.WorldRendererFactory, Is.SameAs(custom ? local : registered));
        Assert.That(view.Drawable, Is.TypeOf<SceneRenderer>());
    }

    [Test]
    public void InitialStateShouldBeEmpty()
    {
        GameSceneManager manager = new(new MockDispatcher(),
            MockServiceScopeFactory.ThatProvides(() => throw new System.InvalidOperationException()));

        manager.State.Should().Be(GameState.Empty);
    }

    [Test]
    public void LoadSceneShouldChangeStateToLoaded()
    {
        var sceneInstance = new MockGameScene();
        GameSceneManager manager = new(
            new MockDispatcher(),
            MockServiceScopeFactory.ThatProvides(
                () => MockServiceScope.WithServiceProvider(
                    MockServiceProvider.ThatProvides(
                        (typeof(MockGameScene), () => sceneInstance)))));

        manager.LoadScene<MockGameScene>(new GameSceneView());

        manager.State.Should().Be(GameState.Loaded);

        manager.CurrentScene.Should().Be(sceneInstance);
    }
}