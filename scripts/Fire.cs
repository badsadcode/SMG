using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>A gulp of burning fuel in the air. Bug: whose it is, because nobody is burnt by their own side.</summary>
public sealed class Gulp { public Vector3 Pos, Speed; public float Age, Life, Heat, Born; public bool Bug, Player, Lands; public float Size => 0.22f + Age / Life * 1.15f; }
/// <summary>Ground that burns.</summary>
public sealed class Blaze { public Vector3 Pos; public float Left, Age, Size; public bool Bug; }

/// <summary>Flamethrowers, for both sides. Fire goes past cover, sets whoever it touches alight, and leaves burning ground.</summary>
public sealed partial class Battle
{
    public const float Touch = 66f, PlayerTouch = 120f, BugTouch = 21f, SearRange = 11f; const int MostBlazes = 140;
    public readonly List<Gulp> Gulps = new(); public readonly List<Blaze> Blazes = new(); public readonly List<Blaze> Lit = new();
    /// <summary>A player's flames touched something since the last look.</summary>
    public bool Seared; float lick;

    /// <summary>One gulp from a muzzle. Heat is damage a second for whoever is in it.</summary>
    public void Spray(Vector3 from, Vector3 way, float reach, float heat, bool bug, bool player = false, float spread = 0.07f)
    {
        way = (way.Normalized() + new Vector3(rng.NextSingle() - 0.5f, rng.NextSingle() - 0.5f, rng.NextSingle() - 0.5f) * 2 * spread).Normalized(); const float speed = 17f;
        Gulps.Add(new Gulp { Pos = from, Speed = way * speed * (0.92f + rng.NextSingle() * 0.16f), Life = reach / speed * 1.25f, Heat = heat, Born = rng.NextSingle(), Bug = bug, Player = player, Lands = rng.Next(4) == 0 });
    }

    void Burn(float dt)
    {
        for (int i = Gulps.Count - 1; i >= 0; i--)
        {
            var g = Gulps[i]; g.Age += dt; g.Speed = g.Speed * MathF.Exp(-dt * 1.1f) + Vector3.Down * 2.2f * dt; g.Pos += g.Speed * dt; float floor = Ground.Height(g.Pos.X, g.Pos.Z); bool down = g.Pos.Y < floor + 0.15f, done = g.Age >= g.Life || down;
            if (!done) foreach (var k in Ground.Near(g.Pos)) if (!k.Field && g.Pos.Y < k.Top && Flat(k.Pos - g.Pos).Length() < k.Radius) { if (g.Bug && k.Owner is { } wall) Works.Hurt(wall, g.Heat * 0.12f); done = true; break; }
            if (g.Bug && Works.Shield(g.Pos) is { } field) { Works.Hurt(field, g.Heat * 0.15f); done = true; }
            float reach = g.Size * 0.6f + 0.25f; int ci = Axis(g.Pos.X), cj = Axis(g.Pos.Z);
            for (int j = Math.Max(0, cj - 1); j <= Math.Min(Cells - 1, cj + 1); j++) for (int c = Math.Max(0, ci - 1); c <= Math.Min(Cells - 1, ci + 1); c++) foreach (var u in grid[j * Cells + c])
                if (u.Alive && u.Bug != g.Bug && Flat(u.Pos - g.Pos).Length() < reach + u.Radius && MathF.Abs(u.Middle.Y - g.Pos.Y) < reach + (u.Kind == Kind.Nest ? 6 : 1.4f)) { u.Heat = MathF.Max(u.Heat, g.Heat * (u.Possessed ? 0.5f : 1)); u.Alight = MathF.Max(u.Alight, 3); if (g.Player) Seared = true; }
            if (!done) continue;
            Gulps.RemoveAt(i); if (g.Lands || down && rng.Next(3) == 0) Ignite(g.Pos, g.Bug);
        }
        lick -= dt; bool now = lick <= 0; if (now) lick = 0.25f;
        for (int i = Blazes.Count - 1; i >= 0; i--)
        {
            var f = Blazes[i]; f.Age += dt; if ((f.Left -= dt) <= 0) { Blazes.RemoveAt(i); continue; }
            if (now) foreach (var u in grid[CellOf(f.Pos)]) if (u.Alive && u.Bug != f.Bug && u.Kind != Kind.Nest && u.High < 1.5f && Flat(u.Pos - f.Pos).Length() < f.Size + u.Radius * 0.5f) u.Alight = MathF.Max(u.Alight, 1.5f);
        }
        foreach (var u in Units)
        {
            if (u.Heat <= 0 && u.Alight <= 0) continue;
            float hurt = (u.Heat + (u.Alight > 0 ? u.Bug ? 13f : 5f : 0)) * dt; u.Heat = 0; u.Alight = MathF.Max(0, u.Alight - dt); if (u.Alive) Hurt(u, hurt, default, true);
        }
    }

    /// <summary>Sets the ground alight, or feeds a fire that is there already.</summary>
    public void Ignite(Vector3 at, bool bug, float size = 1.3f)
    {
        foreach (var f in Blazes) if (f.Bug == bug && Flat(f.Pos - at).Length() < 1.1f) { f.Left = MathF.Max(f.Left, 4.5f); f.Size = MathF.Min(1.9f, f.Size + 0.05f); return; }
        if (Blazes.Count >= MostBlazes) Blazes.RemoveAt(0);
        var n = new Blaze { Pos = Ground.Snap(at), Left = 4.5f + rng.NextSingle() * 2.5f, Size = size, Bug = bug }; Blazes.Add(n); Lit.Add(n);
    }

    /// <summary>A Scorcher comes close and breathes fire in bursts, over sandbags too. Null: too far, walk on.</summary>
    Vector3? Sear(Unit u, Unit t, Vector3 to)
    {
        float d = to.Length(); if (d > SearRange - 1 + t.Radius || !Ground.Clear(u.Pos + Vector3.Up * 1.3f, t.Middle)) return null;
        Face(u, to, 0.12f); bool burst = (Time + u.Variety * 3.2f) % 3.2f < 1.7f;
        if (burst && u.Cooldown <= 0) { u.Cooldown = 0.085f; u.Fired = 0; Vector3 mouth = Mouth(u); Spray(mouth, t.Middle + Vector3.Up * 0.2f - mouth, SearRange + 1, BugTouch, true); }
        return d < 4 && t.Kind == Kind.Trooper ? -to.Normalized() * u.Speed * 0.4f : Vector3.Zero;
    }
    public static Vector3 Mouth(Unit u) => u.Pos + new Basis(Vector3.Up, u.Yaw) * new Vector3(0, 0.95f, 1.75f);
}
