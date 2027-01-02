using System;
using System.Collections.Generic;
using NUnit.Framework;
using Orbit.Engine.Tests.Mocks;

namespace Orbit.Engine.Tests;

public class FramePacingTests
{
    [TestCase(60, 120, 60)]
    [TestCase(120, 120, 120)]
    [TestCase(120, 60, 60)]
    [TestCase(90, 60, 60)]
    [TestCase(120, 0, 120)]
    [TestCase(60, 30, 30)]
    public void RefreshRateDoesNotChangeSimulationTime(int refresh, int target, int expected)
    {
        var pacer = new FramePacer(target);
        int count = 0;
        double total = 0;
        for (int i = 0; i <= refresh * 10; i++)
        {
            if (pacer.TryAdvance(200000 + i * 1000d / refresh, out double elapsed))
            {
                total += elapsed;
                count++;
            }
        }

        Assert.That(count, Is.EqualTo(expected * 10 + 1));
        Assert.That(total, Is.EqualTo(10000).Within(0.001));
    }

    [Test]
    public void DropsDuplicatesAndMissedFramesWithoutBursting()
    {
        var pacer = new FramePacer(60);
        Assert.That(pacer.TryAdvance(0, out var first), Is.True);
        Assert.That(first, Is.Zero);
        Assert.That(pacer.TryAdvance(0, out _), Is.False);
        Assert.That(pacer.TryAdvance(16.5, out _), Is.True);
        Assert.That(pacer.TryAdvance(5000, out double elapsed), Is.True);
        Assert.That(elapsed, Is.EqualTo(100));
        Assert.That(pacer.TryAdvance(5001, out _), Is.False);
        Assert.That(pacer.TryAdvance(5016.7, out _), Is.True);
    }

    private sealed class Subscription(Action<double> callback) : IDisposable
    {
        public bool Stopped { get; private set; }
        public void Fire(double timestamp) => callback(timestamp);
        public void Dispose() => Stopped = true;
    }

    private sealed class Probe : GameScene
    {
        public List<double> Updates { get; } = new();
        public override void Update(double millisecondsSinceLastUpdate) => Updates.Add(millisecondsSinceLastUpdate);
    }

    [Test]
    public void ReplacementOnDetachedViewWaitsForReload()
    {
        var clocks = new List<Subscription>();
        using var manager = new GameSceneManager((_, tick) =>
        {
            var clock = new Subscription(tick);
            clocks.Add(clock);
            return clock;
        }, MockServiceScopeFactory.ThatProvides(() => MockServiceScope.WithServiceProvider(
            MockServiceProvider.ThatProvides((typeof(Probe), () => new Probe())))));
        var view = new GameSceneView();
        manager.LoadScene<Probe>(view);
        manager.Start();
        manager.OnUnloaded(view, EventArgs.Empty);
        manager.LoadScene<Probe>(view);
        manager.Start();
        Assert.That(clocks.Count, Is.EqualTo(1));
        Assert.That(clocks[0].Stopped, Is.True);
        manager.OnLoaded(view, EventArgs.Empty);
        Assert.That(clocks.Count, Is.EqualTo(2));
        Assert.That(clocks[1].Stopped, Is.False);
    }

    [Test]
    public void RestartAndReplacementIgnoreQueuedCallbacks()
    {
        var subscriptions = new List<Subscription>();
        var scene = new Probe();
        using var manager = new GameSceneManager((rate, tick) =>
        {
            var subscription = new Subscription(tick);
            subscriptions.Add(subscription);
            return subscription;
        }, MockServiceScopeFactory.ThatProvides(() => MockServiceScope.WithServiceProvider(
            MockServiceProvider.ThatProvides((typeof(Probe), () => scene)))));
        var view = new GameSceneView();
        manager.LoadScene<Probe>(view);
        manager.Start();
        manager.Start();
        Assert.That(subscriptions.Count, Is.EqualTo(1));
        subscriptions[0].Fire(0);
        subscriptions[0].Fire(17);
        manager.Pause();
        Assert.That(subscriptions[0].Stopped, Is.True);
        manager.Start();
        subscriptions[0].Fire(900);
        subscriptions[1].Fire(1000);
        manager.FrameRate = 120;
        Assert.That(subscriptions[1].Stopped, Is.True);
        subscriptions[2].Fire(2000);
        subscriptions[2].Fire(2008.3);
        manager.LoadScene<Probe>(view);
        Assert.That(subscriptions[2].Stopped, Is.True);
        subscriptions[2].Fire(3000);
        Assert.That(scene.Updates, Is.EqualTo(new[] { 0, 17, 0, 0, 8.3 }).Within(0.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.FrameRate = double.NaN);
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.FrameRate = -1);
    }
}
