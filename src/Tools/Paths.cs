// ReSharper disable InconsistentNaming
using System;

namespace Maple2.Tools;

public static class Paths {
    public static readonly string SOLUTION_DIR = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));

    public static readonly string NAVMESH_DIR = Path.Combine(SOLUTION_DIR, "navmeshes");
    public static readonly string NAVMESH_HASH_DIR = Path.Combine(SOLUTION_DIR, "navmeshes", "hashes");
}
