using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>One cut stone of a ruin: a box, narrower at the top by Taper. Lit ones still glow a little.</summary>
public readonly record struct Slab(Vector3 At, Vector3 Size, Basis Turn, float Taper = 1, bool Lit = false);

/// <summary>
/// What somebody built here long before the bugs. Only a list of stones: Terrain makes them block the way, RuinView draws them.
/// </summary>
public sealed class Ruins
{
    public readonly List<Slab> Slabs = new();
    /// <summary>What still stands.</summary>
    public Collapse Collapse = null!;
    /// <summary>Where salvage lies.</summary>
    public readonly List<Vector3> Crates = new();
    readonly Terrain land; readonly Random r;

    public Ruins(Terrain t, int seed)
    {
        land = t; r = new Random(seed);
        Gate(new(62, 0, 12), 0.5f, 7.5f);
        Avenue(6, 30, 60, 9.5f);
        Ribs(new(-48, 0, 20), 10f);
        Obelisk(new(-118, 0, -12), 15f); Obelisk(new(112, 0, -58), 11f); Obelisk(new(8, 0, -30), 9f);
        foreach (var (x, z) in new[] { (58f, 17f), (-48f, 20f), (6f, 38f), (6f, 53f), (-112f, -9f), (106f, -55f), (13f, -26f), (-22f, -13f), (34f, -23f), (-84f, 9f), (93f, 34f) }) Crates.Add(land.Snap(new Vector3(x, 0, z)));
        Wall(new(-22, 0, -8), 0.3f, 7, 18f); Wall(new(34, 0, -18), 2.6f, 6, 14f); Wall(new(-84, 0, 4), -0.6f, 7, 20f); Wall(new(98, 0, 34), 1.2f, 6, 16f); Wall(new(-40, 0, -62), 3.4f, 6, 15f); Wall(new(42, 0, -66), 3.0f, 6, 15f);
    }

    float Rnd(float a, float b) => a + (b - a) * r.NextSingle();
    float Floor(float x, float z) => land.Height(x, z);
    static Basis Yaw(float a) => new(Vector3.Up, a);

    /// <summary>A stone standing on the ground, with a foot deep enough for a slope.</summary>
    void Stand(float x, float z, Vector3 size, Basis turn, float taper = 1)
    {
        const float foot = 1.6f; Slabs.Add(new Slab(new Vector3(x, Floor(x, z) + size.Y / 2 - foot / 2, z), size + Vector3.Up * foot, turn, taper));
    }

    /// <summary>Lying where it fell, half sunk.</summary>
    void Fallen(Vector3 near, float spread, Vector3 size)
    {
        float x = near.X + Rnd(-spread, spread), z = near.Z + Rnd(-spread, spread);
        Slabs.Add(new Slab(new Vector3(x, Floor(x, z) + size.Y * 0.3f, z), size, Yaw(Rnd(0, 6)) * new Basis(Vector3.Right, Rnd(-0.3f, 0.3f)) * new Basis(Vector3.Back, Rnd(-0.25f, 0.25f))));
    }

    /// <summary>A great ring on its edge, broken open near the top.</summary>
    void Gate(Vector3 at, float turn, float radius)
    {
        const int n = 26; Basis face = Yaw(turn); Vector3 middle = new(at.X, Floor(at.X, at.Z) + radius * 0.62f, at.Z); float long_ = Mathf.Tau * radius / n * 1.06f;
        for (int i = 0; i < n; i++)
        {
            if (i is >= 7 and <= 10) continue; // the gap; angles run up from the right-hand side
            float a = i * Mathf.Tau / n; Basis b = face * new Basis(Vector3.Back, a); Vector3 p = middle + b.X * radius;
            Slabs.Add(new Slab(p, new Vector3(Rnd(1.5f, 1.8f), long_, Rnd(2f, 2.3f)), b)); if (i % 2 == 0) Slabs.Add(new Slab(middle + b.X * (radius - 0.9f), new Vector3(0.12f, long_ * 0.6f, 0.22f), b, 1, true));
        }
        for (int i = 0; i < 4; i++) Fallen(at + face * new Vector3(Rnd(-5, 5), 0, Rnd(3, 8)), 2, new Vector3(1.6f, 1.6f, 2f));
    }

    /// <summary>Two rows of pillars along z, some still carrying a beam.</summary>
    void Avenue(float x, float z0, float z1, float half)
    {
        for (float z = z0; z <= z1; z += 7.5f) foreach (int s in new[] { -1, 1 })
        {
            float px = x + s * half, h = r.Next(3) == 0 ? Rnd(1.4f, 3f) : Rnd(5.5f, 7f); Basis lean = Yaw(Rnd(-0.1f, 0.1f)) * new Basis(Vector3.Back, Rnd(-0.05f, 0.05f));
            Stand(px, z, new Vector3(2.1f, 0.7f, 2.1f), Yaw(0)); Stand(px, z, new Vector3(1.4f, h, 1.4f), lean, 0.78f);
            if (h > 5) { Slabs.Add(new Slab(new Vector3(px, Floor(px, z) + h, z), new Vector3(1.8f, 0.6f, 1.8f), lean)); Slabs.Add(new Slab(new Vector3(px - s * 0.66f, Floor(px, z) + h * 0.55f, z), new Vector3(0.1f, h * 0.4f, 0.16f), lean, 1, true)); }
            else Fallen(new Vector3(px + s * 2.5f, 0, z), 1.2f, new Vector3(1.2f, 1.2f, Rnd(1.6f, 3f)));
        }
    }

    /// <summary>The bones of a dome: curved ribs that lean in to a ring that is gone.</summary>
    void Ribs(Vector3 at, float radius)
    {
        for (int i = 0; i < 9; i++)
        {
            float a = i * Mathf.Tau / 9 + 0.2f; int parts = i % 4 == 1 ? 2 : i % 3 == 2 ? 4 : 7; Vector3 outward = new(MathF.Sin(a), 0, MathF.Cos(a)), foot = at + outward * radius; foot.Y = Floor(foot.X, foot.Z);
            for (int k = 0; k < parts; k++)
            {
                float up = (k + 0.5f) / 7f * 1.25f; Vector3 p = at + outward * radius * MathF.Cos(up); p.Y = foot.Y + radius * 0.95f * MathF.Sin(up);
                Slabs.Add(new Slab(p, new Vector3(1.3f - k * 0.08f, radius * 0.19f, 1.1f - k * 0.08f), Yaw(a) * new Basis(Vector3.Right, -up), 0.94f));
            }
            Stand(foot.X, foot.Z, new Vector3(2f, 0.6f, 2f), Yaw(a)); if (parts < 7) Fallen(foot + outward * -3, 1.5f, new Vector3(1.1f, 1f, 2.4f));
        }
    }

    void Obelisk(Vector3 at, float tall)
    {
        Stand(at.X, at.Z, new Vector3(4.4f, 0.5f, 4.4f), Yaw(0.3f)); Stand(at.X, at.Z, new Vector3(3.2f, 1.1f, 3.2f), Yaw(0.3f)); Basis lean = Yaw(0.3f) * new Basis(Vector3.Right, Rnd(-0.09f, 0.09f)) * new Basis(Vector3.Back, Rnd(-0.07f, 0.07f));
        Vector3 middle = new(at.X, Floor(at.X, at.Z) + tall * 0.5f, at.Z); Slabs.Add(new Slab(middle, new Vector3(1.9f, tall, 1.9f), lean, 0.45f));
        for (int i = 0; i < 4; i++) { float y = (i - 1.2f) * tall * 0.17f, half = 0.95f * Mathf.Lerp(1, 0.45f, y / tall + 0.5f); Slabs.Add(new Slab(middle + lean * new Vector3(0, y, half), new Vector3(0.14f, tall * 0.11f, 0.08f), lean, 1, true)); }
        for (int i = 0; i < 3; i++) Fallen(at, 5, new Vector3(Rnd(0.7f, 1.3f), Rnd(0.6f, 1f), Rnd(1f, 2f)));
    }

    /// <summary>What is left of a curved wall: good cover, with gaps to get through.</summary>
    void Wall(Vector3 at, float turn, int parts, float bend)
    {
        for (int i = 0; i < parts; i++)
        {
            if (i % 3 == 2) { Fallen(at + Yaw(turn) * new Vector3((i - parts / 2f) * 3, 0, 1), 1, new Vector3(1f, 0.6f, 1.3f)); continue; }
            float a = (i - (parts - 1) / 2f) * 3f / bend; Vector3 p = at + Yaw(turn) * new Vector3(MathF.Sin(a) * bend, 0, (MathF.Cos(a) - 1) * bend); Stand(p.X, p.Z, new Vector3(3.05f, Rnd(1.1f, 3.2f), 0.95f), Yaw(turn + a), 0.93f);
        }
    }
}
