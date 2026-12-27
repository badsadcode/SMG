using System;
using System.Collections.Generic;
using Godot;

namespace SMG;

/// <summary>Where a trooper can walk, as squares of 1.5 m. Rocks and walls are closed, steep ground is slow, and low cover costs a little extra because it has to be vaulted.</summary>
public sealed class Paths
{
    const float Cell = 1.5f, Vault = 1.1f; const int N = (int)(Terrain.Playable * 2 / Cell);
    readonly Terrain ground; readonly float[] cost = new float[N * N]; int known = -1;
    public Paths(Terrain g) => ground = g;

    static int Axis(float v) => Math.Clamp((int)((v + Terrain.Playable) / Cell), 0, N - 1);
    static int At(Vector3 p) => Axis(p.Z) * N + Axis(p.X);
    static Vector3 Middle(int c) => new((c % N + 0.5f) * Cell - Terrain.Playable, 0, (c / N + 0.5f) * Cell - Terrain.Playable);

    /// <summary>Low and thin enough to jump.</summary>
    public bool Jumpable(Stone k) => !k.Field && k.Owner is not { Kind: Work.Turret } && k.Radius < 0.95f && k.Top - ground.Height(k.Pos.X, k.Pos.Z) < 1.2f;

    /// <summary>Looks at the ground again, if anything was built or destroyed.</summary>
    void Refresh()
    {
        if (known == ground.Changes) return;
        known = ground.Changes;
        for (int c = 0; c < cost.Length; c++) { Vector3 p = Middle(c); float dx = ground.Height(p.X + 1, p.Z) - ground.Height(p.X - 1, p.Z), dz = ground.Height(p.X, p.Z + 1) - ground.Height(p.X, p.Z - 1); cost[c] = 1 + (dx * dx + dz * dz) * 0.7f; }
        void Mark(Vector3 at, float r, float add)
        {
            for (int j = Axis(at.Z - r); j <= Axis(at.Z + r); j++) for (int i = Axis(at.X - r); i <= Axis(at.X + r); i++) { int c = j * N + i; if (Battle.Flat(Middle(c) - at).Length() < r) cost[c] = add == 0 ? float.PositiveInfinity : MathF.Max(cost[c], add); }
        }
        foreach (var k in ground.Stones) if (!k.Field && Jumpable(k)) Mark(k.Pos, k.Radius + 0.75f, 1 + Vault);
        foreach (var k in ground.Stones) if (!k.Field && !Jumpable(k)) Mark(k.Pos, k.Radius + 0.55f, 0);
    }

    /// <summary>The nearest place to `p` where somebody can stand.</summary>
    public Vector3 Free(Vector3 p)
    {
        Refresh(); if (float.IsFinite(cost[At(p)])) return p;
        int x = Axis(p.X), z = Axis(p.Z);
        for (int r = 1; r < 14; r++) { int best = -1; float near = float.MaxValue; for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) { if (Math.Max(Math.Abs(i), Math.Abs(j)) != r || x + i < 0 || z + j < 0 || x + i >= N || z + j >= N) continue; int c = (z + j) * N + x + i; if (float.IsFinite(cost[c]) && Battle.Flat(Middle(c) - p).Length() is var d && d < near) { near = d; best = c; } } if (best >= 0) return Middle(best); }
        return p;
    }

    /// <summary>Open ground all the way, with nothing to go round, climb or jump?</summary>
    public bool Straight(Vector3 a, Vector3 b)
    {
        Refresh(); Vector3 to = Battle.Flat(b - a); float d = to.Length(); for (float t = 0.75f; t < d; t += 0.75f) if (cost[At(a + to * (t / d))] > 2f) return false; return true;
    }

    /// <summary>The way to one place from everywhere, so that a whole army needs only one.</summary>
    public sealed class Field
    {
        internal float[] Far = null!; internal int Known; Paths paths = null!; Vector3 goal;
        internal static Field To(Paths p, Vector3 goal) { var f = new Field { paths = p, goal = p.Free(goal) }; f.Spread(); return f; }
        /// <summary>Works it out again if the ground has changed.</summary>
        public void Renew() { if (Known != paths.ground.Changes) Spread(); }

        void Spread()
        {
            paths.Refresh(); Known = paths.known; Far = new float[N * N]; Array.Fill(Far, float.PositiveInfinity); var open = new PriorityQueue<int, float>(); int start = At(goal); Far[start] = 0; open.Enqueue(start, 0); var cost = paths.cost;
            while (open.TryDequeue(out int c, out float d))
            {
                if (d > Far[c]) continue;
                int x = c % N, z = c / N;
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    if (i == 0 && j == 0 || x + i < 0 || z + j < 0 || x + i >= N || z + j >= N) continue;
                    int to = c + j * N + i; if (!float.IsFinite(cost[to]) || i != 0 && j != 0 && !(float.IsFinite(cost[c + i]) && float.IsFinite(cost[c + j * N]))) continue;
                    float far = d + (i != 0 && j != 0 ? 1.414f : 1) * Cell * (cost[c] + cost[to]) / 2; if (far < Far[to]) { Far[to] = far; open.Enqueue(to, far); }
                }
            }
        }

        /// <summary>Metres still to go, counted as if all of it were flat. Infinite where there is no way.</summary>
        public float Left(Vector3 p) => Far[At(p)];

        /// <summary>Where to walk to next: the furthest spot of the next few that can be reached in a straight line.</summary>
        public Vector3 Next(Vector3 p)
        {
            int c = At(p); Vector3 best = goal; bool any = false;
            for (int n = 0; n < 6; n++)
            {
                int next = c, x = c % N, z = c / N; float low = Far[c];
                for (int j = Math.Max(0, z - 1); j <= Math.Min(N - 1, z + 1); j++) for (int i = Math.Max(0, x - 1); i <= Math.Min(N - 1, x + 1); i++) if (Far[j * N + i] < low) { low = Far[j * N + i]; next = j * N + i; }
                if (next == c) return any ? best : goal;
                c = next; Vector3 m = Middle(c); if (any && !paths.Straight(p, m)) break;
                best = m; any = true;
            }
            return best;
        }
    }
    public Field To(Vector3 goal) => Field.To(this, goal);
}
