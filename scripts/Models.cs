using System;
using Godot;

namespace SMG;

/// <summary>Our two armies. Everything faces +Z and stands on y = 0, in metres, like the Noor Interchange files.</summary>
public static class Models
{
    static readonly Color Ivory = new(0.78f, 0.74f, 0.64f), Cloth = new(0.16f, 0.17f, 0.2f), Rust = new(0.72f, 0.3f, 0.14f), Steel = new(0.2f, 0.21f, 0.23f), Cyan = new(0.35f, 0.95f, 1f);
    static readonly Color Shell = new(0.07f, 0.27f, 0.29f), ShellPale = new(0.2f, 0.5f, 0.46f), Joint = new(0.2f, 0.13f, 0.2f), Amber = new(1f, 0.58f, 0.14f);
    /// <summary>What Slingers throw. Nothing else is this green, so it reads as danger.</summary>
    public static readonly Color Glob = new(0.72f, 1f, 0.2f);

    public static ArrayMesh Trooper(Material m)
    {
        var k = new MeshKit();
        foreach (int s in new[] { -1, 1 })
        {
            k.StepPhase = s > 0 ? 0 : Mathf.Pi; k.Swing = p => Math.Clamp((0.95f - p.Y) / 0.95f, 0, 1);
            k.Set(Cloth, 0.9f).Limb(new(s * 0.12f, 0.92f, 0), new(s * 0.15f, 0.5f, 0.04f), 0.11f, 0.085f);
            k.Set(Ivory, 0.45f).Limb(new(s * 0.15f, 0.5f, 0.04f), new(s * 0.16f, 0.14f, -0.02f), 0.105f, 0.115f);
            k.Set(Cloth, 0.8f).Box(new(s * 0.16f, 0.06f, 0.04f), new(0.17f, 0.12f, 0.32f));
        }
        k.Swing = _ => 0;
        k.Set(Cloth, 0.9f).Ball(new(0, 0.98f, 0), new(0.2f, 0.15f, 0.15f));
        k.Set(Ivory, 0.42f).Ball(new(0, 1.27f, 0.01f), new(0.25f, 0.27f, 0.19f));
        k.Set(Rust, 0.5f).Limb(new(-0.2f, 1.3f, -0.29f), new(0.2f, 1.3f, -0.29f), 0.15f, 0.15f, 9); // a drum across the back
        k.Set(Steel, 0.4f).Limb(new(0.2f, 1.35f, -0.3f), new(0.25f, 1.98f, -0.36f), 0.012f, 0.006f, 4);
        // bell helmet with one upright slit of light
        k.Set(Ivory, 0.35f).Ball(new(0, 1.62f, 0.01f), new(0.185f, 0.24f, 0.2f), 12, 6, 0, 0.62f);
        k.Set(Steel, 0.5f).Ball(new(0, 1.55f, 0.01f), new(0.15f, 0.13f, 0.16f));
        k.Set(Cyan, 0.3f, 2.6f).Box(new(0, 1.63f, 0.205f), new(0.04f, 0.2f, 0.03f));
        // both hands on the rifle; +Z is ahead, so the right side is -X
        k.Set(Cloth, 0.9f).Limb(new(-0.26f, 1.4f, 0), new(-0.3f, 1.17f, 0.1f), 0.08f, 0.065f).Limb(new(-0.3f, 1.17f, 0.1f), new(-0.13f, 1.2f, 0.3f), 0.06f, 0.05f);
        k.Limb(new(0.26f, 1.4f, 0), new(0.25f, 1.17f, 0.2f), 0.08f, 0.065f).Limb(new(0.25f, 1.17f, 0.2f), new(-0.08f, 1.23f, 0.52f), 0.06f, 0.05f);
        k.Set(Steel, 0.35f).Box(new(-0.12f, 1.27f, 0.36f), new(0.06f, 0.13f, 0.6f)).Limb(new(-0.12f, 1.28f, 0.6f), new(-0.12f, 1.28f, 0.93f), 0.022f, 0.02f, 6);
        k.Set(Rust, 0.5f).Box(new(-0.12f, 1.15f, 0.42f), new(0.05f, 0.18f, 0.09f));
        return k.Build(m);
    }

    /// <summary>Lantern bugs: low, six-legged, with shears in front and a lamp held up behind.</summary>
    public static ArrayMesh Skitter(Material m)
    {
        var k = new MeshKit(); Legs(k, 0.3f, 0.55f, 0.5f, 1.0f, 0.075f);
        k.Set(Shell, 0.25f).Ball(new(0, 0.56f, -0.1f), new(0.36f, 0.25f, 0.62f), 12, 7).Ball(new(0, 0.56f, 0.58f), new(0.22f, 0.16f, 0.26f));
        k.Set(ShellPale, 0.3f); foreach (int s in new[] { -1, 1 }) k.Ball(new(s * 0.2f, 0.7f, -0.12f), new(0.2f, 0.13f, 0.5f), 8, 5);
        foreach (int s in new[] { -1, 1 })
        {
            k.Set(Joint, 0.4f).Limb(new(s * 0.14f, 0.5f, 0.72f), new(s * 0.3f, 0.44f, 0.98f), 0.055f, 0.045f).Limb(new(s * 0.3f, 0.44f, 0.98f), new(s * 0.05f, 0.4f, 1.24f), 0.05f, 0.008f);
            k.Set(Amber, 0.3f, 1.6f).Ball(new(s * 0.13f, 0.66f, 0.72f), Vector3.One * 0.04f, 6, 4);
        }
        k.Set(Joint, 0.5f).Limb(new(0, 0.62f, -0.6f), new(0, 1.0f, -0.92f), 0.08f, 0.04f);
        k.Set(Amber, 0.2f, 3f).Ball(new(0, 1.12f, -0.9f), new(0.14f, 0.19f, 0.14f), 9, 6);
        return k.Build(m);
    }

    public static ArrayMesh Brute(Material m)
    {
        var k = new MeshKit(); Legs(k, 1.05f, 1.3f, 1.25f, 2.3f, 0.24f);
        k.Set(Joint, 0.6f).Ball(new(0, 1.35f, 0), new(1.15f, 0.6f, 1.7f), 12, 7);
        for (int i = 0; i < 4; i++) k.Set(i % 2 == 0 ? Shell : ShellPale, 0.25f).Ball(new(0, 1.5f - i * 0.05f, 0.95f - i * 0.65f), new(1.42f - i * 0.12f, 1.05f - i * 0.1f, 0.75f), 16, 5, 0, 0.55f, new Basis(Vector3.Right, -0.35f));
        k.Set(Shell, 0.3f).Ball(new(0, 1.1f, 1.95f), new(0.95f, 0.4f, 0.5f), 12, 6); // a shovel of a head
        k.Set(ShellPale, 0.35f).Box(new(0, 0.82f, 2.35f), new(1.9f, 0.12f, 0.55f), new Basis(Vector3.Right, 0.35f));
        foreach (int s in new[] { -1, 1 }) k.Set(Amber, 0.3f, 1.8f).Ball(new(s * 0.55f, 1.4f, 2.2f), Vector3.One * 0.1f, 6, 4);
        for (int i = 0; i < 3; i++) k.Set(Amber, 0.2f, 2.6f).Ball(new((i - 1) * 0.62f, 2.25f - MathF.Abs(i - 1) * 0.2f, -1.0f), new(0.2f, 0.36f, 0.2f), 9, 6);
        return k.Build(m);
    }

    /// <summary>Tall on stilts, with a tail curled over its head and a pouch of light in it, ready to throw.</summary>
    public static ArrayMesh Slinger(Material m)
    {
        var k = new MeshKit(); Color violet = new(0.3f, 0.2f, 0.42f), pale = new(0.56f, 0.46f, 0.62f); Legs(k, 0.3f, 1.75f, 0.75f, 1.25f, 0.075f);
        k.Set(violet, 0.3f).Ball(new(0, 1.9f, 0), new(0.36f, 0.42f, 0.55f), 12, 7).Ball(new(0, 2.0f, 0.58f), new(0.2f, 0.17f, 0.3f)); k.Set(pale, 0.35f).Ball(new(0, 2.12f, -0.05f), new(0.27f, 0.28f, 0.46f), 10, 5);
        foreach (int s in new[] { -1, 1 }) k.Set(Glob, 0.3f, 1.4f).Ball(new(s * 0.12f, 2.1f, 0.76f), Vector3.One * 0.045f, 6, 4);
        Vector3[] tail = { new(0, 1.95f, -0.45f), new(0, 2.3f, -0.95f), new(0, 2.85f, -1.05f), new(0, 3.3f, -0.72f), new(0, 3.45f, -0.25f) };
        for (int i = 0; i < 4; i++) k.Set(i % 2 == 0 ? violet : pale, 0.35f).Limb(tail[i], tail[i + 1], 0.17f - i * 0.03f, 0.14f - i * 0.03f, 8);
        k.Set(pale, 0.5f).Ball(new(0, 3.42f, 0), new(0.34f, 0.3f, 0.34f), 12, 5, 0.5f, 1); k.Set(Glob, 0.15f, 2.2f).Ball(new(0, 3.5f, 0), Vector3.One * 0.27f, 10, 7);
        return k.Build(m);
    }

    public static ArrayMesh Nest(Material m)
    {
        var k = new MeshKit(); var r = new Random(5);
        k.Set(new Color(0.17f, 0.13f, 0.17f), 0.85f).Ball(new(0, -0.6f, 0), new(6.2f, 3.4f, 6.2f), 22, 8, 0, 0.6f);
        for (int i = 0; i < 9; i++)
        {
            float a = i / 9f * Mathf.Tau, d = i % 3 == 0 ? 1.6f : 3.6f, h = i % 3 == 0 ? 7.5f + r.NextSingle() * 2 : 3.6f + r.NextSingle() * 2;
            Vector3 foot = new(MathF.Sin(a) * d, 0.8f, MathF.Cos(a) * d), tip = new(foot.X * 1.25f, h, foot.Z * 1.25f);
            k.Set(new Color(0.2f, 0.15f, 0.2f), 0.7f).Limb(foot, tip, 1.15f, 0.42f, 9);
            k.Set(Amber, 0.3f, 3.2f).Ball(tip + Vector3.Up * 0.25f, new(0.4f, 0.55f, 0.4f), 9, 6);
        }
        return k.Build(m);
    }

    static void Legs(MeshKit k, float hip, float hipY, float knee, float reach, float thick)
    {
        for (int i = 0; i < 6; i++)
        {
            int s = i % 2 == 0 ? -1 : 1, row = i / 2 - 1; float z = -row * reach * 0.42f, foot = z - row * reach * 0.4f;
            k.StepPhase = (i / 2 + i % 2) % 2 == 0 ? 0 : Mathf.Pi; // three feet stay down at any time
            k.Swing = p => Math.Clamp((MathF.Abs(p.X) - hip * 0.8f) / (reach - hip * 0.8f), 0, 1);
            Vector3 a = new(s * hip * 0.8f, hipY, z), b = new(s * (hip + reach) * 0.55f, hipY + knee * 0.75f, (z + foot) / 2), c = new(s * reach, 0.02f, foot);
            k.Set(Joint, 0.45f).Limb(a, b, thick * 0.8f, thick); k.Set(Shell, 0.3f).Limb(b, c, thick, thick * 0.18f);
        }
        k.Swing = _ => 0;
    }
}
