using System.Numerics;
using Maple2.Model.Enum;

namespace Maple2.Model.Metadata;

/// <summary>
/// A fluid cube (water, seawater, lava, ...). Fishing spots are the surface
/// cubes of a fluid column.
/// </summary>
public record Ms2Fluid(
    Vector3 Position,
    LiquidType LiquidType)
: MapBlock;
