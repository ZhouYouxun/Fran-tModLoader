using System;
using System.IO;
using FranMod.Content.Companions;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using ReLogic.Utilities;

namespace FranMod.Content.Projectiles;


public sealed class ThorsHammerMarker : ModProjectile
{
    private const int PackedTargetStride = 256;
    internal const int WindupTicks = 50;
    internal const int CircuitWindupTicks = WindupTicks / 2;
    internal const float CircuitHeight = 240f;
    internal const float CircuitMode = 1f;
    internal const int FixedLandingFlag = PackedTargetStride * 2;
    private bool IsCircuitHammer => Projectile.ai[0] == CircuitMode;
    private int ActualWindup => IsCircuitHammer ? CircuitWindupTicks : WindupTicks;
    private float VisualAge => (75f - Projectile.timeLeft) * WindupTicks / ActualWindup;
    internal static float iHateAI_HammerRotation(float age) => age * 0.035f + age * age * 0.0035f;
    private SlotId chargeSoundSlot;
    private bool chargeSoundStarted;

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 120; Projectile.height = 120; Projectile.timeLeft = 75;
        Projectile.tileCollide = false; Projectile.penetrate = -1;
        Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void SendExtraAI(BinaryWriter writer) => writer.Write((byte)Projectile.timeLeft);
    public override void ReceiveExtraAI(BinaryReader reader) => Projectile.timeLeft = Math.Clamp((int)reader.ReadByte(), 1, 75);
    public override void AI()
    {
        // For the Thunder Chain upgrade the seal is fixed directly above the circuit snapshot.
        float age = VisualAge;
        iHateAI_UpdateChargeSound(age);
        float jiao_dian = FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(age, 10f, 49f));
        const float visualIntensity = 1f;
        Lighting.AddLight(Projectile.Center, 0.12f * visualIntensity, 0.22f * visualIntensity,
            0.65f * visualIntensity);
        if (!Main.dedServ && Projectile.timeLeft % (jiao_dian > 0.72f ? 1 : 2) == 0)
        {
            const int sparkPasses = 1;
            for (int i = 0; i < sparkPasses; i++)
                FranParticleEffects.iHateAI_InwardSpark(Projectile.Center, new Color(115, 185, 255),
                    MathHelper.Lerp(62f, 30f, jiao_dian) * visualIntensity,
                    MathHelper.Lerp(108f, 52f, jiao_dian) * visualIntensity,
                    MathHelper.Lerp(2.5f, 6f, jiao_dian) * visualIntensity,
                    (0.8f + jiao_dian * 0.35f) * visualIntensity);
        }
        if (Projectile.timeLeft % (jiao_dian > 0.72f ? 2 : 4) == 0 && !Main.dedServ)
        {
            float jiao = Main.rand.NextFloat(MathHelper.TwoPi);
            float banjing = MathHelper.Lerp(92f, 42f, jiao_dian);
            Vector2 chu = Projectile.Center + jiao.ToRotationVector2() * banjing;
            Dust dust = Dust.NewDustPerfect(chu, DustID.Electric,
                (Projectile.Center - chu).SafeNormalize(Vector2.Zero) * MathHelper.Lerp(1.5f, 4.2f, jiao_dian),
                35, default, 0.9f + jiao_dian * 0.4f);
            dust.noGravity = true;
        }
        if (!Main.dedServ && age >= 26f && (int)age % 5 == 0)
        {
            Vector2 fang = iHateAI_HammerRotation(age).ToRotationVector2();
            FranFlatLightningEffects.iHateAI_Fracture(Projectile.Center + fang * 55f,
                Projectile.Center - fang * 32f, 0.45f + jiao_dian * 0.45f,
                FranFlatLightningPalette.ThorsHammer, Projectile.identity * 71 + (int)age, 1f, 8);
        }
        if (Projectile.timeLeft <= 75 - ActualWindup)
        {
            iHateAI_StopChargeSound();
            if (Main.myPlayer == Projectile.owner)
            {
                Player zhu = Main.player[Projectile.owner];
                NPC mubiao = IsCircuitHammer ? null : FranHammerTargeting.iHateAI_Select(zhu);
                Vector2 luodian = IsCircuitHammer
                    ? Projectile.Center + Vector2.UnitY * CircuitHeight
                    : mubiao?.Center ?? FranCompanionContext.iHateAI_Aim(zhu);
                Vector2 direction = (luodian - Projectile.Center).SafeNormalize(Vector2.UnitY);
                Vector2 sudu = direction * (24f / FranThorsHammerDrop.BaseUpdatesPerTick);
                float packedTarget = (mubiao is null ? 0 : mubiao.whoAmI + 1) + PackedTargetStride +
                    (IsCircuitHammer ? FixedLandingFlag : 0);
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, sudu,
                    ModContent.ProjectileType<FranThorsHammerDrop>(), Projectile.damage, Projectile.knockBack,
                    Projectile.owner, luodian.X, luodian.Y, packedTarget);
            }
            if (!Main.dedServ)
            {
                FranParticleSystem.iHateAI_Spawn(new FranRingPulseParticle(Projectile.Center, Vector2.Zero,
                    new Color(130, 220, 255), new Vector2(35f), new Vector2(155f), 12, opacity: 0.65f));
            }
            Projectile.Kill();
            return;
        }
    }
    public override void OnKill(int timeLeft) => iHateAI_StopChargeSound();

    private void iHateAI_UpdateChargeSound(float age)
    {
        if (Main.dedServ)
            return;

        if (!chargeSoundStarted)
        {
            chargeSoundStarted = true;
            chargeSoundSlot = SoundEngine.PlaySound(SoundID.Item92 with
                { IsLooped = true, Volume = 0.12f, Pitch = -0.70f }, Projectile.Center);
        }

        if (!SoundEngine.TryGetActiveSound(chargeSoundSlot, out ActiveSound sound))
            return;

        float xu = MathHelper.Clamp(age / WindupTicks, 0f, 1f);
        sound.Volume = MathHelper.Lerp(0.12f, 1f, xu);
        sound.Pitch = MathHelper.Lerp(-0.70f, 0.42f, xu);
        sound.Position = Projectile.Center;
    }

    private void iHateAI_StopChargeSound() {
        if (chargeSoundStarted && SoundEngine.TryGetActiveSound(chargeSoundSlot, out ActiveSound sound))
            sound.Stop();
        chargeSoundStarted = false;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float age = VisualAge;
        float introduction = FranMotion.iHateAI_EaseOutBack(FranMotion.iHateAI_Segment(age, 0f, 12f));
        float jiao_dian = FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(age, 10f, 50f));
        float preflash = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 44f, 50f));
        float tou = introduction * (1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 44f, 50f)));
        const float visualIntensity = 1f;
        float outerRadius = MathHelper.Lerp(108f, 55f, jiao_dian) * visualIntensity;
        Color telegraphColor = Color.Lerp(new Color(65, 95, 225), Color.White, preflash * 0.72f);
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawRing(Projectile.Center, telegraphColor, outerRadius,
            tou * (0.24f + jiao_dian * 0.42f) * visualIntensity,
            Main.GlobalTimeWrappedHourly * (0.45f + jiao_dian * 3.2f), "FranVfx_FadedStarRing");
        FranVfx.iHateAI_DrawRing(Projectile.Center, Color.White,
            MathHelper.Lerp(72f, 31f, jiao_dian) * visualIntensity,
            tou * (0.10f + jiao_dian * 0.40f) * visualIntensity,
            -Main.GlobalTimeWrappedHourly * (0.8f + jiao_dian * 3.8f), "FranVfx_BloomRing");
        FranVfx.iHateAI_DrawShared("FranVfx_PulseStar", Projectile.Center,
            new Color(120, 190, 255) * (tou * (0.18f + jiao_dian * 0.48f) * visualIntensity),
            Main.GlobalTimeWrappedHourly * 1.7f, (0.22f + jiao_dian * 0.10f) * visualIntensity);
        FranVfx.iHateAI_DrawBloom(Projectile.Center, telegraphColor,
            (24f + preflash * 34f) * visualIntensity,
            tou * (0.12f + preflash * 0.42f) * visualIntensity, preflash > 0.7f);
        const int sparkCount = 12;
        for (int i = 0; i < sparkCount; i++) {
            float jiao = MathHelper.TwoPi * i / sparkCount + Main.GlobalTimeWrappedHourly * 0.24f;
            Vector2 dian = Projectile.Center + jiao.ToRotationVector2() * outerRadius;
            FranVfx.iHateAI_DrawTexturedSpark(dian, (Projectile.Center - dian).SafeNormalize(Vector2.UnitY),
                i % 2 == 0 ? telegraphColor : new Color(95, 210, 255),
                (18f + jiao_dian * 30f) * visualIntensity,
                (2.4f + jiao_dian * 2.6f) * visualIntensity,
                tou * (0.34f + jiao_dian * 0.54f) * visualIntensity);
        }
        FranVfx.iHateAI_EndAdditive();
        // The hammer exists visually with the seal from age zero, initially fully transparent.
        float hammerOpacity = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 40f));
        FranThorsHammerDrop.iHateAI_DrawHammer(Projectile.Center, iHateAI_HammerRotation(age), hammerOpacity);
        return false;
    }
}

public sealed class ThorsHammerBolt : ModProjectile
{
    private static int ImpactPasses => Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.HammerImpactParticleMultiplier), FranBalance.HammerImpactParticleMultiplier));
    // The falling hammer transmits its incoming velocity for visuals only. Beacon strikes default down.
    private Vector2 ImpactDirection => new Vector2(Projectile.ai[0], Projectile.ai[1]).SafeNormalize(Vector2.UnitY);

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 260; Projectile.height = 260; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 20;
        Projectile.tileCollide = false;
        Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft is <= 19 and >= 12 ? null : false;
    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
        {
            // The same thick Lightning Strike trees used by the ultimate, now discharged outward.
            // These and the interleaved fine fractures remain visual-only.
            if (Main.myPlayer == Projectile.owner)
            {
                float phase = Main.rand.NextFloat(MathHelper.TwoPi);
                for (int i = 0; i < 7; i++) {
                    Vector2 direction = (phase + MathHelper.TwoPi * i / 7f +
                        Main.rand.NextFloat(-0.12f, 0.12f)).ToRotationVector2();
                    Vector2 start = Projectile.Center + direction * 22f;
                    Vector2 end = Projectile.Center + direction * Main.rand.NextFloat(360f, 560f);
                    FranLightningStrikeVisual.iHateAI_Spawn(Projectile.GetSource_FromThis(), start, end,
                        Projectile.owner, new Color(65, 160, 255), i % 3 == 0 ? 14f : 10f);
                }
            }
            FranFlatLightningEffects.iHateAI_Burst(Projectile.Center, 0.72f,
                FranFlatLightningPalette.ThorsHammer, 9, 325f, innerRadius: 24f);
            iHateAI_SpawnImpactEjecta();
            SoundEngine.PlaySound(FranCombatSounds.雷神之锤命中电弧, Projectile.Center);
            SoundEngine.PlaySound(FranCombatSounds.雷神之锤命中轨道炮, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Thunder, Projectile.Center);
            if (!Main.dedServ)
            {
                // Retain the explosion sound and spectator shake formerly supplied by FranBurst.
                Main.LocalPlayer.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 13f *
                    FranBalance.iHateAI_GetFloat(nameof(FranBalance.HammerScreenShakeMultiplier), FranBalance.HammerScreenShakeMultiplier));
            }
            float shakePower = FranBalance.iHateAI_GetFloat(nameof(FranBalance.ThorsHammerBaseScreenShakePower),
                FranBalance.ThorsHammerBaseScreenShakePower);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, shakePower *
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.HammerScreenShakeMultiplier), FranBalance.HammerScreenShakeMultiplier));
        }
        if (Projectile.localAI[0] is 5f or 8f or 11f && !Main.dedServ)
        {
            float cooling = 1f - Projectile.localAI[0] / 18f;
            float wave = (Projectile.localAI[0] - 5f) / 3f;
            for (int i = 0; i < 9 * ImpactPasses; i++) {
                // Separate angular lanes and advancing spawn bands leave the impact core readable.
                float angle = MathHelper.TwoPi * (i + wave * 0.37f) / (9f * ImpactPasses) + Projectile.identity * 0.83f +
                    Main.rand.NextFloat(-0.12f, 0.12f);
                Vector2 radial = angle.ToRotationVector2();
                Vector2 offset = radial * Main.rand.NextFloat(68f + wave * 18f, 130f + wave * 18f);
                offset.Y *= 0.58f;
                Vector2 direction = offset.SafeNormalize(radial);
                FranParticleSystem.iHateAI_Spawn(new FranArcParticle(Projectile.Center + offset,
                    direction * Main.rand.NextFloat(3.8f, 6.4f), direction,
                    Color.Lerp(new Color(92, 196, 255), Color.White, Main.rand.NextFloat(0.2f, 0.6f)) * cooling,
                    Main.rand.NextFloat(45f, 90f), Main.rand.NextFloat(30f, 48f), 10));
            }
        }
        for (int i = 0; i < 2 * ImpactPasses; i++) {
            Dust d = Dust.NewDustPerfect(Projectile.Center + Main.rand.NextVector2Circular(35f, 35f), DustID.Electric,
                Main.rand.NextVector2Circular(2f, 2f), 40, default, 1.5f);
            d.noGravity = true;
        }
        float sceneFlash = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Projectile.localAI[0], 1f, 9f));
        const float sustainedIntensity = 1f;
        Lighting.AddLight(Projectile.Center,
            (0.30f + sceneFlash * 0.72f) * sustainedIntensity,
            (0.42f + sceneFlash * 0.92f) * sustainedIntensity,
            (0.88f + sceneFlash * 1.22f) * sustainedIntensity);
    }

    private void iHateAI_SpawnImpactEjecta()
    {
        if (Main.dedServ)
            return;

        Color azure = new(85, 185, 255);
        Color pale = new(185, 238, 255);
        Vector2 lai = ImpactDirection;
        float pai = Projectile.identity * 0.83f;

        // StellarContemptEcho's alternating sparkle/dust crown: broad speed and lifetime variation.
        // Use Fran particles and the blue hammer palette rather than adding damaging lunar flares.
        for (int i = 0; i < 22 * ImpactPasses; i++) {
            float jiao = pai + MathHelper.TwoPi * i / (22f * ImpactPasses);
            Vector2 fang = jiao.ToRotationVector2();
            float intensity = Main.rand.NextFloat(0.2f, 1f);
            Vector2 wei = Projectile.Center + fang * Main.rand.NextFloat(20f, 32f);
            Vector2 sudu = fang * (41f * intensity);
            Color se = i % 3 == 0 ? pale : azure;
            if (i % 2 == 0)
                FranParticleSystem.iHateAI_Spawn(new FranSparkParticle(wei, sudu * 0.7f, se,
                    intensity * 0.48f, new Vector2(0.45f, 1.4f),
                    Math.Max(8, (int)(40f * intensity)), 0.94f));
            else {
                Dust dust = Dust.NewDustPerfect(wei, DustID.FireworksRGB, sudu,
                    0, se, Main.rand.NextFloat(1.4f, 2.1f) * intensity);
                dust.noGravity = true;
            }
        }

        // Concentrated forward spray carries the hammer's momentum through the impact.
        for (int i = 0; i < 6 * ImpactPasses; i++) {
            float intensity = Main.rand.NextFloat(0.5f, 1.5f);
            Vector2 direction = lai.RotatedBy(Main.rand.NextFloat(-1f, 1f) * (1.5f - intensity) * 0.4f);
            FranParticleSystem.iHateAI_Spawn(new FranLineParticle(Projectile.Center + lai * 16f,
                direction * (45f * intensity), i % 3 == 0 ? pale : azure,
                Main.rand.NextFloat(24f, 46f), 1.4f, Main.rand.Next(12, 23), 0.92f));
        }
        FranParticleSystem.iHateAI_Spawn(new FranBloomCirclePulseParticle(Projectile.Center, Vector2.Zero,
            pale, 12f, 88f, 6, 0.72f, 0.7f));
    }
    private void iHateAI_DrawPressureArcs(float age) {
        Vector2 lai = ImpactDirection;
        Vector2 qie = lai.RotatedBy(MathHelper.PiOver2);
        for (int ring = 0; ring < 2; ring++) {
            float jindu = FranMotion.iHateAI_EaseOutCubic(FranMotion.iHateAI_Segment(age, ring, 17f + ring));
            float dan = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 3f + ring, 20f));
            float banjing = MathHelper.Lerp(22f, ring == 0 ? 235f : 305f, jindu);
            float squash = ring == 0 ? 0.7f : 0.4f;
            Color se = ring == 0 ? new Color(80, 180, 255) : new Color(184, 237, 255);
            for (int i = 0; i < 64; i++) {
                float a = MathHelper.TwoPi * i / 64f;
                float b = MathHelper.TwoPi * (i + 1) / 64f;
                Vector2 p = Projectile.Center + (lai * MathF.Cos(a) * squash + qie * MathF.Sin(a)) * banjing;
                Vector2 q = Projectile.Center + (lai * MathF.Cos(b) * squash + qie * MathF.Sin(b)) * banjing;
                FranFissionArc.iHateAI_DrawLine(Main.spriteBatch, p, q, se * (dan * 0.22f), 7f);
                FranFissionArc.iHateAI_DrawLine(Main.spriteBatch, p, q, se * (dan * 0.72f), 2f);
            }
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float age = 20f - Projectile.timeLeft;
        float coreFlash = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 4f));
        Color azure = new(108, 210, 255);

        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center,
            azure * (0.58f * coreFlash), ImpactDirection.ToRotation(),
            new Vector2(178f, 122f));
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
            Color.White * coreFlash, 0f, new Vector2(202f, 78f));
        iHateAI_DrawPressureArcs(age);

        FranVfx.iHateAI_EndAdditive();
        return false;
    }
    public override void OnKill(int timeLeft)
    {
        FranVfx.iHateAI_SparkBurst(Projectile.Center, new Color(105, 145, 255), 7 * ImpactPasses, 3.5f, 0.8f);
    }
}
