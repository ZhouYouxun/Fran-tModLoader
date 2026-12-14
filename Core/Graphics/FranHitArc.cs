using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace FranMod.Core.Graphics;

// Lightning Strike's 1.4.5.8 weapon geometry, adapted to explicit endpoints and 1.4.4.9.
// Source: WeaponReference/LightningStrike/LightningGenerator.cs (1.4.5.8).
// Adapted from the local ArknightsMod Goldenglow geometry. No gameplay or shader hooks.
internal sealed class FranHitArc
{
    internal sealed class Bolt
    {
        internal Vector2[] Points;
        internal Vector2[] Normals;
        internal float StartProgress;
        internal float EndProgress;
        internal int Depth;
    }

    internal readonly List<Bolt> Bolts = new(7);

    private readonly float width;
    internal readonly Vector2 Point;

    internal FranHitArc(Vector2 p, ImpactThunder kind, int seed, bool spell = false)
    {
        Point = p;
        bool wave = kind == ImpactThunder.Wave, heavy = kind == ImpactThunder.Heavy;
        width = spell || wave ? 1.15f : heavy ? 2f : 1.55f;
        int count = spell ? 3 : wave ? 9 : 4;
        float h = spell ? 112 : wave ? 156 : heavy ? 552 : 384;
        float span = spell ? 26 : wave ? 64 : heavy ? 134 : 96;
        // 一次命中只摇一次骰子。收尾那几帧只改亮度，别又让雷跳舞了。
        for (int i = 0; i < count; i++) {
            int k = unchecked(seed * 397 + i * 2053);
            float x = 2f * (i + .2f + .6f * FranStarVfx.iHateAI_Noise(k)) / count - 1;
            float y = h * (1 - Math.Abs(x) * (wave ? .44f : .17f));
            iHateAI_Build(unchecked((uint)k), 0, p + new Vector2(span*x,-y), p, .9f, 8, 0, 1);
            if (wave || spell) continue;

            // Keep the side branches attached to actual bends, even on a nearly straight roll.
            var trunk = Bolts[^1].Points;
            for (int j = 0; j < 6; j++) {
                int key = unchecked(k + j * 71);
                float t = .14f + j * .135f + .07f * FranStarVfx.iHateAI_Noise(key + 3);
                Vector2 a = trunk[(int)(t * (trunk.Length-1))];
                int side = ((j+i)&1) == 0 ? -1 : 1;
                Vector2 b = a + new Vector2(side * (45 + 80 * FranStarVfx.iHateAI_Noise(key+5)),
                    Math.Min(p.Y-a.Y, 55 + 74 * FranStarVfx.iHateAI_Noise(key+8)));
                iHateAI_Build((uint)key, 1, a, b, .82f, 6.4f, 0, 1);
                if (!heavy) continue;
                var branch = Bolts[^1].Points;
                Vector2 fork = branch[branch.Length * 2 / 3];
                iHateAI_Build(unchecked((uint)key+19), 2, fork, fork + new Vector2(-side*23,45), .72f, 5.12f, 0, 1);
            }
        }
    }

    internal void iHateAI_Draw(float alpha, bool resume = false)
    {
        if (alpha <= 0) return;
        // Thin white core, cyan/violet rim. Keep Fran's existing batch and player shader state.
        for (int pass = 0; pass < 3; pass++)
        for (int j = 0; j < Bolts.Count; j++) {
            var b = Bolts[j];
            float power = b.Depth == 0 ? 1 : b.Depth == 1 ? .64f : .46f;
            Color hue = (j & 1) == 0 ? new Color(36,220,255) : new Color(150,93,255);
            Color tint = pass == 2 ? Color.White : hue;
            tint *= alpha * power * (pass == 0 ? .22f : pass == 1 ? .87f : 1f);
            float w = width * (pass == 0 ? 1.85f : pass == 1 ? 1 : .46f);
            FranCelMesh.iHateAI_Reserve((b.Points.Length-1)*6, resume);
            Vector2 l = default, r = default;
            for (int i = 0; i < b.Points.Length; i++) {
                float t = MathHelper.Lerp(b.StartProgress,b.EndProgress,i/(b.Points.Length-1f));
                float size = w * iHateAI_Remap(t,.5f,1,1,.5f);
                if (b.Depth > 0) size *= .78f * iHateAI_Remap(b.EndProgress-t,0,.1f,0,1);
                Vector2 d = b.Normals[i]*size;
                Vector2 a = b.Points[i]+d, c = b.Points[i]-d;
                if (i > 0) FranCelMesh.iHateAI_Quad(l,a,c,r,tint);
                l = a;
                r = c;
            }
        }
    }

    private void iHateAI_Build(uint seed, int depth, Vector2 start, Vector2 target, float rotationStrength,
        float stepSize, float rangeStart, float rangeEnd)
    {
        Random32 random = new(seed);
        float rotation = 0f;
        float[] layers = new float[4];
        Vector2 point = start;
        Vector2 axis = target - start;
        float length = axis.Length();
        axis /= length;
        Vector2 normal = new(axis.Y, -axis.X);
        int limit = (int)Math.Max(length * 2f / stepSize, 1f);
        Vector2[] points = new Vector2[limit];
        int forks = 0;
        int i;
        for (i = 0; i < limit; i++)
        {
            points[i] = point;
            Vector2 remaining = target - point;
            float forwardDistance = Vector2.Dot(remaining, axis);
            if (forwardDistance < stepSize)
                break;
            float progress = MathHelper.Clamp(1f - forwardDistance / length, 0f, 1f);
            remaining /= remaining.Length();
            float sideways = -Vector2.Dot(remaining, normal);
            float tolerance = Math.Max(0.01f, Math.Min(progress, 1f - progress) * 10f);
            float correction = MathHelper.Clamp(sideways / tolerance, -1f, 1f);
            if (iHateAI_PickLayer(random.iHateAI_NextDouble(), 0.5f, out int layer))
            {
                float strength = rotationStrength;
                for (int higher = 3; higher > layer; higher--)
                    strength /= 1.5f;
                float noise = (float)random.iHateAI_NextDouble() * 2f - 1f;
                noise += (correction - noise * Math.Abs(correction)) / 2f;
                float next = noise * strength;
                float delta = next - layers[layer];
                rotation += delta;
                layers[layer] = next;
                if (layer == 3)
                {
                    float roll = (float)random.iHateAI_NextDouble();
                    float chance = iHateAI_Remap(forks, 0f, 2f, 1f, 0f);
                    float reflectedAngle = rotation - delta * 1.4f;
                    if (Math.Abs(delta) >= rotationStrength * 0.65f && progress >= 0.3f &&
                        progress <= 0.8f && depth < 2 && roll < chance &&
                        Math.Abs(reflectedAngle) < MathHelper.Pi * 4f / 9f)
                    {
                        forks++;
                        float reach = (1f - progress) * 0.8f;
                        Vector2 forkTarget = point + remaining.RotatedBy(reflectedAngle) * length * reach;
                        iHateAI_Build(unchecked(random.State + 1), depth + 1, point, forkTarget,
                            rotationStrength * 0.9f, stepSize * 0.8f,
                            MathHelper.Lerp(rangeStart, rangeEnd, progress),
                            MathHelper.Lerp(rangeStart, rangeEnd, progress + reach));
                    }
                }
            }
            float resetChance = iHateAI_Remap(progress, 0.8f, 1f, 0f, 1f) +
                iHateAI_Remap(Math.Abs(correction), 0.5f, 1f, 0f, 1f);
            if (iHateAI_PickLayer(random.iHateAI_NextDouble(), resetChance, out int resetLayer))
            {
                resetLayer = 3 - resetLayer;
                rotation -= layers[resetLayer];
                layers[resetLayer] = 0f;
            }
            point += remaining.RotatedBy(rotation) * stepSize;
        }
        if (i < limit)
            Array.Resize(ref points, i + 1);
        points[^1] = target;
        if (depth > 0 && i <= 2 || points.Length < 2)
            return;
        Bolts.Add(new Bolt
        {
            Points = points, Normals = iHateAI_CalculateNormals(points), Depth = depth,
            StartProgress = rangeStart, EndProgress = rangeEnd
        });
    }

    private static bool iHateAI_PickLayer(double value, float chance, out int layer)
    {
        for (layer = 0; layer < 4; layer++)
        {
            if (value >= (double)(1f - chance))
                return true;
            value /= chance;
        }
        return false;
    }

    private static Vector2[] iHateAI_CalculateNormals(Vector2[] points)
    {
        float[] rotations = new float[points.Length];
        float previous = (points[0] - points[1]).ToRotation();
        rotations[0] = previous;
        for (int i = 1; i < points.Length - 1; i++)
        {
            float next = (points[i] - points[i + 1]).ToRotation();
            rotations[i] = previous + MathHelper.WrapAngle(next - previous) / 2f;
            previous = next;
        }
        rotations[^1] = previous;
        previous = rotations[0];
        for (int i = 1; i < rotations.Length - 1; i++)
        {
            float current = rotations[i];
            rotations[i] += (MathHelper.WrapAngle(previous - current) +
                MathHelper.WrapAngle(rotations[i + 1] - current)) / 2f;
            previous = current;
        }
        Vector2[] normals = new Vector2[points.Length];
        for (int i = 0; i < normals.Length; i++)
            normals[i] = (rotations[i] + MathHelper.PiOver2).ToRotationVector2();
        return normals;
    }

    internal static float iHateAI_Remap(float value, float from, float to, float low, float high) =>
        MathHelper.Lerp(low, high, MathHelper.Clamp((value - from) / (to - from), 0f, 1f));

    // The original 32-bit generator is kept separate from Terraria's mutable global RNG.
    private struct Random32
    {
        internal uint State;
        internal Random32(uint seed) => State = seed;
        internal double iHateAI_NextDouble()
        {
            State = unchecked(State * 2438952949u + 1u);
            return State / 4294967296.0;
        }
    }
}
