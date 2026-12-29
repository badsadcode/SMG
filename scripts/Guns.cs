using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>
/// The detailed guns from NoorArmory (tools/guns.mts), one for each look of trooper. Their origin is the middle of the grip and +Z points at the
/// target, which is exactly how AvatarLab's `hand_r_socket` holds something. The full model is for first person, two simpler ones are for the crowd.
/// </summary>
public sealed class Gun
{
    static readonly Dictionary<string, Gun> all = new();
    /// <summary>Eye: the height to look through the sight, 0 without one. Chunky hands need guns that are a bit larger than life.</summary>
    public float Size; public Vector3 LeftGrip, Muzzle; public float Top, Eye; PackedScene full = null!; string look = "";

    public static Gun Of(string look)
    {
        if (all.TryGetValue(look, out var ready)) return ready;
        var g = all[look] = new Gun { look = look, Size = look switch { "gunner" => 1.32f, "marksman" => 1.25f, "flamer" => 1.3f, _ => 1.2f }, full = GD.Load<PackedScene>($"res://assets/guns/{look}.glb") }; var n = g.full.Instantiate<Node3D>();
        Vector3 At(string name) => n.FindChild(name, true, false) is Node3D m ? Place(m, n).Origin * g.Size : Vector3.Zero;
        g.LeftGrip = At("hand_l_grip"); g.Muzzle = At("emitter_muzzle_point") is { Z: > 0 } tip ? tip : At("muzzle_point"); g.Eye = At("optic_sight_eye").Y; g.Top = Meshes(n).Max(m => (Place(m, n) * m.GetAabb()).End.Y) * g.Size; n.Free(); return g;
    }

    public Node3D Whole() { var n = full.Instantiate<Node3D>(); n.Scale = Vector3.One * Size; return n; }
    static IEnumerable<MeshInstance3D> Meshes(Node n) => n.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>();
    static Transform3D Place(Node3D n, Node top) { Transform3D t = Transform3D.Identity; for (Node k = n; k != top; k = k.GetParent()) if (k is Node3D at) t = at.Transform * t; return t; }

    /// <summary>Adds a simple version to a trooper's mesh, as a second surface that hangs on one bone. `back` undoes that bone's rest pose.</summary>
    public void Add(ArrayMesh to, int simpler, int bone, Transform3D back, ShaderMaterial skin)
    {
        var n = GD.Load<PackedScene>($"res://assets/guns/{look}_lod{simpler}.glb").Instantiate<Node3D>(); var pos = new List<Vector3>(); var nor = new List<Vector3>(); var tan = new List<float>(); var uv = new List<Vector2>(); var idx = new List<int>();
        foreach (var m in Meshes(n))
        {
            var t = back.AffineInverse() * new Transform3D(Basis.FromScale(Vector3.One * Size), Vector3.Zero) * Place(m, n);
            for (int s = 0; s < m.Mesh.GetSurfaceCount(); s++)
            {
                var a = m.Mesh.SurfaceGetArrays(s); int first = pos.Count; var T = a[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
                foreach (var p in a[(int)Mesh.ArrayType.Vertex].AsVector3Array()) pos.Add(t * p); foreach (var p in a[(int)Mesh.ArrayType.Normal].AsVector3Array()) nor.Add((t.Basis * p).Normalized()); uv.AddRange(a[(int)Mesh.ArrayType.TexUV].AsVector2Array());
                for (int i = 0; i < pos.Count - first; i++) { Vector3 q = T.Length > i * 4 + 3 ? (t.Basis * new Vector3(T[i * 4], T[i * 4 + 1], T[i * 4 + 2])).Normalized() : Vector3.Right; tan.AddRange(new[] { q.X, q.Y, q.Z, T.Length > i * 4 + 3 ? T[i * 4 + 3] : 1 }); }
                foreach (int i in a[(int)Mesh.ArrayType.Index].AsInt32Array()) idx.Add(first + i);
                if (m.Mesh.SurfaceGetMaterial(s) is BaseMaterial3D look) Soldier.Dress(skin, look);
            }
        }
        n.Free(); var who = new float[pos.Count * 4]; var how = new float[pos.Count * 4]; for (int i = 0; i < pos.Count; i++) { who[i * 4] = bone; how[i * 4] = 1; }
        Soldier.Surface(to, pos, nor, tan, uv, who, how, idx); to.SurfaceSetMaterial(to.GetSurfaceCount() - 1, skin);
    }
}

/// <summary>
/// Brings the left hand to a gun the clips were not made for: along the gun and then with the whole gun pulled in, if the arm is too short.
/// The way of holding comes from NoorArmory's test range (HoldWeapon.cs there), the numbers from AvatarLab's grip sheets.
/// </summary>
public sealed class Hold
{
    static readonly Quaternion Under = new(-0.4019f, 0.2711f, 0.4891f, -0.7251f); static readonly Vector3 Palm = new(0.0101f, 0.0016f, 0);
    readonly Skeleton3D sk; readonly Gun gun; readonly int socketR, socketL, upperR, lowerR, handR, upperL, lowerL, handL; readonly float reach; readonly Quaternion[] was = new Quaternion[6]; readonly int[] arms;
    public int Socket => socketR;
    /// <summary>How far the left hand ended up from where it belongs, in metres.</summary>
    public float Miss;

    public Hold(Skeleton3D s, Gun g)
    {
        sk = s; gun = g; socketR = s.FindBone("hand_r_socket"); socketL = s.FindBone("hand_l_socket"); upperR = s.FindBone("RightUpperArm"); lowerR = s.FindBone("RightLowerArm"); handR = s.FindBone("RightHand"); upperL = s.FindBone("LeftUpperArm"); lowerL = s.FindBone("LeftLowerArm"); handL = s.FindBone("LeftHand");
        arms = new[] { upperR, lowerR, handR, upperL, lowerL, handL }; reach = s.GetBonePosePosition(lowerL).Length() + s.GetBonePosePosition(handL).Length() - 0.002f;
    }

    public void Remember() { for (int i = 0; i < 6; i++) was[i] = sk.GetBonePoseRotation(arms[i]); }
    public void Forget() { for (int i = 0; i < 6; i++) sk.SetBonePoseRotation(arms[i], was[i]); }

    public void Reach()
    {
        Transform3D held = sk.GetBoneGlobalPose(socketR).Orthonormalized(), now = sk.GetBoneGlobalPose(socketL).Orthonormalized(), local = sk.GetBonePose(socketL).AffineInverse(); var axes = held.Basis;
        var goal = new Transform3D(axes * new Basis(Under), held * (gun.LeftGrip + Palm));
        // a hand that is nowhere near the gun is busy with something else, such as vaulting or falling
        float near = held.AffineInverse() * now.Origin is var p ? new Vector2(p.X, p.Y - gun.LeftGrip.Y).Length() + MathF.Max(0, MathF.Max(-p.Z, p.Z - 0.7f)) : 0, much = 1 - Mathf.SmoothStep(0.2f, 0.36f, near); if (much <= 0) return;

        Vector3 shoulder = sk.GetBoneGlobalPose(upperL).Origin, v = (goal * local).Origin - shoulder; float along = v.Dot(axes.Z), across = v.LengthSquared() - along * along;
        float slide = Mathf.Clamp(along - MathF.Sqrt(MathF.Max(0, reach * reach - across)), 0, MathF.Max(0, gun.LeftGrip.Z - 0.17f)); goal.Origin -= axes.Z * slide; v -= axes.Z * slide;
        if (much < 1) { goal = now.InterpolateWith(goal, much); v = (goal * local).Origin - shoulder; }
        float pull = Mathf.Clamp(v.Length() - reach, 0, 0.2f) * much;
        if (pull > 0) { var by = -v.Normalized() * pull; var to = sk.GetBoneGlobalPose(handR); to.Origin += by; goal.Origin += by; Bend(upperR, lowerR, handR, to); }
        Bend(upperL, lowerL, handL, goal * local); Miss = sk.GetBoneGlobalPose(socketL).Origin.DistanceTo(goal.Origin);
    }

    /// <summary>Turns an arm so that the hand is at `goal`, with the elbow on the side where the clip has it.</summary>
    void Bend(int upper, int lower, int hand, Transform3D goal)
    {
        Transform3D u = sk.GetBoneGlobalPose(upper), l = sk.GetBoneGlobalPose(lower); Vector3 a = u.Origin, b = l.Origin, c = sk.GetBoneGlobalPose(hand).Origin, to = goal.Origin - a;
        float ab = a.DistanceTo(b), bc = b.DistanceTo(c), d = Mathf.Clamp(to.Length(), MathF.Abs(ab - bc) + 0.001f, ab + bc - 0.0005f); Vector3 dir = to.Normalized(), side = b - a - dir * (b - a).Dot(dir); side = side.LengthSquared() < 1e-6f ? Vector3.Down : side.Normalized();
        float cos = Mathf.Clamp((ab * ab + d * d - bc * bc) / (2 * ab * d), -1, 1); Vector3 elbow = a + dir * (ab * cos) + side * (ab * MathF.Sqrt(1 - cos * cos)), wrist = a + dir * d;
        u.Basis = new Basis(new Quaternion((b - a).Normalized(), (elbow - a).Normalized())) * u.Basis; sk.SetBoneGlobalPose(upper, u); l = sk.GetBoneGlobalPose(lower);
        l.Basis = new Basis(new Quaternion((sk.GetBoneGlobalPose(hand).Origin - l.Origin).Normalized(), (wrist - l.Origin).Normalized())) * l.Basis; sk.SetBoneGlobalPose(lower, l);
        sk.SetBoneGlobalPose(hand, new Transform3D(goal.Basis.Orthonormalized(), sk.GetBoneGlobalPose(hand).Origin));
    }
}

/// <summary>Does the same for the arms in first person, every frame after the clip.</summary>
public partial class HoldLive : SkeletonModifier3D
{
    public Hold? Arms;
    public override void _ProcessModificationWithDelta(double delta) => Arms?.Reach();
}
