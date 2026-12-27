using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Made by tools/rocks.py. Where each rock blocks the way, as circles: x, z, radius, height.</summary>
public static class RockShapes
{
    public static readonly Dictionary<string, Vector4[]> All = new()
    {
        ["boulder_a"] = new Vector4[] { new(0.02f, 0.00f, 1.16f, 1.95f) },
        ["boulder_b"] = new Vector4[] { new(-0.01f, -0.07f, 0.96f, 2.14f) },
        ["boulder_c"] = new Vector4[] { new(0.28f, 0.00f, 1.36f, 2.36f), new(-1.52f, -0.20f, 0.56f, 2.26f) },
        ["group"] = new Vector4[] { new(-0.22f, -0.30f, 0.96f, 2.18f), new(-1.22f, 0.70f, 0.76f, 1.84f), new(1.18f, -0.70f, 0.76f, 1.80f), new(-2.22f, 0.10f, 0.26f, 0.47f), new(-1.02f, -1.70f, 0.26f, 0.61f), new(-0.22f, 1.30f, 0.26f, 1.39f) },
        ["jagged"] = new Vector4[] { new(-0.30f, -1.10f, 0.96f, 4.25f), new(-0.90f, 0.90f, 0.76f, 4.49f), new(-2.50f, -0.10f, 0.56f, 2.29f), new(-2.10f, 0.90f, 0.56f, 3.14f), new(0.30f, 0.50f, 0.56f, 3.70f), new(1.50f, 1.30f, 0.56f, 2.93f), new(1.70f, 0.30f, 0.56f, 1.85f), new(-1.50f, -0.10f, 0.36f, 3.30f), new(0.10f, 1.50f, 0.36f, 4.44f), new(2.30f, -1.10f, 0.36f, 0.80f), new(2.50f, -0.30f, 0.36f, 0.93f) },
        ["spire"] = new Vector4[] { new(-2.30f, 0.34f, 0.76f, 2.90f), new(0.70f, -2.06f, 0.76f, 5.49f), new(1.90f, -1.86f, 0.76f, 3.25f), new(-1.90f, -0.86f, 0.56f, 5.98f), new(-1.30f, -2.26f, 0.56f, 2.06f), new(-1.30f, 1.54f, 0.56f, 5.71f), new(-0.10f, 2.34f, 0.56f, 3.84f), new(0.90f, 1.94f, 0.56f, 6.58f), new(1.90f, 1.14f, 0.56f, 4.84f), new(2.10f, 2.14f, 0.56f, 2.09f), new(-0.90f, -1.26f, 0.36f, 7.33f), new(-0.70f, 0.14f, 0.36f, 14.89f) },
        ["spire_b"] = new Vector4[] { new(-1.30f, 0.30f, 0.56f, 2.44f), new(-0.30f, -1.50f, 0.56f, 2.23f), new(1.50f, -0.70f, 0.56f, 3.16f), new(-1.50f, -1.30f, 0.36f, 1.24f), new(-0.90f, -0.70f, 0.36f, 3.28f), new(-0.70f, 1.50f, 0.36f, 0.99f), new(0.10f, -0.30f, 0.36f, 7.91f), new(0.10f, 1.30f, 0.36f, 2.17f), new(0.70f, -1.30f, 0.36f, 1.80f), new(0.90f, 0.10f, 0.36f, 6.16f), new(1.30f, 1.10f, 0.36f, 1.92f), new(-0.30f, 0.50f, 0.26f, 5.28f) },
        ["arch"] = new Vector4[] { new(7.55f, -0.31f, 1.94f, 10.02f), new(-8.16f, -0.31f, 1.60f, 6.80f), new(-6.82f, 1.36f, 0.60f, 6.76f), new(7.88f, 2.03f, 0.60f, 3.85f), new(8.88f, 1.70f, 0.60f, 8.35f), new(9.22f, -1.98f, 0.60f, 5.24f), new(-9.50f, 1.36f, 0.43f, 2.40f), new(-8.49f, 1.70f, 0.43f, 5.61f), new(5.88f, -1.98f, 0.43f, 9.45f), new(6.88f, 2.03f, 0.43f, 2.91f) },
        ["arch_b"] = new Vector4[] { new(6.33f, 0.15f, 1.92f, 7.86f), new(-7.22f, -0.42f, 1.07f, 5.71f), new(-7.78f, 0.99f, 0.51f, 2.88f), new(4.63f, -1.55f, 0.51f, 6.18f), new(-6.94f, 1.28f, 0.37f, 4.78f), new(7.74f, -1.83f, 0.37f, 3.10f) },
        ["hoodoo"] = new Vector4[] { new(-0.15f, -0.60f, 0.76f, 7.97f), new(-0.35f, 0.80f, 0.56f, 3.36f) },
        ["outcrop"] = new Vector4[] { new(-0.41f, 1.70f, 1.16f, 2.37f), new(-2.81f, -1.30f, 0.96f, 2.23f), new(-2.21f, 0.10f, 0.96f, 2.44f), new(-0.41f, -1.90f, 0.96f, 3.92f), new(0.99f, -1.90f, 0.96f, 4.30f), new(1.39f, 1.70f, 0.96f, 3.01f), new(3.39f, -0.70f, 0.96f, 4.36f), new(-0.01f, -0.30f, 0.76f, 3.13f), new(1.79f, -0.70f, 0.76f, 4.48f), new(2.59f, 0.50f, 0.76f, 3.32f), new(-3.81f, 1.10f, 0.56f, 0.68f), new(0.99f, 0.30f, 0.56f, 3.22f) },
        ["columns"] = new Vector4[] { new(-0.10f, -0.13f, 2.76f, 5.50f), new(-3.30f, 0.07f, 0.56f, 4.72f), new(2.70f, 1.47f, 0.56f, 3.40f), new(2.90f, -1.13f, 0.36f, 3.18f), new(3.10f, -0.13f, 0.36f, 3.33f), new(-3.50f, 1.07f, 0.26f, 4.44f), new(-3.10f, -1.13f, 0.26f, 4.28f), new(-2.90f, 1.47f, 0.26f, 4.75f), new(2.10f, -2.53f, 0.26f, 2.89f), new(2.50f, -1.93f, 0.26f, 2.97f), new(3.30f, 0.67f, 0.26f, 3.18f) },
        ["standing"] = new Vector4[] { new(-0.10f, -0.13f, 0.36f, 4.46f) },
    };
}
