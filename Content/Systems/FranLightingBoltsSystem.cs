using FranMod.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Renderers;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod;

// Terraria 原生池化粒子与 Fran 自定义粒子使用不同的注册入口，调用时保持两套生命周期独立。
[Autoload(Side = ModSide.Client)]
internal sealed class FranLightingBoltsSystem : ModSystem
{
    private static ParticlePool<PrettySparkleParticle> sparklePool;

    public override void Load() => sparklePool = new ParticlePool<PrettySparkleParticle>(420, () => new PrettySparkleParticle());
    public override void Unload() => sparklePool = null;

    private static void iHateAI_Sparkle(Vector2 position, Vector2 velocity, Color color, Vector2 scale, int lifetime,
        float rotation = 0f, float additive = 0.55f)
    {
        if (Main.dedServ || Main.gameMenu || sparklePool is null)
            return;

        PrettySparkleParticle particle = sparklePool.RequestParticle();
        particle.ColorTint = color;
        particle.LocalPosition = position;
        particle.Velocity = velocity;
        particle.Rotation = rotation;
        particle.Scale = scale;
        particle.FadeInNormalizedTime = 0.02f;
        particle.FadeOutNormalizedTime = 0.92f;
        particle.TimeToLive = lifetime;
        particle.FadeInEnd = System.Math.Max(1, lifetime / 4);
        particle.FadeOutStart = System.Math.Max(2, lifetime * 2 / 3);
        particle.FadeOutEnd = lifetime;
        particle.AdditiveAmount = additive;
        Main.ParticleSystem_World_OverPlayers.Add(particle);
    }

    // 凝念核：六向规则亮点先展开，随后四枚随机亮点打散轮廓。
    // 分身/蝶变共鸣共用原版 Lighting Bolts 光点，不附加软光团或 Dust。
    public static void iHateAI_SpawnBlueFlightLight(Vector2 position, Vector2 velocity, Color color, float scale = 1f)
    {
        if (Main.dedServ || Main.gameMenu) return;
        iHateAI_Sparkle(position, velocity, color,
            new Vector2(Main.rand.NextFloat(0.65f, 1.05f), Main.rand.NextFloat(0.20f, 0.36f)) * scale,
            Main.rand.Next(14, 23), velocity.ToRotation(), 0.58f);
    }

    public static void iHateAI_SpawnButterflyLights(Vector2 center)
    {
        if (Main.dedServ || Main.gameMenu) return;
        for (int i = 0; i < 12; i++) {
            Vector2 fang = Main.rand.NextVector2Unit();
            iHateAI_SpawnBlueFlightLight(center + fang * Main.rand.NextFloat(4f, 16f),
                fang * Main.rand.NextFloat(0.8f, 2.4f),
                Color.Lerp(new Color(45, 130, 255), new Color(135, 230, 255), Main.rand.NextFloat()), 0.85f);
        }
    }

    // 这里只注册 PrettySparkleParticle，不隐式补充 Dust 或 Fran 粒子。
    public static void iHateAI_SpawnMindCoreBurst(Vector2 center, float rotation, Color color, bool afterglow)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        int shu = afterglow ? 6 : 8;
        for (int i = 0; i < shu; i++) {
            float jiao = afterglow ? Main.rand.NextFloat(MathHelper.TwoPi)
                : rotation + MathHelper.TwoPi * i / shu;
            Vector2 fang = jiao.ToRotationVector2();
            float banjing = afterglow ? Main.rand.NextFloat(15f, 29f) : 9f;
            Vector2 sudu = fang * (afterglow ? Main.rand.NextFloat(0.6f, 1.6f) : 2.2f);
            Color colur = Color.Lerp(color, Color.White, i % 3 == 0 ? 0.55f : 0.12f);
            iHateAI_Sparkle(center + fang * banjing, sudu, colur,
                new Vector2(afterglow ? 0.72f : 1.10f, 0.25f),
                afterglow ? 48 : 36, jiao, 0.65f);
        }
    }

    // Judgement 光波的十字星节奏：只使用本模组已有的原版 PrettySparkle 粒子池。
    public static void iHateAI_SpawnTelekineticEmissionStar(Vector2 center, Vector2 forward, float scale = 1f)
    {
        if (Main.dedServ || Main.gameMenu) return;
        float zhuan = forward.SafeNormalize(Vector2.UnitX).ToRotation();
        Vector2 drift = -forward.SafeNormalize(Vector2.UnitX) * 0.35f;
        iHateAI_Sparkle(center, drift, new Color(80, 185, 255),
            new Vector2(1.20f, 0.28f) * scale, 16, zhuan, 0.42f);
        iHateAI_Sparkle(center, drift, new Color(210, 245, 255),
            new Vector2(1.20f, 0.28f) * scale, 16,
            zhuan + MathHelper.PiOver2, 0.42f);
    }

    // 凝念核命中后只补四枚小光点，避免覆盖它原本的命中碎片和光环。
    public static void iHateAI_SpawnMindCoreJudgementHitLights(Vector2 center, Vector2 forward)
    {
        if (Main.dedServ || Main.gameMenu) return;
        float zhuan = forward.SafeNormalize(Vector2.UnitX).ToRotation();
        iHateAI_Sparkle(center, Vector2.Zero, new Color(215, 245, 255),
            new Vector2(1.05f, 0.28f), 18, zhuan, 0.45f);
        iHateAI_Sparkle(center, Vector2.Zero, new Color(85, 185, 255),
            new Vector2(1.05f, 0.28f), 18, zhuan + MathHelper.PiOver2, 0.45f);
        for (int side = -1; side <= 1; side += 2) {
            Vector2 pian = (zhuan + MathHelper.PiOver2).ToRotationVector2() * (side * 7f);
            iHateAI_Sparkle(center + pian, pian * 0.12f, new Color(125, 215, 255),
                new Vector2(0.56f, 0.21f), 15, zhuan, 0.34f);
        }
    }

    public static void iHateAI_SpawnIonizingRadiation(Vector2 position, Color color, float scale = 1f)
    {
        const int arms = 3;
        for (int arm = 0; arm < arms; arm++) {
            float baseAngle = MathHelper.ToRadians(-30f) + MathHelper.TwoPi * arm / arms;
            for (int point = 0; point < 4; point++) {
                float jiao = baseAngle + MathHelper.ToRadians(20f) * point;
                Vector2 pian = jiao.ToRotationVector2() * (8f + point * 5f) * scale;
                iHateAI_Sparkle(position + pian, pian.SafeNormalize(Vector2.Zero) * 0.16f, color,
                    new Vector2(1.6f, 0.46f) * scale, 28, jiao, 0.42f);
            }
        }
    }

    public static void iHateAI_SpawnFlowerPattern(Vector2 position, Color petalColor, Color coreColor, float scale = 1f)
    {
        const int petals = 5;
        for (int petal = 0; petal < petals; petal++) {
            float baseAngle = MathHelper.TwoPi * petal / petals;
            for (int point = 1; point <= 5; point++) {
                float jin = point / 5f;
                float curve = System.MathF.Sin(jin * MathHelper.Pi) * 0.24f;
                float jiao = baseAngle + curve;
                Vector2 pian = jiao.ToRotationVector2() * 34f * jin * scale;
                iHateAI_Sparkle(position + pian, jiao.ToRotationVector2() * 0.12f, petalColor,
                    new Vector2(1.35f, 0.48f) * scale, 38, jiao, 0.44f);
            }
        }
        iHateAI_Sparkle(position, Vector2.Zero, coreColor, new Vector2(2.1f, 0.8f) * scale, 44, 0f, 0.62f);
    }

    public static void iHateAI_SpawnSpectralWhispers(Vector2 position, Color color, float radius = 52f, int count = 12)
    {
        for (int i = 0; i < count; i++) {
            float jiao = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 pian = jiao.ToRotationVector2() * Main.rand.NextFloat(radius * 0.42f, radius);
            Vector2 sudu = new(System.MathF.Sin(i * 1.7f) * 0.22f, Main.rand.NextFloat(-0.65f, -0.12f));
            iHateAI_Sparkle(position + pian, sudu, i % 4 == 0 ? Color.White : color,
                Vector2.One * Main.rand.NextFloat(0.8f, 1.35f), Main.rand.Next(34, 56), jiao, 0.58f);
        }
    }

    public static void iHateAI_SpawnConvergingMagic(Vector2 center, Color color, float radius, int count, float scale = 1f)
    {
        for (int i = 0; i < count; i++) {
            Vector2 pian = Main.rand.NextVector2CircularEdge(radius, radius);
            Vector2 sudu = -pian.SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(1.8f, 4.6f);
            iHateAI_Sparkle(center + pian, sudu, i % 5 == 0 ? Color.White : color,
                new Vector2(1.5f, 0.38f) * scale, Main.rand.Next(20, 34), sudu.ToRotation(), 0.62f);
        }
    }

    /// <summary>
    /// 折念刃飞行点缀：使用 Terraria 原版 PrettySparkleParticle 粒子池。
    /// 每次调用只生成一枚细长闪片，避免重新形成遮住波体的发光点云。
    /// </summary>
    public static void iHateAI_SpawnTelekineticWaveFlightSpark(Vector2 center, Vector2 forward,
        float halfWidth, float scale = 1f)
    {
        forward = forward.SafeNormalize(Vector2.UnitX);
        Vector2 fa = forward.RotatedBy(MathHelper.PiOver2);
        Vector2 wei = center + fa * Main.rand.NextFloat(-halfWidth, halfWidth) -
            forward * Main.rand.NextFloat(4f, 24f) * scale;
        Vector2 sudu = -forward * Main.rand.NextFloat(0.25f, 0.70f) +
            fa * Main.rand.NextFloat(-0.12f, 0.12f);
        Color se = Main.rand.NextBool(4)
            ? Color.White
            : Color.Lerp(new Color(65, 160, 255), new Color(145, 230, 255), Main.rand.NextFloat());

        iHateAI_Sparkle(wei, sudu, se,
            new Vector2(Main.rand.NextFloat(0.70f, 1.05f), Main.rand.NextFloat(0.12f, 0.20f)) * scale,
            Main.rand.Next(10, 15), forward.ToRotation(), 0.62f);
    }

    /// <summary>
    /// 沿冲击波外缘生成亮蓝色飞行碎光，分布方式与泰拉刃的大型剑气一致。
    /// </summary>
    public static void iHateAI_SpawnTelekineticWaveFlightDust(Vector2 center, Vector2 velocity,
        float rotation, float scale, float opacity)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        for (int i = 0; i < 3; i++) {
            if (Main.rand.NextFloat() >= opacity + 0.1f)
                continue;
            float san = Main.rand.NextFloatDirection();
            float edgeRotation = rotation + san * MathHelper.PiOver2 * 0.9f;
            Vector2 wei = center + edgeRotation.ToRotationVector2() * 85f * scale;
            Dust dust = Dust.NewDustPerfect(wei, DustID.BlueTorch,
                velocity * 0.7f, 100, new Color(90, 205, 255), 0.56f * opacity);
            dust.noGravity = true;
            dust.velocity -= velocity * Main.rand.NextFloat(0.08f, 0.20f);
            dust.position -= dust.velocity * 4f;
        }
    }

    /// <summary>
    /// 泰拉刃式命中星光：四向外层、两道横向切光和四向亮芯，整体改为亮蓝色。
    /// </summary>
    public static void iHateAI_SpawnTelekineticWaveImpact(Vector2 position, Vector2 movement,
        float scale)
    {
        if (Main.dedServ)
            return;

        const int lifetime = 30;
        float baseRotation = movement.SafeNormalize(Vector2.UnitX).ToRotation() + MathHelper.PiOver2;
        Color wai = new(55, 175, 255, 128);
        Color inner = new(135, 235, 255, 235);

        for (int i = 0; i < 4; i++) {
            Vector2 arm = (baseRotation + MathHelper.PiOver2 * i).ToRotationVector2() * 4f;
            Vector2 sparkleScale = new Vector2(3f, 0.5f) * 1.1f * scale;
            Vector2 sparkleVelocity = -arm * 0.2f;
            if ((i & 1) == 1)
            {
                sparkleScale *= 1.5f;
                sparkleVelocity *= 2f;
            }
            iHateAI_Sparkle(position, sparkleVelocity, wai, sparkleScale, lifetime,
                arm.ToRotation(), 0.35f);
        }

        for (int side = -1; side <= 1; side += 2) {
            Vector2 arm = (baseRotation + MathHelper.PiOver2 * side).ToRotationVector2() * 2f;
            iHateAI_Sparkle(position, arm.RotatedBy(MathHelper.PiOver2) * 0.5f,
                new Color(120, 230, 255, 170), new Vector2(3f, 0.5f) * 1.1f * scale,
                lifetime, arm.ToRotation(), 0.35f);
        }

        for (int i = 0; i < 4; i++) {
            Vector2 arm = (baseRotation + MathHelper.PiOver2 * i).ToRotationVector2() * 4f;
            Vector2 sparkleScale = new Vector2(3f, 0.5f) * 0.7f * scale;
            Vector2 sparkleVelocity = arm * 0.2f;
            if ((i & 1) == 1)
            {
                sparkleScale *= 1.5f;
                sparkleVelocity *= 2f;
            }
            iHateAI_Sparkle(position, sparkleVelocity, inner, sparkleScale, lifetime,
                arm.ToRotation(), 0.50f);

            Dust outward = Dust.NewDustPerfect(position, DustID.BlueTorch,
                arm.RotatedByRandom(MathHelper.TwoPi * 0.025f) * Main.rand.NextFloat(),
                80, new Color(95, 205, 255), 0.8f * scale);
            outward.noGravity = true;
            Dust inward = Dust.NewDustPerfect(position, DustID.BlueTorch,
                -arm.RotatedByRandom(MathHelper.TwoPi * 0.025f) * Main.rand.NextFloat(),
                60, Color.White, 1.15f * scale);
            inward.noGravity = true;
        }
    }

    /// <summary>
    /// 沿完整波刃轮廓释放三段亮蓝碎光，用于自然消失与十次伤害耗尽后的收束。
    /// </summary>
    public static void iHateAI_SpawnTelekineticWaveDissipation(Vector2 center, Vector2 velocity,
        float rotation, float scale)
    {
        if (Main.dedServ)
            return;

        iHateAI_SpawnWaveDissipationBand(center, velocity, rotation, scale, 20, 60f, 85f, 0f);
        iHateAI_SpawnWaveDissipationBand(center, velocity, rotation, scale, 10, 70f, 85f, 0.2f);
        iHateAI_SpawnWaveDissipationBand(center, velocity, rotation, scale, 10, 60f, 75f, 0.5f);
    }

    private static void iHateAI_SpawnWaveDissipationBand(Vector2 center, Vector2 velocity,
        float rotation, float scale, int count, float minimumRadius, float maximumRadius,
        float rearOffset) {
        Vector2 qian = rotation.ToRotationVector2();
        for (int i = 0; i < count; i++) {
            float san = Main.rand.NextFloatDirection();
            float edgeRotation = rotation + san * MathHelper.PiOver2 * 0.9f;
            Vector2 wei = center + edgeRotation.ToRotationVector2() *
                Main.rand.NextFloat(minimumRadius, maximumRadius) * scale;
            float randomizedRearOffset = rearOffset + Main.rand.NextFloat() * 0.25f;
            wei -= qian * randomizedRearOffset * 70f * scale;
            Dust dust = Dust.NewDustPerfect(wei, DustID.BlueTorch,
                velocity.RotatedBy(san * MathHelper.PiOver4) * 0.2f * Main.rand.NextFloat(),
                70, i % 4 == 0 ? Color.White : new Color(85, 200, 255),
                1.4f * (1f - System.MathF.Abs(san)));
            dust.noGravity = true;
            dust.position -= dust.velocity * Main.rand.NextFloat() * 3f;
            dust.scale *= 1f - System.Math.Min(0.85f, randomizedRearOffset * 0.35f);
        }
    }

    public static void iHateAI_SpawnLightningFragments(Vector2 center, Color color, int count = 14, float scale = 1f)
    {
        for (int i = 0; i < count; i++) {
            Vector2 sudu = Main.rand.NextVector2Unit() * Main.rand.NextFloat(2.8f, 11f) * scale;
            FranParticleSystem.iHateAI_Spawn(new FranBoltParticle(center + Main.rand.NextVector2Circular(10f, 10f), sudu,
                i % 4 == 0 ? Color.White : color, Main.rand.NextFloat(0.18f, 0.34f) * scale,
                new Vector2(Main.rand.NextFloat(0.4f, 0.7f), Main.rand.NextFloat(1.1f, 1.9f)), Main.rand.Next(10, 18)));
        }
    }

    public static void iHateAI_SpawnMagicHearts(Vector2 center, Vector2 direction, Color color, int count = 7, float scale = 1f)
    {
        direction = direction.SafeNormalize(-Vector2.UnitY);
        for (int i = 0; i < count; i++) {
            Vector2 sudu = direction.RotatedByRandom(0.9f) * Main.rand.NextFloat(0.8f, 3.4f) * scale;
            FranParticleSystem.iHateAI_Spawn(new FranHeartParticle(center + Main.rand.NextVector2Circular(12f, 12f), sudu,
                i % 3 == 0 ? Color.White : color, Main.rand.NextFloat(0.17f, 0.31f) * scale,
                Main.rand.Next(24, 42), Main.rand.NextFloat(-0.026f, 0.026f), i == 0 && scale > 1.15f));
        }
    }

    public static void iHateAI_SpawnRuneActivation(Vector2 center, Color color, float scale = 1f)
    {
        iHateAI_SpawnFlowerPattern(center, color, Color.White, 0.72f * scale);
        iHateAI_SpawnConvergingMagic(center, color, 72f * scale, 14, scale);
        FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, color,
            Vector2.One * 0.12f * scale, Vector2.One * 0.92f * scale, 0f, 22, 0.035f));
    }

    public static void iHateAI_SpawnThunderImpact(Vector2 center, Color color, float scale = 1f)
    {
        iHateAI_SpawnLightningFragments(center, color, 20, scale);
        iHateAI_SpawnIonizingRadiation(center, Color.Lerp(color, Color.White, 0.4f), scale);
        FranParticleSystem.iHateAI_Spawn(new FranGlowOrbParticle(center, Vector2.Zero, color,
            0.72f * scale, 0.04f, 15, true));
        FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(center, Vector2.Zero, color,
            new Vector2(0.08f, 0.12f), new Vector2(1.2f, 0.46f) * scale, 0f, 16));
    }

    /// <summary>
    /// 普通前三剑的原版池化闪光点缀。三种节奏分别使用十字闪、沿弧双闪与向刃聚拢，
    /// 只补充原有自定义粒子，不把不同剑式统一成同一种雷电效果。
    /// </summary>
    public static void iHateAI_SpawnShiFuSwingAccent(Vector2 position, Vector2 bladeDirection,
        Vector2 tangent, Color color, int combo, float intensity, int tick)
    {
        if (Main.dedServ || combo is < 0 or > 2 || intensity <= 0.08f)
            return;

        bladeDirection = bladeDirection.SafeNormalize(Vector2.UnitX);
        tangent = tangent.SafeNormalize(bladeDirection.RotatedBy(MathHelper.PiOver2));
        intensity = MathHelper.Clamp(intensity, 0f, 1f);

        switch (combo)
        {
            case 0:
                if (tick % 5 != 0)
                    return;
                iHateAI_Sparkle(position, tangent * 0.28f,
                    Color.Lerp(color, new Color(255, 224, 174), 0.20f),
                    new Vector2(1.45f, 0.24f) * (0.72f + intensity * 0.28f),
                    13, tangent.ToRotation(), 0.52f);
                iHateAI_Sparkle(position, bladeDirection * 0.12f, Color.White,
                    new Vector2(0.72f, 0.18f) * (0.68f + intensity * 0.24f),
                    10, bladeDirection.ToRotation(), 0.46f);
                break;

            case 1:
                if (tick % 6 != 0)
                    return;
                for (int side = -1; side <= 1; side += 2) {
                    Vector2 pian = bladeDirection * side * (3f + intensity * 3f);
                    iHateAI_Sparkle(position + pian, tangent * 0.34f,
                        side > 0 ? Color.White : Color.Lerp(color, Color.White, 0.44f),
                        new Vector2(1.08f, 0.22f) * (0.72f + intensity * 0.22f),
                        14, tangent.ToRotation(), 0.55f);
                }
                break;

            default:
                if (tick % 4 != 1)
                    return;
                for (int side = -1; side <= 1; side += 2) {
                    Vector2 offset = bladeDirection * side * 5f;
                    iHateAI_Sparkle(position + offset, tangent * (0.65f + intensity * 0.42f),
                        side > 0 ? Color.White : Color.Lerp(color, Color.White, 0.58f),
                        new Vector2(1.72f, 0.27f) * (0.78f + intensity * 0.30f),
                        15, tangent.ToRotation(), 0.62f);
                }
                break;
        }
    }

    /// <summary>第四刀沿剑身前移的闪星，集中在推出阶段，收剑时停止补发。</summary>
    public static void iHateAI_SpawnShiFuFinisherTrack(Vector2 origin, Vector2 bladeDirection,
        float reach, Color color, float progress, int tick)
    {
        if (Main.dedServ || (tick & 1) != 0 || progress > 0.24f)
            return;
        Vector2 qian = bladeDirection.SafeNormalize(Vector2.UnitX);
        Vector2 fa = qian.RotatedBy(MathHelper.PiOver2);
        bool fang = progress >= 0.10f;
        float front = MathHelper.Lerp(0.38f, 0.94f, MathHelper.Clamp((progress - 0.06f) / 0.18f, 0f, 1f));
        for (int i = 0; i < 3; i++) {
            float lane = (i - 1) * 3f;
            Vector2 wei = origin + qian * reach * (front - i * 0.07f) + fa * lane;
            Vector2 sudu = fang ? qian * (3f + i) : qian - fa * lane * 0.15f;
            iHateAI_Sparkle(wei, sudu, i == 1 ? Color.White : color,
                fang ? new Vector2(0.90f, 0.16f) : new Vector2(0.28f, 0.28f),
                fang ? 7 : 11, qian.ToRotation(), 0.65f);
        }
    }

    /// <summary>CLCB 星格的布局思路：少量错落光点加一枚十字主星，不铺满白色光带。</summary>
    public static void iHateAI_SpawnShiFuFinisherBurst(Vector2 center, Vector2 bladeDirection,
        Color color, float scale = 1f)
    {
        if (Main.dedServ)
            return;
        Vector2 qian = bladeDirection.SafeNormalize(Vector2.UnitX);
        Vector2 fa = qian.RotatedBy(MathHelper.PiOver2);
        for (int i = 0; i < 6; i++) {
            float bian = i % 2 == 0 ? -1f : 1f;
            Vector2 pian = -qian * (i / 2 * 8f) + fa * bian * (3f + i * 0.6f);
            iHateAI_Sparkle(center + pian * scale, qian * 2.5f + fa * bian * 0.4f,
                i % 3 == 0 ? new Color(255, 232, 179) : Color.Lerp(color, Color.White, 0.4f),
                new Vector2(0.32f, 0.32f) * scale, 12 + i % 3, i * 0.8f, 0.66f);
        }
        for (int axis = 0; axis < 2; axis++)
            iHateAI_Sparkle(center, qian * 1.5f, axis == 0 ? Color.White : color,
                new Vector2(axis == 0 ? 1.6f : 0.85f, 0.18f) * scale,
                8, qian.ToRotation() + axis * MathHelper.PiOver2, 0.78f);
    }
}
