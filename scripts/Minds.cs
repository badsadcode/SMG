using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>
/// What a trooper decides alone. The commander says where; from there a trooper takes cover, keeps its distance, goes to help whoever is
/// attacked nearby, steps out of the way of what is about to land, and comes back afterwards. It never leaves for another place by itself.
/// </summary>
public sealed partial class Battle
{
    /// <summary>How far somebody on guard goes from where it was sent, how far away it hears a fight, and how far panic carries it.</summary>
    public const float Leash = 15f, Hearing = 38f, Flight = 26f; const float VaultTime = 0.85f;

    /// <summary>Everybody who got the same order: one way for all, how far they are on average, and where they last met bugs.</summary>
    public sealed class March { public Paths.Field Way = null!; public Vector3 Contact; public float Till, Left; public int Count; internal float Sum; }
    readonly List<March> marches = new(); readonly List<(Vector3 At, float Till)> alarms = new(); readonly List<(Vector3 At, float Reach)> danger = new(); float plan;
    public Paths Paths = null!;

    /// <summary>Once a step, before anybody thinks.</summary>
    void Plan(float dt)
    {
        danger.Clear();
        foreach (var s in Shells)
        {
            if (s.Bounces || s.Wait > 0.4f || s.Speed.Y > 0) continue;
            float high = s.Pos.Y - Ground.Height(s.Pos.X, s.Pos.Z), t = (s.Speed.Y + MathF.Sqrt(s.Speed.Y * s.Speed.Y + 28 * MathF.Max(0, high))) / 14f; if (t < 1.3f) danger.Add((s.Pos + s.Speed * t, s.Size * (s.Glob ? 1 : 0.8f) + 0.9f));
        }
        alarms.RemoveAll(a => a.Till < Time);
        if ((plan -= dt) > 0) return;
        plan = 0.5f; foreach (var m in marches) { m.Sum = 0; m.Count = 0; }
        foreach (var u in Units) if (u.Alive && u.March is { } m && u.Order is Order.Advance or Order.Run or Order.Attack && u.March.Way.Left(u.Pos) is var left && float.IsFinite(left)) { u.March.Sum += left; u.March.Count++; }
        marches.RemoveAll(m => m.Count == 0); foreach (var m in marches) { m.Left = m.Sum / m.Count; m.Way.Renew(); }
        Works.TakeCover();
    }

    void Report(Unit u)
    {
        if (u.Target is not { } t || t.Kind == Kind.Nest) return;
        if (u.March != null) { u.March.Contact = t.Pos; u.March.Till = Time + 1.5f; }
        for (int i = 0; i < alarms.Count; i++) if (alarms[i].At.DistanceSquaredTo(t.Pos) < 100) { alarms[i] = (t.Pos, Time + 2.5f); return; }
        alarms.Add((t.Pos, Time + 2.5f));
    }

    Vector3 ThinkTrooper(Unit u, float dt)
    {
        var gear = Gear.Of(u.Role); u.Backing = false;
        if (u.Panic) return Flee(u);
        if (u.Target is { Alive: false }) { if (u.Order == Order.Attack) Settle(u, u.Pos); u.Target = null; }
        if (u.Think <= 0)
        {
            u.Think = 0.3f; if (u.Order != Order.Attack) u.Target = Choose(u, gear); Report(u);
            u.Threat = Nearest(u.Pos, Eye(u), gear.Keep + 4, true); if (u.Threat?.Kind == Kind.Nest) u.Threat = null;
            u.Direct = u.March == null || Flat(u.Goal - u.Pos).Length() is var g && (g < 5 || g < 45 && Paths.Straight(u.Pos, u.Goal));
        }
        if (u.Order != Order.Hold && u.Variety > 0.25f) foreach (var (at, reach) in danger) if (Flat(u.Pos - at) is var off && off.Length() < reach) return (off.LengthSquared() > 0.01f ? off.Normalized() : new Basis(Vector3.Up, u.Yaw).X) * u.Speed * 1.15f; // the quick ones see it coming

        bool inRange = u.Target != null && Flat(u.Target.Pos - u.Pos).Length() < gear.Range + u.Target.Radius && (u.Order != Order.Attack || Sees(u, u.Target));
        if (u.Order == Order.Attack && u.Target != null && !inRange) return Walk(u, u.Target.Pos, u.Speed);
        if (inRange && u.Order != Order.Run) { Engage(u, gear); return u.Order == Order.Hold ? Vector3.Zero : KeepAway(u, gear); }

        switch (u.Order)
        {
            case Order.Advance or Order.Run:
                Vector3 to = Flat(u.Goal - u.Pos); float d = to.Length(); u.Stuck = d < 5 && u.Pos.DistanceTo(u.Last) < u.Speed * dt * 0.3f ? u.Stuck + dt : 0; u.Last = u.Pos;
                if (d < 0.9f || u.Stuck > 1.2f) { Settle(u, d < 0.9f ? u.Goal : u.Pos); return Vector3.Zero; }
                if (u.Order == Order.Advance && u.March is { } m)
                {
                    // friends have met bugs: help them instead of walking on past
                    if (m.Till > Time && Flat(m.Contact - u.Pos) is var there && there.Length() is var far && far < Hearing + 12) return far < 13 ? Vector3.Zero : Walk(u, m.Contact, u.Speed);
                    if (m.Count > 5 && m.Way.Left(u.Pos) < m.Left - 9) return Along(u) * u.Speed * 0.5f; // too far in front
                }
                return Along(u) * u.Speed;
            case Order.Guard: return Guard(u, gear, dt);
            default: return Vector3.Zero;
        }
    }

    /// <summary>Nothing to shoot at from here. In order: mend, help, go back to the post.</summary>
    Vector3 Guard(Unit u, Gear gear, float dt)
    {
        if (u.Role == Role.Medic && u.Patient is { Alive: true } p && p.Hp < p.MaxHp * 0.75f && Flat(p.Pos - u.Post).Length() < Leash + 6) return Flat(p.Pos - u.Pos).Length() < 4 ? Vector3.Zero : Walk(u, p.Pos, u.Speed);
        if (u.Cover == null)
        {
            Vector3? call = null; float near = Hearing; foreach (var (at, _) in alarms) if (Flat(at - u.Post).Length() is var d && d < near) { near = d; call = at; }
            if (call is { } fight)
            {
                Vector3 way = Flat(fight - u.Pos); if (way.Length() < 12 || Flat(u.Pos + way.Normalized() - u.Post).Length() > Leash) { Face(u, way, 0.1f); return Vector3.Zero; }
                return Walk(u, fight, u.Speed * 0.85f);
            }
        }
        Vector3 place = u.Cover?.Spot ?? u.Post, back = Flat(place - u.Pos); float off = back.Length();
        if (off < (u.Moving > 0.2f ? 0.5f : 1.6f)) { u.Stuck = 0; if (u.Cover is { } c) Face(u, c.Site.Turn.Z, 0.08f); return Vector3.Zero; }
        u.Stuck = u.Pos.DistanceTo(u.Last) < u.Speed * dt * 0.3f ? u.Stuck + dt : 0; u.Last = u.Pos; if (u.Stuck > 2) { u.Stuck = 0; if (u.Cover != null) u.Leave(); u.Post = u.Pos; }
        return Walk(u, place, u.Speed * 0.8f);
    }

    /// <summary>Backs away from what comes too near, still shooting. Whoever has cover stays in it.</summary>
    Vector3 KeepAway(Unit u, Gear gear)
    {
        if (u.Threat is not { Alive: true } t || (u.Trenched || u.Kneel) && u.Hp > u.MaxHp * 0.35f) return Vector3.Zero;
        Vector3 off = Flat(u.Pos - t.Pos); float d = off.Length() - t.Radius, keep = gear.Keep * (u.Hp < u.MaxHp * 0.4f ? 1.5f : 1); if (d > keep + (u.Moving > 0.2f ? 2 : 0) || d < 0.1f) return Vector3.Zero;
        Vector3 way = off.Normalized(); if (u.Order == Order.Guard && Flat(u.Pos + way * 2 - u.Post).Length() > Leash) return Vector3.Zero;
        u.Backing = true; return way * u.Speed * 0.62f;
    }

    void Engage(Unit u, Gear gear)
    {
        Face(u, u.Target!.Pos - u.Pos, 0.2f); if (u.Cooldown > 0) return;
        u.Cooldown = gear.Every * (0.82f + rng.NextSingle() * 0.36f); u.Fired = 0; float far = u.Pos.DistanceTo(u.Target.Pos);
        bool hit = rng.NextSingle() < gear.Aim - far * 0.011f - (u.Moving > 0.3f ? 0.12f : 0) || u.Target.Kind != Kind.Skitter;
        Vector3 aim = u.Target.Middle + (hit ? Vector3.Zero : new Vector3(rng.NextSingle() - 0.5f, rng.NextSingle() - 0.3f, rng.NextSingle() - 0.5f) * 2.5f);
        Shots.Add(new Shot(Muzzle(u), aim, false)); if (hit) Hurt(u.Target, gear.Damage, aim - u.Pos);
        if (u.Role == Role.Grenadier && u.Lob <= 0 && far is > 9f and < 26f) { u.Lob = 1; if (Company(u.Target.Pos, 4.5f) >= 4) { u.Lob = 8f + rng.NextSingle() * 3f; Lob(u, u.Target.Pos); } }
    }

    /// <summary>Marksmen look for the big ones first, everybody else takes the nearest.</summary>
    Unit? Choose(Unit u, Gear gear)
    {
        if (u.Role != Role.Marksman) return Nearest(u.Pos, Eye(u), gear.Range, true);
        Unit? best = null; float near = float.MaxValue;
        foreach (var o in Units) if (o.Alive && o.Kind is Kind.Slinger or Kind.Brute && o.Alive && o.Pos.DistanceTo(u.Pos) is var d && d < gear.Range && d + (o.Kind == Kind.Brute ? 12 : 0) < near && Sees(u, o)) { near = d + (o.Kind == Kind.Brute ? 12 : 0); best = o; }
        var close = Nearest(u.Pos, Eye(u), best == null ? gear.Range : 12, true); return close ?? best;
    }

    // ---- walking ----

    Vector3 Along(Unit u) { Vector3 to = Flat((u.Direct ? u.Goal : u.March!.Way.Next(u.Pos)) - u.Pos); return to.LengthSquared() < 0.01f ? Vector3.Zero : to.Normalized(); }
    static Vector3 Walk(Unit u, Vector3 to, float speed) { to = Flat(to - u.Pos); return to.LengthSquared() < 0.01f ? Vector3.Zero : to.Normalized() * speed; }

    /// <summary>This is the place to guard from now on.</summary>
    static void Settle(Unit u, Vector3 at) { u.Order = Order.Guard; u.Post = u.Goal = at; u.March = null; u.Stuck = 0; }

    /// <summary>Jumps over sandbags or another low thing right in front, if there is room to land.</summary>
    public bool Vault(Unit u, Vector3 want)
    {
        if (u.Jump != null || want.Length() < 1.2f || u.Fling != Vector3.Zero) return false;
        Vector3 way = Flat(want).Normalized();
        foreach (var k in Ground.Near(u.Pos))
        {
            Vector3 off = Flat(k.Pos - u.Pos); float ahead = off.Dot(way); if (ahead <= 0 || ahead > 1.6f || (off - way * ahead).Length() > k.Radius + 0.1f || !Paths.Jumpable(k)) continue;
            Vector3 across = way; float far = ahead;
            if (k.Owner is { Kind: Work.Sandbags } bags) { across = bags.Turn.Z; float side = across.Dot(way); if (MathF.Abs(side) < 0.4f) continue; across *= MathF.Sign(side); far = MathF.Abs(bags.Local(u.Pos).Z); }
            Vector3 over = u.Pos + across * far, land = over + across * (k.Radius + 1.25f); if (MathF.Abs(land.X) > Terrain.Playable || MathF.Abs(land.Z) > Terrain.Playable) continue;
            bool room = true; foreach (var o in Ground.Near(land)) if (!o.Field && Flat(o.Pos - land).Length() < o.Radius + 0.4f) { room = false; break; }
            if (!room) continue;
            u.Jump = new Leap(u.Pos, over, land); u.Jumped = 0; u.Kneel = false; return true;
        }
        return false;
    }

    /// <summary>The clip crosses the obstacle at 0.44 of its time.</summary>
    void Leaping(Unit u, float dt)
    {
        var j = u.Jump!; u.Jumped += dt / VaultTime; float t = MathF.Min(1, u.Jumped); u.Pos = Ground.Snap(t < 0.44f ? j.From.Lerp(j.Over, t / 0.44f) : j.Over.Lerp(j.To, (t - 0.44f) / 0.56f));
        if (!u.Possessed) Face(u, j.To - j.Over, 0.3f); u.Moving = 1; if (u.Jumped >= 1 || u.Fling != Vector3.Zero) u.Jump = null;
    }

    // ---- morale ----

    /// <summary>One of ours died here: whoever is near loses heart, its own squad most of all. Cover, a clear order to stand, and a player close by all help.</summary>
    void Grieve(Unit dead)
    {
        foreach (var u in Units)
        {
            if (u.Bug || !u.Alive || u.Possessed || Flat(u.Pos - dead.Pos).Length() is var d && d > 11) continue;
            float loss = u.Squad >= 0 && u.Squad == dead.Squad ? 0.2f : 0.12f; if (u.Trenched || u.Kneel) loss *= 0.6f; if (u.Order == Order.Hold) loss *= 0.6f; if (Led(u)) loss *= 0.4f;
            u.Nerve = MathF.Max(0, u.Nerve - loss); u.Shaken = 0;
        }
    }

    bool Led(Unit u) => Hero is { Alive: true } h && h.Pos.DistanceSquaredTo(u.Pos) < 225;
    /// <summary>The trooper a player is in, if any.</summary>
    public Unit? Hero { get { foreach (var u in heroes) if (u.Possessed) return u; return null; } }
    readonly List<Unit> heroes = new();
    public void Lead(Unit u) { heroes.Clear(); heroes.Add(u); u.Panic = false; u.Nerve = 1; }

    void Courage(Unit u, float dt)
    {
        u.Shaken += dt; if (u.Shaken > 2) u.Nerve = MathF.Min(1, u.Nerve + dt * (Led(u) ? 0.25f : u.Panic ? 0.13f : 0.07f));
        if (!u.Panic && !u.Possessed && u.Nerve < 0.08f + u.Variety * 0.22f) { u.Panic = true; u.Broke = u.Pos; u.Leave(); }
        else if (u.Panic && u.Nerve > 0.6f) { u.Panic = false; u.Think = 0; }
    }

    /// <summary>Away from the bugs, but not further than Flight from where nerve broke. Then it waits until it dares to go back.</summary>
    Vector3 Flee(Unit u)
    {
        if (u.Think <= 0)
        {
            u.Think = 0.4f; u.Target = null; Vector3 away = Vector3.Zero; int ci = Axis(u.Pos.X), cj = Axis(u.Pos.Z);
            for (int j = Math.Max(0, cj - 2); j <= Math.Min(Cells - 1, cj + 2); j++) for (int i = Math.Max(0, ci - 2); i <= Math.Min(Cells - 1, ci + 2); i++) foreach (var o in grid[j * Cells + i]) if (o.Bug) { Vector3 off = Flat(u.Pos - o.Pos); away += off / MathF.Max(1, off.LengthSquared()); }
            u.Away = away.LengthSquared() < 0.0004f ? Vector3.Zero : away.Normalized();
        }
        if (u.Away == Vector3.Zero || Flat(u.Pos + u.Away - u.Broke).Length() > Flight) return Vector3.Zero;
        return u.Away * u.Speed * 1.3f;
    }
}

/// <summary>A jump over something low: from here, over there, to here.</summary>
public sealed record Leap(Vector3 From, Vector3 Over, Vector3 To);
/// <summary>A place behind sandbags or in a trench, and who has it.</summary>
public sealed class Cover { public Site Site = null!; public Vector3 Spot; public Unit? Who; }
