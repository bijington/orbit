namespace Platformer;

internal sealed class JumpMotion
{
    private bool wasPressed;
    private float velocity;

    // Height above the flat floor as a fraction of the viewport height.
    public float Height { get; private set; }
    public bool IsAirborne => Height > 0;

    private double steps;
    private bool queued;

    public void Update(bool pressed, double elapsed = 1000d / 60)
    {
        if (pressed && !wasPressed && !IsAirborne)
        {
            queued = true;
        }

        wasPressed = pressed;
        steps += Math.Clamp(elapsed, 0, 250) * 60 / 1000;
        while (steps >= 1)
        {
            steps--;
            if (queued) velocity = 0.04f;
            queued = false;
            Height = Math.Max(0, Height + velocity);
            velocity = IsAirborne ? velocity - 0.004f : 0;
        }
    }
}
