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


public enum FranBurstStyle : byte
{
    Slash,
    Telekinetic,
    SkillTaker,
    Barrier,
    SwordArray,
    Flame,
    AirDraw,
    Lightning,
    ShipCutter,
    ThorsHammer,
    DashImpact,
    Potential
}

public sealed class FranBurst : ModProjectile
{
    private FranBurstStyle Style => (FranBurstStyle)(int)Projectile.ai[0];
    private float VisualScale => Math.Max(0.2f, Projectile.ai[1]);
    private float VisualRotation => Projectile.ai[2];

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public static int iHateAI_Spawn(IEntitySource source, Vector2 center, int owner, FranBurstStyle style, float scale,
        int damage = 0, float knockback = 0f, float? rotation = null)
    {
        return Projectile.NewProjectile(source, center, Vector2.Zero, ModContent.ProjectileType<FranBurst>(),
            damage, knockback, owner, (float)style, scale, rotation ?? Main.rand.NextFloat(MathHelper.TwoPi));
    }

    public static int iHateAI_SpawnForOwner(IEntitySource source, Vector2 center, int owner, FranBurstStyle style, float scale,
        int damage = 0, float knockback = 0f, float? rotation = null)
    {
        if (Main.netMode == NetmodeID.Server || Main.myPlayer != owner)
            return -1;
        return iHateAI_Spawn(source, center, owner, style, scale, damage, knockback, rotation);
    }

    public override void SetDefaults()
    {
        Projectile.width = 86;
        Projectile.height = 86;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 20;
        Projectile.tileCollide = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage()
    {
        float jindu = 1f - Projectile.timeLeft / 20f;
        return Projectile.damage > 0 && jindu is >= 0.08f and <= 0.58f ? null : false;
    }

    public override void AI()
    {
        Vector2 xin = Projectile.Center;
        float jindu = 1f - Projectile.timeLeft / 20f;
        float eased = 1f - MathF.Pow(1f - jindu, 3f);
        float banjing = MathHelper.Lerp(14f, 72f * VisualScale, eased);
        int daxiao = Math.Max(24, (int)(banjing * 2f));
        Projectile.width = daxiao;
        Projectile.height = daxiao;
        Projectile.Center = xin;

        if (Projectile.localAI[0]++ != 0f)
            return;

        Color se = iHateAI_StyleColor(Style);
        if (Main.netMode != NetmodeID.Server)
        {
            FranParticleEffects.iHateAI_Burst(Projectile.Center, se, VisualScale, Style, VisualRotation);
            if (Style is FranBurstStyle.ThorsHammer or FranBurstStyle.ShipCutter or FranBurstStyle.DashImpact)
                SoundEngine.PlaySound(SoundID.Item14 with { Volume = 0.48f, Pitch = Style == FranBurstStyle.ThorsHammer ? -0.35f : 0.08f }, Projectile.Center);
            else if (Style == FranBurstStyle.Barrier)
                SoundEngine.PlaySound(SoundID.Item27 with { Volume = 0.58f, Pitch = 0.32f }, Projectile.Center);

            float shake = Style switch
            {
                FranBurstStyle.ThorsHammer => 13f,
                FranBurstStyle.ShipCutter => 9f,
                FranBurstStyle.DashImpact => 5f,
                FranBurstStyle.AirDraw => 4f,
                FranBurstStyle.Flame or FranBurstStyle.Slash => 3.2f,
                FranBurstStyle.Barrier or FranBurstStyle.Lightning => 2.5f,
                FranBurstStyle.Potential => 0.8f,
                _ => 1.5f
            };
            Main.LocalPlayer.GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, shake);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float jindu = 1f - Projectile.timeLeft / 20f;
        float tou = MathF.Sin(jindu * MathHelper.Pi);
        float eased = 1f - MathF.Pow(1f - jindu, 3f);
        float banjing = MathHelper.Lerp(14f, 72f * VisualScale, eased);
        Color se = iHateAI_StyleColor(Style);

        if (Style == FranBurstStyle.Barrier)
            FranVfx.iHateAI_DrawShared("FranVfx_CircularSmearSmokey", Projectile.Center,
                new Color(10, 5, 22, 190) * tou, VisualRotation + jindu,
                0.24f * VisualScale * (0.72f + eased * 0.42f));

        FranVfx.iHateAI_BeginAdditive();
        switch (Style)
        {
            case FranBurstStyle.Slash:
                FranVfx.iHateAI_DrawShared("SlashWide", Projectile.Center, se * (0.58f * tou),
                    VisualRotation, 0.28f * VisualScale * (0.75f + eased * 0.35f));
                break;
            case FranBurstStyle.Telekinetic:
                FranVfx.iHateAI_DrawRing(Projectile.Center, se, banjing, 0.58f * tou, VisualRotation, "FranVfx_BloomRing");
                FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center, se * (0.68f * tou),
                    VisualRotation, new Vector2(banjing * 2.15f, banjing * 1.18f));
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
                    Color.White * (0.76f * tou), VisualRotation, new Vector2(banjing * 1.22f, banjing * 0.68f));
                break;
            case FranBurstStyle.SkillTaker:
                float novaPulse = 0.90f + MathF.Sin(jindu * MathHelper.Pi * 3f) * 0.10f;
                FranVfx.iHateAI_DrawShared("CL_BloomCircle", Projectile.Center,
                    new Color(82, 12, 128, 0) * (0.34f * tou),
                    -VisualRotation - jindu * 0.8f, banjing * 2.15f / 200f);
                FranVfx.iHateAI_DrawShared("CL_BloomCircle", Projectile.Center,
                    new Color(205, 100, 255, 0) * (0.64f * tou),
                    VisualRotation + jindu, banjing * 1.56f / 200f * novaPulse);
                FranVfx.iHateAI_DrawShared("CL_BloomCircle", Projectile.Center,
                    new Color(244, 214, 255, 0) * (0.78f * tou),
                    -VisualRotation, banjing * 0.72f / 200f);
                FranVfx.iHateAI_DrawRing(Projectile.Center, new Color(225, 160, 255), banjing * 1.12f,
                    0.56f * tou, VisualRotation + jindu * 1.4f, "FranVfx_BloomRing");
                break;
            case FranBurstStyle.Barrier:
                FranVfx.iHateAI_DrawRing(Projectile.Center, se, banjing, 0.46f * tou,
                    VisualRotation, "FranVfx_HighResHollowCircle");
                FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", Projectile.Center,
                    new Color(105, 75, 255) * (0.42f * tou), VisualRotation,
                    0.52f * VisualScale * (0.72f + eased * 0.36f));
                FranVfx.iHateAI_DrawShared("Crack", Projectile.Center, se * (0.34f * tou),
                    VisualRotation, 0.18f * VisualScale * (0.8f + eased * 0.4f));
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
                    Color.White * (0.68f * tou), VisualRotation,
                    new Vector2(banjing * 1.72f, banjing * 1.18f));
                break;
            case FranBurstStyle.SwordArray:
                for (int i = 0; i < 4; i++) {
                    float jiao = VisualRotation + i * MathHelper.PiOver2;
                    Vector2 dian = Projectile.Center + jiao.ToRotationVector2() * banjing * 0.46f;
                    FranVfx.iHateAI_DrawShared("FranVfx_ForwardSmear", dian,
                        new Color(145, 255, 120) * (0.42f * tou), jiao - MathHelper.PiOver2,
                        new Vector2(0.10f, 0.035f) * VisualScale);
                }
                FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", Projectile.Center, Color.White * (0.68f * tou),
                    -VisualRotation, new Vector2(0.09f, 0.025f) * VisualScale);
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
                    new Color(210, 255, 195) * (0.72f * tou), VisualRotation,
                    new Vector2(banjing * 1.42f, banjing * 0.78f));
                break;
            case FranBurstStyle.Flame:
                FranVfx.iHateAI_DrawShared("FranVfx_CircularSmear", Projectile.Center,
                    new Color(95, 255, 80) * (0.38f * tou), VisualRotation + jindu * 1.4f,
                    0.42f * VisualScale * (0.82f + eased * 0.4f));
                FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", Projectile.Center,
                    se * (0.48f * tou), -VisualRotation - jindu * 1.8f,
                    0.48f * VisualScale * (0.72f + eased * 0.38f));
                FranVfx.iHateAI_DrawRing(Projectile.Center, new Color(185, 255, 95), banjing * 0.76f, 0.42f * tou,
                    -VisualRotation, "FranVfx_BloomRing");
                break;
            case FranBurstStyle.AirDraw:
                FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center, se * (0.74f * tou),
                    VisualRotation, new Vector2(banjing * 2.35f, banjing * 1.22f));
                FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", Projectile.Center, Color.White * (0.50f * tou),
                    VisualRotation, new Vector2(banjing * 2.05f, banjing * 0.62f));
                break;
            case FranBurstStyle.Lightning:
                FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center, se * (0.68f * tou),
                    VisualRotation, new Vector2(banjing * 1.86f, banjing * 1.34f));
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
                    Color.White * (0.84f * tou), VisualRotation, new Vector2(banjing * 1.54f, banjing * 0.86f));
                FranVfx.iHateAI_DrawRing(Projectile.Center, se, banjing, 0.42f * tou,
                    VisualRotation, "FranVfx_BloomRing");
                for (int i = 0; i < 6; i++)
                    FranVfx.iHateAI_DrawTexturedSpark(Projectile.Center,
                        (VisualRotation + i * MathHelper.TwoPi / 6f).ToRotationVector2(), se,
                        banjing * 1.05f, 3.5f * VisualScale, tou * 0.72f);
                break;
            case FranBurstStyle.ShipCutter:
                for (int i = 0; i < 3; i++)
                    FranVfx.iHateAI_DrawShared("FranVfx_SemiCircularSmearSwipe", Projectile.Center,
                        se * ((0.58f - i * 0.12f) * tou), VisualRotation - i * 0.12f,
                        (0.82f - i * 0.10f) * VisualScale * (0.72f + eased * 0.42f));
                FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", Projectile.Center, Color.White * (0.56f * tou),
                    -VisualRotation, new Vector2(0.16f, 0.035f) * VisualScale);
                break;
            case FranBurstStyle.ThorsHammer:
                float hammerFlash = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(jindu, 0f, 0.24f));
                float hammerAfterglow = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(jindu, 0.14f, 0.88f));
                float hammerExpansion = FranMotion.iHateAI_EaseOutCubic(FranMotion.iHateAI_Segment(jindu, 0f, 0.58f));
                float hammerRadius = MathHelper.Lerp(28f, 112f * VisualScale, hammerExpansion);
                FranVfx.iHateAI_DrawShared("CL_BloomCircle", Projectile.Center,
                    new Color(52, 82, 255, 0) * (0.38f * hammerAfterglow), VisualRotation,
                    hammerRadius * 2.7f / 200f);
                FranVfx.iHateAI_DrawShared("CL_BloomCircle", Projectile.Center,
                    new Color(188, 238, 255, 0) * (0.62f * hammerAfterglow), -VisualRotation,
                    hammerRadius * 1.65f / 200f);
                FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center,
                    se * (0.84f * hammerAfterglow + 0.44f * hammerFlash),
                    VisualRotation, new Vector2(hammerRadius * 2.54f, hammerRadius * 1.62f));
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center,
                    Color.White * (0.94f * hammerFlash + 0.46f * hammerAfterglow), VisualRotation,
                    new Vector2(hammerRadius * 1.94f, hammerRadius * 1.08f));
                FranVfx.iHateAI_DrawShared("Crack", Projectile.Center, se * (0.42f * hammerAfterglow),
                    -VisualRotation, 0.34f * VisualScale * (0.72f + hammerExpansion * 0.46f));
                FranVfx.iHateAI_DrawRing(Projectile.Center, se, hammerRadius, 0.64f * hammerAfterglow,
                    VisualRotation, "FranVfx_HighResHollowCircle");
                FranVfx.iHateAI_DrawRing(Projectile.Center, Color.White, hammerRadius * 0.62f,
                    0.46f * hammerAfterglow, -VisualRotation, "FranVfx_BloomRing");
                for (int i = 0; i < 12; i++) {
                    float angle = VisualRotation + MathHelper.TwoPi * i / 12f;
                    Vector2 fang = angle.ToRotationVector2();
                    FranVfx.iHateAI_DrawTexturedSpark(Projectile.Center + fang * hammerRadius * 0.18f,
                        fang, i % 3 == 0 ? Color.White : se,
                        hammerRadius * (i % 2 == 0 ? 1.16f : 0.82f),
                        4.6f * VisualScale, hammerAfterglow * 0.68f);
                }
                FranVfx.iHateAI_DrawShared("FranVfx_ShineFlare", Projectile.Center,
                    Color.White * (0.96f * hammerFlash + 0.52f * hammerAfterglow),
                    VisualRotation, new Vector2(0.38f, 0.078f) * VisualScale);
                break;
            case FranBurstStyle.DashImpact:
                FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center,
                    new Color(135, 75, 190) * (0.72f * tou), VisualRotation,
                    new Vector2(banjing * 2.34f, banjing * 1.12f));
                FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", Projectile.Center,
                    new Color(205, 165, 255) * (0.46f * tou), VisualRotation,
                    new Vector2(banjing * 2.05f, banjing * 0.58f));
                FranVfx.iHateAI_DrawRing(Projectile.Center, new Color(105, 55, 155), banjing,
                    0.46f * tou, -VisualRotation, "FranVfx_BloomRing");
                FranVfx.iHateAI_DrawShared("Star", Projectile.Center, new Color(205, 165, 255) * (0.34f * tou),
                    -VisualRotation, 0.13f * VisualScale);
                break;
            case FranBurstStyle.Potential:
                FranVfx.iHateAI_DrawRing(Projectile.Center, se, banjing, 0.54f * tou,
                    VisualRotation + jindu, "MagicCircle");
                FranVfx.iHateAI_DrawRing(Projectile.Center, Color.White, banjing * 0.62f, 0.32f * tou,
                    -VisualRotation - jindu * 1.4f, "RingStreak");
                break;
        }
        if (Style != FranBurstStyle.SkillTaker)
            FranVfx.iHateAI_DrawBloom(Projectile.Center, se, banjing * 0.72f, 0.28f * tou,
                Style is FranBurstStyle.ThorsHammer or FranBurstStyle.ShipCutter);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    private static Color iHateAI_StyleColor(FranBurstStyle style) => style switch
    {
        FranBurstStyle.SkillTaker => new Color(205, 100, 255),
        FranBurstStyle.Barrier => new Color(90, 185, 255),
        FranBurstStyle.Flame => new Color(255, 105, 55),
        FranBurstStyle.AirDraw => new Color(205, 245, 255),
        FranBurstStyle.Lightning => new Color(160, 115, 255),
        FranBurstStyle.ShipCutter => new Color(255, 215, 155),
        FranBurstStyle.ThorsHammer => new Color(105, 150, 255),
        FranBurstStyle.DashImpact => new Color(72, 34, 108),
        FranBurstStyle.Potential => new Color(145, 225, 255),
        _ => new Color(155, 225, 255)
    };
}
