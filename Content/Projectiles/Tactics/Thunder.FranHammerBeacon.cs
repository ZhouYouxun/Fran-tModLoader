using System;
using FranMod.Content.Companions;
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


public sealed class FranHammerBeacon : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 80; Projectile.height = 80; Projectile.timeLeft = 300;
        Projectile.tileCollide = false; Projectile.penetrate = -1; Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Projectile.rotation += 0.025f + Projectile.ai[0] * 0.008f;
        Lighting.AddLight(Projectile.Center, 0.08f, 0.14f, 0.42f);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float dan = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
        float boing = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5f + Projectile.identity);
        FranVfx.iHateAI_DrawOriginalPixels("FranResonanceOrb", Projectile.Center,
            new Color(105, 145, 225) * (0.54f * dan), Projectile.rotation * 0.7f,
            Vector2.One * (82f + boing * 12f));
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranResonanceOrb", Projectile.Center,
            new Color(115, 155, 255) * (0.30f * dan), -Projectile.rotation,
            Vector2.One * (96f + boing * 16f));
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", Projectile.Center, Color.White * (0.38f * dan),
            -Projectile.rotation, new Vector2(62f, 36f));
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    public static void iHateAI_Place(Player owner, Terraria.DataStructures.IEntitySource source, Vector2 position, int stage)
    {
        int lei = ModContent.ProjectileType<FranHammerBeacon>();
        int shu = 0;
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (FranCompanionContext.iHateAI_Owns(owner, projectile) && projectile.type == lei)
                shu++;
        if (shu >= 3)
            return;
        Projectile.NewProjectile(source, position, Vector2.Zero, lei, 0, 0f, owner.whoAmI, stage);
    }

    public static int iHateAI_ActivateAll(Player owner, int damage)
    {
        int shu = 0;
        int lei = ModContent.ProjectileType<FranHammerBeacon>();
        foreach (Projectile beacon in Main.ActiveProjectiles) {
            if (!FranCompanionContext.iHateAI_Owns(owner, beacon) || beacon.type != lei)
                continue;
            Projectile.NewProjectile(beacon.GetSource_FromThis(), beacon.Center, Vector2.Zero,
                ModContent.ProjectileType<ThorsHammerBolt>(), Math.Max(1, (int)(damage * 0.92f)),
                6f, owner.whoAmI);
            beacon.Kill();
            shu++;
        }
        return shu;
    }
}
