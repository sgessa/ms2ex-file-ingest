using System.Numerics;

namespace Maple2.Model.Metadata;

/// <summary>
/// A grid-aligned collision box (`GeneratePhysX` cubes and whiteboxes). Only
/// ground boxes make the water above them shallow.
/// </summary>
public record Ms2Collision(
    Vector3 Position,
    Vector3 Min,
    Vector3 Max,
    bool IsGround)
: MapBlock;
