using NUnit.Framework;

namespace Orbit.Engine.Tests;

public class SceneOwnershipTests
{
    private sealed class Scene : GameScene { }
    private sealed class Node : GameObject
    {
        public GameScene? AddedTo, RemovedFrom;
        public int Removals;
        public override void OnAdded() => AddedTo = CurrentScene;
        public override void OnRemoved() { RemovedFrom = CurrentScene; Removals++; }
    }

    [Test]
    public void RootAndChildObserveTheirOwnerDuringCallbacks()
    {
        var first = new Scene();
        var second = new Scene();
        var root = new Node();
        var child = new Node();
        first.Add(root);
        root.Add(child);
        Assert.That(root.AddedTo, Is.SameAs(first));
        Assert.That(child.AddedTo, Is.SameAs(first));
        first.Remove(root);
        Assert.That(root.RemovedFrom, Is.SameAs(first));
        Assert.That(root.CurrentScene, Is.Null);
        Assert.That(child.CurrentScene, Is.Null);
        second.Add(root);
        first.Remove(root);
        Assert.That(root.Removals, Is.EqualTo(1));
        Assert.That(child.CurrentScene, Is.SameAs(second));
        root.Remove(child);
        Assert.That(child.RemovedFrom, Is.SameAs(second));
        Assert.That(child.CurrentScene, Is.Null);
    }
}
