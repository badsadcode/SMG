using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// Dying bugs that tumble: the body and every limb is a piece in Godot's physics, tied together at the joints. Only so many tumble at once
/// (Options, Effects). One that lies still leaves the physics and is just drawn, so a field full of dead bugs costs next to nothing.
/// The battle knows nothing about this; it only looks different.
/// </summary>
public partial class Ragdolls : Node3D
{
    const float Longest = 5f, Farthest = 110f; const int NewInOneFrame = 3;
    static int MostTumbling => new[] { 0, 12, 30, 60 }[Settings.Ragdolls.Index];

    sealed class Doll { public Unit Who = null!; public Node3D? Loose; public RigidBody3D[] Bodies = null!; public Transform3D[] Lies = null!; public float Age, Calm, Ground; public bool Fresh = true; }
    /// <summary>One kind of bug: a MultiMesh, a shape and a joint for each piece. Piece 0 is the body.</summary>
    sealed class Cast { public MultiMesh[] Drawn = null!; public Shape3D[] Shapes = null!; public Vector3[] Joints = null!; public Vector3[] Out = null!; public float Weight; public Vector3 Middle; public readonly List<Doll> Dolls = new(); }

    readonly Dictionary<Kind, Cast> casts = new(); readonly List<Unit> waiting = new(); readonly Terrain land = null!; readonly PhysicsMaterial skin = new() { Friction = 0.85f, Bounce = 0.05f };
    /// <summary>Makes the ground solid around a place, see RuinView.</summary>
    public Action<Vector3> Floor = _ => { };
    public int Tumbling { get; private set; }
    public int Lying { get { int n = 0; foreach (var c in casts.Values) n += c.Dolls.Count; return n - Tumbling; } }

    public Ragdolls() { }
    public Ragdolls(Terrain t) { land = t; }

    public void Add(Kind kind, List<(ArrayMesh Mesh, Vector3 Joint)> pieces, float weight, int most, Func<Mesh, int, MultiMesh> show)
    {
        var c = casts[kind] = new Cast { Weight = weight, Drawn = new MultiMesh[pieces.Count], Shapes = new Shape3D[pieces.Count], Joints = new Vector3[pieces.Count], Out = new Vector3[pieces.Count] };
        for (int i = 0; i < pieces.Count; i++)
        {
            var (mesh, joint) = pieces[i]; c.Drawn[i] = show(mesh, most); c.Shapes[i] = mesh.CreateConvexShape(true, true); c.Joints[i] = joint;
            Vector3 mid = mesh.GetAabb().GetCenter(); if (i == 0) c.Middle = mid; c.Out[i] = mid.LengthSquared() > 0.001f ? mid.Normalized() : Vector3.Up;
        }
    }

    /// <summary>This one just died. False: no room, or too far away to see, and it falls over the simple way.</summary>
    public void Drop(Unit u) { if (MostTumbling > 0 && casts.ContainsKey(u.Kind)) waiting.Add(u); }

    void Begin(Unit u, Cast c)
    {
        Vector3 blow = u.Blow, away = blow.LengthSquared() > 0.001f ? blow.Normalized() : Vector3.Zero, ahead = new Basis(Vector3.Up, u.Yaw).Z;
        bool heavy = u.Kind is Kind.Brute or Kind.Scorcher; float R() => GD.Randf() - 0.5f;
        // where it was going, what threw it, and the last shot
        Vector3 speed = ahead * u.Moving * u.Speed * 0.6f + (heavy ? Vector3.Zero : u.Fling * 0.9f) + blow * (heavy ? 1.6f : 4.5f) + Vector3.Up * (u.Kind == Kind.Brute ? 3.2f : u.Kind == Kind.Scorcher ? 5.5f : u.Charred ? 0.6f : 1.8f);
        Vector3 spin = Vector3.Up.Cross(away + Battle.Flat(u.Fling) * 0.08f) * (heavy ? 1.4f : 5f) + new Vector3(R(), R(), R()) * (heavy ? 1.8f : 4f);
        if (u.Kind == Kind.Brute) spin += ahead * (R() > 0 ? 1.6f : -1.6f); // rolls over to one side, or it would just stay on its feet
        var from = new Transform3D(new Basis(Vector3.Up, u.Yaw), u.Pos + Vector3.Up * (u.Air + u.High + 0.12f)); Floor(u.Pos);
        var d = new Doll { Who = u, Loose = new Node3D(), Bodies = new RigidBody3D[c.Shapes.Length], Lies = new Transform3D[c.Shapes.Length] }; AddChild(d.Loose);
        for (int i = 0; i < d.Bodies.Length; i++)
        {
            // layer 2 sees the ground and the rubble, but not other dead bugs: that is what would cost a lot
            var b = d.Bodies[i] = new RigidBody3D { Transform = from * new Transform3D(Basis.Identity, c.Joints[i]), CollisionLayer = 2, CollisionMask = 1, Mass = c.Weight * (i == 0 ? 1 : 0.07f), PhysicsMaterialOverride = skin, LinearDamp = 0.15f, AngularDamp = i == 0 ? 1.2f : 2.5f, LinearVelocity = speed + spin.Cross(from.Basis * c.Joints[i]), AngularVelocity = spin };
            b.AddChild(new CollisionShape3D { Shape = c.Shapes[i] }); d.Loose.AddChild(b); d.Lies[i] = b.Transform;
            if (i == 0) continue;
            Vector3 x = from.Basis * c.Out[i], y = x.Cross(MathF.Abs(x.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
            var joint = new ConeTwistJoint3D { Transform = new Transform3D(new Basis(x, y, x.Cross(y)), b.Position), SwingSpan = u.Kind == Kind.Brute ? 1.6f : 1.15f, TwistSpan = 0.5f }; d.Loose.AddChild(joint); joint.NodeA = joint.GetPathTo(d.Bodies[0]); joint.NodeB = joint.GetPathTo(b);
        }
        c.Dolls.Add(d); Tumbling++; u.Lies = u.Pos;
    }

    void Rest(Doll d)
    {
        d.Loose!.QueueFree(); d.Loose = null; d.Bodies = null!; Tumbling--; d.Fresh = true; Vector3 p = d.Lies[0].Origin; d.Ground = land.Height(p.X, p.Z);
    }

    /// <summary>Call after the battle has moved and before its list of blasts is empty.</summary>
    public void Tick(Battle battle, float dt, Vector3 ear)
    {
        foreach (var blast in battle.Blasts)
            foreach (var c in casts.Values) foreach (var d in c.Dolls)
            {
                if (d.Loose == null || d.Who.Pos.DistanceTo(blast.At) > blast.Size * 1.5f + 12) continue;
                foreach (var b in d.Bodies) { Vector3 off = b.Position - blast.At; float near = 1 - off.Length() / (blast.Size * 1.3f); if (near > 0) { b.LinearVelocity += (off.Normalized() + Vector3.Up * 0.5f) * near * 11; d.Calm = 0; } }
            }
        waiting.RemoveAll(u => u.DeadFor > 0.2f || u.Lies != null || u.Pos.DistanceSquaredTo(ear) > Farthest * Farthest); int begun = 0;
        if (waiting.Count > 1) waiting.Sort((a, b) => a.Pos.DistanceSquaredTo(ear).CompareTo(b.Pos.DistanceSquaredTo(ear)));
        while (waiting.Count > 0 && begun < NewInOneFrame)
        {
            var u = waiting[0]; waiting.RemoveAt(0); var c = casts[u.Kind];
            if (Tumbling >= MostTumbling && !MakeRoom() || c.Dolls.Count >= c.Drawn[0].InstanceCount) continue;
            Begin(u, c); begun++;
        }
        foreach (var c in casts.Values)
        {
            for (int i = c.Dolls.Count - 1; i >= 0; i--)
            {
                var d = c.Dolls[i];
                if (d.Who.DeadFor > 39.8f) { if (d.Loose != null) Rest(d); c.Dolls[i] = c.Dolls[^1]; c.Dolls[i].Fresh = true; c.Dolls.RemoveAt(c.Dolls.Count - 1); continue; }
                if (d.Loose != null)
                {
                    d.Age += dt; bool still = true;
                    for (int k = 0; k < d.Bodies.Length; k++) { var b = d.Bodies[k]; d.Lies[k] = b.Transform; if (b.LinearVelocity.LengthSquared() > 0.09f || b.AngularVelocity.LengthSquared() > 0.8f) still = false; }
                    Vector3 p = d.Lies[0] * c.Middle; d.Who.Lies = p; Floor(p); d.Calm = still ? d.Calm + dt : 0; d.Fresh = true;
                    if (dt > 0 && (d.Calm > 0.35f || d.Age > Longest || p.Y < land.Height(p.X, p.Z) - 3)) Rest(d);
                }
            }
            for (int i = 0; i < c.Dolls.Count; i++)
            {
                // the ground under a body that lies still can still be blown away, and in the end the body sinks into it
                var d = c.Dolls[i]; bool dug = d.Loose == null && battle.Ground.Fresh.Count > 0, sinking = d.Who.DeadFor > 34; if (!d.Fresh && !dug && !sinking) continue;
                if (dug) { Vector3 p = d.Lies[0].Origin; float g = land.Height(p.X, p.Z), by = g - d.Ground; d.Ground = g; if (by != 0) for (int k = 0; k < d.Lies.Length; k++) d.Lies[k].Origin.Y += by; }
                Vector3 down = Vector3.Down * Math.Max(0, d.Who.DeadFor - 34) * 0.35f; d.Fresh = false;
                for (int k = 0; k < d.Lies.Length; k++) { c.Drawn[k].SetInstanceTransform(i, d.Lies[k].Translated(down)); c.Drawn[k].SetInstanceCustomData(i, new Color(0, 0, 0, d.Who.Charred ? 2 : 1)); }
            }
            foreach (var m in c.Drawn) m.VisibleInstanceCount = c.Dolls.Count;
        }
    }

    /// <summary>Too many: the one that has tumbled longest stays as it lies, if it is down.</summary>
    bool MakeRoom()
    {
        Doll? old = null; foreach (var c in casts.Values) foreach (var d in c.Dolls) if (d.Loose != null && d.Age > 1.2f && (old == null || d.Age > old.Age) && d.Lies[0].Origin is var p && p.Y < land.Height(p.X, p.Z) + 1.6f) old = d;
        if (old == null) return false; Rest(old); return true;
    }
}
