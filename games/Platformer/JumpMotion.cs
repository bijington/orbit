namespace Platformer;

internal sealed class JumpMotion
{
    private bool wasPressed;
    private float velocity;

    // Height above the flat floor as a fraction of the viewport height.
    public float Height { get; private set; }
    public bool IsAirborne => Height > 0;

    public void Update(bool pressed)
    {
        if (pressed && !wasPressed && !IsAirborne)
        {
            velocity = 0.04f;
        }

        wasPressed = pressed;
        Height = Math.Max(0, Height + velocity);
        velocity = IsAirborne ? velocity - 0.004f : 0;
    }
}
