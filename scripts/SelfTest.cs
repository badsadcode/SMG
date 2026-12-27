using System;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>`-- --test`: fights whole battles without drawing them, and checks the rules hold.</summary>
public static class SelfTest
{
    public static bool Failed;
    static void Check(string what, bool ok) { GD.Print((ok ? "ok      " : "FAILED  ") + what); Failed |= !ok; }

    public static void Run(Terrain land)
    {
        foreach (string plan in new[] { "stand still", "rush the middle nest", "one nest after another, with mortars" })
        {
            land = new Terrain(7); var b = new Battle(land, 1); var clock = System.Diagnostics.Stopwatch.StartNew(); int steps = 0, most = 0; Unit? prey = null;
            while (b.Time < 600 && !b.Won && !b.Lost)
            {
                if (plan != "stand still" && steps % 60 == 0)
                {
                    var men = b.Units.Where(u => !u.Bug && u.Alive).ToList(); var nests = b.Units.Where(u => u.Kind == Kind.Nest && u.Alive);
                    var next = plan.StartsWith("rush") ? nests.OrderBy(n => MathF.Abs(n.Pos.X)).First() : nests.OrderBy(n => n.Pos.X).First();
                    if (next != prey) { prey = next; b.Command(men, Order.Advance, next.Pos + new Vector3(0, 0, 22)); }
                }
                if (plan.StartsWith("one") && prey != null && b.Barrage <= 0 && b.Time > 15) b.Bombard(prey.Pos);
                b.Step(1 / 30f); land.Fresh.Clear(); b.Shots.Clear(); b.Blasts.Clear(); b.Splats.Clear(); b.Fallen.Clear(); steps++; most = Math.Max(most, b.Units.Count);
            }
            GD.Print($"{plan}: {(b.Won ? "won" : b.Lost ? "lost" : "undecided")} after {b.Time:0} s, {b.Troopers} troopers left, {b.Nests} nests, {b.Kills} kills, {clock.Elapsed.TotalMilliseconds / steps:0.00} ms a step, {most} units at most");
            Check("everybody is on the map and on the ground", b.Units.All(u => float.IsFinite(u.Pos.X) && MathF.Abs(u.Pos.X) <= Terrain.Playable && MathF.Abs(u.Pos.Z) <= Terrain.Playable && MathF.Abs(u.Pos.Y - land.Height(u.Pos.X, u.Pos.Z)) < 0.01f));
        }
        land = new Terrain(7); var c = new Battle(land, 2); var squad = c.Units.Where(u => !u.Bug).Take(20).ToList(); c.Command(squad, Order.Run, new Vector3(-60, 0, 110));
        for (int i = 0; i < 900; i++) { c.Step(1 / 30f); c.Shots.Clear(); }
        int there = squad.Count(u => u.Alive && Battle.Flat(u.Pos - new Vector3(-60, 0, 110)).Length() < 16); Check($"a squad arrives where it is sent ({there} of 20)", there >= 17);
        var g = new Battle(new Terrain(7), 4); var man = g.Units.First(u => !u.Bug); g.Shells.Add(new Shell { Pos = man.Pos + Vector3.Up * 4, Speed = Vector3.Down, Size = 2.8f, Damage = 38, Glob = true }); int bugs = g.Bugs; for (int i = 0; i < 40; i++) g.Step(1 / 30f);
        Check($"a glob hurts troopers and digs no hole ({man.Hp:0} health left)", man.Hp < 100 && g.Splats.Count == 1 && g.Blasts.Count == 0); Check("Slingers hatch", g.Units.Exists(u => u.Kind == Kind.Slinger));
        Check("nobody sees through a ridge", !land.Clear(land.Snap(new Vector3(48, 0, 62)) + Vector3.Up, land.Snap(new Vector3(48, 0, 26)) + Vector3.Up));
        var e = new Battle(land, 3); var spot = e.Units.First(u => u.Kind == Kind.Skitter && !land.Solid.Exists(s => Battle.Flat(s.Pos - u.Pos).Length() < s.Radius + 3)).Pos; int before = e.Kills; float level = land.Height(spot.X, spot.Z); Vector3 nest = e.Units.First(u => u.Kind == Kind.Nest).Pos; e.Explode(spot, 8, 300); Check($"a blast digs a crater ({level - land.Height(spot.X, spot.Z):0.00} m)", level - land.Height(spot.X, spot.Z) > 0.6f); for (int i = 0; i < 9; i++) e.Explode(nest, 14, 0); Check("but not under a nest", MathF.Abs(land.Height(nest.X, nest.Z) - nest.Y) < 0.01f); for (int i = 0; i < 30; i++) land.Dig(spot, 5, 2); Check("and never deeper than bedrock", level - land.Height(spot.X, spot.Z) < 4.6f); Check($"a blast kills what stands in it ({e.Kills - before})", e.Kills > before);
        Check("mortars fire once, then reload", e.Bombard(spot) && !e.Bombard(spot)); for (int i = 0; i < 240; i++) e.Step(1 / 30f); Check("every shell comes down", e.Shells.Count == 0);
        var bug = c.Units.First(u => u.Alive && u.Kind == Kind.Skitter); float reach = 200; Vector3 from = bug.Middle + Vector3.Up * 20;
        var hit = c.Trace(from, Vector3.Down, ref reach); Check("a player's shot finds the bug under it", hit is { Bug: true }); c.Hurt(bug, 999); Check("and enough damage kills it", !bug.Alive);
    }
}
