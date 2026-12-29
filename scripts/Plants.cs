using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>A few clumps of alien plants. Sparse on purpose: the commander has to read the field. No amber here, that is the bugs' colour.</summary>
public partial class Plants : Node3D
{
    readonly List<(MultiMesh Kind, int Index, Vector3 At)> all = new();
    public int Standing => all.Count; readonly List<MultiMeshInstance3D> beds = new();
    /// <summary>They are listed clump by clump, so fewer plants means fewer clumps.</summary>
    public void Show(float share) { foreach (var b in beds) { b.Visible = share > 0; b.Multimesh.VisibleInstanceCount = (int)MathF.Round(b.Multimesh.InstanceCount * share); } }

    public Plants() { }
    public Plants(Terrain t, int seed)
    {
        var skin = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/plant.gdshader") }; var r = new Random(seed);
        var kinds = new[] { Reeds(skin), Shelves(skin), Bells(skin) }; var spots = new List<Transform3D>[] { new(), new(), new() };
        for (int clump = 0; clump < 85; clump++)
        {
            Vector3 middle = new((r.NextSingle() * 2 - 1) * 145, 0, (r.NextSingle() * 2 - 1) * 145); int kind = r.Next(3), count = 3 + r.Next(7);
            for (int i = 0; i < count; i++)
            {
                float a = r.NextSingle() * Mathf.Tau, d = MathF.Sqrt(r.NextSingle()) * 5f; Vector3 p = t.Snap(middle + new Vector3(MathF.Sin(a) * d, 0, MathF.Cos(a) * d));
                if (t.Solid.Exists(s => new Vector2(s.Pos.X - p.X, s.Pos.Z - p.Z).Length() < s.Radius)) continue;
                spots[kind].Add(new Transform3D(new Basis(Vector3.Up, r.NextSingle() * Mathf.Tau).Scaled(Vector3.One * (0.6f + r.NextSingle() * 0.7f)), p));
            }
        }
        // one bed for each square of the field, so whatever is out of sight or far from a light is not drawn
        for (int k = 0; k < 3; k++) foreach (var square in spots[k].GroupBy(s => ((int)MathF.Floor(s.Origin.X / 60), (int)MathF.Floor(s.Origin.Z / 60))))
        {
            var here = square.ToList(); var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = kinds[k], InstanceCount = here.Count };
            for (int i = 0; i < here.Count; i++) { mm.SetInstanceTransform(i, here[i]); all.Add((mm, i, here[i].Origin)); }
            var bed = new MultiMeshInstance3D { Multimesh = mm }; beds.Add(bed); AddChild(bed);
        }
    }

    /// <summary>A blast takes everything that stood in it.</summary>
    public void Clear(Vector3 at, float radius)
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var p = all[i]; if (new Vector2(p.At.X - at.X, p.At.Z - at.Z).Length() > radius) continue;
            p.Kind.SetInstanceTransform(p.Index, new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.0001f), p.At + Vector3.Down * 20)); all.RemoveAt(i);
        }
    }

    static readonly Color Plum = new(0.36f, 0.16f, 0.36f), Mauve = new(0.62f, 0.36f, 0.58f), Teal = new(0.12f, 0.36f, 0.38f), Mint = new(0.4f, 1f, 0.78f);

    /// <summary>Thin stalks that lean apart, each with a pale light at its tip.</summary>
    static ArrayMesh Reeds(Material m)
    {
        var k = new MeshKit { Swing = p => p.Y / 1.6f }; var r = new Random(1);
        for (int i = 0; i < 7; i++)
        {
            float a = i / 7f * Mathf.Tau, h = 0.9f + r.NextSingle() * 0.9f; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), knee = o * 0.16f + Vector3.Up * h * 0.6f, tip = o * 0.42f + Vector3.Up * h;
            k.Set(Teal, 0.6f).Limb(o * 0.07f, knee, 0.026f, 0.02f, 5).Limb(knee, tip, 0.02f, 0.011f, 5); k.Set(Mint, 0.3f, 1.1f).Ball(tip, new Vector3(0.032f, 0.075f, 0.032f), 6, 4);
        }
        return k.Build(m);
    }

    /// <summary>A bent stem with tilted dishes growing out of it.</summary>
    static ArrayMesh Shelves(Material m)
    {
        var k = new MeshKit { Swing = p => p.Y * 0.35f }; k.Set(Plum, 0.8f).Limb(Vector3.Zero, new(0.08f, 0.7f, 0), 0.09f, 0.06f).Limb(new(0.08f, 0.7f, 0), new(-0.04f, 1.35f, 0.06f), 0.06f, 0.03f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 2.4f, y = 0.35f + i * 0.24f, size = 0.44f - i * 0.055f; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a));
            k.Set(i % 2 == 0 ? Mauve : Plum, 0.55f).Ball(o * size * 0.75f + Vector3.Up * y, new Vector3(size, 0.07f, size), 12, 4, 0, 0.6f, new Basis(new Vector3(o.Z, 0, -o.X), -0.28f));
        }
        return k.Build(m);
    }

    /// <summary>Low pods in a ring, half open.</summary>
    static ArrayMesh Bells(Material m)
    {
        var k = new MeshKit { Swing = p => p.Y * 0.4f };
        for (int i = 0; i < 5; i++)
        {
            float a = i / 5f * Mathf.Tau; Vector3 o = new(MathF.Sin(a), 0, MathF.Cos(a)), at = o * 0.3f + Vector3.Up * (0.3f + i % 2 * 0.16f);
            k.Set(Teal, 0.7f).Limb(o * 0.1f, at, 0.035f, 0.045f, 5); k.Set(i % 2 == 0 ? Mauve : Plum, 0.45f).Ball(at + Vector3.Up * 0.1f, new Vector3(0.15f, 0.2f, 0.15f), 9, 6, 0.22f, 1); k.Set(Mint, 0.3f, 0.7f).Ball(at + Vector3.Up * 0.13f, Vector3.One * 0.065f, 6, 4);
        }
        return k.Build(m);
    }
}
