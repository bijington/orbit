using NUnit.Framework;

namespace Platformer.Tests;

public class JumpMotionTests
{
    [TestCase(30)]
    [TestCase(120)]
    public void JumpHeightDependsOnElapsedTime(int rate)
    {
        var motion = new JumpMotion();
        var reference = new JumpMotion();
        for (int i = 0; i < rate / 5; i++) motion.Update(true, 1000d / rate);
        for (int i = 0; i < 12; i++) reference.Update(true);
        Assert.That(motion.Height, Is.EqualTo(reference.Height));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void LandsAndCanJumpAgain(bool hold)
    {
        var motion = new JumpMotion();
        for (int jump = 0; jump < 3; jump++)
        {
            motion.Update(true);
            Assert.That(motion.IsAirborne, Is.True);
            for (int i = 0; i < 30; i++)
            {
                motion.Update(hold);
            }

            Assert.That(motion.Height, Is.Zero);
            Assert.That(motion.IsAirborne, Is.False);
            motion.Update(false);
        }
    }

    [Test]
    public void PressingAgainDuringDescentDoesNotRestartJump()
    {
        var motion = new JumpMotion();
        motion.Update(true);
        for (int i = 0; i < 12; i++)
        {
            motion.Update(false);
        }

        var height = motion.Height;
        Assert.That(height, Is.Positive);
        motion.Update(true);
        Assert.That(motion.Height, Is.LessThan(height));
    }
}
