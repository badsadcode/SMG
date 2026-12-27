using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Breaks a slab the way stone breaks: points are scattered in it, closer together near the blow, and every piece is the space
/// nearest to one point (a Voronoi cell). Each cell is the slab cut by the planes halfway to all other points.
/// </summary>
public static class Voronoi
{
    /// <summary>Flat faces with their outward normals. Fresh ones were inside the stone until now.</summary>
    public sealed record Face(List<Vector3> Points, Vector3 Normal, bool Fresh);

    public static List<List<Face>> Break(Slab s, Vector3 blow, int pieces, Random r)
    {
        Vector3 h = s.Size / 2, hit = (s.Turn.Inverse() * (blow - s.At)).Clamp(-h, h); var seeds = new List<Vector3>();
        for (int i = 0; i < pieces; i++)
        {
            Vector3 p = new Vector3(r.NextSingle() - 0.5f, r.NextSingle() - 0.5f, r.NextSingle() - 0.5f) * s.Size * 0.96f; if (i % 2 == 0) p = p.Lerp(hit, 0.35f + 0.4f * r.NextSingle()); seeds.Add(p);
        }
        var all = new List<List<Face>>();
        for (int i = 0; i < seeds.Count; i++)
        {
            var cell = Whole(s); for (int j = 0; j < seeds.Count && cell.Count > 0; j++) if (j != i && seeds[j].DistanceSquaredTo(seeds[i]) > 1e-6f) { Vector3 n = (seeds[j] - seeds[i]).Normalized(); cell = Cut(cell, n, n.Dot((seeds[i] + seeds[j]) / 2)); }
            if (cell.Count < 4) continue;
            for (int f = 0; f < cell.Count; f++) cell[f] = new Face(cell[f].Points.ConvertAll(p => s.At + s.Turn * p), s.Turn * cell[f].Normal, cell[f].Fresh);
            all.Add(cell);
        }
        return all;
    }

    /// <summary>The slab itself, in its own space, with its taper.</summary>
    static List<Face> Whole(Slab s)
    {
        Vector3 h = s.Size / 2; Vector3 P(int x, int y, int z) { float t = y > 0 ? s.Taper : 1; return new(x * h.X * t, y * h.Y, z * h.Z * t); }
        var faces = new List<Face>(); void Add(params Vector3[] q) { Vector3 n = (q[1] - q[0]).Cross(q[2] - q[0]).Normalized(), mid = (q[0] + q[1] + q[2] + q[3]) / 4; if (n.Dot(mid) < 0) n = -n; faces.Add(new Face(new List<Vector3>(q), n, false)); }
        foreach (int k in new[] { -1, 1 }) { Add(P(k, -1, -1), P(k, 1, -1), P(k, 1, 1), P(k, -1, 1)); Add(P(-1, k, -1), P(1, k, -1), P(1, k, 1), P(-1, k, 1)); Add(P(-1, -1, k), P(1, -1, k), P(1, 1, k), P(-1, 1, k)); }
        return faces;
    }

    /// <summary>Keeps the part where n.p is below d, and closes the hole with a new face.</summary>
    static List<Face> Cut(List<Face> body, Vector3 n, float d)
    {
        var kept = new List<Face>(); var rim = new List<Vector3>();
        foreach (var f in body)
        {
            var points = new List<Vector3>();
            for (int i = 0; i < f.Points.Count; i++)
            {
                Vector3 a = f.Points[i], b = f.Points[(i + 1) % f.Points.Count]; float da = n.Dot(a) - d, db = n.Dot(b) - d; if (da <= 0) points.Add(a);
                if (da < 0 != db < 0 && MathF.Abs(da - db) > 1e-7f) { Vector3 c = a.Lerp(b, da / (da - db)); points.Add(c); rim.Add(c); }
            }
            if (points.Count >= 3) kept.Add(f with { Points = points });
        }
        if (rim.Count >= 3)
        {
            Vector3 mid = Vector3.Zero; foreach (var p in rim) mid += p; mid /= rim.Count; Vector3 u = (MathF.Abs(n.Y) > 0.9f ? Vector3.Right : Vector3.Up).Cross(n).Normalized(), v = n.Cross(u);
            rim.Sort((a, b) => MathF.Atan2((a - mid).Dot(v), (a - mid).Dot(u)).CompareTo(MathF.Atan2((b - mid).Dot(v), (b - mid).Dot(u)))); for (int i = rim.Count - 1; i > 0; i--) if (rim[i].DistanceSquaredTo(rim[i - 1]) < 1e-7f) rim.RemoveAt(i);
            if (rim.Count >= 3) kept.Add(new Face(rim, n, true));
        }
        return kept;
    }

    public static float Volume(List<Face> cell, Vector3 mid) { float v = 0; foreach (var f in cell) for (int i = 2; i < f.Points.Count; i++) v += MathF.Abs((f.Points[0] - mid).Dot((f.Points[i - 1] - mid).Cross(f.Points[i] - mid))) / 6; return v; }
}
