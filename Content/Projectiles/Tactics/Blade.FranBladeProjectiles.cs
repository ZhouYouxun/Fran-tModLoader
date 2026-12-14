using System;
using System.Collections.Generic;
using FranMod.Content.Players;
using FranMod.Core;
using FranMod.Core.Graphics;
using FranMod.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FloatingSwordArrayProjectile : ModProjectile
{
    private const int CycleLength = 48;
    private Vector2 formationAim;
    private bool initialized;

    public override string Texture => FranShiFuVisuals.TexturePath;
    public override void SetDefaults()
    {
        Projectile.width = 42; Projectile.height = 42; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 240;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = 16;
        Projectile.netImportant = true;
    }

    public override bool ShouldUpdatePosition() => false;

    private int CurrentCycle => Projectile.ai[0] < 0f
        ? 0
        : ((int)Projectile.ai[0] - 1 + CycleLength) % CycleLength;

    public override bool? CanDamage()
    {
        int cycle = CurrentCycle;
        return cycle is >= 16 and <= 31 ? null : false;
    }

    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!initialized)
        {
            initialized = true;
            formationAim = Projectile.velocity.SafeNormalize(Vector2.UnitX * zhu.direction);
            Projectile.velocity = formationAim;
            Projectile.rotation = formationAim.ToRotation() + MathHelper.PiOver4;
        }

        int cycle = (int)Projectile.ai[0] % CycleLength;
        float ge = Projectile.ai[2];
        Vector2 formationForward = Vector2.UnitX * zhu.direction;
        Vector2 formationPosition = zhu.MountedCenter - formationForward * (48f + Math.Abs(ge) * 11f) +
            Vector2.UnitY * (-48f + ge * 24f);

        if (Projectile.ai[0] < 0f)
        {
            Projectile.Center = Vector2.Lerp(Projectile.Center, formationPosition, 0.30f);
            Projectile.rotation = formationForward.ToRotation() + ge * 0.075f * zhu.direction + MathHelper.PiOver4;
            Projectile.ai[0]++;
            Lighting.AddLight(Projectile.Center, 0.12f, 0.18f, 0.25f);
            return;
        }

        if (cycle == 0 && Main.myPlayer == Projectile.owner)
        {
            NPC npc = FranVfx.iHateAI_ClosestTarget(Projectile.Center, 920f);
            Projectile.ai[1] = npc?.whoAmI ?? -1;
            Projectile.netUpdate = true;
        }

        if (cycle < 14)
        {
            float gather = FranMotion.iHateAI_EaseOutCubic(cycle / 14f);
            Projectile.Center = Vector2.Lerp(Projectile.Center, formationPosition, 0.18f + gather * 0.16f);
            float fanAngle = formationForward.ToRotation() + ge * 0.075f * zhu.direction;
            Projectile.rotation = fanAngle + MathHelper.PiOver4;
        }
        else if (cycle == 14)
        {
            Vector2 targetPosition = zhu.Center + formationAim * 720f;
            int shei = (int)Projectile.ai[1];
            if (Main.npc.IndexInRange(shei) && Main.npc[shei].CanBeChasedBy(Projectile))
                targetPosition = Main.npc[shei].Center;
            Projectile.velocity = (targetPosition - Projectile.Center).SafeNormalize(formationAim)
                .RotatedBy(ge * 0.055f);
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
            if (Main.myPlayer == Projectile.owner)
                Projectile.netUpdate = true;
        }
        else if (cycle < 32)
        {
            float dashProgress = FranMotion.iHateAI_Segment(cycle, 14f, 32f);
            float speedEnvelope = MathF.Pow(MathF.Sin(dashProgress * MathHelper.Pi), 0.58f);
            float spd = 8f + speedEnvelope * 34f;
            Projectile.Center += Projectile.velocity.SafeNormalize(formationAim) * spd;
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;

            if (cycle == 16 && Main.myPlayer == Projectile.owner)
                FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_FromThis(), Projectile.Center, Projectile.owner,
                    FranBurstStyle.SwordArray, 0.44f);
        }
        else {
            float recall = FranMotion.iHateAI_EaseOutCubic(FranMotion.iHateAI_Segment(cycle, 32f, CycleLength - 1f));
            Projectile.Center = Vector2.Lerp(Projectile.Center, formationPosition, 0.12f + recall * 0.25f);
            Vector2 returnDirection = (formationPosition - Projectile.Center).SafeNormalize(formationAim);
            Projectile.rotation = returnDirection.ToRotation() + MathHelper.PiOver4;
        }

        if (cycle == CycleLength - 1)
        {
            Projectile.Center = Vector2.Lerp(Projectile.Center, formationPosition, 0.55f);
            FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_FromThis(), Projectile.Center, Projectile.owner,
                FranBurstStyle.SwordArray, 0.28f);
        }

        Projectile.ai[0]++;
        if (!Main.dedServ && cycle is >= 16 and < 32)
            FranParticleEffects.iHateAI_StarlightWake(Projectile.Center,
                (Projectile.rotation - MathHelper.PiOver4).ToRotationVector2() * 12f,
                new Color(155, 235, 255));
        if (cycle is >= 16 and < 32 && Main.rand.NextBool(3))
        {
            Vector2 fang = (Projectile.rotation - MathHelper.PiOver4).ToRotationVector2();
            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.WhiteTorch, -fang * 2.2f,
                70, default, 0.95f);
            d.noGravity = true;
        }
        Lighting.AddLight(Projectile.Center, 0.2f, 0.27f, 0.35f);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tu = FranShiFuVisuals.Texture;
        int cycle = CurrentCycle;
        float dashIntensity = FranMotion.iHateAI_Pulse(cycle, 13f, 18f, 30f, 38f);
        Vector2 fang = (Projectile.rotation - MathHelper.PiOver4).ToRotationVector2();
        Color resonanceBlue = Color.Lerp(new Color(55, 150, 255), new Color(205, 245, 255),
            0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5f + Projectile.identity));
        FranVfx.iHateAI_BeginAdditive();

        FranVfx.iHateAI_DrawShared("FranVfx_ForwardSmear", Projectile.Center - fang * 28f,
            resonanceBlue * (0.16f + dashIntensity * 0.48f), Projectile.rotation - MathHelper.PiOver4,
            new Vector2(0.13f + dashIntensity * 0.09f, 0.06f + dashIntensity * 0.035f));
        FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", Projectile.Center - fang * 96f,
            Projectile.Center + fang * 14f, resonanceBlue * (0.22f + dashIntensity * 0.52f),
            9f + dashIntensity * 12f);
        FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", Projectile.Center - fang * 61f,
            Projectile.Center + fang * 12f, Color.White * (0.14f + dashIntensity * 0.68f),
            3f + dashIntensity * 4f);
        FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", Projectile.Center + fang * 8f,
            Color.White * (0.24f + dashIntensity * 0.54f), Projectile.rotation,
            new Vector2(0.045f, 0.018f));
        FranVfx.iHateAI_DrawBloom(Projectile.Center, resonanceBlue, 15f + dashIntensity * 9f,
            0.16f + dashIntensity * 0.32f);
        for (int i = 4; i >= 1; i--)
            Main.EntitySpriteDraw(tu, Projectile.Center - fang * i * 9f - Main.screenPosition, null,
                resonanceBlue * (dashIntensity * 0.11f * (5 - i)), Projectile.rotation,
                tu.Size() * 0.5f, 0.72f * FranShiFuVisuals.TextureScale, SpriteEffects.None, 0f);
        FranVfx.iHateAI_EndAdditive();
        Main.EntitySpriteDraw(tu, Projectile.Center - Main.screenPosition, null, lightColor, Projectile.rotation,
            tu.Size() * 0.5f, 0.72f * FranShiFuVisuals.TextureScale, SpriteEffects.None, 0f);
        return false;
    }
}

public sealed class FloatingSwordLaser : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 10; Projectile.height = 10; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = 2; Projectile.timeLeft = 50;
        Projectile.tileCollide = false; Projectile.extraUpdates = 2;
    }
    public override bool? CanDamage() => Projectile.localAI[0] >= 2f && Projectile.timeLeft >= 6 ? null : false;
    public override void AI()
    {
        if (Projectile.localAI[0]++ < 12f && Projectile.velocity.Length() < 23f)
            Projectile.velocity *= 1.025f;
        if (Projectile.timeLeft < 12)
            Projectile.velocity *= 0.94f;
        if (!Main.dedServ && ((int)Projectile.localAI[0] % 3 == 0))
            FranParticleEffects.iHateAI_StarlightWake(Projectile.Center, Projectile.velocity, new Color(155, 255, 115));
        Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.WhiteTorch, Vector2.Zero, 70, default, 1f);
        d.noGravity = true;
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float age = 50f - Projectile.timeLeft;
        float tou = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 4f)) *
            FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Projectile.timeLeft, 0f, 12f));
        Color malachite = new(155, 255, 115);
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawCappedLaser(Projectile.Center - fang * 56f, Projectile.Center + fang * 10f,
            new Color(55, 180, 70), malachite, 4.4f, tou);
        FranVfx.iHateAI_DrawShared("FranVfx_PulseStar", Projectile.Center, Color.White * (0.84f * tou),
            Projectile.rotation, 0.065f);
        FranVfx.iHateAI_DrawBloom(Projectile.Center, malachite, 11f, 0.42f * tou);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
    public override void OnKill(int timeLeft) =>
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_Death(), Projectile.Center, Projectile.owner,
            FranBurstStyle.SwordArray, 0.34f);
}

public sealed class AirDrawSlashProjectile : ModProjectile
{
    private bool released;
    private float currentBladeAngle;
    private int facing;
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 160; Projectile.height = 160; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 45;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool? CanDamage() => Projectile.timeLeft is <= 27 and >= 20 ? null : false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead)
        {
            Projectile.Kill();
            return;
        }
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX * zhu.direction);
        facing = Math.Sign(fang.X);
        if (facing == 0)
            facing = zhu.direction;
        zhu.ChangeDir(facing);
        float age = 45f - Projectile.timeLeft;
        float aimRotation = fang.ToRotation();
        float poseOffset = !released
            ? MathHelper.Lerp(0.54f * facing, -0.12f * facing,
                FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(age, 0f, 18f)))
            : MathHelper.Lerp(-0.12f * facing, 0.18f * facing,
                FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 18f, 34f)));
        currentBladeAngle = aimRotation + poseOffset;
        Projectile.Center = zhu.MountedCenter + fang * 70f;
        Projectile.rotation = currentBladeAngle + MathHelper.PiOver4 +
            (facing < 0 ? MathHelper.PiOver2 : 0f);
        zhu.heldProj = Projectile.whoAmI;
        zhu.itemAnimation = zhu.itemTime = 2;
        zhu.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
            currentBladeAngle - MathHelper.PiOver2);

        if (!released && Projectile.timeLeft <= 27)
        {
            released = true;
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.34f, Volume = 0.92f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = 0.48f, Volume = 0.38f }, Projectile.Center);
            zhu.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 3.6f);
            FranVfx.iHateAI_DustLine(zhu.Center, zhu.Center + fang * 190f, DustID.Cloud, 14f, 1.05f);
            FranParticleEffects.iHateAI_LineRelease(zhu.Center + fang * 18f,
                zhu.Center + fang * 235f, new Color(205, 245, 255), 20, 1.12f);
            FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_FromThis(), zhu.Center + fang * 74f,
                Projectile.owner, FranBurstStyle.AirDraw, 1.15f);
        }
        if (!released)
            Lighting.AddLight(zhu.Center, 0.18f, 0.32f, 0.38f);
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_OnHit(target), target.Center, Projectile.owner,
            FranBurstStyle.AirDraw, 0.82f);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!released)
            return false;
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - Projectile.velocity * 85f, Projectile.Center + Projectile.velocity * 120f,
            28f, ref peng);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Player zhu = Main.player[Projectile.owner];
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float age = 45f - Projectile.timeLeft;
        FranVfx.iHateAI_BeginAdditive();
        if (released)
        {
            float tou = FranMotion.iHateAI_Pulse(age, 17f, 19f, 24f, 34f);
            Vector2 qi = zhu.MountedCenter - fang * 78f;
            Vector2 end = zhu.MountedCenter + fang * 248f;

            // One-frame-draw precision: a broad curved air shell, a compressed inner blade and split wakes.
            FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", zhu.MountedCenter + fang * 42f,
                new Color(105, 205, 245) * (0.48f * tou), currentBladeAngle + MathHelper.PiOver2,
                new Vector2(1.36f, 0.72f));
            FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", zhu.MountedCenter + fang * 58f,
                Color.White * (0.32f * tou), currentBladeAngle - MathHelper.PiOver2,
                new Vector2(1.02f, 0.54f));
            FranVfx.iHateAI_DrawVertical("FranVfx_GlowBlade", qi, end,
                new Color(115, 225, 255) * (0.46f * tou), 54f);
            FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", qi + fang * 28f, end,
                Color.White * (0.82f * tou), 9f);
            for (int i = -1; i <= 1; i += 2) {
                Vector2 fa = fang.RotatedBy(MathHelper.PiOver2) * (24f + age * 1.2f) * i;
                FranVfx.iHateAI_DrawStretched("FranVfx_FadeStreak", zhu.MountedCenter + fa,
                    zhu.MountedCenter + fang * 205f + fa * 0.28f,
                    new Color(120, 205, 235) * (0.24f * tou), 13f);
            }
            FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", zhu.MountedCenter + fang * 104f,
                Color.White * (0.68f * tou), currentBladeAngle,
                new Vector2(0.14f, 0.035f));
        }
        else {
            float xu = FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(age, 0f, 18f));
            float banjing = MathHelper.Lerp(62f, 19f, xu);
            Color chargeColor = Color.Lerp(new Color(90, 175, 215), Color.White, xu * 0.72f);
            FranVfx.iHateAI_DrawRing(zhu.MountedCenter, chargeColor, banjing, 0.14f + xu * 0.34f,
                Main.GlobalTimeWrappedHourly * (0.8f + xu * 2.4f), "FranVfx_BloomRing");
            FranVfx.iHateAI_DrawShared("FranVfx_CircularSmear", zhu.MountedCenter,
                chargeColor * (0.10f + xu * 0.30f),
                Main.GlobalTimeWrappedHourly * (1.1f + xu * 2f), 0.30f + xu * 0.10f);
            for (int i = 0; i < 3; i++) {
                float jiao = Main.GlobalTimeWrappedHourly * (0.8f + xu * 1.9f) + i * MathHelper.TwoPi / 3f;
                Vector2 dian = zhu.MountedCenter + jiao.ToRotationVector2() * banjing;
                FranVfx.iHateAI_DrawTexturedSpark(dian, (zhu.MountedCenter - dian).SafeNormalize(Vector2.UnitY),
                    chargeColor, 24f + xu * 22f, 2.5f + xu * 2f, 0.25f + xu * 0.45f);
            }
        }
        FranVfx.iHateAI_EndAdditive();

        Texture2D shiFuTexture = FranShiFuVisuals.Texture;
        SpriteEffects effects = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 yuan = new(facing < 0 ? shiFuTexture.Width : 0f, shiFuTexture.Height);
        Vector2 bladeCenter = zhu.MountedCenter + currentBladeAngle.ToRotationVector2() * 8f - Main.screenPosition;
        Color bladeColor = Color.Lerp(lightColor, Color.White, released ? 0.28f : 0.12f);
        Main.EntitySpriteDraw(shiFuTexture, bladeCenter, null, bladeColor, Projectile.rotation,
            yuan, 1.05f * FranShiFuVisuals.TextureScale, effects, 0f);
        return false;
    }
}

public sealed class LightningSpearProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 8; Projectile.height = 8; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 18;
        Projectile.tileCollide = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft is <= 16 and >= 9 ? null : false;
    public override bool? CanHitNPC(NPC target) =>
        Projectile.ai[1] >= 0f ? target.whoAmI == (int)Projectile.ai[1] : null;
    public override void AI()
    {
        Projectile.localAI[0]++;
        Projectile.rotation = Projectile.velocity.ToRotation();
        Vector2 end = Projectile.Center + Projectile.velocity;
        if (!Main.dedServ)
        {
            FranParticleEffects.iHateAI_InwardSpark(end, new Color(175, 135, 255), 18f, 62f, 5.8f, 0.82f);
            if (Projectile.localAI[0] == 1f)
            {
                FranLightingBoltsSystem.iHateAI_SpawnRuneActivation(end, new Color(155, 125, 255), 0.72f);
                FranLightingBoltsSystem.iHateAI_SpawnLightningFragments(end, new Color(125, 220, 255), 8, 0.62f);
            }
            if (((int)Projectile.localAI[0] & 1) == 0)
                FranParticleEffects.iHateAI_StarlightWake(end, Projectile.velocity.SafeNormalize(Vector2.UnitX) * 7f,
                    new Color(135, 225, 255));
        }
        if (Main.rand.NextBool(2))
        {
            Dust d = Dust.NewDustPerfect(Vector2.Lerp(Projectile.Center, end, Main.rand.NextFloat()),
                DustID.Electric, Main.rand.NextVector2Circular(1f, 1f),
                40, default, 1.05f);
            d.noGravity = true;
        }
        Lighting.AddLight(Vector2.Lerp(Projectile.Center, end, 0.5f), 0.28f, 0.22f, 0.62f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center, Projectile.Center + Projectile.velocity, 12f, ref peng);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float tou = MathF.Sin((18f - Projectile.timeLeft) / 18f * MathHelper.Pi);
        Color arcColor = Color.Lerp(new Color(120, 70, 225), new Color(135, 235, 255),
            0.35f + 0.15f * Projectile.ai[0]);
        float seed = Projectile.identity * 0.71f + Main.GlobalTimeWrappedHourly * 22f;
        Vector2 qi = Projectile.Center;
        Vector2 end = Projectile.Center + Projectile.velocity;
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawTexturedLightning(qi, end, arcColor, 5.5f, 10, seed, tou);
        FranVfx.iHateAI_DrawTexturedLightning(qi, end, Color.White, 2.1f, 8, seed + 4.7f, tou * 0.76f);
        FranVfx.iHateAI_DrawShared("LightningImpact", end, arcColor * (0.50f * tou),
            Projectile.rotation, 0.24f);
        FranVfx.iHateAI_DrawBloom(end, arcColor, 18f, 0.48f * tou);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        FranVfx.iHateAI_SparkBurst(target.Center, new Color(185, 145, 255), 7, 5f, 0.95f);
        FranLightingBoltsSystem.iHateAI_SpawnThunderImpact(target.Center, new Color(155, 135, 255), 0.62f);
        Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(target.Center, 2f);
    }
    public override void OnKill(int timeLeft)
    {
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_Death(), Projectile.Center + Projectile.velocity,
            Projectile.owner, FranBurstStyle.Lightning, 0.38f);
    }
}

public sealed class ShipCutterProjectile : ModProjectile
{
    private float currentAngle;
    private float progress;
    private float currentReach;
    private float slashIntensity;
    private bool released;
    private int facing;
    public override string Texture => FranShiFuVisuals.TexturePath;
    public override void SetDefaults()
    {
        Projectile.width = 210; Projectile.height = 210; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 70;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool? CanDamage() => progress is >= 0.39f and <= 0.66f ? null : false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead)
        {
            Projectile.Kill();
            return;
        }
        if (facing == 0)
        {
            facing = Math.Sign(Projectile.velocity.X);
            if (facing == 0)
                facing = zhu.direction;
        }
        zhu.ChangeDir(facing);

        progress = 1f - Projectile.timeLeft / 70f;
        float angleOffset;
        if (progress < 0.35f)
            angleOffset = MathHelper.Lerp(-1.64f, -2.18f,
                FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(progress, 0f, 0.35f)));
        else if (progress < 0.55f)
            angleOffset = MathHelper.Lerp(-2.18f, 1.72f,
                FranMotion.iHateAI_EaseOutQuart(FranMotion.iHateAI_Segment(progress, 0.35f, 0.55f)));
        else if (progress < 0.70f)
            angleOffset = MathHelper.Lerp(1.72f, 1.80f,
                FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(progress, 0.55f, 0.70f)));
        else
            angleOffset = MathHelper.Lerp(1.80f, 1.53f,
                FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(progress, 0.70f, 1f)));

        currentAngle = Projectile.velocity.ToRotation() + angleOffset * facing;
        slashIntensity = FranMotion.iHateAI_Pulse(progress, 0.34f, 0.40f, 0.66f, 0.84f);
        currentReach = 108f + slashIntensity * 42f;
        Projectile.Center = zhu.MountedCenter + currentAngle.ToRotationVector2() * currentReach * 0.62f;
        Projectile.rotation = currentAngle + MathHelper.PiOver4 + (facing < 0 ? MathHelper.PiOver2 : 0f);
        zhu.itemAnimation = zhu.itemTime = 2;
        zhu.itemRotation = currentAngle + (facing < 0 ? MathHelper.Pi : 0f);
        zhu.heldProj = Projectile.whoAmI;
        zhu.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, currentAngle - MathHelper.PiOver2);
        if (!released && progress >= 0.37f)
        {
            released = true;
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.95f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item1 with { Pitch = -0.48f, Volume = 0.62f }, Projectile.Center);
            zhu.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 7f);
            FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_FromThis(), zhu.MountedCenter + currentAngle.ToRotationVector2() * 215f,
                Projectile.owner, FranBurstStyle.ShipCutter, 1.65f);
            Vector2 releaseDirection = currentAngle.ToRotationVector2();
            FranParticleEffects.iHateAI_WaterBurst(zhu.MountedCenter + releaseDirection * 205f,
                releaseDirection, new Color(115, 225, 255), 26, 1.25f);
            FranLightingBoltsSystem.iHateAI_SpawnSpectralWhispers(zhu.MountedCenter + releaseDirection * 185f,
                new Color(135, 235, 255), 68f, 14);
        }
        if (!Main.dedServ && slashIntensity > 0.12f)
        {
            Vector2 bladeDirection = currentAngle.ToRotationVector2();
            Vector2 qie = bladeDirection.RotatedBy(MathHelper.PiOver2 * facing);
            FranParticleEffects.iHateAI_MeleeTrail(zhu.MountedCenter + bladeDirection * (250f + slashIntensity * 120f),
                bladeDirection, qie, new Color(255, 210, 145), slashIntensity, 2, false);
        }
        Lighting.AddLight(Projectile.Center, 0.65f, 0.5f, 0.22f);
    }
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player zhu = Main.player[Projectile.owner];
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), zhu.MountedCenter,
            zhu.MountedCenter + currentAngle.ToRotationVector2() * (350f + slashIntensity * 70f),
            42f + slashIntensity * 20f, ref peng);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D tu = FranShiFuVisuals.Texture;
        Player zhu = Main.player[Projectile.owner];
        float releaseOpacity = slashIntensity;
        Vector2 fang = currentAngle.ToRotationVector2();
        FranVfx.iHateAI_BeginAdditive();
        if (!released)
        {
            float xu = FranMotion.iHateAI_EaseInCubic(FranMotion.iHateAI_Segment(progress, 0f, 0.36f));
            Color chargeColor = Color.Lerp(new Color(205, 150, 75), Color.White, xu * 0.64f);
            FranVfx.iHateAI_DrawRing(zhu.MountedCenter, chargeColor, MathHelper.Lerp(102f, 38f, xu),
                0.12f + xu * 0.34f, -Main.GlobalTimeWrappedHourly * (0.45f + xu * 1.7f), "FranVfx_BloomRing");
            FranVfx.iHateAI_DrawShared("FranVfx_CircularSmear", zhu.MountedCenter,
                new Color(255, 170, 70) * (0.11f + xu * 0.24f),
                Main.GlobalTimeWrappedHourly * (0.6f + xu * 1.4f), 0.52f - xu * 0.18f);
            for (int i = 0; i < 4; i++) {
                float jiao = Main.GlobalTimeWrappedHourly * 0.72f + i * MathHelper.PiOver2;
                Vector2 dian = zhu.MountedCenter + jiao.ToRotationVector2() * MathHelper.Lerp(94f, 31f, xu);
                FranVfx.iHateAI_DrawTexturedSpark(dian, (zhu.MountedCenter - dian).SafeNormalize(Vector2.UnitY),
                    chargeColor, 22f + xu * 34f, 2.8f + xu * 2.4f, 0.22f + xu * 0.46f);
            }
            FranVfx.iHateAI_DrawBloom(zhu.MountedCenter, chargeColor, 28f + xu * 18f, 0.08f + xu * 0.18f);
        }
        if (releaseOpacity > 0f)
        {
            Vector2 xin = zhu.MountedCenter + fang * 185f;
            Color wai = Color.Lerp(new Color(255, 135, 55), new Color(255, 235, 175), slashIntensity);
            // 三层错位弧形外壳包围紧凑亮刃，形成重型近战层次。
            for (int i = 0; i < 3; i++) {
                float echo = 1f - i * 0.24f;
                float angle = currentAngle + MathHelper.PiOver2 - facing * i * 0.075f;
                FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", zhu.MountedCenter + fang * (45f + i * 18f),
                    wai * (0.40f * echo * releaseOpacity), angle,
                    new Vector2(2.05f - i * 0.18f, 1.12f - i * 0.12f));
            }
            FranVfx.iHateAI_DrawShared("FranVfx_ForwardSmear", xin, wai * (0.52f * releaseOpacity),
                currentAngle - MathHelper.PiOver2, new Vector2(0.54f, 0.16f));
            FranVfx.iHateAI_DrawSharedPixels("FranLegacyBrinySlash", xin + fang * 26f,
                new Color(105, 235, 255) * (0.46f * releaseOpacity),
                currentAngle + MathHelper.PiOver2, new Vector2(460f, 28f));
            FranVfx.iHateAI_DrawVertical("FranVfx_GlowBlade", zhu.MountedCenter - fang * 42f,
                zhu.MountedCenter + fang * 435f, wai * (0.56f * releaseOpacity), 86f);
            FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", zhu.MountedCenter + fang * 18f,
                zhu.MountedCenter + fang * 410f, Color.White * (0.82f * releaseOpacity), 13f);
            FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", xin + fang * 62f,
                Color.White * (0.72f * releaseOpacity), currentAngle,
                new Vector2(0.24f, 0.045f));
            FranVfx.iHateAI_DrawBloom(xin, new Color(255, 205, 135), 82f, 0.28f * releaseOpacity);
        }
        FranVfx.iHateAI_EndAdditive();
        SpriteEffects effects = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 yuan = new(facing < 0 ? tu.Width : 0f, tu.Height);
        Main.EntitySpriteDraw(tu, zhu.MountedCenter + fang * 10f - Main.screenPosition, null,
            new Color(255, 225, 175), Projectile.rotation, yuan,
            3.25f * FranShiFuVisuals.TextureScale, effects, 0f);
        return false;
    }
}
