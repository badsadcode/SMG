using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>The ground as plain numbers: heights and rocks. The battle runs on this, with no scene needed.</summary>
public sealed class Terrain
{
    public const float Half = 180f, Playable = 150f, Cell = 1f;
    public const int Size = (int)(Half * 2 / Cell) + 1;
    public readonly float[] Heights = new float[Size * Size];
    public readonly record struct Rock(Vector3 Pos, float Radius, float Turn);
    public readonly List<Rock> Rocks = new();
    /// <summary>How much of the ground here is freshly thrown up, 0..1.</summary>
    public readonly float[] Dug = new float[Size * Size];
    /// <summary>What must keep its footing: craters stop short of it.</summary>
    public readonly List<(Vector3 Pos, float Radius)> Solid = new();
    /// <summary>Craters nobody has drawn yet.</summary>
    public readonly List<(Vector3 At, float Reach)> Fresh = new();
    readonly float[] first;
    const float Deepest = 4.5f;

    public Terrain(int seed)
    {
        var broad = new FastNoiseLite { Seed = seed, Frequency = 0.011f, FractalOctaves = 3 };
        var fine = new FastNoiseLite { Seed = seed + 1, Frequency = 0.06f, FractalOctaves = 2 };
        for (int j = 0; j < Size; j++)
            for (int i = 0; i < Size; i++)
            {
                float x = i * Cell - Half, z = j * Cell - Half;
                float edge = Mathf.SmoothStep(125f, Half, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
                Heights[j * Size + i] = Shape(x, z, broad) + broad.GetNoise2D(x, z) * 5f + fine.GetNoise2D(x, z) * 0.6f + edge * (16f + 14f * broad.GetNoise2D(x * 2f, z * 2f));
            }
        var r = new Random(seed);
        for (int n = 0; n < 70; n++)
        {
            float x = (r.NextSingle() * 2 - 1) * 140f, z = (r.NextSingle() * 2 - 1) * 72f;
            float size = 1.2f + MathF.Pow(r.NextSingle(), 2) * 3.8f;
            Rocks.Add(new Rock(new Vector3(x, Height(x, z), z), size, r.NextSingle() * Mathf.Tau)); Solid.Add((Rocks[^1].Pos, size + 0.8f));
        }
        first = (float[])Heights.Clone();
    }

    /// <summary>The plan of the battlefield: a dry riverbed across the middle, a broken ridge on either side of it, and flat-topped hills to hold.</summary>
    static float Shape(float x, float z, FastNoiseLite noise)
    {
        float bend = MathF.Sin(x * 0.031f) * 15f + noise.GetNoise2D(x * 1.5f, 400) * 14f, fromRiver = MathF.Abs(z - bend), width = 9f + noise.GetNoise2D(x * 2f, 800) * 5f;
        float river = -5f * Mathf.SmoothStep(width + 9f, width * 0.45f, fromRiver), high = 0;
        foreach (var (line, gaps) in Ridges)
        {
            float off = MathF.Abs(z - line - noise.GetNoise2D(x * 1.3f, line * 9f) * 16f), open = 1;
            foreach (float gap in gaps) open = MathF.Min(open, Mathf.SmoothStep(9f, 25f, MathF.Abs(x - gap)));
            float crest = 9.5f + noise.GetNoise2D(x * 4f, line) * 5f; high = MathF.Max(high, crest * open * Mathf.SmoothStep(17f, 1.5f, off));
        }
        foreach (var (px, pz, radius, top) in Plateaus)
        {
            float d = new Vector2(x - px, z - pz).Length() + noise.GetNoise2D(x * 3f, z * 3f) * 9f; high = MathF.Max(high, top * Mathf.SmoothStep(radius + 8f, radius, d));
        }
        return river + high;
    }

    /// <summary>Each ridge runs from west to east; the gaps are the ways through.</summary>
    static readonly (float Line, float[] Gaps)[] Ridges = { (44f, new[] { -78f, 6f, 92f }), (-46f, new[] { -112f, -34f, 48f }) };
    static readonly (float X, float Z, float Radius, float Top)[] Plateaus = { (-48f, 20f, 13f, 6.5f), (62f, 12f, 15f, 7f), (8f, -30f, 11f, 6f), (-118f, -12f, 14f, 8f) };

    public float Height(float x, float z)
    {
        float fx = Math.Clamp((x + Half) / Cell, 0, Size - 1.001f), fz = Math.Clamp((z + Half) / Cell, 0, Size - 1.001f);
        int i = (int)fx, j = (int)fz;
        fx -= i; fz -= j;
        float a = Heights[j * Size + i], b = Heights[j * Size + i + 1], c = Heights[(j + 1) * Size + i], d = Heights[(j + 1) * Size + i + 1];
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
    }

    /// <summary>A bowl with a raised rim. Craters add up, but never below bedrock.</summary>
    public void Dig(Vector3 at, float radius, float depth)
    {
        float reach = radius * 1.7f;
        int i0 = Math.Max(1, (int)((at.X - reach + Half) / Cell)), i1 = Math.Min(Size - 2, (int)((at.X + reach + Half) / Cell) + 1), j0 = Math.Max(1, (int)((at.Z - reach + Half) / Cell)), j1 = Math.Min(Size - 2, (int)((at.Z + reach + Half) / Cell) + 1);
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float x = i * Cell - Half, z = j * Cell - Half, d = new Vector2(x - at.X, z - at.Z).Length() / radius; if (d > 1.7f) continue;
                float bowl = d < 1 ? -(1 - d * d) : 0, rim = MathF.Exp(-(d - 1.12f) * (d - 1.12f) * 14f) * 0.28f, hold = 1;
                foreach (var s in Solid) hold = MathF.Min(hold, Mathf.SmoothStep(s.Radius, s.Radius + 2f, new Vector2(x - s.Pos.X, z - s.Pos.Z).Length()));
                int k = j * Size + i; Heights[k] = Math.Clamp(Heights[k] + (bowl + rim) * depth * hold, first[k] - Deepest, first[k] + 1.2f);
                Dug[k] = MathF.Min(1, Dug[k] + Mathf.SmoothStep(1.7f, 0.7f, d) * hold);
            }
        Fresh.Add((at, reach));
    }

    public Vector3 Snap(Vector3 p) => new(p.X, Height(p.X, p.Z), p.Z);

    /// <summary>Distance along the ray to the ground or a rock, or max.</summary>
    public float Cast(Vector3 from, Vector3 dir, float max)
    {
        float hit = RockHit(from, dir, max);
        for (float t = 0.5f, last = 0; t < hit; last = t, t += 1f)
        {
            Vector3 p = from + dir * t;
            if (p.Y > Height(p.X, p.Z)) continue;
            for (int k = 0; k < 8; k++)
            {
                float mid = (last + t) / 2; p = from + dir * mid;
                if (p.Y > Height(p.X, p.Z)) last = mid; else t = mid;
            }
            return t;
        }
        return hit;
    }

    /// <summary>Is there clear air between two points? Coarse, because the whole army asks.</summary>
    public bool Clear(Vector3 a, Vector3 b)
    {
        Vector3 to = b - a; float d = to.Length(); if (d < 0.1f) return true;
        for (float t = 2.5f; t < d - 1.5f; t += 2.5f) { Vector3 p = a + to * (t / d); if (p.Y < Height(p.X, p.Z)) return false; }
        return RockHit(a, to / d, d) >= d;
    }

    public float RockHit(Vector3 from, Vector3 dir, float max)
    {
        foreach (var k in Rocks) max = MathF.Min(max, Sphere(from, dir, k.Pos, k.Radius * 0.85f, max));
        return max;
    }

    public static float Sphere(Vector3 from, Vector3 dir, Vector3 centre, float radius, float max)
    {
        Vector3 to = centre - from;
        float along = to.Dot(dir), off = to.LengthSquared() - along * along, r2 = radius * radius;
        if (along < 0 || off > r2) return max;
        float t = along - MathF.Sqrt(r2 - off);
        return t > 0 && t < max ? t : max;
    }
}
