using System;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class FranReplaySlash : ModProjectile
{
    public override string Texture => FranShiFuVisuals.MiniBladePath;
    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 10;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }
    public override void SetDefaults()
    {
        Projectile.width = 48; Projectile.height = 48; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = 2; Projectile.timeLeft = 42;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = 14;
    }
    private float Age => 42f - Projectile.timeLeft;
    public override bool? CanDamage() => Age >= Projectile.ai[0] ? null : false;
    public override void AI()
    {
        if (Age < Projectile.ai[0])
        {
            Projectile.velocity *= 0.72f;
            Projectile.Opacity = .9f;
        }
        else {
            if (Age == Projectile.ai[0])
            {
                Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * (17f + Projectile.ai[1]);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Volume = .34f, Pitch = .18f + Projectile.ai[1] * .08f }, Projectile.Center);
            }
            Projectile.velocity *= 1.008f;
            Projectile.Opacity = MathHelper.Clamp(Projectile.timeLeft / 10f, 0f, .9f);
        }
        Projectile.rotation = Projectile.velocity.ToRotation();
    }
    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D dao = TextureAssets.Projectile[Type].Value;
        // Хвост сзади, ага. Белый ромб на кончике нам больше не нужен.
        for (int i = 5; i >= 1; i -= 2) {
            if (Projectile.oldPos[i] == Vector2.Zero || Age <= i) continue;
            FranStarVfx.iHateAI_MiniBlade(dao, Projectile.oldPos[i] + Projectile.Size * .5f,
                Projectile.oldRot[i], Projectile.Opacity * (.21f - i*.035f));
        }
        FranStarVfx.iHateAI_MiniBlade(dao, Projectile.Center, Projectile.velocity.ToRotation(), Projectile.Opacity);
        return false;
    }
}
