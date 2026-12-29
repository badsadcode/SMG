using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>A trooper the bugs have got: carried through the air by a moth, later wrapped in a cocoon near a nest.</summary>
public sealed class Captive
{
    public Unit Who = null!, Nest = null!; public Unit? Hauler; public Vector3 Home;
    /// <summary>Wrapped: in a cocoon. Left: seconds until the young have eaten him. Shell: what is left of the cocoon. Cut: 0 to 1, how far somebody next to it has opened it.</summary>
    public bool Wrapped; public float Left, Shell, Hurt, Cut, Age, Drop;
    public Vector3 Middle => Who.Pos + Vector3.Up * (Wrapped ? 1.1f : 0.3f + Who.High);
}

/// <summary>
/// Lantern moths snatch troopers, fly them to the nearest nest and wrap them up. A nest that has fed hatches a brood at once, and all its young are stronger from then on.
/// Shoot the moth down, or open the cocoon in time, and the trooper is back.
/// </summary>
public sealed partial class Battle
{
    public const float Digest = 45f, ShellHp = 160f, CutTime = 2.5f, Pause = 5f, Grit = 0.7f; public const int MostCaptives = 4, MostMeals = 4;
    public readonly List<Captive> Captives = new(); public int Snatched, Wrapped, Rescued, Eaten; float cryFor, grabFor;

    /// <summary>A moth has reached him: up and away, wounded or not. Never a player, and never one right after the other.</summary>
    bool Seize(Unit bug, Unit man)
    {
        if (man.Possessed || man.Jump != null || Captives.Count >= MostCaptives || grabFor > 0 || NearestNest(man.Pos) is not { } nest) return false;
        var home = man.Post; grabFor = Pause; man.Leave(); man.Selected = man.Panic = man.Backing = false; man.March = null; man.Patient = man.Target = man.Threat = null; man.DeadFor = 0; man.Moving = 0; man.Alight = man.Heat = 0;
        var c = man.Taken = new Captive { Who = man, Nest = nest, Hauler = bug, Home = home }; bug.Prize = c; bug.Hp += bug.MaxHp * Grit; Captives.Add(c); Snatched++; Fallen.Add(man); Grieve(man);
        if (cryFor <= 0) { cryFor = 14; Drops.News.Add("A moth has snatched a trooper! Shoot it down"); }
        return true;
    }

    Unit? NearestNest(Vector3 at) { Unit? best = null; float near = float.MaxValue; foreach (var u in Units) if (u.Kind == Kind.Nest && u.Alive && u.Pos.DistanceSquaredTo(at) is var d && d < near) { near = d; best = u; } return best; }

    /// <summary>What a moth with a prize does: home, slower than without him, and down next to the nest.</summary>
    Vector3 Haul(Unit u, Captive c, float dt)
    {
        Vector3 to = Flat(c.Nest.Pos - u.Pos); float d = to.Length(); Vector3 want = d > 10.5f ? to / d * Loaded : Vector3.Zero; Fly(u, want, d < 16 ? 1.6f : Cruise(u), dt);
        if (d > 10.5f || u.High > 2) return want;
        c.Hauler = null; u.Prize = null; u.Cooldown = 3; c.Who.High = 0; for (int i = 0; i < 8 && Captives.Exists(o => o != c && o.Wrapped && Flat(o.Who.Pos - c.Who.Pos).Length() < 2.4f); i++) c.Who.Pos = Ground.Snap(c.Nest.Pos + Flat(c.Who.Pos - c.Nest.Pos).Rotated(Vector3.Up, 0.25f)); c.Wrapped = true; Wrapped++; c.Left = Digest; c.Shell = ShellHp; return Vector3.Zero;
    }

    void Feed(float dt)
    {
        cryFor -= dt; grabFor -= dt;
        for (int i = Captives.Count - 1; i >= 0; i--)
        {
            var c = Captives[i]; var man = c.Who; c.Age += dt; c.Hurt = MathF.Max(0, c.Hurt - dt * 4); man.DeadFor = MathF.Min(3, man.DeadFor + dt);
            if (!c.Nest.Alive) { if (c.Wrapped || NearestNest(man.Pos) is not { } other) { Release(c); continue; } c.Nest = other; }
            if (!c.Wrapped)
            {
                if (c.Hauler is not { Alive: true } bug) { c.Drop += dt * 14; man.High -= c.Drop * dt; if (man.High <= 0) Release(c); continue; } // shot down: he falls first
                man.Pos = bug.Pos; man.High = MathF.Max(0, bug.High - Hang); man.Yaw = Mathf.LerpAngle(man.Yaw, bug.Yaw + 1.2f, 0.15f); continue;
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
        Captives.Remove(c); var man = c.Who; if (c.Hauler != null) c.Hauler.Prize = null; man.Taken = null; man.DeadFor = 0; man.High = 0; man.Hp = MathF.Max(man.Hp - (c.Drop > 0 ? 20 : 0), man.MaxHp * 0.4f); man.Nerve = 1; man.Clip = ""; Rescued++; if (c.Wrapped) Splats.Add(man.Pos + Vector3.Up);
        man.Pos = Ground.Snap(Paths.Free(man.Pos)); Command(new List<Unit> { man }, Order.Run, c.Home); Drops.News.Add("Trooper rescued");
    }

    /// <summary>What a player's ray hits first among the cocoons.</summary>
    public Captive? TraceCocoon(Vector3 from, Vector3 dir, ref float reach)
    {
        Captive? best = null; foreach (var c in Captives) if (c.Wrapped && Terrain.Sphere(from, dir, c.Middle, 0.95f, reach) is var t && t < reach) { reach = t; best = c; }
        return best;
    }
}
