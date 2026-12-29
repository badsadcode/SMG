using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>A trooper who is down but not dead: dragged along by a bug, later wrapped in a cocoon near a nest.</summary>
public sealed class Captive
{
    public Unit Who = null!, Nest = null!; public Unit? Hauler; public Vector3 Home;
    /// <summary>Wrapped: in a cocoon. Left: seconds until the young have eaten him. Shell: what is left of the cocoon. Cut: 0 to 1, how far somebody next to it has opened it.</summary>
    public bool Wrapped; public float Left, Shell, Hurt, Cut, Age;
    public Vector3 Middle => Who.Pos + Vector3.Up * (Wrapped ? 1.1f : 0.3f);
}

/// <summary>
/// Skitters drag wounded troopers off to the nearest nest and wrap them up. A nest that has fed hatches a brood at once, and all its young are stronger from then on.
/// Kill the one that drags, or open the cocoon in time, and the trooper is back.
/// </summary>
public sealed partial class Battle
{
    public const float Digest = 45f, ShellHp = 160f, CutTime = 2.5f; public const int MostCaptives = 4, MostMeals = 4;
    /// <summary>How likely a deadly bite becomes a kidnapping. Tests set it to 0 or 1.</summary>
    public float Greed = 0.35f;
    public readonly List<Captive> Captives = new(); public int Rescued, Eaten; float cryFor;

    /// <summary>This bite would kill him. Take him along instead?</summary>
    bool Seize(Unit bug, Unit man, float bite)
    {
        if (bug.Kind != Kind.Skitter || man.Possessed || man.Jump != null || Captives.Count >= MostCaptives || man.Hp > bite * (man.Trenched || man.Kneel ? 0.5f : 1) || rng.NextSingle() >= Greed || NearestNest(man.Pos) is not { } nest) return false;
        var home = man.Post; man.Leave(); man.Selected = man.Panic = man.Backing = false; man.March = null; man.Patient = man.Target = man.Threat = null; man.Hp = 1; man.DeadFor = 0; man.Moving = 0; man.Alight = man.Heat = 0;
        var c = man.Taken = new Captive { Who = man, Nest = nest, Hauler = bug, Home = home }; bug.Prize = c; Captives.Add(c); Fallen.Add(man); Bleeds.Add(new Bleed(man.Middle, Flat(man.Pos - bug.Pos), 1, false, man, false)); Grieve(man);
        if (cryFor <= 0) { cryFor = 14; Drops.News.Add("They are dragging a trooper away! Kill the one that drags"); }
        return true;
    }

    Unit? NearestNest(Vector3 at) { Unit? best = null; float near = float.MaxValue; foreach (var u in Units) if (u.Kind == Kind.Nest && u.Alive && u.Pos.DistanceSquaredTo(at) is var d && d < near) { near = d; best = u; } return best; }

    /// <summary>What a bug with a prize does: home, not very fast. The man slides along behind it.</summary>
    Vector3 Haul(Unit u, Captive c)
    {
        if (c.Age < 0.9f) return Vector3.Zero; // he has to fall first
        Vector3 to = Flat(c.Nest.Pos - u.Pos); if (to.Length() > 10.5f) return to.Normalized() * u.Speed * 0.5f;
        c.Hauler = null; u.Prize = null; c.Wrapped = true; c.Left = Digest; c.Shell = ShellHp; return Vector3.Zero;
    }

    void Feed(float dt)
    {
        cryFor -= dt;
        for (int i = Captives.Count - 1; i >= 0; i--)
        {
            var c = Captives[i]; var man = c.Who; c.Age += dt; c.Hurt = MathF.Max(0, c.Hurt - dt * 4); man.DeadFor = MathF.Min(3, man.DeadFor + dt);
            if (!c.Nest.Alive) { if (c.Wrapped || NearestNest(man.Pos) is not { } other) { Release(c); continue; } c.Nest = other; }
            if (!c.Wrapped)
            {
                if (c.Hauler is not { Alive: true } bug) { Release(c); continue; }
                Vector3 off = Flat(man.Pos - bug.Pos); float d = off.Length(); if (c.Age > 0.9f && d > 1.5f) man.Pos = bug.Pos + off / d * 1.5f;
                if (d > 0.1f && c.Age > 0.9f) man.Yaw = Mathf.LerpAngle(man.Yaw, MathF.Atan2(-off.X, -off.Z), 0.1f); man.Pos = Ground.Snap(man.Pos); continue;
            }
            bool help = false; foreach (var u in grid[CellOf(man.Pos)]) if (!u.Bug && u.Alive && u.Pos.DistanceTo(man.Pos) < 3) { help = true; break; }
            c.Cut = help ? c.Cut + dt / CutTime : MathF.Max(0, c.Cut - dt / CutTime); if (c.Cut >= 1 || c.Shell <= 0) { Release(c); continue; }
            if ((c.Left -= dt) > 0) continue;
            Captives.RemoveAt(i); Eaten++; man.Taken = null; man.Hp = 0; man.DeadFor = 99; var nest = c.Nest; nest.Might = Math.Min(MostMeals, nest.Might + 1); Splats.Add(man.Pos + Vector3.Up);
            Drops.News.Add(nest.Might == 1 ? "A nest has fed: its young will be stronger" : "A nest has fed again: its young grow even stronger"); if (!Calm) for (int k = 0; k < 3; k++) if (Bugs < MaxBugs) Hatch(nest);
        }
    }

    /// <summary>Free again: he gets up, weak, and runs back to where he belongs.</summary>
    void Release(Captive c)
    {
        Captives.Remove(c); var man = c.Who; if (c.Hauler != null) c.Hauler.Prize = null; man.Taken = null; man.DeadFor = 0; man.Hp = man.MaxHp * 0.4f; man.Nerve = 1; man.Clip = ""; Rescued++; if (c.Wrapped) Splats.Add(man.Pos + Vector3.Up);
        man.Pos = Ground.Snap(Paths.Free(man.Pos)); Command(new List<Unit> { man }, Order.Run, c.Home); Drops.News.Add("Trooper rescued");
    }

    /// <summary>What a player's ray hits first among the cocoons.</summary>
    public Captive? TraceCocoon(Vector3 from, Vector3 dir, ref float reach)
    {
        Captive? best = null; foreach (var c in Captives) if (c.Wrapped && Terrain.Sphere(from, dir, c.Middle, 0.95f, reach) is var t && t < reach) { reach = t; best = c; }
        return best;
    }
}
