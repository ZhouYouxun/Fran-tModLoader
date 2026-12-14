using System;
using FranMod.Core;
using FranMod.Core.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

// The target point is fixed at launch. Only the initial shock front deals damage.
public sealed class FranKineticBurst : ModProjectile, IFranStarProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    private float Radius => Math.Clamp(Projectile.ai[0], 28f, 300f);
    private float Age => Projectile.localAI[0];

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 16;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.friendly = true;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = false;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 19;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Age <= 3 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox) =>
        targetHitbox.Distance(Projectile.Center) <= Radius;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (FranBalance.iHateAI_IsWormBossSegment(target))
            modifiers.FinalDamage *= FranBalance.SwingWormBossDamageMultiplier;
    }

    public override void AI()
    {
        Projectile.localAI[0]++;
        if (Main.dedServ) return;
        if (Age == 1f) SoundEngine.PlaySound(FlightSounds.Slam with { Volume = .42f, Pitch = .3f }, Projectile.Center);
        Lighting.AddLight(Projectile.Center, new Vector3(.72f, .4f, .18f) * Math.Max(0, 1 - Age / 11f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        FranStarVfx.iHateAI_Detonation(Projectile.Center, Projectile.ai[1], Radius, Age, Projectile.identity, Projectile.ai[2] > 0f);
        FranCelMesh.iHateAI_Flush(true);
        return false;
    }
}
