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


public sealed class FranAutoBarrierProjectile : ModProjectile
{
    private int recoveryTicks;
    private ulong nextIntegrityHitTick;
    private float visualIntegrity;
    private float MaxIntegrity => Math.Max(1, FranBalance.iHateAI_GetInt(
        nameof(FranBalance.MagicBarrierMaximumIntegrity), FranBalance.MagicBarrierMaximumIntegrity)) +
        Math.Max(0, Main.player[Projectile.owner].GetModPlayer<FranPlayer>()
            .iHateAI_GetSkillStacks(FranSkill.MagicBarrier) - 1) *
        Math.Max(0, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierExtraLayerIntegrity),
            FranBalance.MagicBarrierExtraLayerIntegrity));
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 104; Projectile.height = 136; Projectile.timeLeft = 3600;
        Projectile.tileCollide = false; Projectile.penetrate = -1; Projectile.netImportant = true;
    }
    public override bool? CanDamage() => false;
    public override bool ShouldUpdatePosition() => false;
    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead) { Projectile.Kill(); return; }
        if (Projectile.localAI[1] == 0f)
        {
            Projectile.localAI[1] = 1f;
            // NewProjectile overwrites SetDefaults' AI values with its arguments (zero by default).
            // Initialize once, after owner/loadout assignment, while preserving synced positive integrity.
            if (Projectile.ai[1] <= 0f)
            {
                Projectile.ai[1] = MaxIntegrity;
                if (owner.whoAmI == Main.myPlayer)
                    Projectile.netUpdate = true;
            }
            visualIntegrity = Projectile.ai[1];
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.46f, Pitch = 0.32f }, Projectile.Center);
            iHateAI_EmitShards(Projectile.Center, new Color(95, 190, 255), 8, true);
            FranParticleEffects.iHateAI_RingPulse(Projectile.Center, new Color(105, 205, 255), Vector2.One * 34f,
                new Vector2(126f, 162f), 22, 0f, 0.024f, 0.72f);
            FranParticleEffects.iHateAI_MysticGlyphs(Projectile.Center, new Color(125, 215, 255), 5, 54f, 0.82f);
            FranVanillaDustEffects.iHateAI_SkillRelease(Projectile.Center, -Vector2.UnitY,
                FranSkill.MagicBarrier, new Color(105, 205, 255), 13, 1f);
        }
        if (owner.whoAmI == Main.myPlayer &&
            owner.GetModPlayer<FranPlayer>().iHateAI_GetSkillStacks(FranSkill.MagicBarrier) <= 0)
        {
            Projectile.localAI[2] = 2f;
            Projectile.Kill();
            return;
        }
        Projectile.Center = owner.MountedCenter;
        if (owner.whoAmI == Main.myPlayer)
        {
            float maximum = MaxIntegrity;
            if (Projectile.ai[1] > maximum)
            {
                Projectile.ai[1] = maximum;
                Projectile.netUpdate = true;
            }
            if (Projectile.ai[1] >= maximum)
                recoveryTicks = 0;
            else if (Projectile.ai[1] > 0f)
            {
                int delay = Math.Max(0, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierRecoveryDelayFrames),
                    FranBalance.MagicBarrierRecoveryDelayFrames));
                int interval = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierRecoveryIntervalFrames),
                    FranBalance.MagicBarrierRecoveryIntervalFrames));
                if (iHateAI_AdvanceRecovery(ref recoveryTicks, delay, interval))
                {
                    Projectile.ai[1] = Math.Min(maximum, Projectile.ai[1] + 1f);
                    Projectile.ai[2] = 0.35f;
                    Projectile.netUpdate = true;
                }
            }
        }
        float recoveringLayer = 0f;
        if (Projectile.ai[1] > 0f && Projectile.ai[1] < MaxIntegrity)
        {
            int delay = Math.Max(0, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierRecoveryDelayFrames),
                FranBalance.MagicBarrierRecoveryDelayFrames));
            int interval = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierRecoveryIntervalFrames),
                FranBalance.MagicBarrierRecoveryIntervalFrames));
            recoveringLayer = MathHelper.Clamp((recoveryTicks - delay) / (float)interval, 0f, 1f);
        }
        // 半层盾画着玩可以，真挨打还得按整层算。
        visualIntegrity = MathHelper.Lerp(visualIntegrity, Projectile.ai[1] + recoveringLayer, 0.16f);
        Projectile.rotation += 0.012f;
        Projectile.timeLeft = 2;
        Projectile.ai[0]++;
        Projectile.ai[2] = Math.Max(0f, Projectile.ai[2] - 0.075f);
        Lighting.AddLight(Projectile.Center, 0.10f + Projectile.ai[2] * 0.18f,
            0.28f + Projectile.ai[2] * 0.22f, 0.48f + Projectile.ai[2] * 0.26f);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float integrity = MathHelper.Clamp(visualIntegrity / MaxIntegrity, 0f, 1f);
        float hitFlash = MathHelper.Clamp(Projectile.ai[2], 0f, 1f);
        FranBarrierRenderer.iHateAI_TryDraw(Projectile.Center, integrity, hitFlash, Projectile.rotation);
        return false;
    }

    internal static bool iHateAI_AdvanceRecovery(ref int ticks, int delay, int interval)
    {
        if (++ticks < delay + interval)
            return false;
        ticks = delay;
        return true;
    }

    public override void OnKill(int timeLeft)
    {
        bool broken = Projectile.localAI[2] == 1f || Projectile.ai[1] <= 0f;
        Color se = broken ? new Color(105, 185, 255) : new Color(85, 145, 205);
        SoundEngine.PlaySound((broken ? SoundID.Item122 : SoundID.Item27) with
            { Volume = broken ? 0.62f : 0.30f, Pitch = broken ? -0.12f : 0.42f }, Projectile.Center);
        iHateAI_EmitShards(Projectile.Center, se, broken ? 18 : 7, false);
        FranParticleEffects.iHateAI_RingPulse(Projectile.Center, se, new Vector2(72f, 92f),
            new Vector2(broken ? 184f : 126f, broken ? 218f : 158f), broken ? 24 : 17,
            Projectile.rotation, broken ? 0.052f : 0.024f, broken ? 1f : 0.58f);
        if (broken)
        {
            FranBurst.iHateAI_Spawn(Projectile.GetSource_Death(), Projectile.Center, Projectile.owner,
                FranBurstStyle.Barrier, 1.08f);
            FranSpectatorVfx.iHateAI_SpawnImpactPetals(Projectile.GetSource_Death(), Projectile.Center,
                -Vector2.UnitY, Projectile.owner, FranSpectatorPalette.Cyan, 5, 1.02f);
            Main.player[Projectile.owner].GetModPlayer<FranPlayer>().iHateAI_ShakeScreen(Projectile.Center, 5.5f);
        }
    }

    private static void iHateAI_EmitShards(Vector2 center, Color color, int count, bool inward) {
        if (Main.dedServ)
            return;
        for (int i = 0; i < count; i++) {
            Vector2 fang = Main.rand.NextVector2Unit();
            Vector2 wei = inward ? center + fang * Main.rand.NextFloat(28f, 68f) : center;
            Vector2 sudu = fang * Main.rand.NextFloat(inward ? -4.5f : 2.5f, inward ? -1.8f : 7f);
            FranParticleSystem.iHateAI_Spawn(new FranBarrierShardParticle(wei, sudu, color,
                new Vector2(Main.rand.NextFloat(12f, 24f), Main.rand.NextFloat(3f, 7f)), Main.rand.Next(14, 24)));
        }
    }

    public static bool iHateAI_IsActive(Player owner)
    {
        foreach (Projectile projectile in Main.ActiveProjectiles)
            if (FranCompanionContext.iHateAI_Owns(owner, projectile) &&
                projectile.type == ModContent.ProjectileType<FranAutoBarrierProjectile>() && projectile.ai[1] > 0f)
                return true;
        return false;
    }

    public static bool iHateAI_HandlePlayerHit(Player owner, int damageTaken)
    {
        if (owner.whoAmI != Main.myPlayer || damageTaken <= 0)
            return false;
        foreach (Projectile projectile in Main.ActiveProjectiles) {
            if (!FranCompanionContext.iHateAI_Owns(owner, projectile) ||
                projectile.type != ModContent.ProjectileType<FranAutoBarrierProjectile>() || projectile.ai[1] <= 0f)
                continue;

            var barrier = (FranAutoBarrierProjectile)projectile.ModProjectile;
            // Получили по шапке — всё, отсчёт заново. Даже в другом слоте.
            barrier.recoveryTicks = 0;
            if (Main.GameUpdateCount < barrier.nextIntegrityHitTick)
                return false;
            int protectionFrames = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierHitImmunityFrames),
                FranBalance.MagicBarrierHitImmunityFrames));
            barrier.nextIntegrityHitTick = Main.GameUpdateCount + (ulong)protectionFrames;
            projectile.ai[1] -= 1f;
            projectile.ai[2] = 1f;
            projectile.netUpdate = true;
            FranBurst.iHateAI_Spawn(projectile.GetSource_FromThis(), owner.Center, owner.whoAmI,
                FranBurstStyle.Barrier, 0.82f + Math.Min(0.34f, damageTaken / 180f),
                Math.Max(1, (int)(projectile.damage *
                    FranBalance.iHateAI_GetFloat(nameof(FranBalance.MagicBarrierCounterDamageMultiplier),
                        FranBalance.MagicBarrierCounterDamageMultiplier))), 5f);
            iHateAI_EmitShards(owner.Center, new Color(105, 205, 255), 10, false);
            FranParticleEffects.iHateAI_BloomPulse(owner.Center, new Color(105, 205, 255), 24f, 104f,
                16, 0.72f, true);
            FranParticleEffects.iHateAI_RingPulse(owner.Center, Color.White, new Vector2(62f, 82f),
                new Vector2(138f, 174f), 17, projectile.rotation, -0.036f, 0.64f);
            FranVanillaDustEffects.iHateAI_Impact(owner.Center, Vector2.UnitY, FranSkill.MagicBarrier,
                new Color(105, 205, 255), 18, 1f);
            SoundEngine.PlaySound(SoundID.NPCHit53 with { Volume = 0.50f, Pitch = 0.24f }, owner.Center);

            owner.immune = true;
            int immunityFrames = FranBalance.iHateAI_GetInt(nameof(FranBalance.MagicBarrierHitImmunityFrames),
                FranBalance.MagicBarrierHitImmunityFrames);
            owner.immuneTime = Math.Max(owner.immuneTime, immunityFrames);
            for (int i = 0; i < owner.hurtCooldowns.Length; i++)
                owner.hurtCooldowns[i] = Math.Max(owner.hurtCooldowns[i], immunityFrames);

            if (projectile.ai[1] <= 0f)
            {
                projectile.localAI[2] = 1f;
                owner.GetModPlayer<FranPlayer>().iHateAI_OnBarrierBroken();
                projectile.Kill();
            }
            return true;
        }
        return false;
    }
}

public sealed class FranBarrierCounterCut : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";
    public override void SetDefaults()
    {
        Projectile.width = 12; Projectile.height = 12; Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee; Projectile.penetrate = -1; Projectile.timeLeft = 16;
        Projectile.tileCollide = false; Projectile.usesLocalNPCImmunity = true; Projectile.localNPCHitCooldown = -1;
    }
    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => Projectile.timeLeft is <= 14 and >= 8 ? null : false;
    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float peng = 0f;
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), Projectile.Center,
            Projectile.Center + fang * (230f + Projectile.ai[0] * 42f), 13f + Projectile.ai[0] * 3f,
            ref peng);
    }
    public override bool PreDraw(ref Color lightColor)
    {
        float jindu = 1f - Projectile.timeLeft / 16f;
        float tou = MathF.Sin(jindu * MathHelper.Pi);
        Vector2 fang = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 end = Projectile.Center + fang * (230f + Projectile.ai[0] * 42f);
        Vector2 midpoint = (Projectile.Center + end) * 0.5f;
        float chang = Vector2.Distance(Projectile.Center, end);
        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", midpoint,
            new Color(90, 185, 255) * (tou * 0.72f), fang.ToRotation(),
            new Vector2(chang, 42f + Projectile.ai[0] * 6f));
        FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", Projectile.Center, end, Color.White * (tou * 0.82f), 5f);
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", end, Color.White * (tou * 0.84f),
            fang.ToRotation(), new Vector2(76f, 42f));
        FranVfx.iHateAI_EndAdditive();
        return false;
    }
}
