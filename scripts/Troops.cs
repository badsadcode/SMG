using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

public enum Role { Rifle, Gunner, Marksman, Grenadier, Medic, Flamer }

/// <summary>What a role carries, once for the army and once (My...) for a player inside it. Keep: how near it lets bugs come before it backs away. Speed and health are in here too.</summary>
public sealed record Gear(string Name, float Hp, float Speed, float Range, float Damage, float Every, float Aim,
    float MyEvery, float MyDamage, float MySpread, int Magazine, float Reload, float Zoom, int Grenades, float Keep)
{
    static readonly Dictionary<Role, Gear> all = new()
    {
        [Role.Rifle] = new("Rifle", 100, 5.2f, 32, 6, 0.37f, 0.85f, 0.095f, 24, 0.011f, 40, 1.5f, 45, 4, 9),
        [Role.Gunner] = new("Gunner", 170, 4.2f, 30, 3.8f, 0.13f, 0.66f, 0.066f, 21, 0.02f, 120, 2.8f, 55, 2, 6),
        [Role.Marksman] = new("Marksman", 80, 5.4f, 52, 60, 2.4f, 1.3f, 0.85f, 240, 0.03f, 8, 2.1f, 16, 2, 17),
        [Role.Grenadier] = new("Grenadier", 115, 5f, 27, 5, 0.42f, 0.8f, 0.11f, 19, 0.017f, 60, 1.9f, 55, 10, 11),
        [Role.Medic] = new("Medic", 90, 5.7f, 26, 5, 0.42f, 0.82f, 0.075f, 16, 0.014f, 35, 1.3f, 50, 3, 13),
        [Role.Flamer] = new("Flamer", 150, 5f, 13, 0, 0.09f, 1, 0.055f, 0, 0.02f, 110, 2.6f, 62, 2, 5),
    };
    public static Gear Of(Role r) => all[r];
}

/// <summary>
/// AvatarLab's soldiers (tools/avatars.cjs) for drawing in crowds. A skeleton for each of 160 men would be slow, so every clip is
/// worked out once when the game starts and stored as a picture: one row per moment, three pixels (a 3x4 matrix) per bone.
/// troop.gdshader bends the mesh with it, so a whole role is one draw call.
/// </summary>
public sealed class Soldier
{
    public static readonly string[] Looks = { "rifle", "rifle_b", "gunner", "marksman", "grenadier", "medic", "flamer" };
    public const float Rate = 20f; static readonly Dictionary<string, Soldier> loaded = new();
    /// <summary>With AvatarLab's own simple guns, and with the detailed ones, see Guns.cs.</summary>
    public ArrayMesh Near = null!, Far = null!, NearFine = null!, FarFine = null!;
    public readonly Dictionary<string, (int Row, int Count, float Length)> Clips = new();

    public static string Path(string look) => $"res://assets/troops/{look}.glb";

    /// <summary>`stage` only has to be in the tree: animation players do nothing outside it.</summary>
    public static Soldier Load(string look, Node stage)
    {
        // kept for the next battle: loading them again while .NET cleans up the old ones made Godot complain, and it takes time
        if (loaded.TryGetValue(look, out var ready)) return ready;
        var s = loaded[look] = new Soldier(); var scene = GD.Load<PackedScene>(Path(look)).Instantiate<Node3D>(); stage.AddChild(scene); scene.Visible = false;
        var sk = (Skeleton3D)scene.FindChildren("*", "Skeleton3D", true, false)[0]; var player = (AnimationPlayer)scene.FindChildren("*", "AnimationPlayer", true, false)[0];
        var parts = scene.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToList(); int bones = sk.GetBoneCount(); var back = new Transform3D[bones]; Array.Fill(back, Transform3D.Identity); bool Bare(MeshInstance3D p) => !p.Name.ToString().StartsWith("Held");
        s.Near = Join(parts.Where(p => p.Name.ToString().Contains("LOD0")), sk, back); s.Far = Join(parts.Where(p => p.Name.ToString().Contains("LOD1")), sk, back);
        s.NearFine = Join(parts.Where(p => p.Name.ToString().Contains("LOD0") && Bare(p)), sk, back); s.FarFine = Join(parts.Where(p => p.Name.ToString().Contains("LOD1") && Bare(p)), sk, back); var gun = Gun.Of(look); var hold = new Hold(sk, gun);
        Transform3D place = Transform3D.Identity; for (Node n = sk; n != scene; n = n.GetParent()) if (n is Node3D at) place = at.Transform * place;

        List<float> rows = new(), fine = new(); int row = 0;
        foreach (string clip in player.GetAnimationList())
        {
            float length = (float)player.GetAnimation(clip).Length; int count = (int)MathF.Ceiling(length * Rate) + 1; s.Clips[clip] = (row, count, length); player.Play(clip);
            // the battle moves whoever vaults, so the way the clip itself travels is taken out
            Vector3 travel = Vector3.Zero; if (clip == "fence_vault_run") { int hip = sk.FindBone("Hips"); player.Seek(0, true); Vector3 from = (place * sk.GetBoneGlobalPose(hip)).Origin; player.Seek(length * 0.9999f, true); travel = Battle.Flat((place * sk.GetBoneGlobalPose(hip)).Origin - from); }
            for (int f = 0; f < count; f++, row++)
            {
                player.Seek(length * f / (count - 1) * 0.9999f, true); Transform3D stay = new Transform3D(Basis.Identity, -travel * f / (count - 1)) * place;
                void Write(List<float> to)
                {
                    for (int b = 0; b < bones; b++)
                    {
                        Transform3D m = stay * sk.GetBoneGlobalPose(b) * back[b];
                        to.AddRange(new[] { m.Basis.X.X, m.Basis.Y.X, m.Basis.Z.X, m.Origin.X, m.Basis.X.Y, m.Basis.Y.Y, m.Basis.Z.Y, m.Origin.Y, m.Basis.X.Z, m.Basis.Y.Z, m.Basis.Z.Z, m.Origin.Z });
                    }
                }
                Write(rows); hold.Remember(); if (!clip.StartsWith("death")) hold.Reach(); Write(fine); hold.Forget(); // the detailed gun is held elsewhere
            }
        }
        ImageTexture Poses(List<float> from) { var bytes = new byte[from.Count * 4]; Buffer.BlockCopy(from.ToArray(), 0, bytes, 0, bytes.Length); return ImageTexture.CreateFromImage(Image.CreateFromData(bones * 3, row, false, Image.Format.Rgbaf, bytes)); }
        ShaderMaterial Skin(ImageTexture poses) { var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/troop.gdshader") }; m.SetShaderParameter("poses", poses); return m; }
        ImageTexture usual = Poses(rows), other = Poses(fine); ShaderMaterial skin = Skin(usual), skinFine = Skin(other);
        if (parts[0].Mesh.SurfaceGetMaterial(0) is BaseMaterial3D m0) { Dress(skin, m0); Dress(skinFine, m0); }
        s.Near.SurfaceSetMaterial(0, skin); s.Far.SurfaceSetMaterial(0, skin); s.NearFine.SurfaceSetMaterial(0, skinFine); s.FarFine.SurfaceSetMaterial(0, skinFine);
        gun.Add(s.NearFine, 1, hold.Socket, back[hold.Socket], Skin(other)); gun.Add(s.FarFine, 2, hold.Socket, back[hold.Socket], Skin(other)); scene.QueueFree(); return s;
    }
    public static void Dress(ShaderMaterial skin, BaseMaterial3D from) { skin.SetShaderParameter("colour", from.AlbedoTexture); skin.SetShaderParameter("bumps", from.NormalTexture); skin.SetShaderParameter("surface", from.RoughnessTexture); skin.SetShaderParameter("light", from.EmissionTexture); }

    /// <summary>Body, face and weapon as one surface, with bones and weights where the shader can read them.</summary>
    static ArrayMesh Join(IEnumerable<MeshInstance3D> parts, Skeleton3D sk, Transform3D[] back)
    {
        var pos = new List<Vector3>(); var nor = new List<Vector3>(); var tan = new List<float>(); var uv = new List<Vector2>(); var who = new List<float>(); var how = new List<float>(); var idx = new List<int>();
        foreach (var p in parts)
        {
            var bone = new int[p.Skin.GetBindCount()];
            for (int i = 0; i < bone.Length; i++) { bone[i] = p.Skin.GetBindName(i) is { IsEmpty: false } name ? sk.FindBone(name) : p.Skin.GetBindBone(i); back[bone[i]] = p.Skin.GetBindPose(i); }
            for (int s = 0; s < p.Mesh.GetSurfaceCount(); s++)
            {
                var a = p.Mesh.SurfaceGetArrays(s); int first = pos.Count; var P = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); pos.AddRange(P); nor.AddRange(a[(int)Mesh.ArrayType.Normal].AsVector3Array()); uv.AddRange(a[(int)Mesh.ArrayType.TexUV].AsVector2Array());
                var T = a[(int)Mesh.ArrayType.Tangent].AsFloat32Array(); if (T.Length == P.Length * 4) tan.AddRange(T); else for (int i = 0; i < P.Length; i++) tan.AddRange(new[] { 1f, 0, 0, 1 });
                int[] B = a[(int)Mesh.ArrayType.Bones].AsInt32Array(); float[] W = a[(int)Mesh.ArrayType.Weights].AsFloat32Array(); int per = B.Length / P.Length;
                for (int i = 0; i < P.Length; i++) for (int k = 0; k < 4; k++) { who.Add(bone[B[i * per + k]]); how.Add(W[i * per + k]); }
                foreach (int i in a[(int)Mesh.ArrayType.Index].AsInt32Array()) idx.Add(first + i);
            }
        }
        var mesh = new ArrayMesh(); Surface(mesh, pos, nor, tan, uv, who.ToArray(), how.ToArray(), idx); return mesh;
    }

    public static void Surface(ArrayMesh mesh, List<Vector3> pos, List<Vector3> nor, List<float> tan, List<Vector2> uv, float[] who, float[] how, List<int> idx)
    {
        var all = new Godot.Collections.Array(); all.Resize((int)Mesh.ArrayType.Max);
        all[(int)Mesh.ArrayType.Vertex] = pos.ToArray(); all[(int)Mesh.ArrayType.Normal] = nor.ToArray(); all[(int)Mesh.ArrayType.Tangent] = tan.ToArray(); all[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
        all[(int)Mesh.ArrayType.Custom0] = who; all[(int)Mesh.ArrayType.Custom1] = how; all[(int)Mesh.ArrayType.Index] = idx.ToArray();
        long full = (long)Mesh.ArrayCustomFormat.RgbaFloat;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, all, null, null, (Mesh.ArrayFormat)(full << (int)Mesh.ArrayFormat.FormatCustom0Shift | full << (int)Mesh.ArrayFormat.FormatCustom1Shift));
    }

    /// <summary>Which picture row shows this unit now. Keeps the last one for a moment, so clips flow into each other.</summary>
    public Color Pose(Unit u, float dt)
    {
        string clip; float t;
        if (!u.Alive) { clip = u.Variety > 0.5f ? "death_back" : "death_front"; t = MathF.Min(u.DeadFor, Clips[clip].Length); }
        else if (u.Jump != null) { clip = "fence_vault_run"; t = MathF.Min(1, u.Jumped) * Clips[clip].Length; }
        else if (u.Backing && u.Moving > 0.15f) { clip = "walk_aim"; t = Mathf.PosMod(-u.Phase / 1.9f / 1.5f, 1) * Clips[clip].Length; }
        else if (u.Moving > 0.15f) { clip = "run_rifle"; t = Mathf.PosMod(u.Phase / 1.9f / 3.1f, 1) * Clips[clip].Length; }
        else if (u.Fired < 0.3f) { clip = u.Kneel ? "rifle_crouch_aim" : "rifle_fire"; t = u.Fired; }
        else { clip = u.Kneel ? "rifle_crouch_aim" : u.Target != null ? "rifle_aim" : "rifle_idle"; t = Mathf.PosMod(u.Age + u.Variety * 9f, Clips[clip].Length); }
        var (row, count, length) = Clips[clip]; float now = row + t / length * (count - 1.001f);
        if (clip != u.Clip) { u.Was = u.Row; u.Blend = u.Clip == "" ? 0 : 1; u.Clip = clip; }
        u.Row = now; u.Blend = MathF.Max(0, u.Blend - dt * 7f); return new Color(now, u.Was, u.Blend, u.Hurt);
    }
}
