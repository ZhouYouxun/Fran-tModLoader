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
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FranSkillSealDetonation : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 116; Projectile.height = 116; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 18;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool? CanDamage() => Projectile.timeLeft is <= 16 and >= 11 ? null : false;
    public override void AI()
    {
        if (Projectile.localAI[0]++ == 0f)
        {
            SoundEngine.PlaySound(SoundID.Item103 with { Volume = 0.52f, Pitch = 0.24f }, Projectile.Center);
            FranParticleEffects.iHateAI_Implosion(Projectile.Center, new Color(210, 95, 255), 0.62f + Projectile.ai[0] * 0.09f);
            float sealScale = 0.68f + Projectile.ai[0] * 0.10f;
            FranParticleEffects.iHateAI_BlackLight(Projectile.Center, new Color(195, 72, 255), sealScale, 21);
            FranParticleEffects.iHateAI_MysticGlyphs(Projectile.Center, new Color(220, 120, 255),
                3 + (int)Projectile.ai[0], 42f + Projectile.ai[0] * 5f, sealScale);
            FranSpectatorVfx.iHateAI_SpawnImpactPetals(Projectile.GetSource_FromThis(), Projectile.Center,
                Projectile.ai[2].ToRotationVector2(), Projectile.owner, FranSpectatorPalette.Purple,
                3 + (int)Projectile.ai[0], 0.82f + Projectile.ai[0] * 0.08f);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center,
                1.8f + Projectile.ai[0] * 0.22f);
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float jindu = 1f - Projectile.timeLeft / 18f;
        float tou = MathF.Sin(jindu * MathHelper.Pi);
        float banjing = MathHelper.Lerp(14f, 74f + Projectile.ai[0] * 8f, FranMotion.iHateAI_EaseOutCubic(jindu));
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranResonanceOrb", Projectile.Center,
            new Color(185, 70, 255) * (tou * 0.62f), jindu * 1.8f,
            Vector2.One * banjing * 1.72f);
        FranVfx.iHateAI_DrawOriginalPixels("FranImpactBurst", Projectile.Center,
            new Color(220, 125, 255) * (tou * 0.72f), Projectile.ai[2],
            new Vector2(banjing * 2.2f, banjing * 1.34f));
        for (int i = 0; i < 3 + (int)Projectile.ai[0]; i++) {
            float jiao = i * MathHelper.Pi / Math.Max(1, 2 + Projectile.ai[0]) + Projectile.rotation;
            Vector2 zhou = jiao.ToRotationVector2();
            FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", Projectile.Center - zhou * banjing * 0.72f,
                Projectile.Center + zhou * banjing * 0.72f, Color.White * (tou * 0.62f), 4f);
        }
        FranVfx.iHateAI_DrawBloom(Projectile.Center, new Color(220, 120, 255), 42f, tou * 0.5f);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
}
