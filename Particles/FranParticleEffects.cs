using System;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FranMod.Content.Projectiles;

internal static class FranParticleEffects
{
    private static Color iHateAI_WhiteCore(Color color, float amount = 0.74f) => Color.Lerp(color, Color.White, amount);

    private static void iHateAI_Spawn(FranParticle particle) => FranParticleSystem.iHateAI_Spawn(particle);

    public static void iHateAI_MeleeTrail(Vector2 tip, Vector2 bladeDirection, Vector2 tangent, Color color,
        float intensity, int combo, bool flame)
    {
        if (Main.dedServ || intensity < 0.1f)
            return;

        bladeDirection = bladeDirection.SafeNormalize(Vector2.UnitX);
        tangent = tangent.SafeNormalize(bladeDirection.RotatedBy(MathHelper.PiOver2));
        float heavy = combo == 2 ? 1.45f : combo == 3 ? 1.2f : 1f;

        iHateAI_Spawn(new FranSparkParticle(tip - bladeDirection * Main.rand.NextFloat(3f, 18f),
            tangent * Main.rand.NextFloat(2.8f, 7.5f) * heavy + Main.rand.NextVector2Circular(1.2f, 1.2f),
            color, Main.rand.NextFloat(0.07f, 0.13f) * heavy,
            new Vector2(Main.rand.NextFloat(0.45f, 0.8f), Main.rand.NextFloat(1.5f, 2.4f)),
            Main.rand.Next(10, 17), critical: combo == 2));

        if (Main.rand.NextBool(combo == 2 ? 1 : 2))
            iHateAI_Spawn(new FranLineParticle(tip, tangent * Main.rand.NextFloat(1.8f, 5.4f), iHateAI_WhiteCore(color),
                Main.rand.NextFloat(24f, 52f) * heavy, Main.rand.NextFloat(1.5f, 3.2f), Main.rand.Next(8, 14)));

        if (Main.rand.NextBool(3))
            iHateAI_Spawn(new FranGlowOrbParticle(tip - bladeDirection * Main.rand.NextFloat(5f, 24f),
                tangent * Main.rand.NextFloat(0.4f, 1.5f), color,
                Main.rand.NextFloat(0.05f, 0.10f), Main.rand.NextFloat(0.015f, 0.04f), Main.rand.Next(8, 15), true));

        if (combo == 2 && Main.rand.NextBool(2))
            iHateAI_Spawn(new FranBladeChipParticle(tip + Main.rand.NextVector2Circular(10f, 10f),
                tangent * Main.rand.NextFloat(3.5f, 9f) + Main.rand.NextVector2Circular(2f, 2f), color,
                Main.rand.NextFloat(0.8f, 1.35f), Main.rand.Next(12, 20), 0.09f));

        if (combo == 3 && Main.rand.NextBool(2))
            iHateAI_Spawn(new FranBoltParticle(tip, -bladeDirection * Main.rand.NextFloat(1.5f, 4.5f), color,
                Main.rand.NextFloat(0.18f, 0.3f), new Vector2(0.55f, 1.4f), Main.rand.Next(8, 13)));

        if (flame && Main.rand.NextBool(3))
            iHateAI_Spawn(new FranHeavySmokeParticle(tip - bladeDirection * Main.rand.NextFloat(8f, 30f),
                -tangent * Main.rand.NextFloat(0.5f, 1.8f), new Color(255, 74, 25),
                Main.rand.NextFloat(0.22f, 0.38f), Main.rand.Next(18, 28), 0.42f, true));
    }

    public static void iHateAI_MeleeImpact(Vector2 center, Vector2 incomingDirection, Color color, int combo)
    {
        if (Main.dedServ)
            return;

        // 大剑命中的小型冲击波保持等比圆形，外侧切痕继续表达入射方向。
        incomingDirection = incomingDirection.SafeNormalize(Vector2.UnitX);
        Vector2 fa = incomingDirection.RotatedBy(MathHelper.PiOver2);
        float intensity = combo == 2 ? 1.22f : combo == 3 ? 1.08f : 0.94f;
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, color,
            Vector2.One * 0.10f, Vector2.One * 0.52f * intensity,
            incomingDirection.ToRotation(), combo == 2 ? 15 : 12, preserveCircularShape: true));

        int cutCount = combo == 2 ? 4 : combo == 3 ? 3 : 2;
        float middle = (cutCount - 1f) * 0.5f;
        for (int i = 0; i < cutCount; i++) {
            float lane = i - middle;
            Vector2 cutDirection = incomingDirection.RotatedBy(lane * 0.085f);
            Vector2 wei = center - incomingDirection * (3f + MathF.Abs(lane) * 2f) + fa * lane * 6f;
            Vector2 sudu = incomingDirection * (2.6f + i * 0.55f) + fa * lane * 1.15f;
            iHateAI_Spawn(new FranBladeEdgeMoteParticle(wei, sudu, cutDirection,
                i == cutCount / 2 ? Color.White : color,
                (combo == 2 ? 31f : 25f) - MathF.Abs(lane) * 3f,
                combo == 2 ? 1.7f : 1.45f, combo == 2 ? 12 : 10));
        }

        float arcSide = combo == 3 ? -1f : 1f;
        iHateAI_Spawn(new FranBladeArcFragmentParticle(center - incomingDirection * 4f,
            incomingDirection * 0.7f + fa * arcSide * 0.28f, incomingDirection, color,
            combo == 2 ? 32f : 26f, arcSide * (combo == 2 ? 0.86f : 0.68f),
            combo == 2 ? 2.8f : 2.2f, combo == 2 ? 13 : 11, arcSide * 0.018f));
    }

    public static void iHateAI_PhantomBladeExplosion(Vector2 center, Vector2 direction, float scale = 1f)
    {
        if (Main.dedServ)
            return;

        direction = direction.SafeNormalize(Vector2.UnitX);
        iHateAI_Spawn(new FranPhantomCutParticle(center, direction.ToRotation(), scale));
        // 烟冠和魔力流由命中绘制器负责，粒子只补一次短促穿刺和轻盈余光。
        for (int i = 0; i < 6; i++) {
            Vector2 ray = direction.RotatedBy(Main.rand.NextFloat(-0.65f, 0.65f));
            float san = Main.rand.NextFloat(2f, 4f);
            FranParticleSystem.iHateAI_Spawn(new FranSparkParticle(center + Main.rand.NextVector2Circular(4f, 4f) * san, ray * Main.rand.NextFloat(3f, 10f) * san,
                i % 3 == 0 ? FranPhantomVisuals.Cyan : FranPhantomVisuals.Blue,
                Main.rand.NextFloat(0.09f, 0.18f), new Vector2(0.4f, 2.1f), Main.rand.Next(9, 17), 0.82f), spawnSupportingDust: false);
        }
        iHateAI_PhantomMatrixAftershock(center, direction);
    }

    public static void iHateAI_PhantomMatrixAftershock(Vector2 center, Vector2 direction)
    {
        if (Main.dedServ) return;
        direction = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < 4; i++) {
            Vector2 ray = direction.RotatedBy(Main.rand.NextFloat(-1.3f, 1.3f));
            float san = Main.rand.NextFloat(2f, 4f);
            Vector2 wei = center + ray * Main.rand.NextFloat(5f, 22f) * san;
            if (i < 1)
                FranParticleSystem.iHateAI_Spawn(new FranBladeChipParticle(wei, ray * Main.rand.NextFloat(1f, 2.5f) * san,
                    FranPhantomVisuals.Blue, Main.rand.NextFloat(0.22f, 0.4f), Main.rand.Next(12, 20), 0.015f), false);
            FranLightingBoltsSystem.iHateAI_SpawnBlueFlightLight(wei, ray * (0.4f * san),
                i % 2 == 0 ? FranPhantomVisuals.Cyan : FranPhantomVisuals.Blue, Main.rand.NextFloat(0.5f, 0.8f));
        }
    }

    public static void iHateAI_SpawnImpact(Vector2 center, Vector2 direction, Color color, int count, float speed,
        float scale = 1f)
    {
        direction = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < count; i++) {
            Vector2 sudu = direction.RotatedByRandom(0.95f) * Main.rand.NextFloat(speed * 0.28f, speed);
            if (i % 3 == 0)
                iHateAI_Spawn(new FranLineParticle(center + Main.rand.NextVector2Circular(6f, 6f), sudu,
                    i % 5 == 0 ? Color.White : color, Main.rand.NextFloat(22f, 52f) * scale,
                    Main.rand.NextFloat(1.2f, 2.8f) * scale, Main.rand.Next(8, 17)));
            else
                iHateAI_Spawn(new FranSparkParticle(center + Main.rand.NextVector2Circular(8f, 8f), sudu,
                    i % 4 == 0 ? Color.White : color, Main.rand.NextFloat(0.06f, 0.13f) * scale,
                    new Vector2(0.5f, Main.rand.NextFloat(1.2f, 2.1f)), Main.rand.Next(10, 20), critical: i % 4 == 0));
        }
    }

    public static void iHateAI_CrescentWake(Vector2 center, Vector2 velocity, Color color, float width)
    {
        Vector2 back = -velocity.SafeNormalize(Vector2.UnitX);
        iHateAI_Spawn(new FranLineParticle(center + Main.rand.NextVector2Circular(width * 0.22f, width * 0.22f),
            back * Main.rand.NextFloat(0.8f, 2.4f), color, Main.rand.NextFloat(28f, 62f),
            Main.rand.NextFloat(1.2f, 2.6f), Main.rand.Next(10, 18)));
        if (Main.rand.NextBool(3))
            iHateAI_Spawn(new FranWaterParticle(center, back.RotatedByRandom(0.55f) * Main.rand.NextFloat(1.2f, 3.8f),
                Color.Lerp(color, Color.White, 0.18f), Main.rand.NextFloat(0.5f, 0.9f), Main.rand.Next(14, 24), 0.04f));
    }

    public static void iHateAI_StarlightOrbit(Vector2 center, Color color, float phase)
    {
        float jiao = phase * 0.12f + Main.rand.NextFloat(-0.22f, 0.22f);
        Vector2 wei = center + jiao.ToRotationVector2() * Main.rand.NextFloat(18f, 38f);
        iHateAI_Spawn(new FranStarMoteParticle(wei, jiao.ToRotationVector2().RotatedBy(MathHelper.PiOver2) * 0.45f,
            Color.White, color, Main.rand.NextFloat(0.28f, 0.55f), Main.rand.Next(18, 30)));
    }

    public static void iHateAI_StarlightWake(Vector2 center, Vector2 velocity, Color color)
    {
        Vector2 back = -velocity.SafeNormalize(Vector2.UnitX);
        iHateAI_Spawn(new FranStarMoteParticle(center + Main.rand.NextVector2Circular(8f, 8f),
            back.RotatedByRandom(0.7f) * Main.rand.NextFloat(0.5f, 2.5f), Color.White, color,
            Main.rand.NextFloat(0.24f, 0.48f), Main.rand.Next(15, 26)));
        if (Main.rand.NextBool(2))
            iHateAI_Spawn(new FranGlowOrbParticle(center, back * 0.8f, color, 0.09f, 0.02f, 12));
    }

    public static void iHateAI_Implosion(Vector2 center, Color color, float scale = 1f)
    {
        for (int i = 0; i < 18; i++) {
            Vector2 fang = (MathHelper.TwoPi * i / 18f).ToRotationVector2();
            Vector2 wei = center + fang * Main.rand.NextFloat(55f, 110f) * scale;
            iHateAI_Spawn(new FranLineParticle(wei, -fang * Main.rand.NextFloat(3f, 8f), color,
                Main.rand.NextFloat(28f, 58f) * scale, Main.rand.NextFloat(1.5f, 3f) * scale, Main.rand.Next(12, 20)));
        }
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, color, Vector2.One * 0.9f * scale,
            Vector2.One * 0.12f * scale, 0f, 18));
    }

    public static void iHateAI_Compression(Vector2 center, Vector2 velocity, Color color, float phase, bool released)
    {
        Vector2 fang = velocity.SafeNormalize(Vector2.UnitX);
        if (released)
        {
            iHateAI_Spawn(new FranDirectionalRingParticle(center, fang * 0.6f, color, new Vector2(0.08f, 0.16f),
                new Vector2(0.95f, 0.34f), fang.ToRotation(), 15));
            iHateAI_SpawnImpact(center, fang, color, 14, 9f, 1.15f);
        }
        else if (Main.rand.NextBool(2))
        {
            Vector2 wei = center + Main.rand.NextVector2CircularEdge(48f, 48f);
            iHateAI_Spawn(new FranLineParticle(wei, (center - wei).SafeNormalize(Vector2.Zero) * 3.5f,
                color, 30f, 2f, 15));
        }
    }

    public static void iHateAI_InwardSpark(Vector2 center, Color color, float minRadius, float maxRadius, float speed,
        float scale = 1f)
    {
        Vector2 wei = center + Main.rand.NextVector2Unit() * Main.rand.NextFloat(minRadius, maxRadius);
        iHateAI_Spawn(new FranLineParticle(wei, (center - wei).SafeNormalize(Vector2.Zero) * speed,
            color, Main.rand.NextFloat(24f, 48f) * scale, Main.rand.NextFloat(1.4f, 2.8f) * scale,
            Main.rand.Next(12, 20)));
    }

    public static void iHateAI_LineRelease(Vector2 start, Vector2 end, Color color, int count, float strength = 1f)
    {
        Vector2 fang = (end - start).SafeNormalize(Vector2.UnitX);
        Vector2 fa = fang.RotatedBy(MathHelper.PiOver2);
        for (int i = 0; i < count; i++) {
            Vector2 wei = Vector2.Lerp(start, end, Main.rand.NextFloat()) + fa * Main.rand.NextFloat(-9f, 9f);
            iHateAI_Spawn(new FranLineParticle(wei, fang.RotatedByRandom(0.35f) * Main.rand.NextFloat(2f, 6f) * strength,
                color, Main.rand.NextFloat(20f, 52f) * strength, Main.rand.NextFloat(1.2f, 2.6f), Main.rand.Next(8, 16)));
        }
    }

    public static void iHateAI_AuraMote(Vector2 center, Color color, bool flame, float radius = 42f)
    {
        Vector2 pian = Main.rand.NextVector2CircularEdge(radius, radius);
        if (flame)
            iHateAI_Spawn(new FranHeavySmokeParticle(center + pian, -pian.SafeNormalize(Vector2.UnitY) * 0.55f,
                color, Main.rand.NextFloat(0.16f, 0.28f), Main.rand.Next(18, 30), 0.35f, true));
        else
            iHateAI_Spawn(new FranGlowOrbParticle(center + pian, -pian.SafeNormalize(Vector2.UnitY) * 0.42f,
                color, 0.07f, 0.018f, Main.rand.Next(16, 28)));
    }

    public static void iHateAI_Burst(Vector2 center, Color color, float scale, FranBurstStyle style, float rotation)
    {
        Vector2 fang = rotation.ToRotationVector2();
        int customParticleEstimate = style switch
        {
            FranBurstStyle.SkillTaker => 20,
            FranBurstStyle.ThorsHammer => 18,
            FranBurstStyle.ShipCutter => 18,
            FranBurstStyle.DashImpact => 18,
            FranBurstStyle.AirDraw => 19,
            FranBurstStyle.Flame => 22,
            _ => 12
        };
        FranVanillaDustEffects.iHateAI_Burst(center, fang, color, style, customParticleEstimate, scale);
        switch (style)
        {
            case FranBurstStyle.Telekinetic:
                iHateAI_Implosion(center, color, scale);
                iHateAI_StarlightOrbit(center, color, rotation * 17f);
                break;
            case FranBurstStyle.SkillTaker:
                iHateAI_SkillTakerNovaExplosion(center, fang, color, scale);
                break;
            case FranBurstStyle.Barrier:
                iHateAI_BarrierWard(center, color, scale);
                break;
            case FranBurstStyle.SwordArray:
                iHateAI_BladeConstellation(center, color, scale, 12);
                break;
            case FranBurstStyle.Flame:
                for (int i = 0; i < 10; i++)
                    iHateAI_AuraMote(center + Main.rand.NextVector2Circular(18f, 18f), color, true, 48f * scale);
                iHateAI_SpawnImpact(center, fang, color, 12, 8f * scale, scale);
                break;
            case FranBurstStyle.AirDraw:
                iHateAI_LineRelease(center - fang * 50f * scale, center + fang * 70f * scale, color, 18, scale);
                iHateAI_Spawn(new FranDirectionalRingParticle(center, fang, color, new Vector2(0.06f, 0.12f),
                    new Vector2(1.15f, 0.42f) * scale, rotation, 15));
                break;
            case FranBurstStyle.Lightning:
                iHateAI_LightningBurst(center, color, 10, scale);
                break;
            case FranBurstStyle.ThorsHammer:
                // The hammer projectile emits its dedicated high-speed ordered/chaotic detonation
                // immediately on impact. Do not append the old slow generic lightning cloud here.
                break;
            case FranBurstStyle.ShipCutter:
                iHateAI_WaterBurst(center, fang, color, 18, scale);
                break;
            case FranBurstStyle.DashImpact:
                iHateAI_SpawnImpact(center, fang, color, 18, 11f * scale, scale);
                break;
            case FranBurstStyle.Potential:
                iHateAI_Implosion(center, color, scale * 1.2f);
                iHateAI_HeartMagic(center, fang, Color.Lerp(color, Color.Magenta, 0.35f), scale, 6);
                break;
            default:
                iHateAI_MeleeImpact(center, fang, color, 2);
                break;
        }
    }

    private static void iHateAI_SkillTakerNovaExplosion(Vector2 center, Vector2 direction, Color color, float scale)
    {
        direction = direction.SafeNormalize(Vector2.UnitX);
        Color pale = Color.Lerp(color, Color.White, 0.68f);
        Color deep = Color.Lerp(color, new Color(72, 8, 112), 0.46f);

        // Three differently timed circles give the detonation a bright core, a purple body and
        // a slower afterglow without falling back to the generic HardBloom plate.
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, Vector2.Zero, pale,
            12f * scale, 58f * scale, 11, 0.96f));
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, -direction * 0.18f, color,
            22f * scale, 118f * scale, 18, 0.84f, spin: 0.025f));
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, -direction * 0.10f, deep,
            34f * scale, 146f * scale, 24, 0.52f, spin: -0.018f));
        iHateAI_Spawn(new FranRingPulseParticle(center, Vector2.Zero, pale,
            Vector2.One * 18f * scale, Vector2.One * 126f * scale, 18,
            direction.ToRotation(), 0.026f, 0.78f));

        float pai = direction.ToRotation();
        for (int i = 0; i < 8; i++) {
            Vector2 ray = (pai + MathHelper.TwoPi * i / 8f).ToRotationVector2();
            Color rayColor = i % 3 == 0 ? pale : color;
            iHateAI_Spawn(new FranNeedleParticle(center + ray * 4f, ray * (4.8f + i % 2 * 1.1f) * scale,
                rayColor, new Vector2(44f, 5.5f) * scale, new Vector2(9f, 1.4f) * scale,
                13 + i % 3, ray.ToRotation(), 0.91f));
            if (i % 2 == 0)
                iHateAI_Spawn(new FranBloomCirclePulseParticle(center + ray * 8f, ray * 2.4f * scale,
                    rayColor, 10f * scale, 24f * scale, 13, 0.62f, 0.90f));
        }

        FranVanillaDustEffects.iHateAI_Impact(center, direction, FranSkill.SkillTaker, pale, 16, scale);
    }

    public static void iHateAI_DashLaunch(Vector2 center, Vector2 velocity)
    {
        if (Main.dedServ)
            return;

        Vector2 fang = velocity.SafeNormalize(Vector2.UnitX);
        Vector2 back = -fang;
        Vector2 fa = fang.RotatedBy(MathHelper.PiOver2);
        Color zi = new(122, 62, 184);
        Color yan = new(214, 176, 255);

        iHateAI_Spawn(new FranDirectionalRingParticle(center - fang * 8f, back * 0.35f, zi,
            new Vector2(0.08f, 0.20f), new Vector2(1.12f, 0.46f), fang.ToRotation(), 14));
        iHateAI_Spawn(new FranDirectionalRingParticle(center - fang * 14f, back * 0.22f, yan,
            new Vector2(0.05f, 0.12f), new Vector2(0.76f, 0.26f), fang.ToRotation(), 11));
        iHateAI_Spawn(new FranBloomParticle(center, back * 0.18f, zi, 58f, 9f, 12, 0.82f, hardCenter: true));

        for (int i = 0; i < 8; i++) {
            float bian = Main.rand.NextFloat(-22f, 22f);
            Vector2 wei = center + fa * bian + fang * Main.rand.NextFloat(-8f, 12f);
            Vector2 particleVelocity = back.RotatedByRandom(0.34f) * Main.rand.NextFloat(4.5f, 10.5f) +
                fa * MathF.Sign(bian == 0f ? Main.rand.NextFloat(-1f, 1f) : bian) * Main.rand.NextFloat(0.3f, 1.6f);
            iHateAI_Spawn(new FranNeedleParticle(wei, particleVelocity, i % 3 == 0 ? Color.White : yan,
                new Vector2(Main.rand.NextFloat(36f, 60f), Main.rand.NextFloat(5f, 9f)),
                new Vector2(10f, 2f), Main.rand.Next(10, 17), particleVelocity.ToRotation()));
        }

        FranVanillaDustEffects.iHateAI_SkillRelease(center, back, FranSkill.None, yan, 14, 0.92f);
    }

    public static void iHateAI_DashWake(Vector2 center, Vector2 velocity, int tick)
    {
        if (Main.dedServ || velocity.LengthSquared() < 1f)
            return;

        Vector2 fang = velocity.SafeNormalize(Vector2.UnitX);
        Vector2 back = -fang;
        Vector2 fa = fang.RotatedBy(MathHelper.PiOver2);
        float bian = tick % 2 == 0 ? 1f : -1f;
        Color zi = tick % 3 == 0 ? new Color(188, 136, 238) : new Color(112, 55, 172);

        iHateAI_Spawn(new FranLineParticle(center - fang * Main.rand.NextFloat(10f, 28f) +
            fa * bian * Main.rand.NextFloat(9f, 18f), back * Main.rand.NextFloat(2.8f, 5.6f), zi,
            Main.rand.NextFloat(34f, 68f), Main.rand.NextFloat(1.5f, 2.8f), Main.rand.Next(9, 15), 0.91f));

        if (tick % 2 == 0)
        {
            iHateAI_Spawn(new FranNeedleParticle(center - fang * Main.rand.NextFloat(18f, 42f) -
                fa * bian * Main.rand.NextFloat(4f, 15f), back * Main.rand.NextFloat(3f, 7f),
                tick % 4 == 0 ? Color.White : new Color(205, 164, 255),
                new Vector2(Main.rand.NextFloat(34f, 58f), Main.rand.NextFloat(4f, 7f)), new Vector2(8f, 1.5f),
                Main.rand.Next(8, 14), back.ToRotation()));
        }

        // Together with the authored wake particles this keeps vanilla Dust close to the project's
        // intended one-fifth support layer without allowing it to replace the readable dash silhouette.
        FranVanillaDustEffects.iHateAI_ProjectileTrail(center - fang * 8f, velocity, FranSkill.None,
            new Color(174, 112, 228), 0.44f, 0.88f);
    }

    public static void iHateAI_DashBrake(Vector2 center, Vector2 velocity)
    {
        if (Main.dedServ)
            return;

        Vector2 fang = velocity.SafeNormalize(Vector2.UnitX);
        Vector2 back = -fang;
        Color zi = new(112, 53, 174);
        Color yan = new(218, 182, 255);

        iHateAI_Spawn(new FranDirectionalRingParticle(center, back * 0.25f, zi,
            new Vector2(0.10f, 0.22f), new Vector2(0.92f, 0.40f), fang.ToRotation(), 15));
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, yan,
            new Vector2(0.06f, 0.14f), new Vector2(0.62f, 0.28f), fang.ToRotation(), 11));
        iHateAI_Spawn(new FranBloomParticle(center, Vector2.Zero, zi, 42f, 8f, 13, 0.72f, hardCenter: true));

        for (int i = 0; i < 9; i++) {
            Vector2 ray = fang.RotatedBy(Main.rand.NextFloat(-1.12f, 1.12f));
            iHateAI_Spawn(new FranLineParticle(center + ray * Main.rand.NextFloat(2f, 12f), ray * Main.rand.NextFloat(2.5f, 7f),
                i % 4 == 0 ? Color.White : yan, Main.rand.NextFloat(24f, 52f), Main.rand.NextFloat(1.2f, 2.8f),
                Main.rand.Next(9, 16)));
        }

        FranVanillaDustEffects.iHateAI_Impact(center, fang, FranSkill.None, yan, 15, 0.9f);
    }

    public static void iHateAI_PotentialAura(Vector2 center, Color color)
    {
        iHateAI_Spawn(new FranStarMoteParticle(center, Main.rand.NextVector2Circular(0.8f, 0.8f), Color.White, color,
            Main.rand.NextFloat(0.24f, 0.48f), Main.rand.Next(18, 30)));
        if (Main.rand.NextBool(3))
            iHateAI_Spawn(new FranHeartParticle(center, Main.rand.NextVector2Circular(0.5f, 0.5f),
                Color.Lerp(color, new Color(255, 105, 205), 0.5f), Main.rand.NextFloat(0.18f, 0.3f), Main.rand.Next(22, 36)));
    }

    public static void iHateAI_HeartMagic(Vector2 center, Vector2 direction, Color color, float scale, int count)
    {
        direction = direction.SafeNormalize(Vector2.UnitY);
        for (int i = 0; i < count; i++) {
            Vector2 sudu = direction.RotatedByRandom(0.9f) * Main.rand.NextFloat(0.8f, 3.8f) * scale;
            iHateAI_Spawn(new FranHeartParticle(center + Main.rand.NextVector2Circular(12f, 12f), sudu,
                i % 3 == 0 ? Color.White : color, Main.rand.NextFloat(0.16f, 0.32f) * scale,
                Main.rand.Next(22, 40), Main.rand.NextFloat(-0.025f, 0.025f), i == 0 && scale > 1f));
        }
    }

    public static void iHateAI_BarrierWard(Vector2 center, Color color, float scale)
    {
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, color, Vector2.One * 0.18f * scale,
            Vector2.One * 0.95f * scale, 0f, 24, 0.025f));
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, Color.White, Vector2.One * 0.12f * scale,
            Vector2.One * 0.70f * scale, MathHelper.PiOver2, 18, -0.032f));
        for (int i = 0; i < 8; i++) {
            Vector2 pian = (MathHelper.TwoPi * i / 8f).ToRotationVector2() * 44f * scale;
            iHateAI_Spawn(new FranStarMoteParticle(center + pian, pian.RotatedBy(MathHelper.PiOver2).SafeNormalize(Vector2.Zero) * 0.6f,
                Color.White, color, 0.24f * scale, 28));
        }
    }

    public static void iHateAI_BladeConstellation(Vector2 center, Color color, float scale, int count)
    {
        for (int i = 0; i < count; i++) {
            Vector2 fang = (MathHelper.TwoPi * i / count).ToRotationVector2();
            iHateAI_Spawn(new FranLineParticle(center + fang * Main.rand.NextFloat(12f, 34f) * scale,
                fang * Main.rand.NextFloat(2f, 6f) * scale, i % 4 == 0 ? Color.White : color,
                Main.rand.NextFloat(34f, 72f) * scale, Main.rand.NextFloat(1.4f, 3f), Main.rand.Next(12, 22)));
            if (i % 3 == 0)
                iHateAI_Spawn(new FranBladeChipParticle(center + fang * 20f * scale, fang * 5f * scale,
                    color, Main.rand.NextFloat(0.7f, 1.2f) * scale, Main.rand.Next(12, 20), 0.02f));
        }
    }

    public static void iHateAI_LightningBurst(Vector2 center, Color color, int count, float scale)
    {
        for (int i = 0; i < count; i++) {
            Vector2 sudu = Main.rand.NextVector2Unit() * Main.rand.NextFloat(2f, 10f) * scale;
            iHateAI_Spawn(new FranBoltParticle(center + Main.rand.NextVector2Circular(10f, 10f), sudu,
                i % 4 == 0 ? Color.White : color, Main.rand.NextFloat(0.16f, 0.32f) * scale,
                new Vector2(Main.rand.NextFloat(0.4f, 0.75f), Main.rand.NextFloat(1.1f, 1.8f)), Main.rand.Next(9, 17)));
        }
        iHateAI_Spawn(new FranGlowOrbParticle(center, Vector2.Zero, color, 0.58f * scale, 0.04f, 14, true));
    }

    public static void iHateAI_ThorsHammerDetonation(Vector2 center, float scale = 1f)
    {
        if (Main.dedServ)
            return;

        scale = MathHelper.Clamp(scale, 0.65f, 1.8f);
        Color deepBlue = new(46, 66, 188);
        Color electricBlue = new(92, 155, 255);
        Color qing = new(132, 232, 255);
        Color pale = new(224, 250, 255);
        Color zi = new(138, 112, 255);
        float pai = Main.rand.NextFloat(MathHelper.TwoPi);

        // Ordered pressure structure: concentric flashes and two synchronized rings make the
        // detonation readable before the chaotic ejecta fills the surrounding space.
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, Vector2.Zero, Color.White,
            18f * scale, 132f * scale, 7, 1.28f, 0.78f));
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, Vector2.Zero, qing,
            28f * scale, 224f * scale, 11, 1.12f, 0.84f));
        iHateAI_Spawn(new FranBloomCirclePulseParticle(center, Vector2.Zero, deepBlue,
            42f * scale, 286f * scale, 17, 0.82f, 0.88f));
        iHateAI_Spawn(new FranRingPulseParticle(center, Vector2.Zero, pale,
            Vector2.One * 24f * scale, Vector2.One * 250f * scale, 11,
            pai, 0f, 1.16f));
        iHateAI_Spawn(new FranRingPulseParticle(center, Vector2.Zero, electricBlue,
            new Vector2(34f, 20f) * scale, new Vector2(318f, 178f) * scale, 15,
            pai + MathHelper.PiOver2, 0f, 0.96f));
        iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, qing,
            new Vector2(0.10f, 0.16f), new Vector2(2.15f, 0.72f) * scale,
            pai, 12));

        const int orderedRayCount = 18;
        for (int i = 0; i < orderedRayCount; i++) {
            float jiao = pai + MathHelper.TwoPi * i / orderedRayCount;
            Vector2 fang = jiao.ToRotationVector2();
            float spd = (i % 3 == 0 ? 29f : i % 2 == 0 ? 24f : 19f) * scale;
            Color rayColor = i % 6 == 0 ? Color.White : i % 3 == 0 ? pale :
                i % 2 == 0 ? qing : electricBlue;
            float chang = (i % 3 == 0 ? 92f : i % 2 == 0 ? 72f : 56f) * scale;
            float kuan = (i % 3 == 0 ? 10f : 7f) * scale;

            iHateAI_Spawn(new FranNeedleParticle(center + fang * 10f, fang * spd, rayColor,
                new Vector2(chang, kuan), new Vector2(chang * 0.18f, kuan * 0.24f),
                8 + i % 4, jiao, 0.90f));
            iHateAI_Spawn(new FranLineParticle(center + fang * 18f, fang * spd * 0.72f,
                rayColor, chang * 0.84f, Math.Max(2f, kuan * 0.34f), 7 + i % 3, 0.88f));
        }

        // Chaotic ejecta: short lives and very high initial velocity keep this layer explosive.
        // It scatters across the ordered rays without turning the blast into a slowly drifting cloud.
        for (int i = 0; i < 48; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 sudu = direction * Main.rand.NextFloat(14f, 36f) * scale;
            Color particleColor = i % 9 == 0 ? Color.White : i % 4 == 0 ? pale :
                i % 3 == 0 ? zi : qing;
            iHateAI_Spawn(new FranBoltParticle(center + Main.rand.NextVector2Circular(14f, 14f), sudu,
                particleColor, Main.rand.NextFloat(0.22f, 0.42f) * scale,
                new Vector2(Main.rand.NextFloat(0.46f, 0.82f), Main.rand.NextFloat(1.45f, 2.35f)),
                Main.rand.Next(7, 13)));
        }

        for (int i = 0; i < 34; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 velocity = direction * Main.rand.NextFloat(10f, 29f) * scale;
            Color particleColor = i % 7 == 0 ? Color.White : i % 2 == 0 ? pale : electricBlue;
            iHateAI_Spawn(new FranLightParticle(center + Main.rand.NextVector2Circular(12f, 12f), velocity,
                Main.rand.NextFloat(0.38f, 0.78f) * scale, particleColor, Main.rand.Next(7, 14),
                Main.rand.NextFloat(0.88f, 1.24f), 1.35f, 4.6f));
        }

        for (int i = 0; i < 30; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 velocity = direction * Main.rand.NextFloat(12f, 33f) * scale;
            Color particleColor = i % 6 == 0 ? Color.White : i % 2 == 0 ? qing : zi;
            iHateAI_Spawn(new FranBarrierShardParticle(center + direction * Main.rand.NextFloat(2f, 22f), velocity,
                particleColor, new Vector2(Main.rand.NextFloat(22f, 48f), Main.rand.NextFloat(3.5f, 9f)) * scale,
                Main.rand.Next(8, 16)));
        }

        for (int i = 0; i < 12; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 velocity = direction * Main.rand.NextFloat(9f, 22f) * scale;
            Color bloomColor = i % 4 == 0 ? Color.White : i % 2 == 0 ? qing : electricBlue;
            iHateAI_Spawn(new FranBloomParticle(center + direction * Main.rand.NextFloat(6f, 36f), velocity,
                bloomColor, Main.rand.NextFloat(34f, 64f) * scale,
                Main.rand.NextFloat(4f, 12f) * scale, Main.rand.Next(8, 14),
                Main.rand.NextFloat(0.72f, 1.08f), 0.86f, hardCenter: i % 3 == 0));
        }

        for (int i = 0; i < 8; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 velocity = direction * Main.rand.NextFloat(6f, 15f) * scale;
            Color bloomColor = i % 3 == 0 ? pale : i % 2 == 0 ? qing : zi;
            iHateAI_Spawn(new FranBloomCirclePulseParticle(center + direction * Main.rand.NextFloat(4f, 24f),
                velocity, bloomColor, Main.rand.NextFloat(12f, 24f) * scale,
                Main.rand.NextFloat(42f, 82f) * scale, Main.rand.Next(9, 15),
                Main.rand.NextFloat(0.68f, 0.98f), 0.88f));
        }

        for (int i = 0; i < 14; i++) {
            Vector2 direction = Main.rand.NextVector2Unit();
            Vector2 velocity = direction * Main.rand.NextFloat(8f, 22f) * scale;
            iHateAI_Spawn(new FranGlowOrbParticle(center + direction * Main.rand.NextFloat(4f, 24f), velocity,
                i % 4 == 0 ? Color.White : i % 2 == 0 ? qing : electricBlue,
                Main.rand.NextFloat(0.24f, 0.52f) * scale, 0.02f, Main.rand.Next(8, 15), true));
        }
    }

    public static void iHateAI_WaterBurst(Vector2 center, Vector2 direction, Color color, int count, float scale)
    {
        direction = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < count; i++) {
            Vector2 sudu = direction.RotatedByRandom(1.15f) * Main.rand.NextFloat(2f, 9f) * scale;
            iHateAI_Spawn(new FranWaterParticle(center + Main.rand.NextVector2Circular(10f, 10f), sudu,
                i % 4 == 0 ? Color.White : color, Main.rand.NextFloat(0.45f, 0.95f) * scale,
                Main.rand.Next(16, 28)));
        }
        iHateAI_Spawn(new FranDirectionalRingParticle(center, direction, color, new Vector2(0.08f, 0.14f),
            new Vector2(0.92f, 0.36f) * scale, direction.ToRotation(), 17));
    }

    public static void iHateAI_ToxicBurst(Vector2 center, Vector2 direction, int count, float scale = 1f)
    {
        direction = direction.SafeNormalize(Vector2.UnitY);
        Color acid = new(155, 255, 66);
        for (int i = 0; i < count; i++) {
            Vector2 sudu = direction.RotatedByRandom(1.35f) * Main.rand.NextFloat(1.2f, 6f) * scale;
            iHateAI_Spawn(new FranToxicMoteParticle(center + Main.rand.NextVector2Circular(12f, 12f), sudu,
                i % 4 == 0 ? new Color(225, 255, 120) : acid,
                Main.rand.NextFloat(0.65f, 1.25f) * scale, Main.rand.Next(22, 40)));
        }
    }

    public static void iHateAI_NeedleFan(Vector2 center, Vector2 direction, Color color, int count, float speed,
        float scale = 1f, float spread = 0.72f)
    {
        if (Main.dedServ)
            return;

        direction = direction.SafeNormalize(Vector2.UnitX);
        for (int i = 0; i < count; i++) {
            Vector2 ray = direction.RotatedBy(Main.rand.NextFloat(-spread, spread));
            float sudu = Main.rand.NextFloat(speed * 0.42f, speed);
            float chang = Main.rand.NextFloat(36f, 68f) * scale;
            float kuan = Main.rand.NextFloat(9f, 16f) * scale;
            iHateAI_Spawn(new FranNeedleParticle(center + ray * Main.rand.NextFloat(2f, 14f), ray * sudu,
                i % 4 == 0 ? iHateAI_WhiteCore(color, 0.82f) : color,
                new Vector2(chang, kuan), new Vector2(chang * 0.28f, kuan * 0.28f),
                Main.rand.Next(10, 18), ray.ToRotation(), Main.rand.NextFloat(0.89f, 0.96f)));
        }
    }

    public static void iHateAI_BloomPulse(Vector2 center, Color color, float startSize, float endSize,
        int lifetime = 18, float opacity = 1f, bool hardCenter = false)
    {
        if (Main.dedServ)
            return;
        iHateAI_Spawn(new FranBloomParticle(center, Vector2.Zero, color, startSize, endSize, lifetime,
            opacity, 0.92f, hardCenter));
    }

    public static void iHateAI_RingPulse(Vector2 center, Color color, Vector2 startSize, Vector2 endSize,
        int lifetime = 18, float rotation = 0f, float spin = 0f, float opacity = 1f)
    {
        if (Main.dedServ)
            return;
        iHateAI_Spawn(new FranRingPulseParticle(center, Vector2.Zero, color, startSize, endSize,
            lifetime, rotation, spin, opacity));
    }

    public static void iHateAI_MysticGlyphs(Vector2 center, Color color, int count, float radius, float scale = 1f,
        Vector2? drift = null)
    {
        if (Main.dedServ)
            return;

        Vector2 baseDrift = drift ?? Vector2.Zero;
        float pai = Main.rand.NextFloat(MathHelper.TwoPi);
        for (int i = 0; i < count; i++) {
            float jiao = pai + MathHelper.TwoPi * i / Math.Max(1, count) + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 jing = jiao.ToRotationVector2();
            Vector2 wei = center + jing * Main.rand.NextFloat(radius * 0.72f, radius);
            Vector2 sudu = baseDrift + jing.RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(0.2f, 0.7f);
            float daxiao = Main.rand.NextFloat(16f, 25f) * scale;
            iHateAI_Spawn(new FranMysticGlyphParticle(wei, sudu, color, Main.rand.Next(1, 6),
                daxiao * 0.72f, daxiao, Main.rand.Next(22, 34), jiao + MathHelper.PiOver2,
                Main.rand.NextFloat(-0.025f, 0.025f)));
        }
    }

    public static void iHateAI_BlackLight(Vector2 center, Color coronaColor, float scale = 1f, int lifetime = 22)
    {
        if (Main.dedServ)
            return;

        iHateAI_Spawn(new FranBlackLightCoreParticle(center, Vector2.Zero, 18f * scale, 106f * scale,
            lifetime, 0.80f, Main.rand.NextFloat(MathHelper.TwoPi), 0.028f));
        iHateAI_Spawn(new FranBloomParticle(center, Vector2.Zero, coronaColor, 28f * scale, 136f * scale,
            lifetime, 0.72f, 0.92f, true));
        iHateAI_Spawn(new FranRingPulseParticle(center, Vector2.Zero, coronaColor,
            Vector2.One * 24f * scale, Vector2.One * 126f * scale, lifetime,
            Main.rand.NextFloat(MathHelper.TwoPi), -0.024f, 0.82f));
    }

    public static void iHateAI_CompressionSignature(Vector2 center, Vector2 direction, float scale,
        float opacity = 1f)
    {
        opacity = MathHelper.Clamp(opacity, 0f, 1f);
        Color qing = new(75, 205, 255);
        direction = direction.SafeNormalize(Vector2.UnitX);
        iHateAI_BloomPulse(center, qing, 18f * scale, 112f * scale, 17, 0.92f * opacity, true);
        iHateAI_RingPulse(center, new Color(135, 235, 255), Vector2.One * 18f * scale,
            Vector2.One * 122f * scale, 16, direction.ToRotation(), 0.03f, 0.92f * opacity);
        iHateAI_NeedleFan(center, direction, qing * opacity, scale >= 0.9f ? 11 : 7, 8.5f * scale,
            0.82f * scale, scale >= 0.9f ? 1.08f : 0.82f);
    }
}
