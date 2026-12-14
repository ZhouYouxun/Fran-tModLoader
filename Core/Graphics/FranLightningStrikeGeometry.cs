using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;

namespace FranMod.Core.Graphics;

// Lightning Strike's 1.4.5.8 weapon geometry, adapted to explicit endpoints and 1.4.4.9.
// No tile/liquid checks: this geometry belongs exclusively to non-damaging visual projectiles.
internal sealed class FranLightningStrikeGeometry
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

    internal FranLightningStrikeGeometry(uint seed, Vector2 start, Vector2 end)
    {
        float chang = Vector2.Distance(start, end);
        if (!float.IsFinite(chang) || chang < 8f || chang > 1600f)
            return;
        iHateAI_Build(seed, 0, start, end, 0.9f, 8f, 0f, 1f);
    }

    private void iHateAI_Build(uint seed, int depth, Vector2 start, Vector2 target, float rotationStrength,
        float stepSize, float rangeStart, float rangeEnd)
    {
        Random32 random = new(seed);
        float zhuan = 0f;
        float[] ceng = new float[4];
        Vector2 dian = start;
        Vector2 zhou = target - start;
        float chang = zhou.Length();
        zhou /= chang;
        Vector2 fa = new(zhou.Y, -zhou.X);
        int limit = (int)Math.Max(chang * 2f / stepSize, 1f);
        Vector2[] points = new Vector2[limit];
        int forks = 0;
        int i;
        for (i = 0; i < limit; i++) {
            points[i] = dian;
            Vector2 sheng = target - dian;
            float forwardDistance = Vector2.Dot(sheng, zhou);
            if (forwardDistance < stepSize)
                break;
            float jindu = MathHelper.Clamp(1f - forwardDistance / chang, 0f, 1f);
            sheng /= sheng.Length();
            float sideways = -Vector2.Dot(sheng, fa);
            float tolerance = Math.Max(0.01f, Math.Min(jindu, 1f - jindu) * 10f);
            float correction = MathHelper.Clamp(sideways / tolerance, -1f, 1f);
            if (iHateAI_PickLayer(random.iHateAI_NextDouble(), 0.5f, out int layer))
            {
                float li = rotationStrength;
                for (int higher = 3; higher > layer; higher--)
                    li /= 1.5f;
                float noise = (float)random.iHateAI_NextDouble() * 2f - 1f;
                noise += (correction - noise * Math.Abs(correction)) / 2f;
                float xia = noise * li;
                float cha = xia - ceng[layer];
                zhuan += cha;
                ceng[layer] = xia;
                if (layer == 3)
                {
                    float roll = (float)random.iHateAI_NextDouble();
                    float chance = iHateAI_Remap(forks, 0f, 2f, 1f, 0f);
                    float reflectedAngle = zhuan - cha * 1.4f;
                    if (Math.Abs(cha) >= rotationStrength * 0.65f && jindu >= 0.3f &&
                        jindu <= 0.8f && depth < 2 && roll < chance &&
                        Math.Abs(reflectedAngle) < MathHelper.Pi * 4f / 9f)
                    {
                        forks++;
                        float gou = (1f - jindu) * 0.8f;
                        Vector2 forkTarget = dian + sheng.RotatedBy(reflectedAngle) * chang * gou;
                        iHateAI_Build(unchecked(random.State + 1), depth + 1, dian, forkTarget,
                            rotationStrength * 0.9f, stepSize * 0.8f,
                            MathHelper.Lerp(rangeStart, rangeEnd, jindu),
                            MathHelper.Lerp(rangeStart, rangeEnd, jindu + gou));
                    }
                }
            }
            float resetChance = iHateAI_Remap(jindu, 0.8f, 1f, 0f, 1f) +
                iHateAI_Remap(Math.Abs(correction), 0.5f, 1f, 0f, 1f);
            if (iHateAI_PickLayer(random.iHateAI_NextDouble(), resetChance, out int resetLayer))
            {
                resetLayer = 3 - resetLayer;
                zhuan -= ceng[resetLayer];
                ceng[resetLayer] = 0f;
            }
            dian += sheng.RotatedBy(zhuan) * stepSize;
        }
        if (i < limit)
            Array.Resize(ref points, i + 1);
        if (depth > 0 && i <= 2 || points.Length < 2)
            return;
        Bolts.Add(new Bolt
        {
            Points = points, Normals = iHateAI_CalculateNormals(points), Depth = depth,
            StartProgress = rangeStart, EndProgress = rangeEnd
        });
    }

    private static bool iHateAI_PickLayer(double value, float chance, out int layer) {
        for (layer = 0; layer < 4; layer++) {
            if (value >= (double)(1f - chance))
                return true;
            value /= chance;
        }
        return false;
    }

    private static Vector2[] iHateAI_CalculateNormals(Vector2[] points)
    {
        float[] rotations = new float[points.Length];
        float shang = (points[0] - points[1]).ToRotation();
        rotations[0] = shang;
        for (int i = 1; i < points.Length - 1; i++) {
            float xia = (points[i] - points[i + 1]).ToRotation();
            rotations[i] = shang + MathHelper.WrapAngle(xia - shang) / 2f;
            shang = xia;
        }
        rotations[^1] = shang;
        shang = rotations[0];
        for (int i = 1; i < rotations.Length - 1; i++) {
            float dangqian = rotations[i];
            rotations[i] += (MathHelper.WrapAngle(shang - dangqian) +
                MathHelper.WrapAngle(rotations[i + 1] - dangqian)) / 2f;
            shang = dangqian;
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
