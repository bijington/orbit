namespace Orbit.Engine;

/// <summary>Outcome of the most recent draw in a GameSceneView.</summary>
public enum LightingStatus
{
    /// <summary>No lighting pass requested or no draw yet.</summary>
    Inactive,
    /// <summary>The world was composited with lighting.</summary>
    Active,
    /// <summary>The canvas or surface size is unsupported. The world was drawn unlit.</summary>
    Unavailable
}
