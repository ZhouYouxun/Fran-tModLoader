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


public sealed class FranCompressionNode : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 50; Projectile.height = 50; Projectile.timeLeft = 180;
        Projectile.tileCollide = false; Projectile.penetrate = -1; Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Projectile.rotation += 0.035f + Projectile.ai[0] * 0.008f;
        Lighting.AddLight(Projectile.Center, 0.10f, 0.31f, 0.42f);
        if (!Main.dedServ && Projectile.timeLeft % 7 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranResonanceNoteParticle(Projectile.Center,
                new Color(210, 250, 255), 28f + Projectile.ai[0] * 5f, 18, Projectile.rotation));
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float dan = MathHelper.Clamp(Projectile.timeLeft / 18f, 0f, 1f);
        float boing = 0.5f + MathF.Sin(Main.GlobalTimeWrappedHourly * 7f + Projectile.identity) * 0.5f;
        FranVfx.iHateAI_DrawOriginalPixels("FranResonanceOrb", Projectile.Center,
            new Color(155, 225, 245) * (0.64f * dan), Projectile.rotation * 0.55f,
            Vector2.One * (58f + boing * 10f));
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranResonanceOrb", Projectile.Center,
            new Color(210, 250, 255) * (0.42f * dan), -Projectile.rotation * 1.2f,
            Vector2.One * (70f + boing * 12f));
        Vector2 zhou = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        FranVfx.iHateAI_DrawTexturedSpark(Projectile.Center, zhou, Color.White, 48f, 3.2f, 0.68f * dan);
        FranVfx.iHateAI_EndAdditive();
        return false;
    }

    public static void iHateAI_Place(Player owner, Terraria.DataStructures.IEntitySource source, Vector2 position,
        Vector2 direction, int stage)
    {
        int lei = ModContent.ProjectileType<FranCompressionNode>();
        Projectile oldest = null;
        int shu = 0;
        foreach (Projectile projectile in Main.ActiveProjectiles) {
            if (projectile.owner != owner.whoAmI || projectile.type != lei)
                continue;
            shu++;
            if (oldest is null || projectile.timeLeft < oldest.timeLeft)
                oldest = projectile;
        }
        if (shu >= 3)
            oldest?.Kill();
        Projectile.NewProjectile(source, position, direction.SafeNormalize(Vector2.UnitX * owner.direction),
            lei, 0, 0f, owner.whoAmI, stage);
        SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.25f, Pitch = 0.45f + stage * 0.08f }, position);
    }

    public static int iHateAI_DetonateAll(Player owner, int damage, int pressure)
    {
        int shu = 0;
        int lei = ModContent.ProjectileType<FranCompressionNode>();
        foreach (Projectile node in Main.ActiveProjectiles) {
            if (node.owner != owner.whoAmI || node.type != lei)
                continue;
            Vector2 fang = node.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.NewProjectile(node.GetSource_FromThis(), node.Center - fang * 42f, fang,
                ModContent.ProjectileType<FranCompressedCut>(),
                Math.Max(1, (int)(damage * (0.38f + pressure * 0.12f))), 4f,
                owner.whoAmI, pressure);
            FranParticleEffects.iHateAI_Compression(node.Center, fang, new Color(210, 250, 255), 0.82f, true);
            node.Kill();
            shu++;
        }
        return shu;
    }

    public static void iHateAI_DismissAll(Player owner)
    {
        int lei = ModContent.ProjectileType<FranCompressionNode>();
        foreach (Projectile node in Main.ActiveProjectiles)
            if (node.owner == owner.whoAmI && node.type == lei)
                node.Kill();
    }
}
