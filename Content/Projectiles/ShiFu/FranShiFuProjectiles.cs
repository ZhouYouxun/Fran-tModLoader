using System;
using System.Collections.Generic;
using FranMod.Content.Config;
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


public sealed class FloatingShiFuVisual : ModProjectile
{
    public override string Texture => FranShiFuVisuals.TexturePath;

    public override void SetDefaults()
    {
        Projectile.width = 30;
        Projectile.height = 60;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.netImportant = true;
    }

    public override bool? CanDamage() => false;

    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        FranPlayer fran = zhu.GetModPlayer<FranPlayer>();
        int flightVisualType = ModContent.ProjectileType<FranTelekineticFlightVisual>();
        bool disabledByOwner = Projectile.owner == Main.myPlayer &&
            !ModContent.GetInstance<FranClientConfig>().AlwaysFloatShiFu;
        if (disabledByOwner || !zhu.active || zhu.dead || !fran.HasShiFu || fran.TelekineticFlightVisualActive ||
            zhu.ownedProjectileCounts[flightVisualType] > 0 ||
            zhu.HeldItem.type == ModContent.ItemType<Content.Items.ShiFu>())
        {
            Projectile.Kill();
            return;
        }

        Vector2 mubiao = zhu.Center + new Vector2(-zhu.direction * 32f, -30f + MathF.Sin(Main.GlobalTimeWrappedHourly * 3f) * 5f);
        Projectile.Center = Vector2.Lerp(Projectile.Center, mubiao, 0.18f);
        Projectile.rotation = -0.62f * zhu.direction;
        Projectile.timeLeft = 2;
        Lighting.AddLight(Projectile.Center, 0.08f, 0.18f, 0.28f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Player zhu = Main.player[Projectile.owner];
        Texture2D tu = FranShiFuVisuals.Texture;
        Vector2 wei = Projectile.Center - Main.screenPosition;
        Vector2 yuan = tu.Size() * 0.5f;
        SpriteEffects effects = zhu.direction == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        for (int i = 0; i < 5; i++)
            Main.EntitySpriteDraw(tu, wei + (MathHelper.TwoPi * i / 5f).ToRotationVector2() * 2f, null,
                new Color(100, 205, 255) * 0.28f, Projectile.rotation, yuan,
                0.82f * FranShiFuVisuals.TextureScale, effects, 0f);
        Main.EntitySpriteDraw(tu, wei, null, lightColor, Projectile.rotation, yuan,
            0.82f * FranShiFuVisuals.TextureScale, effects, 0f);
        return false;
    }
}

public sealed class TelekineticCannonProjectile : ModProjectile
{
    public override string Texture => FranShiFuVisuals.TexturePath;
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }
    public override void SetDefaults()
    {
        Projectile.width = 36; Projectile.height = 36; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 70;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Projectile.ai[0] == 0f ? null : false;

    public override void AI()
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active || zhu.dead)
        {
            Projectile.Kill();
            return;
        }

        float age = Projectile.localAI[0]++;
        if (Projectile.ai[0] == 0f)
        {
            if (age < 7f && Projectile.velocity.Length() < 22f)
                Projectile.velocity *= 1.055f;
            if (age >= 20f || Vector2.DistanceSquared(Projectile.Center, zhu.Center) > 680f * 680f)
            {
                Projectile.ai[0] = 1f;
                Projectile.tileCollide = false;
                Projectile.netUpdate = true;
            }
        }
        else {
            Vector2 toOwner = zhu.MountedCenter - Projectile.Center;
            if (toOwner.LengthSquared() < 38f * 38f)
            {
                Projectile.Kill();
                return;
            }
            Vector2 yao = toOwner.SafeNormalize(Vector2.UnitX * zhu.direction) * 23f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, yao, 0.20f);
        }

        Lighting.AddLight(Projectile.Center, 0.1f, 0.42f, 0.65f);
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver4;
        if (!Main.dedServ && age > 2f)
            FranParticleEffects.iHateAI_StarlightWake(Projectile.Center, Projectile.velocity,
                Projectile.ai[0] == 0f ? new Color(135, 225, 255) : new Color(95, 155, 255));
        if (age > 3f && Main.rand.NextBool(4))
        {
            Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.BlueTorch,
                -Projectile.velocity * 0.04f + Main.rand.NextVector2Circular(0.8f, 0.8f), 70, default, 1.05f);
            d.noGravity = true;
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        float speedRatio = FranMotion.iHateAI_Clamp01((Projectile.velocity.Length() - 10f) / 13f);
        Color deepColor = new(35, 85, 210);
        Color edgeColor = Color.Lerp(new Color(55, 145, 255), new Color(185, 245, 255), speedRatio);
        float boing = 0.86f + MathF.Sin(Main.GlobalTimeWrappedHourly * 18f + Projectile.identity) * 0.08f;
        float tou = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Projectile.localAI[0], 0f, 4f)) *
            FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(Projectile.timeLeft, 0f, 14f));
        FranVfx.iHateAI_BeginAdditive();

        for (int i = Projectile.oldPos.Length - 1; i > 0; i--) {
            Vector2 oldCenter = Projectile.oldPos[i] + Projectile.Size * 0.5f;
            Vector2 newerCenter = Projectile.oldPos[i - 1] + Projectile.Size * 0.5f;
            if (oldCenter == Projectile.Size * 0.5f || newerCenter == Projectile.Size * 0.5f)
                continue;
            float jin = 1f - i / (float)Projectile.oldPos.Length;
            FranVfx.iHateAI_DrawStretched("FranVfx_FadeStreak", oldCenter, newerCenter,
                Color.Lerp(deepColor, edgeColor, jin) * (jin * 0.32f * tou),
                MathHelper.Lerp(4f, 18f, jin));
        }
        FranVfx.iHateAI_DrawVertical("TraceSoft", Projectile.Center - fang * (72f + speedRatio * 36f),
            Projectile.Center + fang * 12f, edgeColor * (0.38f * tou), 18f + speedRatio * 8f);
        FranVfx.iHateAI_DrawShared("FranVfx_BloomCirclePinpoint", Projectile.Center, edgeColor * (0.72f * tou),
            0f, 0.13f * boing);
        FranVfx.iHateAI_DrawShared("FranVfx_BloomFlare", Projectile.Center, Color.White * (0.56f * tou),
            Projectile.rotation, new Vector2(0.055f, 0.018f) * boing);
        FranVfx.iHateAI_DrawShared("FranVfx_PulseStar", Projectile.Center, Color.White * (0.88f * tou),
            -Projectile.rotation * 0.35f, 0.10f * boing);
        FranVfx.iHateAI_EndAdditive();

        Texture2D tu = FranShiFuVisuals.Texture;
        Main.EntitySpriteDraw(tu, Projectile.Center - Main.screenPosition, null,
            Color.Lerp(lightColor, Color.White, 0.22f), Projectile.rotation, tu.Size() * 0.5f,
            0.92f * FranShiFuVisuals.TextureScale, SpriteEffects.None, 0f);
        return false;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        Projectile.ai[0] = 1f;
        Projectile.tileCollide = false;
        Projectile.velocity = -oldVelocity * 0.55f;
        Projectile.netUpdate = true;
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_OnHit(target), target.Center, Projectile.owner,
            FranBurstStyle.Telekinetic, 0.58f);
    }
    public override void OnKill(int timeLeft)
    {
        FranBurst.iHateAI_SpawnForOwner(Projectile.GetSource_Death(), Projectile.Center, Projectile.owner,
            FranBurstStyle.Telekinetic, 0.78f);
        FranVfx.iHateAI_SparkBurst(Projectile.Center, new Color(120, 225, 255), 7, 4.5f);
    }
}

internal static class ShiFuWaveVisuals
{
    public static void iHateAI_GetPalette(int stage, int element, out Color deep, out Color body, out Color edge)
    {
        if (element == 1)
        {
            deep = new Color(190, 28, 8);
            body = new Color(255, 92, 28);
        }
        else {
            deep = stage >= 5 ? new Color(40, 52, 205) : new Color(25, 105, 210);
            body = stage >= 4 ? new Color(70, 185, 255) : new Color(65, 158, 242);
        }
        edge = Color.Lerp(body, Color.White, stage >= 4 ? 0.74f : 0.58f);
    }

    public static void iHateAI_Light(Vector2 center, int element, float strength = 1f) =>
        Lighting.AddLight(center, (element == 1 ? new Vector3(0.84f, 0.20f, 0.03f) : new Vector3(0.08f, 0.34f, 0.62f)) * strength);

    public static void iHateAI_Hit(Projectile projectile, NPC target, int element, float size, int sparks, float sparkSpeed)
    {
        if (element == 1)
            target.AddBuff(BuffID.OnFire3, 180);
        FranBurst.iHateAI_SpawnForOwner(projectile.GetSource_OnHit(target), target.Center, projectile.owner,
            element == 1 ? FranBurstStyle.Flame : FranBurstStyle.Slash, size);
        FranVfx.iHateAI_SparkBurst(target.Center, element == 1 ? new Color(255, 110, 45) : new Color(125, 215, 255),
            sparks, sparkSpeed, 0.95f + size * 0.25f);
    }

    public static void iHateAI_Death(Projectile projectile, int element, float size, int dustCount, float dustSpeed)
    {
        FranVfx.iHateAI_Burst(projectile.Center, element == 1 ? DustID.Torch : DustID.BlueTorch,
            dustCount, dustSpeed, 1.05f);
        FranBurst.iHateAI_SpawnForOwner(projectile.GetSource_Death(), projectile.Center, projectile.owner,
            element == 1 ? FranBurstStyle.Flame : FranBurstStyle.Slash, size);
    }
}

// 五层错位灰度波纹分别控制横向与纵向扩张，避免所有层完全重合。
public sealed class ShiFuCrescentWave : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    private int Stage => (int)Projectile.ai[0];
    private int Combo => (int)Projectile.ai[1];
    private int Element => (int)Projectile.ai[2];
    private float FaceLength => Stage >= 5 ? 92f : Stage >= 4 ? 82f : 72f;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 360;
    }

    public override void SetDefaults()
    {
        Projectile.width = 44;
        Projectile.height = 44;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 3;
        Projectile.timeLeft = 72;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
    }

    public override bool? CanDamage() => Projectile.localAI[0] >= 2f && Projectile.timeLeft > 7 ? null : false;

    public override void AI()
    {
        float age = Projectile.localAI[0]++;
        float curveSign = Combo == 1 ? -1f : 1f;
        if (age < 7f)
            Projectile.velocity *= 1.035f;
        else if (Projectile.timeLeft < 15)
            Projectile.velocity *= 0.94f;

        float curve = curveSign * MathHelper.Lerp(0.0105f, 0.0015f, FranMotion.iHateAI_Clamp01(age / 50f));
        Projectile.velocity = Projectile.velocity.RotatedBy(curve);
        float spd = Projectile.velocity.Length();
        if (Stage >= 4 && age > 10f)
        {
            NPC mubiao = FranVfx.iHateAI_ClosestTarget(Projectile.Center, 500f);
            if (mubiao != null)
            {
                float desiredAngle = (mubiao.Center - Projectile.Center).ToRotation();
                float steeredAngle = Projectile.velocity.ToRotation().AngleTowards(desiredAngle, 0.025f);
                Projectile.velocity = steeredAngle.ToRotationVector2() * spd;
            }
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ && age > 3f && age < 58f)
        {
            ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out _, out Color wakeColor, out _);
            FranParticleEffects.iHateAI_CrescentWake(Projectile.Center, Projectile.velocity, wakeColor, FaceLength);
        }
        if (!Main.dedServ && age > 3f && age < 58f)
        {
            Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Vector2 fa = fang.RotatedBy(MathHelper.PiOver2);
            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustPerfect(Projectile.Center + fa * Main.rand.NextFloat(-FaceLength * 0.76f, FaceLength * 0.76f),
                    Element == 1 ? DustID.Torch : DustID.BlueTorch,
                    -fang * Main.rand.NextFloat(0.5f, 1.8f) + fa * Main.rand.NextFloat(-1.1f, 1.1f),
                    65, default, Main.rand.NextFloat(0.82f, 1.16f));
                dust.noGravity = true;
            }
        }
        ShiFuWaveVisuals.iHateAI_Light(Projectile.Center, Element, 0.9f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 fa = Projectile.velocity.SafeNormalize(Vector2.UnitX).RotatedBy(MathHelper.PiOver2);
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - fa * FaceLength, Projectile.Center + fa * FaceLength, 14f, ref peng);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float age = 72f - Projectile.timeLeft;
        float tou = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 5f)) *
            (1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 57f, 72f)));
        ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out Color deep, out Color body, out Color edge);
        Texture2D lang = FranVfx.iHateAI_Shared("FranVfx_JudgementWave");
        float waveFade = Utils.GetLerpValue(0f, 57f, Projectile.timeLeft, true);
        float zhang = MathHelper.Lerp(0.72f, 1.08f, FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 27f)));
        float baseScale = FaceLength * 2f / lang.Width * zhang;
        float drawRotation = Projectile.rotation - MathHelper.PiOver2 + (Combo == 1 ? MathHelper.Pi : 0f);
        Vector2 qian = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 fa = qian.RotatedBy(MathHelper.PiOver2);
        // This block already uses BlendState.Additive. Unlike the common A=0 additive trick inside
        // AlphaBlend, a zero source alpha here suppresses the entire contribution.
        Color layerColor = body;
        Color coreColor = edge;

        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawShared("FranVfx_VerticalSmearLarge", Projectile.Center - qian * 8f,
            deep * (0.16f * tou), drawRotation,
            new Vector2(baseScale * 0.78f, baseScale * 0.46f));
        for (int i = 0; i < 5; i++) {
            Vector2 bei = new(1f - 0.2f * waveFade + 0.01f * i,
                1f + 0.45f * waveFade - 0.06f * i);
            Main.EntitySpriteDraw(lang, Projectile.Center - Main.screenPosition + qian * 9f * i,
                null, layerColor * (0.54f * tou), drawRotation, lang.Size() * 0.5f,
                bei * baseScale, SpriteEffects.None, 0f);
        }
        Main.EntitySpriteDraw(lang, Projectile.Center - Main.screenPosition + qian * 12f,
            null, coreColor * (0.46f * tou), drawRotation, lang.Size() * 0.5f,
            new Vector2(0.78f, 1.12f) * baseScale, SpriteEffects.None, 0f);

        iHateAI_DrawWingSparks(Projectile.Center + fa * FaceLength * 0.82f, fa, age, body, edge, tou, 1f);
        iHateAI_DrawWingSparks(Projectile.Center - fa * FaceLength * 0.82f, -fa, age, body, edge, tou, -1f);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    private static void iHateAI_DrawWingSparks(Vector2 wing, Vector2 outward, float age, Color body, Color edge,
        float opacity, float phaseOffset) {
        for (int i = 0; i < 3; i++) {
            float sparkAge = (age + i * 4f + phaseOffset * 2f) % 15f;
            float jin = sparkAge / 15f;
            Vector2 wei = wing + outward * sparkAge * (0.72f + i * 0.12f) +
                outward.RotatedBy(MathHelper.PiOver2) * MathF.Sin(age * 0.24f + i * 2.1f) * 4f;
            Color se = Color.Lerp(edge, body, jin);
            FranVfx.iHateAI_DrawShared("FranVfx_HalfStar", wei, se * (opacity * (1f - jin) * 0.72f),
                outward.ToRotation(), new Vector2(0.38f, 1.05f) * (0.72f + i * 0.14f));
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone) =>
        ShiFuWaveVisuals.iHateAI_Hit(Projectile, target, Element, 0.48f, 7, 4.5f);

    public override void OnKill(int timeLeft) => ShiFuWaveVisuals.iHateAI_Death(Projectile, Element, 0.42f, 10, 4.2f);
}

// 星光质量体依次经历悬停、锁定与突进；主体淡出后，拖尾继续完成闭合。
public sealed class ShiFuStarlightMass : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    private int Stage => (int)Projectile.ai[0];
    private int Element => (int)Projectile.ai[2];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 24;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 420;
    }

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.timeLeft = 180;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 0;
    }

    private bool FakeKilling => Projectile.ai[1] >= 1f;

    public override bool? CanDamage() => !FakeKilling && Projectile.localAI[0] >= 30f ? null : false;

    public override void AI()
    {
        if (FakeKilling)
        {
            Projectile.localAI[1]++;
            Projectile.velocity = Vector2.Zero;
            Projectile.friendly = false;
            Projectile.alpha = 255;
            Projectile.timeLeft = 2;
            if (Projectile.localAI[1] >= 36f)
                Projectile.Kill();
            return;
        }

        float age = Projectile.localAI[0]++;
        if (Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height))
        {
            iHateAI_TriggerFakeKill();
            return;
        }

        if (age < 30f)
            Projectile.velocity *= 0.98f;
        else {
            NPC mubiao = FranVfx.iHateAI_ClosestTarget(Projectile.Center, 900f);
            if (mubiao != null)
            {
                float targetSpeed = age < 130f ? 30f : 50f;
                Vector2 desiredVelocity = (mubiao.Center - Projectile.Center).SafeNormalize(Projectile.velocity) * targetSpeed;
                Projectile.velocity = (Projectile.velocity * 49f + desiredVelocity) / 50f;
            }
            else
                Projectile.velocity *= 0.98f;
        }

        float fang = Math.Sign(Projectile.velocity.X);
        if (fang == 0f)
            fang = 1f;
        Projectile.rotation += (Projectile.velocity.X + MathF.Abs(Projectile.velocity.Y) * fang) * 0.01f;

        if (!Main.dedServ)
        {
            ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out _, out Color body, out Color edge);
            if (age < 30f)
                FranParticleEffects.iHateAI_StarlightOrbit(Projectile.Center, Color.Lerp(body, edge, 0.5f), age);
            else
                FranParticleEffects.iHateAI_StarlightWake(Projectile.Center, Projectile.velocity, edge);
        }

        if (!Main.dedServ && age > 30f && Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(Projectile.Center - Projectile.velocity * 0.5f,
                Element == 1 ? DustID.GoldFlame : DustID.BlueTorch, -Projectile.velocity * Main.rand.NextFloat(0.08f, 0.18f),
                60, default, Main.rand.NextFloat(0.78f, 1.08f));
            dust.noGravity = true;
        }
        ShiFuWaveVisuals.iHateAI_Light(Projectile.Center, Element, age < 30f ? 0.82f : 1.05f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float banjing = 18f + Projectile.scale * 8f;
        Vector2 closest = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(),
            new Vector2(targetHitbox.Right, targetHitbox.Bottom));
        return Vector2.DistanceSquared(Projectile.Center, closest) <= banjing * banjing;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float age = Projectile.localAI[0];
        float fakeOpacity = FakeKilling ? 1f - FranMotion.iHateAI_Clamp01(Projectile.localAI[1] / 36f) : 1f;
        ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out Color deep, out Color body, out Color edge);
        Color deepAdditive = deep;
        Color bodyAdditive = body;
        Color edgeAdditive = edge;

        FranVfx.iHateAI_BeginAdditive();
        Vector2 shang = Projectile.Center;
        for (int i = 0; i < Projectile.oldPos.Length; i++) {
            if (Projectile.oldPos[i] == Vector2.Zero)
                break;
            float jin = 1f - i / (float)Projectile.oldPos.Length;
            Vector2 dian = Projectile.oldPos[i] + Projectile.Size * 0.5f;
            FranVfx.iHateAI_DrawStretched("Red_Trail4", dian, shang,
                deepAdditive * (jin * jin * 0.30f * fakeOpacity), 84f * jin);
            FranVfx.iHateAI_DrawStretched("Red_Trail4", dian, shang,
                edgeAdditive * (jin * jin * 0.34f * fakeOpacity), 42f * jin);
            if (i % 4 == 0)
                FranVfx.iHateAI_DrawShared("Red_WhiteFlare", dian, bodyAdditive * (jin * 0.16f * fakeOpacity),
                    Projectile.oldRot[i], 0.26f + jin * 0.18f);
            shang = dian;
        }

        if (!FakeKilling)
        {
            if (age < 30f)
            {
                float auraOpacity = 1f - age / 30f;
                float auraScale = MathHelper.Lerp(0.42f, 0.62f, FranMotion.iHateAI_Smooth(age / 30f));
                FranVfx.iHateAI_DrawShared("Red_HolyGlow2", Projectile.Center, Color.White * (0.18f * auraOpacity),
                    Projectile.rotation + age * 0.06f, auraScale);
                FranVfx.iHateAI_DrawShared("Red_HolyGlow2", Projectile.Center, Color.White * (0.13f * auraOpacity),
                    -Projectile.rotation - age * 0.04f, auraScale * 0.86f);
            }

            float boing = 0.92f + MathF.Sin(Main.GlobalTimeWrappedHourly * 12f + Projectile.identity) * 0.08f;
            FranVfx.iHateAI_DrawShared("Red_WhiteFlare", Projectile.Center, bodyAdditive * 0.82f,
                Projectile.rotation, 0.64f * boing);
            FranVfx.iHateAI_DrawShared("FranVfx_StarOfJudgement", Projectile.Center, bodyAdditive * 0.86f,
                Projectile.rotation, 0.62f * boing);
            FranVfx.iHateAI_DrawShared("FranVfx_StarOfJudgement", Projectile.Center, Color.White,
                Projectile.rotation, 0.48f * boing);
        }
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    private void iHateAI_TriggerFakeKill()
    {
        if (FakeKilling)
            return;
        Projectile.ai[1] = 1f;
        Projectile.localAI[1] = 0f;
        Projectile.friendly = false;
        Projectile.velocity = Vector2.Zero;
        Projectile.netUpdate = true;
        if (!Main.dedServ)
        {
            ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out _, out Color body, out Color edge);
            FranParticleEffects.iHateAI_Implosion(Projectile.Center, Color.Lerp(body, edge, 0.55f), 1.05f);
            for (int i = 0; i < 8; i++) {
                Dust dust = Dust.NewDustPerfect(Projectile.Center,
                    Element == 1 ? DustID.GoldFlame : DustID.BlueTorch,
                    Main.rand.NextVector2Circular(4.5f, 4.5f), 40, default, Main.rand.NextFloat(0.95f, 1.28f));
                dust.noGravity = true;
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        ShiFuWaveVisuals.iHateAI_Hit(Projectile, target, Element, 0.48f, 8, 5.2f);
        iHateAI_TriggerFakeKill();
    }
}

// 终结波先减速压缩，再蓄势突进并在末端坍缩。
public sealed class ShiFuCompressionWave : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    private int Stage => (int)Projectile.ai[0];
    private int Element => (int)Projectile.ai[2];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 14;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 440;
    }

    public override void SetDefaults()
    {
        Projectile.width = 76;
        Projectile.height = 76;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 5;
        Projectile.timeLeft = 70;
        Projectile.tileCollide = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 17;
    }

    public override bool? CanDamage() => Projectile.localAI[0] >= 4f && Projectile.timeLeft > 8 ? null : false;

    public override void AI()
    {
        float age = Projectile.localAI[0]++;
        Projectile.localAI[1] += 0.10f + FranMotion.iHateAI_Clamp01(age / 28f) * 0.16f;
        if (age < 9f)
            Projectile.velocity *= 0.94f;
        else if (age < 29f)
            Projectile.velocity *= 1.035f;
        else if (Projectile.timeLeft < 17)
            Projectile.velocity *= 0.92f;
        else
            Projectile.velocity *= 0.992f;

        float spd = Projectile.velocity.Length();
        if (Stage >= 4 && age > 18f)
        {
            NPC mubiao = FranVfx.iHateAI_ClosestTarget(Projectile.Center, 520f);
            if (mubiao != null)
            {
                float jiao = Projectile.velocity.ToRotation().AngleTowards((mubiao.Center - Projectile.Center).ToRotation(), 0.018f);
                Projectile.velocity = jiao.ToRotationVector2() * spd;
            }
        }
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ && age > 3f && Projectile.timeLeft > 8)
        {
            ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out _, out Color body, out Color edge);
            FranParticleEffects.iHateAI_Compression(Projectile.Center, Projectile.velocity,
                Color.Lerp(body, edge, age > 22f ? 0.58f : 0.22f), age, age >= 22f);
        }

        if (!Main.dedServ && age > 4f && Projectile.timeLeft > 12 && Main.rand.NextBool(2))
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 jing = angle.ToRotationVector2();
            Dust dust = Dust.NewDustPerfect(Projectile.Center + jing * Main.rand.NextFloat(30f, 54f),
                Element == 1 ? DustID.Torch : DustID.BlueTorch, -jing * Main.rand.NextFloat(1.2f, 3f),
                70, default, Main.rand.NextFloat(0.88f, 1.24f));
            dust.noGravity = true;
        }
        ShiFuWaveVisuals.iHateAI_Light(Projectile.Center, Element, 1.05f);
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float banjing = Stage >= 5 ? 65f : 58f;
        Vector2 zhou = Projectile.localAI[1].ToRotationVector2();
        float peng = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
                Projectile.Center - zhou * banjing, Projectile.Center + zhou * banjing, 23f, ref peng))
            return true;
        zhou = zhou.RotatedBy(MathHelper.PiOver2);
        peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - zhou * banjing, Projectile.Center + zhou * banjing, 23f, ref peng);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float age = 70f - Projectile.timeLeft;
        float tou = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 7f)) *
            (1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 53f, 70f)));
        float windup = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 4f, 22f));
        float fang = FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 22f, 34f));
        float banjing = MathHelper.Lerp(43f, Stage >= 5 ? 68f : 61f, windup) + fang * 7f;
        float spin = Projectile.localAI[1];
        ShiFuWaveVisuals.iHateAI_GetPalette(Stage, Element, out Color deep, out Color body, out Color edge);

        Color deepAdditive = deep;
        Color bodyAdditive = body;
        Color edgeAdditive = edge;
        float circularScale = banjing * 2f / FranVfx.iHateAI_Shared("FranVfx_CircularSmearSmokey").Width;
        float trientScale = banjing * 1.72f / FranVfx.iHateAI_Shared("FranVfx_TrientCircularSmear").Width;
        float slashScale = banjing * 2.15f / FranVfx.iHateAI_Shared("FranVfx_SlashSmear").Width;

        FranVfx.iHateAI_BeginAdditive();
        for (int i = 10; i >= 4; i -= 3) {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;
            float jin = 1f - i / 14f;
            FranVfx.iHateAI_DrawShared("FranVfx_CircularSmearSmokey", Projectile.oldPos[i] + Projectile.Size * 0.5f,
                deepAdditive * (tou * jin * 0.16f), spin - i * 0.14f,
                circularScale * jin);
        }

        FranVfx.iHateAI_DrawShared("FranVfx_CircularSmearSmokey", Projectile.Center,
            deepAdditive * (0.46f * tou), -spin * 0.72f,
            new Vector2(circularScale * 1.15f, circularScale * 0.94f));
        FranVfx.iHateAI_DrawShared("FranVfx_CircularSmearSmokey",
            Projectile.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 6f,
            bodyAdditive * (0.42f * tou), spin * 0.48f,
            new Vector2(circularScale * 0.92f, circularScale * 1.16f));

        for (int i = 0; i < 3; i++) {
            float jiao = spin + i * MathHelper.TwoPi / 3f + MathF.Sin(age * 0.21f + i) * 0.13f;
            Vector2 jing = jiao.ToRotationVector2();
            Vector2 bladeCenter = Projectile.Center + jing * banjing * (0.12f + i * 0.07f);
            Color arcColor = Color.Lerp(body, edge, i * 0.24f);
            FranVfx.iHateAI_DrawShared("FranVfx_TrientCircularSmear", bladeCenter,
                arcColor * ((0.58f - i * 0.07f) * tou), jiao + MathHelper.PiOver2,
                trientScale * (1f - i * 0.08f));
            FranVfx.iHateAI_DrawShared("FranVfx_SlashSmear", bladeCenter + jing * 8f,
                edgeAdditive * ((0.28f - i * 0.035f) * tou), jiao,
                new Vector2(slashScale * (0.90f - i * 0.08f), slashScale * (0.72f + i * 0.05f)));
        }

        float jawScale = banjing * 2.15f / FranVfx.iHateAI_Shared("FranVfx_VerticalSmearLarge").Width;
        FranVfx.iHateAI_DrawShared("FranVfx_VerticalSmearLarge", Projectile.Center, bodyAdditive * (0.22f * tou),
            Projectile.rotation + MathHelper.PiOver2 - spin * 0.11f,
            new Vector2(jawScale * (0.82f + fang * 0.24f), jawScale * 0.62f));
        FranVfx.iHateAI_DrawShared("FranVfx_VerticalSmearLarge", Projectile.Center, edgeAdditive * (0.16f * tou),
            Projectile.rotation - MathHelper.PiOver2 + spin * 0.08f,
            new Vector2(jawScale * 0.72f, jawScale * (0.54f + fang * 0.18f)));

        for (int i = 0; i < 5; i++) {
            float sparkAge = (age - 22f - i * 2.4f);
            if (sparkAge < 0f || sparkAge > 16f)
                continue;
            float completion = sparkAge / 16f;
            float angle = Projectile.rotation + i * MathHelper.TwoPi / 5f + spin * 0.18f;
            Vector2 sparkPosition = Projectile.Center + angle.ToRotationVector2() *
                MathHelper.Lerp(banjing * 0.18f, banjing * 1.15f, FranMotion.iHateAI_Smooth(completion));
            FranVfx.iHateAI_DrawShared("FranVfx_HalfStar", sparkPosition,
                edgeAdditive * ((1f - completion) * 0.74f * tou), angle,
                new Vector2(0.44f, 1.18f) * (1f - completion * 0.46f));
        }
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Projectile.velocity *= 0.78f;
        ShiFuWaveVisuals.iHateAI_Hit(Projectile, target, Element, 0.74f, 12, 6.3f);
    }

    public override void OnKill(int timeLeft) => ShiFuWaveVisuals.iHateAI_Death(Projectile, Element, 0.72f, 16, 5.8f);
}
