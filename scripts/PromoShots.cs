using System;
using System.Linq;
using Godot;

namespace SMG;

/// <summary>The shots of the promo video: who stands where, what happens when, and the way of the camera.</summary>
public sealed partial class Promo
{
    void Shoot(string shot)
    {
        War.Calm = true; Zone zone = War.Drops.Zones[0]; Vector3 pad = zone.Pos; Vector3 P(float x, float up, float z) => G(pad.X + x, up, pad.Z + z);
        Unit? Prey(Vector3 from) => War.Units.Where(u => u.Bug && u.Alive && u.Kind != Kind.Nest).OrderBy(u => u.Pos.DistanceSquaredTo(from)).FirstOrDefault();
        void Flying(float x, float up, float z) { zone.Ours = true; zone.Hold = 1; War.Drops.Request(zone, SMG.Call.Troops); var s = War.Drops.Ship!; s.Now = Dropship.Leg.Coming; s.Pos = pad + new Vector3(x, up, z); s.Speed = Battle.Flat(pad - s.Pos).Normalized() * 40; s.Yaw = MathF.Atan2(s.Speed.X, s.Speed.Z); }
        switch (shot)
        {
            // quiet: the line, the valley, and lights in the haze
            case "field":
                length = 8; hand = 0.4f; film = -4; Cam(0, G(-28.5f, 2.2f, 101.5f), G(-4, 3.5f, 60), 38); Cam(8, G(-20, 7.5f, 107), G(1, 1, 52), 33);
                break;
            // faces along the sandbags, against the sun
            case "line":
                length = 6; Clear(); Line(game.Squads.Of(3).Concat(game.Squads.Of(4)).Concat(game.Squads.Of(5)), 0, 86, 20, 1.6f, 2.6f); foreach (var u in Men.Where(u => u.Squad is not (3 or 4 or 5)).ToList()) War.Units.Remove(u);
                film = -6; Build(Work.Sandbags, G(-17, 0, 84.4f), G(17, 0, 84.4f)); blur = 0.12f; hand = 0.5f; Cam(0, G(-14, 1.35f, 81.4f), G(-8, 1.2f, 86.5f), 32, 5.5f); Cam(6, G(-7, 1.25f, 81.2f), G(-1, 1.25f, 86.5f), 32, 5.5f);
                break;
            // the swarm comes down the old avenue and over the lens
            case "swarm":
                length = 6; film = -1.5f; Clear(); foreach (var c in War.Works.Crates.ToList()) War.Works.Collect(c); Swarm(230, G(5, 0, -6), 34, 46); hand = 0.5f; Cam(0, G(3, 1.1f, 66), G(6, 1.4f, 30), 26); Cam(6, G(4, 0.7f, 63), G(6, 1.2f, 30), 34);
                break;
            // everybody fires, seen from above
            case "volley":
                length = 7; film = -5; Clear(); Line(Men, 2, 78, 40, 1.7f, 2.2f); At(-3.2f, () => Swarm(330, G(4, 0, 8), 70, 50)); hand = 0.4f;
                Cam(0, G(-34, 15, 96), G(4, 0, 54), 45); Cam(7, G(-12, 13, 95), G(6, 0, 52), 45); break;
            // along the firing line, low
            case "rank":
                length = 5; film = -5; Clear(); Line(Men, 2, 80, 40, 1.7f, 2.2f); Build(Work.Turret, G(-15, 0, 77), G(-15, 0, 77)); Build(Work.Sandbags, G(-12.5f, 0, 78.4f), G(18, 0, 78.4f)); At(-3.4f, () => Swarm(330, G(2, 0, 14), 60, 44)); blur = 0.06f; hand = 0.8f;
                Cam(0, G(-22, 1.9f, 75.3f), G(-4, 1.1f, 78.6f), 36, 8); Cam(5, G(-20, 1.6f, 74.8f), G(-2, 1.1f, 78.2f), 36, 7); break;
            // the commander's screen, then into a trooper's head
            case "dive":
                length = 10; film = -4; Clear(); Line(Men, 2, 78, 40, 1.7f, 2.2f); Build(Work.Turret, G(-9, 0, 76), G(-9, 0, 76)); foreach (var u in Men) u.Order = Order.Hold; At(-2.2f, () => Swarm(280, G(2, 0, 4), 64, 40));
                game.Screen.Visible = true; Hand(false); game.Watch(G(2, 0, 70), 40); foreach (var u in Men.Where(u => u.Role == Role.Flamer && MathF.Abs(u.Pos.X + 5) < 14).ToList()) War.Units.Remove(u); At(0, () => game.Screen.NoteFor = 0);
                At(2.4f, () => { var me = Men.Where(u => u.Role == Role.Gunner).OrderBy(u => u.Pos.DistanceTo(G(4, 0, 76))).First(); aim = () => Prey(me.Pos)?.Middle ?? me.Pos + new Vector3(0, 1.5f, -20); me.Pos = me.Post = me.Goal = G(-5, 0, 77); foreach (var u in Men.Where(u => u != me && u.Pos.DistanceTo(me.Pos) < 3.2f || u.Pos.Z < 79 && MathF.Abs(u.Pos.X + 5) < 7).ToList()) if (u != me) War.Units.Remove(u); Hand(true, me); me.MaxHp = me.Hp = 900; }); At(3.2f, () => Firing = true); At(4.4f, () => Swarm(60, G(4, 0, 30), 40, 14));
                break;
            // a grenade from the inside
            case "grenade":
                length = 7; film = -2; Clear(); Line(Men, 2, 80, 40, 1.7f, 2.2f); { var me = Men.First(u => u.Role == Role.Grenadier); foreach (var u in Men.ToList()) if (u != me && (MathF.Abs(u.Pos.X - 3) < 7 || u.Role == Role.Flamer || u.Variety < 0.6f)) War.Units.Remove(u); me.Pos = me.Post = me.Goal = G(3, 0, 74); me.Yaw = Mathf.Pi; me.MaxHp = me.Hp = 900; Swarm(85, G(3, 0, 42), 17, 12, false, Kind.Skitter); foreach (var b in War.Units.Where(u => u.Bug && u.Kind != Kind.Nest)) b.Speed *= 0.37f;
                    At(-1.5f, () => { Hand(true, me); aim = () => film is > 0.3f and < 1 ? G(3, 0.4f, 65) : G(3, 1.4f, 57); foreach (var b in War.Units.Where(u => u.Bug)) b.Roused = true; }); At(-0.6f, () => Firing = true); At(0.6f, () => { Firing = false; game.Lob(); }); At(1.2f, () => Firing = true); }
                Speed(2.2f, 1); Speed(2.5f, 0.22f); Speed(5, 0.22f); Speed(5.6f, 1); break;
            // our fire
            case "flamers":
                length = 5; film = -2; Clear(); { var f = Men.Where(u => u.Role == Role.Flamer).Take(7).ToList(); foreach (var u in Men.Where(u => !f.Contains(u)).ToList()) War.Units.Remove(u); Line(f, 0, 79, 7, 2.6f); foreach (var u in f) { u.Hp = u.MaxHp = 2000; u.Order = Order.Hold; } }
                Swarm(34, G(1, 0, 50), 17, 14, true, Kind.Skitter); At(0.8f, () => Swarm(24, G(1, 0, 50), 15, 8, true, Kind.Skitter)); hand = 0.7f; Cam(0, G(-14.5f, 2.1f, 78), G(0, 1.1f, 73), 46); Cam(5, G(-12.5f, 1.6f, 76.6f), G(2, 1.2f, 73), 46);
                Speed(0, 1); Speed(2.4f, 1); Speed(2.9f, 0.4f); break;
            // theirs, until it bursts
            case "scorcher":
                length = 6; film = -1.6f; Clear(); { var f = Men.Where(u => u.Role == Role.Flamer).Take(5).ToList(); foreach (var u in Men.Where(u => !f.Contains(u)).ToList()) War.Units.Remove(u); Line(f, 0, 79, 5, 2.8f); foreach (var u in f) u.Hp = u.MaxHp = 3000; }
                { var s = Swarm(3, G(0, 0, 61), 9, 3, true, Kind.Scorcher); foreach (var u in s) u.Hp = u.MaxHp = 5000; At(3.1f, () => { foreach (var u in s) War.Hurt(u, 9999, new Vector3(0, 0, -1)); }); }
                hand = 0.7f; Cam(0, G(-14, 1.2f, 69), G(0, 1.4f, 72.5f), 50); Cam(6, G(-11.5f, 1.4f, 67.5f), G(1, 1.3f, 72), 50); Speed(2.8f, 1); Speed(3.1f, 0.25f); Speed(6, 0.25f); break;
            // the gate comes down on whoever runs through it
            case "ruin":
                length = 7; film = -3; Clear(); Swarm(46, G(63, 0, -14), 16, 16, true, Kind.Skitter); { void Hit(float x, float z) => War.Explode(G(x, 0.5f, z), 8.5f, 330); At(1.3f, () => Hit(66.5f, 9.5f)); At(2.3f, () => Hit(57.5f, 14.5f)); }
                hand = 0.5f; Cam(0, G(52, 1.6f, 35), G(62, 5.5f, 12), 46); Cam(7, G(56, 1.4f, 34), G(62, 4.2f, 12), 46); Speed(1.25f, 1); Speed(1.6f, 0.35f); Speed(7, 0.35f); break;
            // nine shells, very slowly
            case "barrage":
                length = 10; film = -3; Clear(); foreach (var c in War.Works.Crates.ToList()) War.Works.Collect(c); Swarm(210, G(6, 0, 34), 28, 24, true, Kind.Skitter); foreach (var b in War.Units.Where(u => u.Bug && u.Kind != Kind.Nest)) b.Speed *= 0.33f; At(-0.5f, () => War.Bombard(G(4, 0, 46)));
                hand = 0.4f; Cam(0, G(3, 2.4f, 71), G(6, 4.5f, 46), 44); Cam(10, G(7.5f, 3.4f, 73), G(6, 4, 46), 44); Speed(1.2f, 1); Speed(1.7f, 0.18f); Speed(8.5f, 0.22f); Speed(9.2f, 1); break;
            // goo, near
            case "goo":
                length = 8; film = -4; Clear(); { var s = new[] { (3.6f, 70.6f), (6f, 69.6f), (1.6f, 68.4f), (7.8f, 67.6f), (4.4f, 66.6f) }.Select(p => War.Spawn(Kind.Skitter, G(p.Item1, 0, p.Item2))).ToList(); foreach (var u in s) { u.Roused = true; u.Speed = 0.6f; }
                    int[] turn = { 2, 0, 1, 4, 3 }; for (int i = 0; i < s.Count; i++) { int n = turn[i]; At(0.7f + i * 0.9f, () => War.Hurt(s[n], 999, new Vector3(-0.7f, 0.3f, -0.5f))); } } foreach (var u in Men.Where(u => u.Role == Role.Marksman || u.Pos.Z < 100).ToList()) War.Units.Remove(u);
                blur = 0.12f; hand = 0.4f; Cam(0, G(1.2f, 1.0f, 74.6f), G(4, 0.8f, 69), 40, 5); Cam(8, G(2.6f, 1.9f, 74.8f), G(4, 0.2f, 69.5f), 40, 5.5f); Speed(0, 0.18f); Speed(5.2f, 0.18f); Speed(6, 1); break;
            // the dropship comes in over the heads
            case "ship":
                length = 9; film = -3.4f; Clear(); Line(game.Squads.Of(7).Concat(game.Squads.Of(8)), pad.X, pad.Z - 14, 10, 2.4f); At(-1.2f, () => Flying(22, 30, 80)); hand = 0.4f; { Vector3 seen = P(0, 10, 10); track = () => War.Drops.Ship is { } s ? seen = seen.Lerp(s.Pos + new Vector3(0, -1.5f, 0), 0.12f) : seen; }
                Cam(0, P(-11, 1.8f, -17), pad, 56); Cam(9, P(-14, 1.8f, -11), pad, 48); break;
            // down the ramp
            case "ramp":
                length = 9; film = -9.6f; Clear(); Line(game.Squads.Of(7).Concat(game.Squads.Of(8)), pad.X, pad.Z - 14, 10, 2.4f); Flying(0, 20, 60); hand = 0.4f; blur = 0.05f;
                Cam(0, P(-6, 1.2f, 17.5f), P(0, 1.7f, 6), 44, 11); Cam(9, P(-9, 1.7f, 21), P(0, 1.6f, 10), 44, 12); break;
            // the push, and the end of a nest
            case "nest":
                length = 10; film = -5; Clear(); { var nest = War.Units.First(u => u.Kind == Kind.Nest && MathF.Abs(u.Pos.X) < 5); Line(Men.Take(90), 0, -68, 30, 1.9f, 2.4f); At(-4, () => Swarm(80, G(0, 0, -96), 34, 10, true, Kind.Skitter)); nest.Hp = nest.MaxHp = 200000; At(2.6f, () => War.Hurt(nest, 999999)); }
                hand = 0.5f; Cam(0, G(-15, 2.2f, -62), G(0, 5, -96), 44); Cam(10, G(-9, 3.2f, -59), G(0, 6, -96), 44); Speed(2.6f, 1); Speed(3.0f, 0.3f); Speed(8, 0.3f); Speed(9, 1); break;
            // ---- cameras no player has ----

            // down with a mortar shell
            case "shell":
                length = 7; film = -3; Clear(); foreach (var c in War.Works.Crates.ToList()) War.Works.Collect(c); Swarm(260, G(4, 0, 26), 44, 34, true, Kind.Skitter).ForEach(u => u.Speed *= 0.3f); At(-0.55f, () => War.Bombard(G(4, 0, 32)));
                { Shell? mine = null; Vector3 at = G(0, 60, 60), look = G(4, 0, 32); ride = t => { mine ??= War.Shells.Where(s => !s.Glob && !s.Bounces && s.Wait <= 0).OrderBy(s => s.Pos.DistanceTo(G(4, 0, 32))).FirstOrDefault(); if (mine != null && War.Shells.Contains(mine)) { Vector3 way = mine.Speed.Normalized(); at = mine.Pos - way * 3.4f + new Vector3(0.7f, 0.9f, 0.5f); look = mine.Pos + way * 14; at.Y = MathF.Max(at.Y, War.Ground.Height(at.X, at.Z) + 7); } return (at, look); }; }
                Cam(0, Vector3.Zero, Vector3.Up, 62); hand = 0.5f; shake = 2; Speed(0, 0.44f); Speed(2.7f, 0.345f); Speed(4, 0.16f); Speed(7, 0.16f); break;
            // round a gunner, very slowly, while the shells come down behind
            case "orbit":
                length = 8; film = -4; Clear(); { var hero = Men.First(u => u.Role == Role.Gunner); Vector3 c = G(-6, 0, 74); foreach (var u in Men.Where(u => u != hero && u.Role == Role.Flamer).ToList()) War.Units.Remove(u); Line(Men.Where(u => u != hero).Take(60), -6, 79, 30, 2.1f, 2.4f); Line(new[] { hero }, -6, 74, 1); hero.Order = Order.Hold; hero.Hp = hero.MaxHp = 3000;
                    At(-2.6f, () => Swarm(260, G(-4, 0, 26), 56, 26, true, Kind.Skitter).ForEach(u => u.Speed *= 0.6f)); At(-1.75f, () => War.Bombard(G(-6, 0, 50)));
                    ride = t => { float a = Mathf.Lerp(-2.75f, -0.35f, t / 8), d = Mathf.Lerp(3.3f, 2.9f, t / 8); return (hero.Pos + new Vector3(MathF.Sin(a) * d, 0.75f + t * 0.06f, MathF.Cos(a) * d), hero.Pos + new Vector3(0, 1.35f, 0)); }; }
                Cam(0, Vector3.Zero, Vector3.Up, 50); hand = 0.4f; shake = 0.7f; Speed(0, 0.4f); Speed(1, 0.25f); Speed(8, 0.25f); break;
            // running with the bugs at the sandbags
            case "charge":
                length = 6; film = -5; Clear(); Line(Men, 0, 80, 32, 1.7f, 2.2f); Build(Work.Sandbags, G(-18, 0, 78.3f), G(18, 0, 78.3f)); At(-0.7f, () => { var pack = Swarm(170, G(-5, 0, 26), 26, 22, true, Kind.Skitter); foreach (var u in pack) u.Hp *= 2.2f; var mine = pack.OrderBy(u => u.Pos.DistanceTo(G(-6, 0, 30))).First(); mine.Hp = mine.MaxHp = 90000; mine.Speed = 10.5f; Vector3 at = mine.Pos, to = mine.Pos; ride = _ => { var turn = new Basis(Vector3.Up, mine.Yaw); at = at.Lerp(mine.Pos + turn * new Vector3(0.5f, 1.5f, -2.5f), 0.22f); to = to.Lerp(mine.Pos + turn * new Vector3(0, 1.0f, 9), 0.12f); return (at, to); }; });
                Cam(0, G(5, 1.5f, 27), G(5, 1, 40), 74); hand = 1.6f; shake = 1.6f; Speed(0, 0.9f); Speed(2.8f, 0.8f); Speed(3.6f, 0.4f); break;
            // on the ground, between the legs
            case "legs":
                length = 5; film = -1.9f; Clear(); foreach (var c in War.Works.Crates.ToList()) War.Works.Collect(c); Swarm(90, G(5, 0, 26), 20, 30, true, Kind.Skitter); hand = 1; Cam(0, G(3, 0.5f, 60), G(6, 1.2f, 48), 72); Cam(5, G(5, 0.4f, 61), G(7, 1.3f, 48), 72); Speed(0, 0.7f); Speed(1.5f, 0.35f); break;
            // through the avenue while it falls
            case "fly":
                length = 6; film = -3; Clear(); foreach (var c in War.Works.Crates.ToList()) War.Works.Collect(c); Swarm(60, G(6, 0, 4), 14, 20, true, Kind.Skitter); { int k = 0; foreach (float z in new[] { 52.5f, 45f, 37.5f, 30f }) { float t = 0.7f + k * 0.8f; float at = z; At(t, () => War.Explode(G(-3.5f - 1.5f, 0.5f, at + 1), 8.5f, 330)); At(t + 0.35f, () => War.Explode(G(15.5f + 1.5f, 0.5f, at - 1), 8.5f, 330)); k++; } }
                hand = 0.8f; shake = 1.4f; Cam(0, G(8, 3.2f, 72), G(5, 3.5f, 48), 62); Cam(2, G(6.5f, 2.2f, 57), G(6, 3.2f, 35), 66); Cam(4.2f, G(4.5f, 2.4f, 40), G(6.5f, 3, 16), 66); Cam(6, G(6, 4, 26), G(6, 2, 2), 62); Speed(0, 0.7f); Speed(1, 0.4f); break;
            // from inside the ship, as the ramp opens
            case "inside":
                length = 6; film = -9.6f; Clear(); Line(game.Squads.Of(7).Concat(game.Squads.Of(8)), pad.X, pad.Z - 14, 10, 2.4f); Flying(0, 20, 60); hand = 0.7f;
                ride = t => { var s = War.Drops.Ship!; return (s.Pos + new Vector3(0.2f, 1.9f, 3.2f + t * 0.3f), s.Pos + new Vector3(0, 1.5f, 14)); }; Cam(0, Vector3.Zero, Vector3.Up, 54); break;
            // under it while it comes down
            case "belly":
                length = 7; film = -5.2f; Clear(); Line(game.Squads.Of(7).Concat(game.Squads.Of(8)), pad.X, pad.Z - 24, 10, 2.4f); At(-4.8f, () => Flying(0, 26, 34)); { Vector3 seen = pad + Vector3.Up * 18; track = () => seen = seen.Lerp((War.Drops.Ship?.Pos ?? pad) + Vector3.Up * 1.2f, 0.1f); }
                hand = 0.6f; Cam(0, P(3, 0.4f, -9.5f), pad, 70); Cam(7, P(6.5f, 0.6f, -11), pad, 62); break;
            // the one with everything: sunset, burning bugs, and the ship over them, slowly
            case "bay":
                length = 9; film = -5.8f; Clear(); Sunset(13, 84); Line(game.Squads.Of(7).Concat(game.Squads.Of(8)), pad.X + 30, pad.Z - 6, 10, 2.4f); { var r = new Random(4); var heap = new System.Collections.Generic.List<Unit>(); Vector3 mid = P(-18, 0, 1.5f);
                    for (int i = 0; i < 85; i++) { float a = r.NextSingle() * Mathf.Tau, d = 5.5f * MathF.Pow(r.NextSingle(), 0.7f); heap.Add(War.Spawn(Kind.Skitter, mid + new Vector3(MathF.Sin(a) * d * 0.8f, 0, MathF.Cos(a) * d * 1.7f))); }
                    At(-5.79f, () => { foreach (var u in heap) War.Hurt(u, 99999, default, true); }); foreach (float t in new[] { -0.5f, 3f, 6f }) At(t, () => { foreach (var u in heap) if (r.Next(10) < 8) War.Ignite(u.Pos + new Vector3(r.NextSingle() - 0.5f, 0, r.NextSingle() - 0.5f), false, 1.2f); }); }
                At(-5.2f, () => Flying(9, 21, 34)); { Vector3 seen = P(-2, 9, 0); track = () => War.Drops.Ship is { } s ? seen = seen.Lerp(P(-8, 0.8f, 0).Lerp(s.Pos + Vector3.Up, 0.5f), 0.05f) : seen; }
                hand = 0.5f; Cam(0, P(-31, 1.8f, 7), pad, 54); Cam(9, P(-30, 2.1f, 1), pad, 50); Speed(0, 0.45f); break;
            // what is left, behind the logo
            case "after":
                length = 12; film = -9; Clear(); Line(Men, 2, 78, 40, 1.7f, 2.2f); At(-8, () => Swarm(260, G(4, 0, 20), 50, 30)); At(-1, () => { foreach (var u in War.Units.Where(u => u.Bug && u.Kind != Kind.Nest).ToList()) War.Hurt(u, 9999); });
                hand = 0.3f; Cam(0, G(-16, 3, 50), G(10, 4, 84), 42); Cam(12, G(-20, 5, 47), G(8, 5, 84), 42); break;
            default: GD.PrintErr($"No shot called {shot}"); length = 0; break;
        }
    }
}
