using System;
using FranMod.Content.Companions;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

internal static class FranPlanetVisuals
{
    private const string Root = "Fran/Textures/kenney_planets/Planets/planet";

    public static string iHateAI_TexturePath(int variant) => $"{Root}{Math.Clamp(variant, 0, 9):D2}";

    public static Color iHateAI_Palette(int variant) => Math.Clamp(variant, 0, 9) switch
    {
        0 => new Color(104, 226, 222),
        1 => new Color(150, 125, 245),
        2 => new Color(245, 101, 55),
        3 => new Color(113, 211, 174),
        4 => new Color(105, 139, 183),
        5 => new Color(215, 165, 121),
        6 => new Color(176, 104, 137),
        7 => new Color(83, 204, 238),
        8 => new Color(245, 91, 43),
        _ => new Color(171, 91, 245)
    };

}

/// <summary>
/// 六体念动力引力坠落：星体高速入轨、稳定公转，再维持角速度螺旋坠向锁定目标。
/// </summary>
public sealed class Telekinetic_GravityStarfall : ModProjectile
{
    // 蓄力附加层暂时关闭；代码保留，便于以后单独恢复。
    private static readonly bool ChargeVisualsEnabled = false;
    internal const int PlanetCount = 6;
    private const int OrbitIngressTicks = 42;
    private const int StableOrbitTicks = 18;
    // 同组共享收缩时钟；相同路程速度提高 20%，30 / 1.2 = 25 帧。
    private const int SpiralCollapseTicks = 25;
    private const int FadeOutTicks = 12;
    private const float InitialRadiusOffset = 200f;
    private const float StableAngularSpeed = 0.042f;
    private const float InitialAngularBoost = 0.18f;
    private int EncodedAppearance => Math.Max(0, (int)Projectile.ai[0]);
    private int Variant => EncodedAppearance % 10;
    private int OrbitSlot => Math.Clamp(EncodedAppearance / 10, 0, PlanetCount - 1);
    private ref float EncodedTarget => ref Projectile.ai[1];
    private ref float StateTimer => ref Projectile.ai[2];
    private bool FadingOut => StateTimer < 0f;
    private float AgeTicks => Math.Max(0f, StateTimer);
    private float SpiralStartTick => OrbitIngressTicks + StableOrbitTicks;
    private bool Spiraling => !FadingOut && AgeTicks >= SpiralStartTick;
    private ref float FadeOutTimer => ref Projectile.localAI[1];
    private float Diameter => 54f + (uint)Projectile.identity % 17u;
    private float Spin => (Projectile.identity % 2 == 0 ? 1f : -1f) *
        (0.035f + (uint)Projectile.identity % 9u * 0.004f);
    private Vector2 lastFocus;
    private bool focusInitialized;
    private float lockedOrbitRadius;
    private bool orbitRadiusInitialized;

    public override string Texture => FranPlanetVisuals.iHateAI_TexturePath(0);

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 12;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
    }

    public override void SetDefaults()
    {
        Projectile.width = 38;
        Projectile.height = 38;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 600;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.extraUpdates = 0;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;

    // 等六颗星体共同抵达中心才结算，避免长条敌人的不同边缘造成提前错峰命中。
    public override bool? CanDamage() => Spiraling && AgeTicks >= SpiralStartTick + SpiralCollapseTicks ? null : false;

    public override bool? CanHitNPC(NPC target)
    {
        NPC lockedTarget = iHateAI_ResolveTarget();
        return Spiraling && lockedTarget is not null && target.whoAmI == lockedTarget.whoAmI
            ? null
            : false;
    }

    public override void AI()
    {
        if (FadingOut)
        {
            iHateAI_UpdateFadeOut();
            return;
        }

        StateTimer++;
        iHateAI_UpdateOrbitalMotion();
    }

    internal static int iHateAI_EncodeAppearance(int variant, int orbitSlot) =>
        Math.Clamp(variant, 0, 9) + Math.Clamp(orbitSlot, 0, PlanetCount - 1) * 10;

    internal static Vector2 iHateAI_InitialOrbitPosition(Vector2 focus, NPC target, int owner, int orbitSlot)
    {
        float pai = iHateAI_InitialOrbitPhase(owner, target?.whoAmI ?? -1, orbitSlot);
        float banjing = iHateAI_StableOrbitRadius(target) + InitialRadiusOffset;
        return focus + pai.ToRotationVector2() * banjing;
    }

    private void iHateAI_UpdateOrbitalMotion()
    {
        Player zhu = Main.player[Projectile.owner];
        NPC mubiao = iHateAI_ResolveTarget();
        Vector2 jiao_dian = iHateAI_ResolveFocus(zhu, mubiao);
        if (!orbitRadiusInitialized)
        {
            lockedOrbitRadius = iHateAI_StableOrbitRadius(mubiao);
            orbitRadiusInitialized = true;
        }
        float stableRadius = lockedOrbitRadius;
        float banjing;
        if (AgeTicks < OrbitIngressTicks)
        {
            float ingress = MathHelper.Clamp(AgeTicks / OrbitIngressTicks, 0f, 1f);
            banjing = MathHelper.Lerp(stableRadius + InitialRadiusOffset, stableRadius,
                MathHelper.SmoothStep(0f, 1f, ingress));
        }
        else if (!Spiraling)
        {
            banjing = stableRadius;
        }
        else {
            float collapse = MathHelper.Clamp((AgeTicks - SpiralStartTick) / SpiralCollapseTicks, 0f, 1f);
            float gravitationalFall = collapse * collapse;
            banjing = MathHelper.Lerp(stableRadius, 0f, gravitationalFall);
        }

        float jiao = iHateAI_CalculateOrbitAngle(AgeTicks);
        Vector2 previousCenter = Projectile.Center;
        Projectile.Center = jiao_dian + jiao.ToRotationVector2() * banjing;
        Projectile.velocity = Projectile.Center - previousCenter;
        Projectile.rotation += Spin;
        Projectile.Opacity = MathHelper.SmoothStep(0f, 1f,
            MathHelper.Clamp(AgeTicks / 14f, 0f, 1f));

        if (ChargeVisualsEnabled && !Spiraling)
            iHateAI_SpawnChargeParticles();
        if (Spiraling)
            iHateAI_UpdateSpiralEffects();

        // 所有星体在同一终点帧爆炸，即使目标被同组第一颗击杀也不延后。
        if (AgeTicks == SpiralStartTick + SpiralCollapseTicks)
            iHateAI_SpawnImpactExplosion(Projectile.velocity);
        // 保留终点这一帧的正常 NPC 直击结算，未命中的星体下一帧退场。
        if (AgeTicks > SpiralStartTick + SpiralCollapseTicks)
        {
            iHateAI_BeginFadeOut();
        }
    }

    private float iHateAI_CalculateOrbitAngle(float age) {
        float decelerationAge = Math.Min(age, OrbitIngressTicks);
        float boostAngle = InitialAngularBoost *
            (decelerationAge - decelerationAge * decelerationAge / (2f * OrbitIngressTicks));
        return iHateAI_InitialOrbitPhase(Projectile.owner, (int)EncodedTarget - 1, OrbitSlot) +
            StableAngularSpeed * age + boostAngle;
    }

    private Vector2 iHateAI_ResolveFocus(Player owner, NPC target) {
        if (target is not null)
        {
            lastFocus = target.Center;
            focusInitialized = true;
            return lastFocus;
        }

        if (!focusInitialized)
        {
            float pai = iHateAI_InitialOrbitPhase(Projectile.owner, (int)EncodedTarget - 1, OrbitSlot);
            lastFocus = Projectile.Center - pai.ToRotationVector2() *
                (iHateAI_StableOrbitRadius(null) + InitialRadiusOffset);
            if (!float.IsFinite(lastFocus.X) || !float.IsFinite(lastFocus.Y))
                lastFocus = iHateAI_GetFallbackAim(owner);
            focusInitialized = true;
        }
        return lastFocus;
    }

    private static float iHateAI_InitialOrbitPhase(int owner, int targetIndex, int orbitSlot) =>
        owner * 0.61f + Math.Max(0, targetIndex) * 0.37f +
        MathHelper.TwoPi * Math.Clamp(orbitSlot, 0, PlanetCount - 1) / PlanetCount;

    private static float iHateAI_StableOrbitRadius(NPC target) {
        float targetExtent = target is null
            ? 40f
            : Math.Max(target.width, target.height) * 0.5f;
        return MathHelper.Clamp(targetExtent + 150f, 200f, 620f);
    }

    private void iHateAI_SpawnChargeParticles()
    {
        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        float xu = MathHelper.Clamp(AgeTicks / OrbitIngressTicks, 0f, 1f);
        Lighting.AddLight(Projectile.Center, se.ToVector3() * (0.20f + xu * 0.54f));
        if (Main.dedServ)
            return;

        int timer = (int)AgeTicks;
        if (timer % 3 == 0)
        {
            float pai = Projectile.identity * 0.71f + timer * 1.37f;
            Vector2 jing = pai.ToRotationVector2();
            Vector2 wei = Projectile.Center + jing * MathHelper.Lerp(42f, 13f, xu);
            FranParticleSystem.iHateAI_Spawn(new FranGlowOrbParticle(wei,
                -jing * MathHelper.Lerp(1.2f, 3.6f, xu), se,
                0.16f + xu * 0.13f, 0.025f, 13));
        }
        if (timer % 6 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranSkillGlyphParticle(Projectile.Center,
                Vector2.Zero, Color.Lerp(se, Color.White, 0.25f),
                0.30f + xu * 0.24f, 12));
    }

    private void iHateAI_UpdateSpiralEffects()
    {
        Projectile.Opacity = 1f;
        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        Lighting.AddLight(Projectile.Center, se.ToVector3() * 0.78f);

        if (Main.dedServ || (int)AgeTicks % 2 != 0)
            return;

        float collapse = MathHelper.Clamp((AgeTicks - SpiralStartTick) / SpiralCollapseTicks, 0f, 1f);
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitY);
        Vector2 fa = fang.RotatedBy(MathHelper.PiOver2);
        Vector2 pian = fa * MathF.Sin(AgeTicks * 0.7f + OrbitSlot) *
            MathHelper.Lerp(12f, 38f, collapse) * Projectile.scale;
        for (int side = -1; side <= 1; side += 2) {
            FranParticleSystem.iHateAI_Spawn(new FranSmallBloomParticle(Projectile.Center + pian * side,
                -Projectile.velocity * 0.45f, se, 22f * Projectile.scale,
                4f * Projectile.scale, 10));
        }
    }

    private NPC iHateAI_ResolveTarget() {
        int shei = (int)EncodedTarget - 1;
        return Main.npc.IndexInRange(shei) && Main.npc[shei].active &&
               Main.npc[shei].CanBeChasedBy()
            ? Main.npc[shei]
            : null;
    }

    private static Vector2 iHateAI_GetFallbackAim(Player owner)
    {
        Vector2 aim = owner.whoAmI == Main.myPlayer ? FranCompanionContext.iHateAI_Aim(owner) : owner.Center + Vector2.UnitY * 720f;
        Vector2 pian = aim - owner.MountedCenter;
        if (!float.IsFinite(pian.X) || !float.IsFinite(pian.Y))
            return owner.Center + Vector2.UnitY * 720f;
        if (pian.LengthSquared() > 2400f * 2400f)
            pian = pian.SafeNormalize(Vector2.UnitY) * 2400f;
        return owner.MountedCenter + pian;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (FadingOut)
            return;
        iHateAI_BeginFadeOut();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float nearestX = MathHelper.Clamp(Projectile.Center.X, targetHitbox.Left, targetHitbox.Right);
        float nearestY = MathHelper.Clamp(Projectile.Center.Y, targetHitbox.Top, targetHitbox.Bottom);
        float banjing = 80f * Projectile.scale;
        return Vector2.DistanceSquared(Projectile.Center, new Vector2(nearestX, nearestY)) <= banjing * banjing;
    }

    private void iHateAI_SpawnImpactExplosion(Vector2 impactVelocity) {
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
                ModContent.ProjectileType<Telekinetic_GravityStarfallExplosion>(),
                Math.Max(1, (int)(Projectile.damage * FranBalance.iHateAI_GetFloat(
                    nameof(FranBalance.TelekineticPlanetExplosionDamageMultiplier),
                    FranBalance.TelekineticPlanetExplosionDamageMultiplier))), Projectile.knockBack,
                Projectile.owner, Variant, Diameter * 1.35f,
                impactVelocity.SafeNormalize(Vector2.UnitY).ToRotation());
        }
    }

    private void iHateAI_BeginFadeOut()
    {
        if (FadingOut)
            return;

        StateTimer = -1f;
        FadeOutTimer = 0f;
        Projectile.penetrate = -1;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.velocity *= 0.18f;
        Projectile.timeLeft = FadeOutTicks + 2;
        Projectile.netUpdate = true;
    }

    private void iHateAI_UpdateFadeOut()
    {
        if (Projectile.numUpdates == 0)
        {
            FadeOutTimer++;
            Projectile.Center += Projectile.velocity;
            Projectile.velocity *= 0.72f;
        }

        float jin = MathHelper.Clamp(FadeOutTimer / FadeOutTicks, 0f, 1f);
        Projectile.Opacity = 1f - MathHelper.SmoothStep(0f, 1f, jin);
        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        Lighting.AddLight(Projectile.Center, se.ToVector3() * (0.46f * Projectile.Opacity));
        if (jin >= 1f)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tu = ModContent.Request<Texture2D>(FranPlanetVisuals.iHateAI_TexturePath(Variant)).Value;
        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        float bei = Diameter / Math.Max(tu.Width, tu.Height) * Projectile.scale;
        float xu = MathHelper.Clamp(AgeTicks / OrbitIngressTicks, 0f, 1f);
        Vector2 visualCenter = Projectile.Center;
        if (!Spiraling && !FadingOut)
            visualCenter += Vector2.UnitY * MathF.Sin(AgeTicks * 0.22f + Projectile.identity) * 4f;

        if (ChargeVisualsEnabled && !Spiraling && !FadingOut)
        {
            FranVfx.iHateAI_BeginAdditive();
            float chargePower = xu * xu * xu;
            FranVfx.iHateAI_DrawBloom(visualCenter, se,
                MathHelper.Lerp(Diameter * 0.74f, Diameter * 2.8f, chargePower),
                (0.20f + chargePower * 0.42f) * Projectile.Opacity);
            FranVfx.iHateAI_DrawBloom(visualCenter, Color.White,
                MathHelper.Lerp(Diameter * 0.32f, Diameter * 1.15f, chargePower),
                (0.12f + chargePower * 0.34f) * Projectile.Opacity);
            FranVfx.iHateAI_DrawRing(visualCenter, Color.Lerp(se, Color.White, 0.34f),
                MathHelper.Lerp(Diameter * 0.90f, Diameter * 0.56f, xu),
                (0.18f + xu * 0.28f) * Projectile.Opacity,
                -Projectile.rotation * 1.6f, "BloomRing");
            FranVfx.iHateAI_EndAdditive();
        }
        else if (Spiraling)
        {
            FranVfx.iHateAI_BeginAdditive();
            Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitY);
            for (int i = 0; i < 8; i++) {
                float layerFade = (1f - i / 8f) * Projectile.Opacity;
                FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward",
                    Projectile.Center - fang * (18f + i * 9f), se * (0.26f * layerFade),
                    fang.ToRotation(), new Vector2(92f + i * 16f, 30f - i * 1.8f) * Projectile.scale);
            }
            FranVfx.iHateAI_DrawBloom(Projectile.Center, se, Diameter * 1.22f,
                0.46f * Projectile.Opacity);
            FranVfx.iHateAI_EndAdditive();
        }

        Main.EntitySpriteDraw(tu, visualCenter - Main.screenPosition, null,
            Color.White * Projectile.Opacity, Projectile.rotation, tu.Size() * 0.5f,
            bei, SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>Short-lived synchronized area hit and coloured impact for a telekinetic planet.</summary>
public sealed class Telekinetic_GravityStarfallExplosion : ModProjectile
{
    private const int Lifetime = 12;
    private bool hitShakeTriggered;
    private int Variant => Math.Clamp((int)Projectile.ai[0], 0, 9);
    private float Diameter => MathHelper.Clamp(Projectile.ai[1], 64f, 118f);
    private float ImpactRotation => Projectile.ai[2];
    private float Progress => 1f - Projectile.timeLeft / (float)Lifetime;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetDefaults()
    {
        Projectile.width = 160;
        Projectile.height = 160;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.netImportant = true;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft >= Lifetime - 3 ? null : false;

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (hitShakeTriggered)
            return;
        hitShakeTriggered = true;
        Main.LocalPlayer.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(target.Center, 4.6f * 0.7f);
    }

    public override void OnSpawn(IEntitySource source)
    {
        if (Main.dedServ)
            return;

        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        Vector2 impactDirection = ImpactRotation.ToRotationVector2();
        Vector2 impactNormal = impactDirection.RotatedBy(MathHelper.PiOver2);
        SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.62f, Pitch = -0.10f }, Projectile.Center);
        SoundEngine.PlaySound(SoundID.Item94 with { Volume = 0.44f, Pitch = 0.16f }, Projectile.Center);
        FranParticleEffects.iHateAI_BloomPulse(Projectile.Center, se, 32f, 196f, 18, 0.96f, true);
        FranParticleEffects.iHateAI_BloomPulse(Projectile.Center, Color.White, 20f, 126f, 15, 0.94f, true);
        FranParticleEffects.iHateAI_RingPulse(Projectile.Center, Color.Lerp(se, Color.White, 0.28f),
            new Vector2(24f, 40f), new Vector2(214f, 72f), 18,
            ImpactRotation, 0.012f, 0.88f);
        FranParticleEffects.iHateAI_RingPulse(Projectile.Center, Color.White,
            new Vector2(14f, 25f), new Vector2(142f, 44f), 13,
            ImpactRotation, -0.010f, 0.76f);
        FranParticleEffects.iHateAI_LineRelease(Projectile.Center - impactDirection * 72f,
            Projectile.Center + impactDirection * 128f, Color.Lerp(se, Color.White, 0.62f), 18, 1.34f);

        float pai = Projectile.identity * 0.618f + Variant * 0.37f;
        const int moteCount = 24;
        for (int i = 0; i < moteCount; i++) {
            float jiao = pai + MathHelper.TwoPi * i / moteCount + (i % 3 - 1) * 0.035f;
            Vector2 jing = jiao.ToRotationVector2();
            Vector2 sudu = jing * (4.8f + i % 4 * 1.55f) +
                impactDirection * (i % 2 == 0 ? 2.8f : -0.8f);
            Color moteColor = Color.Lerp(se, Color.White, 0.12f + i % 4 * 0.10f);
            if (i % 3 == 0)
                FranParticleSystem.iHateAI_Spawn(new FranSmallBloomParticle(Projectile.Center, sudu,
                    moteColor, 17f + i % 4 * 2f, 3f, 16 + i % 5));
            else if (i % 3 == 1)
                FranParticleSystem.iHateAI_Spawn(new FranLightParticle(Projectile.Center + jing * 6f, sudu,
                    0.30f + i % 4 * 0.035f, moteColor, 16 + i % 5,
                    0.88f, 1.35f, 3.2f));
            else
                FranParticleSystem.iHateAI_Spawn(new FranSparkParticle(Projectile.Center, sudu, moteColor,
                    0.21f + i % 4 * 0.025f, new Vector2(0.34f, 1.08f), 17 + i % 5, 0.91f));
        }

        for (int side = -1; side <= 1; side += 2) {
            for (int i = 0; i < 4; i++) {
                Vector2 velocity = impactDirection * (5.8f + i * 2.4f) +
                    impactNormal * side * (1.4f + i * 0.85f);
                FranParticleSystem.iHateAI_Spawn(new FranHalleySparkParticle(
                    Projectile.Center + impactNormal * side * (5f + i * 2f), velocity,
                    i == 0 ? Color.White : se, 1.5f - i * 0.12f, 12 + i));
            }
        }

        for (int i = 0; i < 18; i++) {
            Vector2 velocity = Main.rand.NextVector2Unit() * Main.rand.NextFloat(5.5f, 18f);
            Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.FireworksRGB, velocity,
                0, Color.Lerp(se, Color.White, Main.rand.NextFloat(0.28f, 0.72f)),
                Main.rand.NextFloat(0.75f, 1.18f));
            dust.noGravity = true;
        }

    }

    public override bool PreDraw(ref Color lightColor)
    {
        Color se = FranPlanetVisuals.iHateAI_Palette(Variant);
        float dan = MathF.Pow(1f - Progress, 1.25f);
        float banjing = MathHelper.Lerp(Diameter * 0.58f, Diameter * 1.95f, Progress);
        Vector2 impactDirection = ImpactRotation.ToRotationVector2();
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawBloom(Projectile.Center, se, banjing, 0.64f * dan);
        FranVfx.iHateAI_DrawBloom(Projectile.Center, Color.White, banjing * 0.52f, 0.70f * dan);
        FranVfx.iHateAI_DrawRing(Projectile.Center, Color.Lerp(se, Color.White, 0.42f), banjing,
            0.72f * dan, ImpactRotation + Progress * 0.34f, "BloomRing");
        FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward",
            Projectile.Center - impactDirection * MathHelper.Lerp(8f, 44f, Progress),
            se * (0.52f * dan), ImpactRotation,
            new Vector2(MathHelper.Lerp(92f, 218f, Progress),
                MathHelper.Lerp(46f, 18f, Progress)));
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
            Color.White * (0.86f * dan), ImpactRotation,
            Vector2.One * MathHelper.Lerp(62f, 126f, Progress));
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
}
