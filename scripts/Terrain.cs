using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>A round thing in the way. Rocks, ruins and barriers are all made of these. Top is a height in the world. A Low one can be shot over by whoever stands behind it.</summary>
/// Owner: what somebody built and bugs can chew. A Field stops only bugs.
public sealed record Stone(Vector3 Pos, float Radius, float Top, bool Low = false, Site? Owner = null, bool Field = false, int Slab = -1);

/// <summary>The ground as plain numbers: heights, rocks and ruins. The battle runs on this, with no scene needed.</summary>
public sealed class Terrain
{
    public const float Half = 180f, Playable = 150f, Cell = 1f;
    public const int Size = (int)(Half * 2 / Cell) + 1;
    public readonly float[] Heights = new float[Size * Size];
    /// <summary>A model from BadRocks and where it stands.</summary>
    public readonly record struct Rock(string Model, Vector3 Pos, float Turn, float Scale);
    public readonly List<Rock> Rocks = new();
    /// <summary>How much of the ground here is freshly thrown up, 0..1.</summary>
    public readonly float[] Dug = new float[Size * Size];
    /// <summary>What must keep its footing: craters stop short of it.</summary>
    public readonly List<(Vector3 Pos, float Radius)> Solid = new();
    /// <summary>Craters nobody has drawn yet.</summary>
    public readonly List<(Vector3 At, float Reach)> Fresh = new();
    public readonly Ruins Ruins;
    /// <summary>Everything that blocks the way, and the same sorted into squares of 8 m, each stone in every square it can be touched from.</summary>
    public readonly List<Stone> Stones = new();
    /// <summary>Goes up whenever a stone comes or goes.</summary>
    public int Changes;
    const float Square = 8f, Reach = 2.6f; const int Squares = (int)(Half * 2 / Square) + 1; readonly List<Stone>[] near = new List<Stone>[Squares * Squares];
    /// <summary>How high something here blocks the view.</summary>
    readonly float[] wall = new float[Size * Size];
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
        for (int i = 0; i < near.Length; i++) near[i] = new List<Stone>();
        Array.Fill(wall, -999f); first = (float[])Heights.Clone();
        Ruins = new Ruins(this, seed + 5); for (int i = 0; i < Ruins.Slabs.Count; i++) Block(Ruins.Slabs[i], i); Ruins.Collapse = new Collapse(this, Ruins.Slabs);
        foreach (var (model, x, z, turn, scale) in Landmarks) Place(model, x, z, turn, scale);
        var r = new Random(seed); string[] loose = { "boulder_a", "boulder_b", "boulder_c", "boulder_a", "boulder_b", "group", "jagged", "standing", "outcrop", "columns", "spire_b", "hoodoo" };
        for (int n = 0, tries = 0; n < 75 && tries < 2000; tries++)
        {
            float x = (r.NextSingle() * 2 - 1) * 142f, z = (r.NextSingle() * 2 - 1) * 76f; string model = loose[r.Next(loose.Length)]; float scale = 0.7f + r.NextSingle() * 0.7f;
            if (Crowded(new Vector3(x, 0, z), 9f)) continue;
            Place(model, x, z, r.NextSingle() * Mathf.Tau, scale); n++;
        }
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

    /// <summary>The big rocks have fixed places: arches over two of the passes, spires on the ridges.</summary>
    static readonly (string Model, float X, float Z, float Turn, float Scale)[] Landmarks =
    {
        ("arch", -78, 44, 0.1f, 1.15f), ("arch_b", -34, -47, -0.15f, 1.1f), ("spire", -52, 47, 1, 1.1f), ("spire", 66, 43, 4, 1.25f), ("spire_b", 118, 47, 2, 1.3f), ("spire", 12, -52, 2.5f, 1f), ("spire_b", 76, -47, 0, 1.2f), ("spire", -82, -48, 5, 1.2f),
        ("columns", -8, 47, 0.4f, 1.2f), ("columns", 84, 2, 1.9f, 1.3f), ("outcrop", -104, 30, 0.7f, 1.4f), ("hoodoo", 24, -4, 1, 1.1f), ("hoodoo", 28, -8, 3, 0.8f), ("jagged", -66, -20, 0.5f, 1.3f),
    };

    void Place(string model, float x, float z, float turn, float scale)
    {
        Vector3 at = Snap(new Vector3(x, 0, z)); Rocks.Add(new Rock(model, at, turn, scale)); var b = new Basis(Vector3.Up, turn);
        foreach (var c in RockShapes.All[model]) { Vector3 p = at + b * new Vector3(c.X, 0, c.Y) * scale; Add(new Stone(Snap(p), c.Z * scale, at.Y + c.W * scale)); Solid.Add((p, c.Z * scale + 0.8f)); }
    }

    /// <summary>A slab blocks the way where any of it is between knee and head.</summary>
    void Block(Slab s, int number)
    {
        if (s.Lit) return;
        Vector3 h = s.Size / 2; float tall = MathF.Abs(s.Turn.X.Y) * h.X + MathF.Abs(s.Turn.Y.Y) * h.Y + MathF.Abs(s.Turn.Z.Y) * h.Z; Solid.Add((s.At, MathF.Max(h.X, h.Z) + 0.8f));
        // circles along its longest side that lies flat
        Vector3 Lie(Vector3 v) => new(v.X, 0, v.Z); Vector3 x = Lie(s.Turn.X * h.X), y = Lie(s.Turn.Y * h.Y), z = Lie(s.Turn.Z * h.Z), along = x.Length() > z.Length() ? x : z, across = x.Length() > z.Length() ? z : x; if (y.Length() > along.Length()) (across, along) = (along, y);
        float wide = MathF.Max(0.3f, across.Length()), run = MathF.Max(0, along.Length() - wide); int n = (int)MathF.Ceiling(run / wide) + 1;
        for (int i = 0; i < n; i++)
        {
            Vector3 p = s.At + (along.Length() > 0.01f ? along.Normalized() : Vector3.Zero) * (n == 1 ? 0 : Mathf.Lerp(-run, run, i / (n - 1f))); float floor = Height(p.X, p.Z);
            if (s.At.Y - tall < floor + 1.7f && s.At.Y + tall > floor + 0.55f) Add(new Stone(Snap(p), wide * 1.05f, s.At.Y + tall, Slab: number));
        }
    }

    public void Add(Stone s)
    {
        Changes++; Stones.Add(s); foreach (var list in Around(s)) list.Add(s);
        if (s.Low) return;
        for (int j = (int)MathF.Ceiling(s.Pos.Z - s.Radius + Half); j <= s.Pos.Z + s.Radius + Half; j++) for (int i = (int)MathF.Ceiling(s.Pos.X - s.Radius + Half); i <= s.Pos.X + s.Radius + Half; i++)
            if (i >= 0 && j >= 0 && i < Size && j < Size && new Vector2(i - Half - s.Pos.X, j - Half - s.Pos.Z).Length() <= s.Radius) wall[j * Size + i] = MathF.Max(wall[j * Size + i], s.Top);
    }
    /// <summary>For things that were built and got destroyed. Only Low ones: the view past the others is worked out once.</summary>
    public void Remove(Stone s) { Changes++; Stones.Remove(s); foreach (var list in Around(s)) list.Remove(s); }
    /// <summary>A slab of the ruins is gone: the way and the view are free, and craters may open where it stood.</summary>
    public void Raze(int slab)
    {
        var s = Ruins.Slabs[slab]; Solid.RemoveAll(q => q.Pos == s.At); var gone = Stones.FindAll(k => k.Slab == slab);
        foreach (var k in gone) Remove(k);
        foreach (var k in gone) for (int j = (int)(k.Pos.Z - k.Radius + Half); j <= k.Pos.Z + k.Radius + Half + 1; j++) for (int i = (int)(k.Pos.X - k.Radius + Half); i <= k.Pos.X + k.Radius + Half + 1; i++)
        {
            if (i < 0 || j < 0 || i >= Size || j >= Size) continue;
            Vector3 p = new(i - Half, 0, j - Half); float top = -999; foreach (var o in Near(p)) if (!o.Low && new Vector2(p.X - o.Pos.X, p.Z - o.Pos.Z).Length() <= o.Radius) top = MathF.Max(top, o.Top); wall[j * Size + i] = top;
        }
    }
    IEnumerable<List<Stone>> Around(Stone s) { float d = s.Radius + Reach; for (int j = At(s.Pos.Z - d); j <= At(s.Pos.Z + d); j++) for (int i = At(s.Pos.X - d); i <= At(s.Pos.X + d); i++) yield return near[j * Squares + i]; }
    static int At(float v) => Math.Clamp((int)((v + Half) / Square), 0, Squares - 1);
    public List<Stone> Near(Vector3 p) => near[At(p.Z) * Squares + At(p.X)];

    /// <summary>Is something solid closer than this, or a place that has to stay free: the nests, the passes and our own lines?</summary>
    bool Crowded(Vector3 p, float room)
    {
        if (p.Z < -80 && MathF.Min(MathF.Abs(p.X), MathF.Abs(MathF.Abs(p.X) - 80)) < 20) return true;
        foreach (var (line, gaps) in Ridges) foreach (float gap in gaps) if (new Vector2(p.X - gap, p.Z - line).Length() < 15) return true;
        foreach (var s in Stones) if (new Vector2(p.X - s.Pos.X, p.Z - s.Pos.Z).Length() < room + s.Radius) return true;
        return false;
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
    readonly float[] trench = new float[Size * Size];
    public bool InTrench(Vector3 p) => trench[Math.Clamp((int)(p.Z + Half + 0.5f), 0, Size - 1) * Size + Math.Clamp((int)(p.X + Half + 0.5f), 0, Size - 1)] > 0.5f;

    /// <summary>One piece of trench along the local x axis, with the spoil piled up on both sides. Pieces side by side join up.</summary>
    public void Trench(Vector3 at, float yaw, float length)
    {
        const float depth = 0.95f; var back = new Basis(Vector3.Up, -yaw); float reach = length / 2 + 3;
        for (int j = Math.Max(1, (int)(at.Z - reach + Half)); j <= Math.Min(Size - 2, at.Z + reach + Half); j++) for (int i = Math.Max(1, (int)(at.X - reach + Half)); i <= Math.Min(Size - 2, at.X + reach + Half); i++)
        {
            Vector3 p = back * new Vector3(i - Half - at.X, 0, j - Half - at.Z); float along = Mathf.SmoothStep(length / 2 + 0.9f, length / 2 + 0.1f, MathF.Abs(p.X)), across = MathF.Abs(p.Z); if (along <= 0) continue;
            int k = j * Size + i; float cut = along * Mathf.SmoothStep(1.75f, 0.95f, across), pile = along * MathF.Exp(-(across - 2.1f) * (across - 2.1f) * 4f) * 0.28f, was = trench[k];
            if (cut > was) { Heights[k] -= (cut - was) * depth; trench[k] = cut; } else if (was < 0.1f && cut < 0.05f) Heights[k] += pile;
            Dug[k] = MathF.Min(1, Dug[k] + MathF.Max(cut, pile * 2));
        }
        Fresh.Add((at, reach));
    }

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
        for (float t = 1.4f; t < d - 1.4f; t += 1.4f)
        {
            Vector3 p = a + to * (t / d); int i = (int)(p.X + Half + 0.5f), j = (int)(p.Z + Half + 0.5f); if (i < 0 || j < 0 || i >= Size || j >= Size) continue;
            int k = j * Size + i; if (p.Y < Heights[k] || p.Y < wall[k]) return false;
        }
        return true;
    }

    public float RockHit(Vector3 from, Vector3 dir, float max)
    {
        // against upright cylinders: where the ray crosses the circle, and whether it is below the top there
        float flat = dir.X * dir.X + dir.Z * dir.Z;
        foreach (var k in Stones)
        {
            if (k.Field) continue;
            float x = from.X - k.Pos.X, z = from.Z - k.Pos.Z, r = k.Radius * 0.92f, c = x * x + z * z - r * r, half = x * dir.X + z * dir.Z, root = half * half - flat * c; if (root < 0 || flat < 1e-6f || c < 0) continue;
            float t = (-half - MathF.Sqrt(root)) / flat, leave = (-half + MathF.Sqrt(root)) / flat; if (t < 0 || t >= max) continue;
            float y = from.Y + dir.Y * t; if (y > k.Top) { if (dir.Y >= 0) continue; t = (k.Top - from.Y) / dir.Y; if (t > leave || t >= max) continue; }
            max = t;
        }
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
