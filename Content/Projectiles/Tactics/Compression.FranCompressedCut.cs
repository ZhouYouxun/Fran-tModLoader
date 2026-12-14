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


public sealed class FranCompressedCut : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 10; Projectile.height = 10; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 18;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft is <= 13 and >= 9 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float peng = 0f;
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.Center - fang * 26f, Projectile.Center + fang * (310f + Projectile.ai[0] * 46f),
            11f + Projectile.ai[0] * 2f, ref peng);
    }
    public override void AI()
    {
        if (Projectile.timeLeft == 13)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.78f, Pitch = -0.18f }, Projectile.Center);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 5f + Projectile.ai[0]);
        }
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float age = 18f - Projectile.timeLeft;
        float warning = 1f - FranMotion.iHateAI_Smooth(FranMotion.iHateAI_Segment(age, 0f, 5f));
        float fang = FranMotion.iHateAI_Pulse(age, 4f, 6f, 9f, 16f);
        Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 qi = Projectile.Center - direction * 26f;
        Vector2 end = Projectile.Center + direction * (310f + Projectile.ai[0] * 46f);
        Vector2 midpoint = (qi + end) * 0.5f;
        float chang = Vector2.Distance(qi, end);
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", qi, end,
            new Color(210, 250, 255) * (0.14f * warning + 0.76f * fang), 2f + fang * 12f);
        if (fang > 0f)
        {
            FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", midpoint,
                new Color(155, 225, 255) * (fang * 0.62f), direction.ToRotation(),
                new Vector2(chang, 52f + Projectile.ai[0] * 5f));
            FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", end, Color.White * (fang * 0.82f),
                direction.ToRotation(), new Vector2(82f, 44f));
        }
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
}
