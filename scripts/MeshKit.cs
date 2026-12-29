using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Builds small models in code. Colour is the vertex colour; UV = (step phase, how far this point swings when walking);
/// UV2 = (glow, roughness). unit.gdshader reads all of it, so hundreds of units share one mesh and still walk.
/// </summary>
public sealed class MeshKit
{
    readonly List<Vector3> pos = new(), nor = new();
    readonly List<Color> col = new();
    readonly List<Vector2> uv = new(), uv2 = new();
    readonly List<int> idx = new(), part = new(); readonly List<Vector3> joints = new() { Vector3.Zero }; int now;
    public Color Paint = Colors.White;
    public float Glow, Rough = 0.6f, StepPhase;
    public Func<Vector3, float> Swing = _ => 0;

    /// <summary>What follows is a limb of its own that hangs on the body here. Body() goes back to the body.</summary>
    public void Part(Vector3 joint) { joints.Add(joint); now = joints.Count - 1; }
    public void Body() => now = 0;

    public MeshKit Set(Color paint, float rough = 0.6f, float glow = 0) { Paint = paint; Rough = rough; Glow = glow; return this; }

    int Point(Vector3 p, Vector3 n)
    {
        pos.Add(p); part.Add(now); nor.Add(n.Normalized()); col.Add(Paint); uv.Add(new Vector2(StepPhase, Swing(p))); uv2.Add(new Vector2(Glow, Rough));
        return pos.Count - 1;
    }

    void Tri(int a, int b, int c)
    {
        Vector3 face = (pos[b] - pos[a]).Cross(pos[c] - pos[a]);
        if (face.LengthSquared() < 1e-12f) return;
        if (face.Dot(nor[a] + nor[b] + nor[c]) > 0) (b, c) = (c, b); // Godot's front faces are clockwise
        idx.Add(a); idx.Add(b); idx.Add(c);
    }

    public MeshKit Ball(Vector3 at, Vector3 radii, int around = 10, int up = 6, float from = 0, float to = 1, Basis? turn = null)
    {
        Basis b = turn ?? Basis.Identity; int first = pos.Count;
        for (int j = 0; j <= up; j++)
            for (int i = 0; i <= around; i++)
            {
                float v = Mathf.Lerp(from, to, j / (float)up) * MathF.PI, u = i / (float)around * MathF.Tau;
                var d = new Vector3(MathF.Sin(v) * MathF.Cos(u), MathF.Cos(v), MathF.Sin(v) * MathF.Sin(u));
                Point(at + b * (d * radii), b * (d / radii));
            }
        Sheet(first, around, up); return this;
    }

    public MeshKit Limb(Vector3 a, Vector3 b, float ra, float rb, int around = 7)
    {
        Vector3 axis = (b - a).Normalized(), x = axis.Cross(MathF.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized(), y = axis.Cross(x);
        int first = pos.Count;
        foreach (var (at, r, lean) in new[] { (a - axis * ra * 0.6f, ra * 0.35f, -2f), (a, ra, -0.2f), (b, rb, 0.2f), (b + axis * rb * 0.6f, rb * 0.35f, 2f) })
            for (int i = 0; i <= around; i++)
            {
                float u = i / (float)around * MathF.Tau; Vector3 d = x * MathF.Cos(u) + y * MathF.Sin(u);
                Point(at + d * r, d + axis * lean);
            }
        Sheet(first, around, 3); return this;
    }

    public MeshKit Box(Vector3 at, Vector3 size, Basis? turn = null)
    {
        Basis b = turn ?? Basis.Identity; Vector3 h = size / 2;
        foreach (var n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            Vector3 s = MathF.Abs(n.Y) > 0.5f ? Vector3.Right : Vector3.Up, t = n.Cross(s);
            int k = pos.Count;
            foreach (var (p, q) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) Point(at + b * ((n + s * p + t * q) * h), b * n);
            Tri(k, k + 1, k + 2); Tri(k, k + 2, k + 3);
        }
        return this;
    }

    void Sheet(int first, int around, int up)
    {
        for (int j = 0; j < up; j++)
            for (int i = 0; i < around; i++)
            {
                int a = first + j * (around + 1) + i, c = a + around + 1;
                Tri(a, a + 1, c); Tri(a + 1, c + 1, c);
            }
    }

    /// <summary>The body and every limb as meshes of their own, each around its joint. They do not walk any more.</summary>
    public List<(ArrayMesh Mesh, Vector3 Joint)> Pieces(Func<Vector3, Material> skin)
    {
        var all = new List<(ArrayMesh, Vector3)>();
        for (int p = 0; p < joints.Count; p++)
        {
            var one = new MeshKit(); var place = new Dictionary<int, int>();
            foreach (int i in idx)
            {
                if (part[i] != p) continue;
                if (!place.TryGetValue(i, out int k)) { place[i] = k = one.pos.Count; one.pos.Add(pos[i] - joints[p]); one.nor.Add(nor[i]); one.col.Add(col[i]); one.uv.Add(Vector2.Zero); one.uv2.Add(uv2[i]); }
                one.idx.Add(k);
            }
            all.Add((one.Build(skin(joints[p])), joints[p]));
        }
        return all;
    }

    public ArrayMesh Build(Material material)
    {
        var a = new Godot.Collections.Array(); a.Resize((int)Mesh.ArrayType.Max);
        a[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); a[(int)Mesh.ArrayType.Normal] = nor.ToArray(); a[(int)Mesh.ArrayType.Color] = col.ToArray();
        a[(int)Mesh.ArrayType.TexUV] = uv.ToArray(); a[(int)Mesh.ArrayType.TexUV2] = uv2.ToArray(); a[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, a); m.SurfaceSetMaterial(0, material); return m;
    }
}
