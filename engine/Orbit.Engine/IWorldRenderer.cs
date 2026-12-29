namespace Orbit.Engine;

/// <summary>Draws a scene before lighting. Owned and disposed by the view's backing surface.</summary>
public interface IWorldRenderer : IDisposable
{
    /// <summary>
    /// Replace the entire tightly packed premultiplied frame using the dimensions and
    /// channel order supplied to the factory. Do not retain the span after returning.
    /// </summary>
    void Draw(IDrawable scene, Span<byte> pixels);
}
