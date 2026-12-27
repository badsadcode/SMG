using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>
/// What a player sees of themselves: AvatarLab's first-person arms with the soldier's own weapon, playing the same clips as the soldiers
/// outside. The weapon is measured in its aiming pose and turned straight, so the hands stay where the clip puts them.
/// This node sits at the weapon: its grip end is the origin, and -Z is where it points.
/// </summary>
public partial class FirstPerson : Node3D
{
    sealed class Rig { public Node3D Root = null!; public AnimationPlayer Clips = null!; public float Sight, Length, Back; }
    readonly Rig?[] rigs = new Rig?[Soldier.Looks.Length]; Rig? now;
    /// <summary>How far the top of the weapon is above the origin, and how far the muzzle is ahead.</summary>
    public float Sight => now?.Sight ?? 0.1f;
    public float Length => now?.Length ?? 0.6f;
    /// <summary>How far ahead of the eye to hold it, so that both shoulders, where the arms end, stay behind the camera.</summary>
    public float Ahead => now?.Back ?? 0.4f;

    public override void _Ready() { for (int i = 0; i < rigs.Length; i++) { rigs[i] = Make(Soldier.Looks[i]); rigs[i]!.Root.Visible = false; } }

    public void Take(int look) { if (now != null) now.Root.Visible = false; now = rigs[look]; now!.Root.Visible = true; now.Clips.Play("rifle_aim"); }

    public void Fire() { if (now == null) return; now.Clips.Stop(); now.Clips.Play("rifle_fire"); now.Clips.Queue("rifle_aim"); }

    Rig Make(string look)
    {
        var turn = new Node3D(); AddChild(turn); var arms = GD.Load<PackedScene>($"res://assets/troops/{look}_FP_Arms.glb").Instantiate<Node3D>(); turn.AddChild(arms);
        var sk = (Skeleton3D)arms.FindChildren("*", "Skeleton3D", true, false)[0]; var clips = (AnimationPlayer)arms.FindChildren("*", "AnimationPlayer", true, false)[0]; clips.GetAnimation("rifle_aim").LoopMode = Animation.LoopModeEnum.Linear;
        var whole = GD.Load<PackedScene>(Soldier.Path(look)).Instantiate<Node3D>(); var held = whole.FindChildren("Held*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().First(m => m.Name.ToString().Contains("LOD0"));
        held.GetParent().RemoveChild(held); held.Owner = null; sk.AddChild(held); held.Skeleton = held.GetPathTo(sk); held.Transform = Transform3D.Identity; whole.Free();
        foreach (MeshInstance3D m in arms.FindChildren("*", "MeshInstance3D", true, false)) { m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; m.ExtraCullMargin = 4; }

        clips.Play("rifle_aim"); clips.Seek(0, true); Transform3D place = Transform3D.Identity; for (Node n = sk; n != turn; n = n.GetParent()) if (n is Node3D at) place = at.Transform * place;
        var skin = held.Skin; var bind = new Transform3D[skin.GetBindCount()]; for (int i = 0; i < bind.Length; i++) { int b = skin.GetBindName(i) is { IsEmpty: false } name ? sk.FindBone(name) : skin.GetBindBone(i); bind[i] = place * sk.GetBoneGlobalPose(b) * skin.GetBindPose(i); }
        var a = held.Mesh.SurfaceGetArrays(0); var P = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); int[] B = a[(int)Mesh.ArrayType.Bones].AsInt32Array(); float[] W = a[(int)Mesh.ArrayType.Weights].AsFloat32Array(); int per = B.Length / P.Length;
        var points = new List<Vector3>(); for (int i = 0; i < P.Length; i++) { Vector3 p = Vector3.Zero; for (int k = 0; k < per; k++) p += bind[B[i * per + k]] * P[i] * W[i * per + k]; points.Add(p); }
        // which way it points: from the middle of its rear end to the middle of its front end
        points.Sort((x, y) => x.Z.CompareTo(y.Z)); int some = Math.Max(4, points.Count / 12); Vector3 Mean(IEnumerable<Vector3> s) => s.Aggregate(Vector3.Zero, (x, y) => x + y) / s.Count();
        Vector3 back = Mean(points.Take(some)), front = Mean(points.TakeLast(some)), way = (front - back).Normalized(); float slope = MathF.Atan2(way.Y, new Vector2(way.X, way.Z).Length()); if (MathF.Abs(slope) < 0.12f) way = Battle.Flat(way).Normalized(); // the two ends are not equally high on every weapon
        Basis straight = Basis.LookingAt(way, Vector3.Up).Inverse(); var level = points.Select(p => straight * p).ToList(); float top = level.Max(p => p.Y), z0 = level.Max(p => p.Z), z1 = level.Min(p => p.Z), mid = level.Average(p => p.X), length = z0 - z1;
        var origin = new Vector3(mid, top - 0.1f, z0 - length * 0.3f); turn.Transform = new Transform3D(straight, -origin); 
        float Behind(string bone) => (turn.Transform * place * sk.GetBoneGlobalPose(sk.FindBone(bone)).Origin).Z; float shoulders = MathF.Min(Behind("RightUpperArm"), Behind("LeftUpperArm"));
        return new Rig { Root = turn, Clips = clips, Sight = 0.1f, Length = length * 0.7f, Back = Mathf.Clamp(shoulders - 0.06f, 0.16f, 0.5f) };
    }
}
