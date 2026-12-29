using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>What a player on foot can tell the squad, see the wheel on V in Main.cs.</summary>
public enum Shout { Go, Cover, Follow, Shoot }

/// <summary>Orders from first person. They go to the player's squad, or to whoever stands near if he has none.</summary>
public sealed partial class Battle
{
    const float SuppressFor = 9f, Wide = 10f;
    Vector3 heading = Vector3.Forward, heroWas, trailTo; Paths.Field? trail; float trailAge;

    public List<Unit> Squad(Unit hero)
    {
        var men = hero.Squad < 0 ? new List<Unit>() : Units.Where(u => !u.Bug && u.Alive && u != hero && u.Squad == hero.Squad).ToList();
        return men.Count > 0 ? men : Units.Where(u => !u.Bug && u.Alive && u != hero && Flat(u.Pos - hero.Pos).Length() < 25).OrderBy(u => u.Pos.DistanceSquaredTo(hero.Pos)).Take(10).ToList();
    }

    /// <summary>Returns how many heard it.</summary>
    public int Give(Unit hero, Shout what, Vector3 at, Unit? prey = null)
    {
        var men = Squad(hero); if (men.Count == 0) return 0; at = Ground.Snap(at); Vector3 mid = Vector3.Zero; foreach (var u in men) mid += u.Pos / men.Count;
        switch (what)
        {
            case Shout.Go: Command(men, prey != null ? Order.Attack : Order.Advance, at, prey); break;
            case Shout.Follow:
                heading = new Basis(Vector3.Up, hero.Yaw).Z; heroWas = hero.Pos; trail = null; int n = 0;
                foreach (var u in men.OrderBy(Rank)) { Ready(u); u.Leave(); u.Guide = hero; int row = n / 4, k = n % 4; u.Slot = new Vector3(new[] { -2.4f, 2.4f, -5f, 5f }[k], 0, -1.6f - row * 2.4f - k / 2 * 0.8f); n++; }
                break;
            default:
                // from where they are if they can reach it, otherwise closer first
                Vector3 way = Flat(at - mid); float reach = what == Shout.Shoot ? 24 : 27;
                if (way.Length() > reach) Command(men, what == Shout.Shoot ? Order.Run : Order.Advance, at - way.Normalized() * (reach - 4), null, way);
                else foreach (var u in men) { Ready(u); if (u.Cover == null) u.Post = u.Goal = u.Pos; u.Facing = MathF.Atan2(at.X - u.Pos.X, at.Z - u.Pos.Z); }
                foreach (var u in men) { u.Ward = at; u.Suppress = what == Shout.Shoot ? SuppressFor : 0; }
                break;
        }
        return men.Count;
    }

    /// <summary>Drops everything it was doing, like Command does.</summary>
    static void Ready(Unit u) { Forget(u); u.Order = Order.Guard; u.March = null; u.Target = u.Patient = null; u.Think = 0; u.Stuck = 0; u.Panic = false; u.Nerve = MathF.Max(u.Nerve, 0.7f); u.Steady = 10; u.Facing = null; }
    static void Forget(Unit u) { u.Guide = null; u.Ward = null; u.Suppress = 0; }

    /// <summary>Which way the player goes. Looking round does not count, or everybody would run in circles behind him.</summary>
    void Heed(float dt)
    {
        trailAge += dt; if (Hero is not { } h) return;
        Vector3 step = Flat(h.Pos - heroWas); if (step.Length() < 0.6f) return; heroWas = h.Pos; heading = (heading + step.Normalized() * 0.35f).Normalized(); if (!heading.IsFinite() || heading == Vector3.Zero) heading = step.Normalized();
    }

    /// <summary>Stays with the player: shoots while it is near its place, runs when it falls behind. Null: nothing to do about it now.</summary>
    Vector3? Tail(Unit u, bool busy)
    {
        if (u.Guide is not { Alive: true, Possessed: true } g) { Forget(u); Settle(u, u.Pos); return null; }
        var ahead = new Basis(Vector3.Up, MathF.Atan2(heading.X, heading.Z)); u.Post = u.Goal = g.Pos + ahead * u.Slot; Vector3 to = Flat(u.Post - u.Pos); float d = to.Length();
        if (d < (busy ? 9 : u.Moving > 0.2f ? 0.7f : 2.2f)) return busy ? null : Vector3.Zero;
        float speed = u.Speed * (d > 5 ? 1.5f : 1); if (d < 7 || Paths.Straight(u.Pos, u.Post)) return to / d * speed;
        if (trail == null || trailAge > 2 && Flat(trailTo - g.Pos).Length() > 6) { trail = Paths.To(g.Pos); trailTo = g.Pos; trailAge = 0; } // one way for all of them
        return Walk(u, trail.Next(u.Pos), speed);
    }

    /// <summary>Fires at a place whether there is something in it or not. True while it does.</summary>
    bool Pepper(Unit u, Gear gear, float dt)
    {
        if (u.Suppress <= 0 || u.Ward is not { } at || u.Order != Order.Guard || u.Threat is { Alive: true }) return false;
        u.Suppress -= dt; Vector3 to = Flat(at - u.Pos); float far = to.Length(); if (far > gear.Range * 1.25f || u.Role == Role.Flamer && far > gear.Range) return false;
        Face(u, to, 0.2f); if (u.Cooldown > 0) return true;
        u.Cooldown = gear.Every * (0.82f + rng.NextSingle() * 0.36f); u.Fired = 0; Vector3 spot = Ground.Snap(at + new Vector3(rng.NextSingle() - 0.5f, 0, rng.NextSingle() - 0.5f) * 7) + Vector3.Up * 0.4f, from = Muzzle(u);
        if (u.Role == Role.Flamer) { Spray(from, spot - from, gear.Range + 1, Touch, false); return true; }
        if (u.Role == Role.Grenadier && u.Lob <= 0 && far is > 9 and < 26) { u.Lob = 9; if (!Friends(at, 6)) Lob(u, at); }
        Vector3 dir = (spot - from).Normalized(); float reach = Ground.Cast(from, dir, from.DistanceTo(spot) + 4); var hit = Trace(from, dir, ref reach); Shots.Add(new Shot(from, from + dir * reach, false)); if (hit != null) Hurt(hit, gear.Damage, dir); return true;
    }

    /// <summary>Whoever watches a place shoots at what is in it first, but never ignores what is close.</summary>
    Unit? Watched(Unit u, Gear gear)
    {
        if (u.Ward is not { } at || u.Order != Order.Guard) return null;
        Unit? best = null; float near = float.MaxValue; int ci = Axis(at.X), cj = Axis(at.Z);
        for (int j = Math.Max(0, cj - 2); j <= Math.Min(Cells - 1, cj + 2); j++) for (int i = Math.Max(0, ci - 2); i <= Math.Min(Cells - 1, ci + 2); i++) foreach (var o in grid[j * Cells + i])
            if (o.Bug && Flat(o.Pos - at).Length() < Wide + o.Radius && o.Pos.DistanceTo(u.Pos) is var d && d < gear.Range && d < near && Sees(u, o)) { near = d; best = o; }
        return best == null ? null : Nearest(u.Pos, Eye(u), 8, true) ?? best;
    }
}
