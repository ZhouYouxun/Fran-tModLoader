using System;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FranPressurizedTerraWave : ModProjectile
{
    private bool Finisher => Projectile.ai[0] > 0.5f;
    private bool airburstsSpawned;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 28;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 500;
    }

    public override void SetDefaults()
    {
        Projectile.width = 46;
        Projectile.height = 46;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 100;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void AI()
    {
        if (Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            Projectile.localAI[2] = Projectile.identity % 2 == 0 ? 1f : -1f;
            Projectile.scale = Finisher ? 0.82f : 1.34f;
            if (Finisher)
                Projectile.timeLeft = 78;
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * (Finisher ? 20f : 12.5f);
            SoundEngine.PlaySound(SoundID.Item60 with
                { Volume = Finisher ? 0.48f : 0.34f, Pitch = Finisher ? 0.32f : -0.08f }, Projectile.Center);
            FranParticleEffects.iHateAI_LineRelease(Projectile.Center - Projectile.velocity.SafeNormalize(Vector2.UnitX) * 26f,
                Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 72f,
                new Color(145, 225, 255), Finisher ? 9 : 13, Finisher ? 0.72f : 1.02f);
            FranSpectatorVfx.iHateAI_SpawnReleaseFan(Projectile.GetSource_FromThis(), Projectile.Center,
                Projectile.velocity, Projectile.owner, FranSpectatorPalette.Cyan, Finisher ? 4 : 2,
                Finisher ? 1.08f : 0.86f);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center,
                Finisher ? 2f : 1.2f);
        }

        float age = Projectile.localAI[0]++;
        Vector2 fallback = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        NPC mubiao = iHateAI_FindTarget(760f);
        Vector2 aimDirection = fallback;
        if (mubiao is not null)
        {
            Vector2 intercept = mubiao.Center + mubiao.velocity * (Finisher ? 3.2f : 5.2f);
            aimDirection = (intercept - Projectile.Center).SafeNormalize(fallback);
        }

        float acceleration = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, Finisher ? 13f : 20f));
        float lateDrag = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, Finisher ? 48f : 62f,
            Finisher ? 72f : 94f));
        float startSpeed = Finisher ? 20f : 12.5f;
        float peakSpeed = Finisher ? 34f : 25f;
        float spd = MathHelper.Lerp(startSpeed, peakSpeed, acceleration) * MathHelper.Lerp(1f, 0.66f, lateDrag);
        float openingCurve = Projectile.localAI[2] * MathHelper.Lerp(Finisher ? 0.12f : 0.22f, 0f,
            FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, Finisher ? 20f : 34f)));
        float weave = MathF.Sin(age * (Finisher ? 0.27f : 0.20f) + Projectile.identity * 0.71f) *
            (Finisher ? 0.045f : 0.085f);
        Vector2 yao = aimDirection.RotatedBy(openingCurve + weave) * spd;
        float steering = mubiao is null ? 0.055f : MathHelper.Lerp(0.075f, 0.16f, acceleration);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, yao, steering);
        Projectile.rotation = Projectile.velocity.ToRotation();
        Projectile.Opacity = MathHelper.Clamp(Projectile.timeLeft / 15f, 0f, 1f);
        Lighting.AddLight(Projectile.Center, 0.15f, 0.52f, 0.62f);
        if (!Main.dedServ && Projectile.timeLeft % 3 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranBladeWakeSliverParticle(Projectile.Center,
                -Projectile.velocity * 0.04f + Main.rand.NextVector2Circular(1.2f, 1.2f),
                Projectile.velocity.SafeNormalize(Vector2.UnitX), new Color(125, 235, 255),
                Main.rand.NextFloat(12f, 22f), Main.rand.NextFloat(2f, 4.5f), 14,
                Main.rand.NextFloat(-0.04f, 0.04f)));

        float detonationAge = Finisher ? 30f : 42f;
        if (age >= detonationAge && Main.myPlayer == Projectile.owner)
        {
            Vector2 airburstCenter = mubiao?.Center + mubiao.velocity * 1.5f ??
                Projectile.Center + Projectile.velocity * 1.8f;
            iHateAI_SpawnAirburstSequence(airburstCenter);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float peng = 0f;
        float chang = (Finisher ? 78f : 112f) * Projectile.scale;
        float kuan = (Finisher ? 32f : 45f) * Projectile.scale;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - fang * 22f * Projectile.scale,
            Projectile.Center + fang * chang, kuan, ref peng);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_OnHit(target), target.Center, Projectile.owner,
            FranBurstStyle.AirDraw, Finisher ? 0.52f : 0.68f);
        if (Main.myPlayer == Projectile.owner)
            iHateAI_SpawnAirburstSequence(target.Center + target.velocity * 1.5f);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (Main.myPlayer == Projectile.owner)
            iHateAI_SpawnAirburstSequence(Projectile.Center + oldVelocity.SafeNormalize(Vector2.UnitX) * 24f);
        return true;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float boing = 0.94f + MathF.Sin(Main.GlobalTimeWrappedHourly * 10f + Projectile.identity) * 0.06f;
        float trailWidth = (Finisher ? 25f : 42f) * Projectile.scale;

        if (!FranProjectileTrailRenderer.iHateAI_TryDraw(Projectile, FranProjectileTrailProfile.TelekineticNeedle,
                new Color(8, 44, 66), new Color(65, 205, 255), Color.White, trailWidth,
                Projectile.Opacity * (Finisher ? 0.90f : 0.96f)))
            FranProjectileTrailRenderer.iHateAI_DrawFallback(Projectile, FranProjectileTrailProfile.TelekineticNeedle,
                new Color(75, 210, 255), trailWidth * 1.35f, Projectile.Opacity);

        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 bodySize = new(Finisher ? 88f : 122f, Finisher ? 38f : 54f);
        FranVfx.iHateAI_DrawOriginalPixels("FranPressureNeedle", Projectile.Center - fang * 5f,
            new Color(120, 225, 250) * (0.82f * Projectile.Opacity), Projectile.rotation,
            bodySize * Projectile.scale * boing);
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranPressureNeedle", Projectile.Center - fang * 8f,
            new Color(65, 195, 255) * (0.38f * Projectile.Opacity), Projectile.rotation,
            bodySize * Projectile.scale * 1.16f);
        FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", Projectile.Center - fang * 44f,
            new Color(125, 230, 255) * (0.46f * Projectile.Opacity), Projectile.rotation,
            new Vector2(Finisher ? 126f : 174f, Finisher ? 30f : 48f) * Projectile.scale);
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center + fang * 27f,
            Color.White * (0.66f * Projectile.Opacity), Projectile.rotation,
            new Vector2(Finisher ? 44f : 60f, Finisher ? 24f : 34f) * Projectile.scale);
        FranVfx.iHateAI_DrawBloom(Projectile.Center, new Color(95, 225, 255), 66f * Projectile.scale,
            0.38f * Projectile.Opacity, !Finisher);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    private void iHateAI_SpawnAirburstSequence(Vector2 center)
    {
        if (airburstsSpawned)
            return;
        airburstsSpawned = true;

        Vector2 qian = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 fa = qian.RotatedBy(MathHelper.PiOver2);
        int shu = Finisher ? 5 : 3;
        float centerIndex = (shu - 1) * 0.5f;
        float jian = Finisher ? 38f : 54f;
        int burstDamage = Math.Max(1, (int)(Projectile.damage * (Finisher ? 0.28f : 0.42f)));
        for (int i = 0; i < shu; i++) {
            float lane = i - centerIndex;
            float normalizedLane = centerIndex <= 0f ? 0f : MathF.Abs(lane) / centerIndex;
            float jiao_dian = 1f - normalizedLane;
            float waveOffset = MathF.Sin(Projectile.identity * 0.73f + i * 1.91f) * (Finisher ? 7f : 10f);
            Vector2 wei = center + fa * (lane * jian + waveOffset) +
                qian * (jiao_dian * (Finisher ? 28f : 36f) - normalizedLane * 14f);
            float bei = Finisher ? 0.74f + jiao_dian * 0.10f : 0.92f + jiao_dian * 0.12f;
            float deng = 6f + MathF.Abs(lane) * 3f;
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), wei, qian,
                ModContent.ProjectileType<FranCompressionAirburst>(), burstDamage,
                Projectile.knockBack * 0.55f, Projectile.owner, deng, bei,
                Projectile.identity * 0.73f + i * 1.17f);
        }

        Projectile.netUpdate = true;
        Projectile.Kill();
    }

    private NPC iHateAI_FindTarget(float distance)
    {
        NPC zuijia = null;
        float gaofen = distance * distance;
        Vector2 qian = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!npc.CanBeChasedBy())
                continue;
            Vector2 pian = npc.Center - Projectile.Center;
            float candidateDistance = pian.LengthSquared();
            if (candidateDistance >= distance * distance)
                continue;
            float alignment = Vector2.Dot(qian, pian.SafeNormalize(qian));
            if (alignment < -0.18f)
                continue;
            float fen = candidateDistance * MathHelper.Lerp(1.45f, 0.72f,
                MathHelper.Clamp((alignment + 1f) * 0.5f, 0f, 1f));
            if (fen >= gaofen)
                continue;
            gaofen = fen;
            zuijia = npc;
        }
        return zuijia;
    }
}

public sealed class FranCompressionAirburst : ModProjectile
{
    private const int BaseLifetime = 40;
    private const float CollisionDiameter = 7f * 16f;
    private const float CollisionRadius = CollisionDiameter * 0.5f;
    private const float FullLoadoutLifetimeFlag = 100f;
    private const float FullDiscVisualFlag = 200f;
    private const float OrbitScaleFlag = 10f;
    private bool OrbitVisual => Projectile.ai[1] >= OrbitScaleFlag;
    private bool FullDiscVisual => Projectile.ai[0] >= FullDiscVisualFlag;
    private int OrbitSide => (int)Projectile.ai[2] % 2;
    private float BurstSeed => OrbitVisual
        ? Projectile.identity * 0.73f + OrbitSide * MathHelper.Pi
        : Projectile.ai[2];
    internal bool FullLoadoutLifetime => Projectile.ai[0] >= FullLoadoutLifetimeFlag;
    private int Lifetime => FullLoadoutLifetime
        ? Math.Max(BaseLifetime, (int)Math.Round(BaseLifetime * FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.QuickdrawFullLoadoutLifetimeMultiplier),
            FranBalance.QuickdrawFullLoadoutLifetimeMultiplier), MidpointRounding.AwayFromZero))
        : BaseLifetime;
    private float Age => Lifetime - Projectile.timeLeft;
    private float Delay => Math.Max(14f, MathHelper.Clamp(Projectile.ai[0] -
        (FullDiscVisual ? FullDiscVisualFlag : FullLoadoutLifetime ? FullLoadoutLifetimeFlag : 0f), 4f, 16f));
    private float BurstScale => MathHelper.Clamp(Projectile.ai[1] -
        (OrbitVisual ? OrbitScaleFlag : 0f), 0.55f, 1.25f);
    private float BlastRadius => 108f * BurstScale;
    private float VisualOpacity => FullDiscVisual
        ? MathHelper.Clamp(FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.QuickdrawFullDiscAirburstOpacityMultiplier),
            FranBalance.QuickdrawFullDiscAirburstOpacityMultiplier), 0f, 1f)
        : 1f;

    internal static float iHateAI_EncodeDelay(float delay, bool fullLoadout, bool fullDiscVisual = false) =>
        MathHelper.Clamp(delay, 4f, 16f) +
        (fullDiscVisual ? FullDiscVisualFlag : fullLoadout ? FullLoadoutLifetimeFlag : 0f);

    internal static float iHateAI_EncodeOrbit(int parentIndex, int side) => parentIndex * 2 + side;
    internal static float iHateAI_EncodeOrbitScale(float scale) => OrbitScaleFlag + scale;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 420;

    public override void SetDefaults()
    {
        Projectile.width = (int)CollisionDiameter;
        Projectile.height = (int)CollisionDiameter;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = BaseLifetime;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void OnSpawn(Terraria.DataStructures.IEntitySource source) =>
        Projectile.timeLeft = Lifetime;

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age >= Delay && Age <= Delay + 6f ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(Projectile.Center, closest) <= CollisionRadius * CollisionRadius;
    }

    public override void AI()
    {
        Projectile.rotation += 0.075f + BurstScale * 0.015f;
        if (Age < Delay)
        {
            if (!Main.dedServ && (int)Age % 2 == 0)
                FranParticleEffects.iHateAI_InwardSpark(Projectile.Center,
                    new Color(105, 225, 255) * VisualOpacity,
                    46f * BurstScale, 92f * BurstScale, 5.5f,
                    0.76f * BurstScale * VisualOpacity);
            Lighting.AddLight(Projectile.Center,
                new Vector3(0.08f, 0.30f, 0.42f) * VisualOpacity);
            return;
        }

        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            iHateAI_SpawnBurstEffects();
        }

        float dan = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Age, Delay + 7f, Lifetime));
        Lighting.AddLight(Projectile.Center,
            new Vector3(0.20f, 0.62f, 0.78f) * (dan * VisualOpacity));
    }

    private void iHateAI_SpawnBurstEffects()
    {
        float tou = VisualOpacity;
        if (!OrbitVisual || OrbitSide == 0)
            SoundEngine.PlaySound(SoundID.Item14 with
                { Volume = 0.24f * tou, Pitch = 0.22f + BurstScale * 0.12f,
                    PitchVariance = 0.08f, MaxInstances = FullDiscVisual ? 2 : 4 },
                Projectile.Center);
        if (!FullDiscVisual)
            FranParticleEffects.iHateAI_Implosion(Projectile.Center, new Color(90, 215, 255), 0.52f * BurstScale);
        FranParticleEffects.iHateAI_CompressionSignature(Projectile.Center,
            BurstSeed.ToRotationVector2(), BurstScale, tou);
        FranVanillaDustEffects.iHateAI_Impact(Projectile.Center, BurstSeed.ToRotationVector2(),
            FranSkill.PressurizedQuickdraw, new Color(90, 215, 255) * tou,
            FullDiscVisual ? 8 : 20, 0.82f * BurstScale);
        if (!Main.dedServ)
        {
            if (!FullDiscVisual)
            {
                int rayCount = BurstScale >= 0.9f ? 18 : 14;
                float baseAngle = BurstSeed;
                for (int i = 0; i < rayCount; i++) {
                    Vector2 fang = (baseAngle + MathHelper.TwoPi * i / rayCount +
                        Main.rand.NextFloat(-0.08f, 0.08f)).ToRotationVector2();
                    Color se = i % 4 == 0 ? Color.White : new Color(80, 205, 255);
                    FranParticleSystem.iHateAI_Spawn(new FranLineParticle(Projectile.Center + fang * 5f,
                        fang * Main.rand.NextFloat(4.5f, 11f) * BurstScale, se,
                        Main.rand.NextFloat(38f, 78f) * BurstScale,
                        Main.rand.NextFloat(1.6f, 3.4f) * BurstScale, Main.rand.Next(12, 22), 0.90f));
                    if (i % 3 == 0)
                        FranParticleSystem.iHateAI_Spawn(new FranBoltParticle(Projectile.Center + fang * 12f,
                            fang * Main.rand.NextFloat(2.5f, 6f), new Color(105, 230, 255),
                            Main.rand.NextFloat(0.16f, 0.28f) * BurstScale,
                            new Vector2(0.48f, 1.45f), Main.rand.Next(10, 17)));
                }
            }
            for (int i = 0; i < (FullDiscVisual ? 2 : 5); i++) {
                Vector2 sudu = Main.rand.NextVector2Circular(2.8f, 2.8f) - Vector2.UnitY * 0.6f;
                FranParticleSystem.iHateAI_Spawn(new FranHeavySmokeParticle(
                    Projectile.Center + Main.rand.NextVector2Circular(18f, 18f), sudu,
                    new Color(22, 60, 78), Main.rand.NextFloat(0.32f, 0.58f) * BurstScale * tou,
                    Main.rand.Next(20, 32), 0.32f, true));
            }
        }
        if (!FullDiscVisual)
        {
            FranSpectatorVfx.iHateAI_SpawnImpactPetals(Projectile.GetSource_FromThis(), Projectile.Center,
                BurstSeed.ToRotationVector2(), Projectile.owner, FranSpectatorPalette.Cyan,
                BurstScale >= 0.9f ? 5 : 3, 0.72f + BurstScale * 0.34f);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>()
                .iHateAI_ShakeScreen(Projectile.Center, 2.6f * BurstScale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float tou = VisualOpacity;
        Color qing = new Color(75, 205, 255) * tou;
        Color pale = new Color(175, 245, 255) * tou;
        float seed = BurstSeed;
        if (Age < Delay)
        {
            float xu = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Age, 0f, Delay));
            float banjing = MathHelper.Lerp(82f, 22f, xu) * BurstScale;
            FranVfx.iHateAI_BeginAdditive();
            for (int i = 0; i < 6; i++) {
                float jiao = seed + i * MathHelper.TwoPi / 6f + Projectile.rotation * 0.6f;
                Vector2 fang = jiao.ToRotationVector2();
                Vector2 wei = Projectile.Center + fang * banjing * 0.62f;
                FranVfx.iHateAI_DrawSharedPixels("BloomLineSoftEdge", wei, pale * (0.18f + xu * 0.30f),
                    fang.ToRotation() + MathHelper.PiOver2,
                    new Vector2(8f, 34f + xu * 24f) * BurstScale);
            }
            FranVfx.iHateAI_EndAdditive();
            return false;
        }

        float zhang = FranMotion.iHateAI_EaseOutCubic(FranMotion.iHateAI_Segment(Age, Delay, Delay + 14f));
        float dan = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Age, Delay + 8f, Lifetime));
        float shellRadius = MathHelper.Lerp(18f, BlastRadius * 1.18f, zhang);
        float coreFlash = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Age, Delay, Delay + 7f));
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center,
            pale * (0.82f * coreFlash + 0.34f * dan), seed,
            new Vector2(MathHelper.Lerp(88f, BlastRadius * 2.05f, zhang),
                MathHelper.Lerp(58f, BlastRadius * 1.18f, zhang)));
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
            Color.White * (tou * 0.94f * coreFlash), seed, new Vector2(136f, 74f) * BurstScale);
        FranVfx.iHateAI_DrawSharedPixels("FranVfx_HighResFoggyCircleHardEdge", Projectile.Center,
            qing * (0.46f * dan), Projectile.rotation, Vector2.One * shellRadius * 2f);
        FranVfx.iHateAI_DrawRing(Projectile.Center, pale, shellRadius * 0.88f,
            0.72f * dan, Projectile.rotation * 1.7f, "FranVfx_BloomRing");
        FranVfx.iHateAI_DrawRing(Projectile.Center, Color.White, shellRadius * 0.52f,
            tou * 0.52f * dan, -Projectile.rotation * 2.1f, "FranVfx_FadedStarRing");
        FranVfx.iHateAI_DrawBloom(Projectile.Center, pale, 38f + coreFlash * 34f,
            tou * (0.38f * dan + coreFlash * 0.38f), true);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
}
