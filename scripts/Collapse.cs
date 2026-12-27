using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>A stone that gave way. Shattered: broken where it stood. Otherwise it only lost what held it up, and falls whole.</summary>
public readonly record struct Fall(int Slab, Vector3 From, float Size, bool Shattered);

/// <summary>
/// Which stones of the ruins still stand. Part of the battle, so it is plain C#: explosions wear stones down, and every stone that has no
/// line of touching neighbours down to the ground falls. How the pieces fly is only for the eye, see RuinView.
/// </summary>
public sealed class Collapse
{
    readonly Terrain land; readonly List<Slab> slabs; readonly float[] strength; readonly List<int>[] touching;
    public readonly bool[] Gone; public readonly List<Fall> Falls = new();

    public Collapse(Terrain t, List<Slab> s)
    {
        land = t; slabs = s; Gone = new bool[s.Count]; strength = new float[s.Count]; touching = new List<int>[s.Count];
        for (int i = 0; i < s.Count; i++) { strength[i] = s[i].Lit ? 15 : 90 + s[i].Size.X * s[i].Size.Y * s[i].Size.Z * 12; touching[i] = new List<int>(); }
        for (int i = 0; i < s.Count; i++) for (int j = i + 1; j < s.Count; j++) if ((s[i].At - s[j].At).Length() < (s[i].Size.Length() + s[j].Size.Length()) / 2 && (Touch(s[i], s[j]) || Touch(s[j], s[i]))) { touching[i].Add(j); touching[j].Add(i); }
    }

    /// <summary>Is any point of a's surface in b, or a hand's width from it?</summary>
    static bool Touch(Slab a, Slab b)
    {
        for (int x = -2; x <= 2; x++) for (int y = -4; y <= 4; y++) for (int z = -2; z <= 2; z++)
        {
            if (Math.Abs(x) < 2 && Math.Abs(y) < 4 && Math.Abs(z) < 2) continue;
            if (Inside(b, a.At + a.Turn * (a.Size * new Vector3(x / 4f, y / 8f, z / 4f)), 0.16f)) return true;
        }
        return false;
    }
    static bool Inside(Slab s, Vector3 p, float slack) { Vector3 q = (s.Turn.Inverse() * (p - s.At)).Abs(), h = s.Size / 2 + Vector3.One * slack; return q.X <= h.X && q.Y <= h.Y && q.Z <= h.Z; }
    static Vector3 Closest(Slab s, Vector3 p) => s.At + s.Turn * (s.Turn.Inverse() * (p - s.At)).Clamp(-s.Size / 2, s.Size / 2);

    bool Grounded(Slab s)
    {
        float tall = MathF.Abs(s.Turn.X.Y) * s.Size.X / 2 + MathF.Abs(s.Turn.Y.Y) * s.Size.Y / 2 + MathF.Abs(s.Turn.Z.Y) * s.Size.Z / 2; return s.At.Y - tall < land.Height(s.At.X, s.At.Z) + 0.1f;
    }

    public void Blast(Vector3 at, float size, float damage)
    {
        bool any = false;
        for (int i = 0; i < slabs.Count; i++)
        {
            if (Gone[i] || slabs[i].At.DistanceSquaredTo(at) > 900) continue;
            float d = Closest(slabs[i], at).DistanceTo(at); if (d >= size) continue;
            any = true; if ((strength[i] -= damage * MathF.Sqrt(1 - d / size)) <= 0) Drop(i, at, size, true);
        }
        if (any) Settle(at, size);
    }

    void Drop(int i, Vector3 at, float size, bool shattered) { Gone[i] = true; land.Raze(i); Falls.Add(new Fall(i, at, size, shattered)); }

    /// <summary>Follows what touches what up from the ground. Whatever it does not reach comes down.</summary>
    void Settle(Vector3 at, float size)
    {
        var held = new bool[slabs.Count]; var next = new Queue<int>();
        for (int i = 0; i < slabs.Count; i++) if (!Gone[i] && !slabs[i].Lit && Grounded(slabs[i])) { held[i] = true; next.Enqueue(i); }
        while (next.Count > 0) { int i = next.Dequeue(); if (slabs[i].Lit) continue; foreach (int j in touching[i]) if (!Gone[j] && !held[j]) { held[j] = true; next.Enqueue(j); } }
        for (int i = 0; i < slabs.Count; i++) if (!Gone[i] && !held[i]) Drop(i, at, size, slabs[i].Lit);
    }
}
