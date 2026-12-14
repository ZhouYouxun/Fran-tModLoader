using System;
using System.Collections.Generic;
using System.IO;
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
using Terraria.ID;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;


public sealed class Telekinetic_CondensedMindCore : ModProjectile
{
    private bool hasHit;
    private int flightVisualTick;
    private int parentWaveIndex = -1;
    private int parentWaveIdentity = -1;
    private int preferredWaveTargetIndex = -1;
    private const float WaveAcquisitionRadius = 1600f;
    internal static readonly Color TrailBlue = new(28, 145, 235);
    internal static readonly Color TrailLightBlue = new(55, 178, 235);
    private bool UpgradedVisual => FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh);
    private float UpgradeVisualScale => Projectile.ai[2] > 0f ? Projectile.ai[2] : 1f;
    private bool WaveEmitted => Projectile.ai[0] == 2f;

    internal void iHateAI_LinkToWave(Projectile wave)
    {
        parentWaveIndex = wave.whoAmI;
        parentWaveIdentity = wave.identity;
    }

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.CultistIsResistantTo[Type] = true;
        ProjectileID.Sets.TrailCacheLength[Type] = FranProjectileTrailRenderer.TelekineticCoreHistoryLength;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 12;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = !FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.EyeOfCthulhu);
        Projectile.timeLeft = 135;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.extraUpdates = 1;
    }

    public override void AI()
    {
        // 击败克苏鲁之眼后才解锁念核穿墙；追踪不依赖技能槽是否全选。
        Projectile.tileCollide = !FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.EyeOfCthulhu);
        NPC mubiao = iHateAI_ResolveHomingTarget();
        Projectile.extraUpdates = mubiao is null ? 1 : 2;
        if (mubiao is not null && !hasHit)
            Projectile.velocity = FranMindCoreGuidance.iHateAI_Steer(Projectile.velocity,
                mubiao.Center - Projectile.Center, mubiao.velocity, Projectile.MaxUpdates,
                FranMindCoreGuidance.PursuitSpeed * FranBalance.iHateAI_GetTelekineticCoreSpeedMultiplier());
        Projectile.scale = Utils.GetLerpValue(0f, 8f, Projectile.timeLeft, true);
        Projectile.rotation = Projectile.velocity.ToRotation();

        // 粒子按游戏帧发射，追踪时增加子更新不会把视觉密度也提高。
        if (!Main.dedServ && Projectile.numUpdates == 0 && !hasHit)
        {
            iHateAI_EmitCoreFlightParticles();
            if (UpgradedVisual)
                iHateAI_EmitUpgradedFlightParticles();
        }
    }

    private NPC iHateAI_ResolveHomingTarget()
    {
        float acquisitionRadius = WaveEmitted ? WaveAcquisitionRadius : FranMindCoreGuidance.AcquisitionRadius;
        bool iHateAI_CanTrack(NPC npc) => npc.CanBeChasedBy(Projectile, false) &&
            (WaveEmitted && iHateAI_IsBoss(npc) || Projectile.WithinRange(npc.Center,
                acquisitionRadius + npc.width / 2 + npc.height / 2));
        static bool iHateAI_IsBoss(NPC npc) => npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type];

        // ai[1] 存目标序号+1；保持当前目标，出范围/失效才重新选择，避免怪群之间来回摆尾。
        int index = (int)Projectile.ai[1] - 1;
        NPC current = Main.npc.IndexInRange(index) && iHateAI_CanTrack(Main.npc[index]) ? Main.npc[index] : null;
        if (!WaveEmitted && current is not null)
            return current;
        if (Main.myPlayer != Projectile.owner)
            return current;

        Telekinetic_DestructiveWave parentWave = null;
        if (WaveEmitted && Main.projectile.IndexInRange(parentWaveIndex))
        {
            Projectile parent = Main.projectile[parentWaveIndex];
            if (parent.active && parent.owner == Projectile.owner && parent.identity == parentWaveIdentity)
                parentWave = parent.ModProjectile as Telekinetic_DestructiveWave;
        }

        NPC selected = null;
        int selectedPriority = int.MinValue;
        int selectedLife = -1;
        float selectedDistance = float.MaxValue;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (!iHateAI_CanTrack(npc))
                continue;
            float distance = Projectile.Distance(npc.Center);
            bool parentHit = parentWave?.iHateAI_HasHitTarget(npc.whoAmI) == true ||
                parentWave is null && preferredWaveTargetIndex == npc.whoAmI;
            int priority = WaveEmitted ? iHateAI_IsBoss(npc) ? 3 : parentHit ? 1 : 0 : 0;
            if (WaveEmitted && iHateAI_IsBoss(npc) && parentHit)
                priority = 4;
            int life = WaveEmitted && priority > 0 ? npc.lifeMax : 0;
            if (priority > selectedPriority || priority == selectedPriority &&
                (life > selectedLife || life == selectedLife && distance < selectedDistance))
            {
                selectedPriority = priority;
                selectedLife = life;
                selectedDistance = distance;
                selected = npc;
            }
        }
        int targetIndex = selected is null ? 0 : selected.whoAmI + 1;
        if (selected is not null && parentWave?.iHateAI_HasHitTarget(selected.whoAmI) == true)
            preferredWaveTargetIndex = selected.whoAmI;
        if (Projectile.ai[1] != targetIndex)
        {
            Projectile.ai[1] = targetIndex;
            Projectile.netUpdate = true;
        }
        return selected;
    }

    private void iHateAI_EmitCoreFlightParticles()
    {
        int bu = flightVisualTick++;
        Vector2 qian = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 bian = qian.RotatedBy(MathHelper.PiOver2);
        if (bu % 2 == 0)
        {
            for (int sign = -1; sign <= 1; sign += 2) {
                Vector2 pian = bian * sign * (8f + bu % 3);
                FranParticleSystem.iHateAI_Spawn(new FranLightParticle(Projectile.Center - qian * 8f + pian,
                    -qian * 1.5f - pian * 0.24f, 0.16f, sign < 0 ? TrailBlue : TrailLightBlue,
                    8, 0.75f, 1.2f, 1.8f), spawnSupportingDust: false);
            }
        }
        if (bu % 6 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(Projectile.Center - qian * 12f,
                -qian * 1.2f, TrailLightBlue, new Vector2(0.035f, 0.10f),
                new Vector2(0.015f, 0.035f), Projectile.rotation, 9), spawnSupportingDust: false);
    }

    private void iHateAI_EmitUpgradedFlightParticles()
    {
        Vector2 qian = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Lighting.AddLight(Projectile.Center, TrailLightBlue.ToVector3() * 0.32f * Projectile.scale);
        // Three visual samples per game frame match the reference's bloom density
        // regardless of this core's homing extraUpdates. No extra damaging projectile.
        for (int sample = 0; sample < 3; sample++) {
            int history = sample * Projectile.MaxUpdates / 3;
            Vector2 wei = sample > 0 && history < Projectile.oldPos.Length &&
                Projectile.oldPos[history] != Vector2.Zero
                ? Projectile.oldPos[history] + Projectile.Size * 0.5f : Projectile.Center;
            FranMindCoreBloomParticle.iHateAI_CreatePair(wei, Projectile.velocity, flightVisualTick,
                Projectile.scale * UpgradeVisualScale, out var body, out var core);
            FranParticleSystem.iHateAI_Spawn(body, spawnSupportingDust: false);
            FranParticleSystem.iHateAI_Spawn(core, spawnSupportingDust: false);
        }
        if (flightVisualTick % 3 == 0)
            FranParticleSystem.iHateAI_Spawn(new FranDirectionalRingParticle(Projectile.Center,
                -qian * 0.5f, TrailLightBlue, new Vector2(0.045f, 0.045f) * UpgradeVisualScale,
                new Vector2(0.016f, 0.016f) * UpgradeVisualScale, Projectile.rotation, 11),
                spawnSupportingDust: false);
        if (flightVisualTick % 9 == 0)
            FranLightingBoltsSystem.iHateAI_SpawnTelekineticEmissionStar(
                Projectile.Center, qian, 0.52f * UpgradeVisualScale);
    }

    public override bool? CanDamage() => hasHit ? false : null;

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // 命中时实时判断，Boss 死亡或进入困难模式后，已发射的念核也不再享受增伤。
        if (FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh))
            return;
        foreach (NPC npc in Main.ActiveNPCs) {
            if (npc.life <= 0 || !(npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type]))
                continue;
            modifiers.FinalDamage *= Math.Max(0f, FranBalance.iHateAI_GetFloat(
                nameof(FranBalance.TelekineticCorePreHardmodeBossDamageMultiplier),
                FranBalance.TelekineticCorePreHardmodeBossDamageMultiplier));
            return;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (Projectile.oldPos[0] == Vector2.Zero)
            return false;
        float peng = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(),
            Projectile.oldPos[0] + Projectile.Size * 0.5f, Projectile.Center,
            UpgradedVisual ? 5f : 0f, ref peng);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (hasHit)
            return;
        hasHit = true;
        // 只同步一次 Fran 粒子爆发；后续消散不再生成追随敌人的切割特效。
        if (Main.myPlayer == Projectile.owner)
            Projectile.NewProjectile(Projectile.GetSource_OnHit(target), target.Center, Vector2.Zero,
                ModContent.ProjectileType<FranCoreImpactBurst>(), 0, 0f, Projectile.owner,
                Projectile.velocity.ToRotation(), UpgradedVisual ? 1f : 0f);
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, 12);
        Projectile.velocity *= 0.2f;
        Projectile.damage = 0;
        Projectile.netUpdate = true;
    }

    public override void OnKill(int timeLeft)
    {
        // 未命中的核心在寿命结束处释放同一套爆发，命中过的核心避免重复播放。
        if (Main.myPlayer != Projectile.owner || hasHit)
            return;
        Projectile.NewProjectile(Projectile.GetSource_FromThis(), Projectile.Center, Vector2.Zero,
            ModContent.ProjectileType<FranCoreImpactBurst>(), 0, 0f, Projectile.owner,
            Projectile.rotation);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(hasHit);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        hasHit |= reader.ReadBoolean();
        if (hasHit)
        {
            Projectile.damage = 0;
            Projectile.timeLeft = Math.Min(Projectile.timeLeft, 12);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!FranProjectileTrailRenderer.iHateAI_TryDrawTelekineticCore(Projectile,
                TrailBlue, TrailLightBlue, Color.White, 1f))
            FranProjectileTrailRenderer.iHateAI_DrawTelekineticCoreFallback(Projectile, TrailLightBlue);
        FranProjectileTrailRenderer.iHateAI_DrawTelekineticCoreHead(Projectile, TrailBlue, TrailLightBlue);
        if (UpgradedVisual)
            iHateAI_DrawUpgradedCoreHalo();
        return false;
    }

    private void iHateAI_DrawUpgradedCoreHalo()
    {
        float boing = 0.92f + 0.08f * MathF.Sin(Main.GlobalTimeWrappedHourly * 12f + Projectile.identity);
        float daxiao = Projectile.scale * UpgradeVisualScale * boing;
        Vector2 qian = Projectile.rotation.ToRotationVector2();
        Vector2 bian = qian.RotatedBy(MathHelper.PiOver2);
        FranVfx.iHateAI_BeginAdditive();
        try
        {
            FranVfx.iHateAI_DrawSharedPixels("BloomCircle", Projectile.Center,
                TrailLightBlue * (0.42f * Projectile.scale), Projectile.rotation,
                new Vector2(36f, 36f) * daxiao);
            for (int i = 0; i < 4; i++) {
                Vector2 ray = (i % 2 == 0 ? qian : bian) * (i < 2 ? 1f : -1f);
                FranVfx.iHateAI_DrawVertical("FranVfx_ThinEndedLine", Projectile.Center + ray * 3f * daxiao,
                    Projectile.Center + ray * 18f * daxiao, TrailLightBlue * 0.66f, 2.1f * daxiao);
            }
            FranVfx.iHateAI_DrawSharedPixels("BloomCircle", Projectile.Center,
                Color.White * (0.58f * Projectile.scale), Projectile.rotation,
                new Vector2(15f, 15f) * daxiao);
            if (Projectile.ai[0] == 2f)
            {
                Vector2 tip = Projectile.Center + qian * 11f * daxiao;
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", tip,
                    new Color(65, 190, 255, 0) * (0.78f * Projectile.scale),
                    Projectile.rotation, new Vector2(58f, 39f) * daxiao);
                FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", tip,
                    new Color(255, 255, 255, 0) * (0.94f * Projectile.scale),
                    Projectile.rotation, new Vector2(38f, 31f) * daxiao);
            }
        }
        finally { FranVfx.iHateAI_EndAdditive(); }
    }
}

/// <summary>
/// 折念刃：使用泰拉刃式实体波体作为底层，并在其上叠加 Fran 的着色器冲击波。
/// 本体最多造成十次近战伤害，命中后降低速度与后续伤害。
/// </summary>
public sealed class Telekinetic_DestructiveWave : ModProjectile
{
    // 保留着色器实现，当前只显示泰拉刃式波体。
    private static readonly bool ShaderWaveEnabled = false;
    private const float VisualScaleMultiplier = 1.30f;
    private const float ActiveLifetime = 43f;
    private const float DamageEndTime = 34f;
    private const float TerrainDissipationLifetime = 16f;
    private const int FirstEmissionFrame = 6;
    // Increase the current emission cadence by another 30%; the fifth pulse
    // carries one bonus core so a faster schedule also increases total output.
    private const float EmissionInterval = 7f / (1.3f * 1.3f);
    private const int BaseEmissionPulses = 4;
    private const int EmissionPulses = BaseEmissionPulses + 1;
    private const float EmittedShotDamageMultiplier = 0.8f;
    private readonly HashSet<int> hitTargets = new();
    private bool emitsPattern;
    private int emissionStage;
    private int emissionCombo;
    private int emissionLayers;
    private int emissionFacing;
    private int emissionDamage;
    private ref float Age => ref Projectile.localAI[0];
    private ref float DamagingHitCount => ref Projectile.localAI[1];
    private ref float DissipationAge => ref Projectile.localAI[2];
    private bool Dissipating => Projectile.ai[1] != 0f;
    private bool SuppressDeathBurst => Projectile.ai[1] == 1f;
    private float BaseScale => Projectile.ai[2] > 0f ? Projectile.ai[2] : 1f;
    private float SwingSign => Projectile.ai[0] < 0f ? -1f : 1f;
    private int DamagingHitLimit => Math.Max(1, FranBalance.iHateAI_GetInt(
        nameof(FranBalance.TelekineticFoldBladeHitLimit), FranBalance.TelekineticFoldBladeHitLimit));

    internal void iHateAI_EnablePatternEmission(int stage, int combo, int layers, int facing)
    {
        emitsPattern = true;
        emissionStage = stage;
        emissionCombo = combo;
        emissionLayers = layers;
        emissionFacing = facing;
        emissionDamage = Projectile.damage;
        Projectile.netUpdate = true;
    }

    internal bool iHateAI_HasHitTarget(int npcIndex) => hitTargets.Contains(npcIndex);

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.TerraBlade2Shot}";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 2;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;
    }

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 90;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = !FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh);
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 10;
        Projectile.ownerHitCheck = true;
        Projectile.ownerHitCheckDistance = 300f;
    }

    public override bool? CanDamage() => !Dissipating && Age < DamageEndTime &&
        DamagingHitCount < DamagingHitLimit ? null : false;

    public override void AI()
    {
        if (Dissipating)
        {
            iHateAI_UpdateDissipation();
            return;
        }

        Age++;
        Projectile.tileCollide = !FranBalance.iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh);
        Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Projectile.rotation = forward.ToRotation();
        Projectile.ownerHitCheck = Age <= 6f;

        float contraction = 1f - MathF.Pow(1f - Utils.Remap(
            Age, ActiveLifetime * 0.2f, ActiveLifetime, 0f, 1f), 2f);
        Projectile.scale = MathHelper.Lerp(1.5f, 1f, contraction) * BaseScale;
        Projectile.Opacity = Utils.Remap(Age, 0f, 9f, 0f, 1f) *
            Utils.Remap(Age, ActiveLifetime - 12f, ActiveLifetime, 1f, 0f);

        // 肉前保留原版遇阻消散；困难模式后的光波穿过方块。
        if (Projectile.tileCollide && iHateAI_IsWaveFrontBlocked())
        {
            iHateAI_BeginDissipation(suppressDeathBurst: true);
            iHateAI_UpdateDissipation();
            return;
        }

        if (Projectile.velocity.Length() > 8f)
        {
            float deceleration = MathHelper.Clamp(FranBalance.iHateAI_GetFloat(
                nameof(FranBalance.TelekineticFoldBladeFlightDeceleration),
                FranBalance.TelekineticFoldBladeFlightDeceleration), 0.01f, 1f);
            Projectile.velocity *= deceleration;
        }

        Vector2 lightPosition = Projectile.Center + forward * 85f * Projectile.scale;
        Lighting.AddLight(lightPosition, new Vector3(0.12f, 0.58f, 1f) * Projectile.Opacity);

        if (!Main.dedServ)
            FranLightingBoltsSystem.iHateAI_SpawnTelekineticWaveFlightDust(
                Projectile.Center, Projectile.velocity, Projectile.rotation, Projectile.scale,
                Projectile.Opacity);

        if (emitsPattern)
        {
            for (int pulse = 0; pulse < EmissionPulses; pulse++) {
                int releaseFrame = FirstEmissionFrame + (int)MathF.Floor(pulse * EmissionInterval + 0.5f);
                if ((int)Age == releaseFrame)
                    iHateAI_EmitPatternShots(pulse, forward);
            }
        }

        if (Age >= DamageEndTime)
        {
            Projectile.friendly = false;
            Projectile.damage = 0;
            Age += 3f;
            Projectile.velocity *= 0.76f;
        }

        if (Age >= ActiveLifetime)
            Projectile.Kill();
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float coneLength = 90f * Projectile.scale;
        const float maximumAngle = MathHelper.PiOver4;
        return targetHitbox.IntersectsConeFastInaccurate(Projectile.Center, coneLength,
            Projectile.rotation, maximumAngle) &&
            Collision.CanHit(Projectile.Center, 0, 0, targetHitbox.Center.ToVector2(), 0, 0);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (emitsPattern && hitTargets.Add(target.whoAmI))
            Projectile.netUpdate = true;
        DamagingHitCount++;
        float speedRetention = MathHelper.Clamp(FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.TelekineticFoldBladeHitSpeedRetention),
            FranBalance.TelekineticFoldBladeHitSpeedRetention), 0.01f, 1f);
        float damageRetention = MathHelper.Clamp(FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.TelekineticFoldBladeHitDamageRetention),
            FranBalance.TelekineticFoldBladeHitDamageRetention), 0.01f, 1f);
        Projectile.velocity *= speedRetention;
        Projectile.damage = Math.Max(1, (int)(Projectile.damage * damageRetention));
        Projectile.netUpdate = true;

        if (!Main.dedServ)
            FranLightingBoltsSystem.iHateAI_SpawnTelekineticWaveImpact(
                Main.rand.NextVector2FromRectangle(target.Hitbox), Projectile.velocity,
                Projectile.scale);

        if (DamagingHitCount >= DamagingHitLimit)
            iHateAI_BeginDissipation(suppressDeathBurst: false);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        // 已到达实体方块：留在接触处收拢闪光，不能把整个波体推进墙内。
        Projectile.velocity = Vector2.Zero;
        iHateAI_BeginDissipation(suppressDeathBurst: true);
        return false;
    }

    private bool iHateAI_IsWaveFrontBlocked() {
        float gou = 110f * Projectile.scale;
        for (float side = -1f; side <= 1f; side += 0.5f) {
            Vector2 fang = (Projectile.rotation + side * MathHelper.PiOver4 * 0.25f)
                .ToRotationVector2();
            if (Collision.CanHit(Projectile.Center + fang * gou * 0.5f, 0, 0,
                    Projectile.Center + fang * gou, 0, 0))
                return false;
        }
        return true;
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(Age);
        writer.Write(DamagingHitCount);
        writer.Write(DissipationAge);
        writer.Write(emitsPattern);
        if (emitsPattern)
        {
            writer.Write((byte)emissionStage);
            writer.Write((byte)emissionCombo);
            writer.Write((byte)emissionLayers);
            writer.Write((sbyte)emissionFacing);
            writer.Write(emissionDamage);
        }
        writer.Write((byte)hitTargets.Count);
        foreach (int targetIndex in hitTargets)
            writer.Write((byte)targetIndex);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        Age = reader.ReadSingle();
        DamagingHitCount = reader.ReadSingle();
        DissipationAge = reader.ReadSingle();
        emitsPattern = reader.ReadBoolean();
        if (emitsPattern)
        {
            emissionStage = reader.ReadByte();
            emissionCombo = reader.ReadByte();
            emissionLayers = reader.ReadByte();
            emissionFacing = reader.ReadSByte();
            emissionDamage = reader.ReadInt32();
        }
        hitTargets.Clear();
        int hitCount = reader.ReadByte();
        for (int i = 0; i < hitCount; i++)
            hitTargets.Add(reader.ReadByte());
        if (Dissipating)
        {
            Projectile.friendly = false;
            Projectile.damage = 0;
        }
    }

    private void iHateAI_EmitPatternShots(int pulse, Vector2 forward)
    {
        Player zhu = Main.player[Projectile.owner];
        if (!zhu.active)
            return;
        List<FranTelekineticShot> shots = new(16);
        FranTelekineticPattern.iHateAI_Fill(shots, emissionStage, emissionCombo, emissionLayers, emissionFacing);
        float damageScale = FranTelekineticPattern.iHateAI_GetDamageScale(emissionStage,
            FranPlayer.iHateAI_AttackBudgetSlots(emissionLayers));
        Vector2 bian = forward.RotatedBy(MathHelper.PiOver2);
        if (pulse == BaseEmissionPulses)
        {
            float originalWeight = 0f;
            foreach (FranTelekineticShot shot in shots) {
                if (shot.Kind != FranTelekineticShotKind.Planet)
                    originalWeight += shot.Weight * FranTelekineticPattern.iHateAI_GetHitWeight(shot.Kind);
            }
            if (originalWeight <= 0f)
                return;
            float flank = Projectile.identity % 2 == 0 ? -1f : 1f;
            Vector2 launch = (-forward).RotatedBy(flank * MathHelper.ToRadians(
                Main.rand.NextFloat(15f, 20f))) * 30f;
            Vector2 fang = Projectile.Center - forward * 6f * Projectile.scale +
                bian * flank * 38f * Projectile.scale;
            if (!Main.dedServ)
                FranLightingBoltsSystem.iHateAI_SpawnTelekineticEmissionStar(fang, launch, 1.15f);
            if (Main.myPlayer == Projectile.owner)
                ShiFuImprintCombat.iHateAI_SpawnTelekineticPressureCore(zhu, Projectile, forward, 0f,
                    originalWeight * damageScale * EmittedShotDamageMultiplier * 0.3f,
                    fang, emissionDamage, launchOverride: launch, judgementStar: true,
                    fullLoadout: FranPlayer.iHateAI_IsFullAttackStack(emissionLayers));
            return;
        }
        int hao = 0;
        foreach (FranTelekineticShot shot in shots) {
            if (shot.Kind == FranTelekineticShotKind.Planet)
                continue;
            if (hao++ % BaseEmissionPulses != pulse)
                continue;

            // 从波体中心附近向正后方两侧散开，每发随机偏转十五至二十度。
            float flank = pulse % 2 == 0 ? -1f : 1f;
            float san = MathHelper.ToRadians(Main.rand.NextFloat(15f, 20f));
            Vector2 launch = (-forward).RotatedBy(-flank * san) * 30f;
            Vector2 release = Projectile.Center - forward * 6f * Projectile.scale +
                bian * (flank * 38f * Projectile.scale + shot.Offset * 0.20f);
            if (!Main.dedServ)
                FranLightingBoltsSystem.iHateAI_SpawnTelekineticEmissionStar(release, launch, 1.15f);
            if (Main.myPlayer != Projectile.owner)
                continue;
            // Every wave-carried slot becomes a small core. Convert former wave slots'
            // expected multi-hit budget to one core hit; never spawn a child wave here.
            float bei = shot.Weight * FranTelekineticPattern.iHateAI_GetHitWeight(shot.Kind) *
                damageScale * EmittedShotDamageMultiplier;
            ShiFuImprintCombat.iHateAI_SpawnTelekineticPressureCore(zhu, Projectile, forward, 0f,
                bei, release, emissionDamage, shot.Scale, launch, judgementStar: true,
                fullLoadout: FranPlayer.iHateAI_IsFullAttackStack(emissionLayers));
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!SuppressDeathBurst && !Main.dedServ)
        {
            SoundEngine.PlaySound(FranCombatSounds.念动光波消散, Projectile.Center);
            FranLightingBoltsSystem.iHateAI_SpawnTelekineticWaveDissipation(
                Projectile.Center, Projectile.velocity, Projectile.rotation, Projectile.scale);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        float tou = MathHelper.Clamp(Projectile.Opacity, 0f, 1f);
        iHateAI_DrawTerraStyleWave(tou);

        if (ShaderWaveEnabled && !FranProjectileTrailRenderer.iHateAI_TryDrawTelekineticWave(Projectile, tou))
            FranProjectileTrailRenderer.iHateAI_DrawFallback(Projectile, FranProjectileTrailProfile.TelekineticWave,
                new Color(75, 195, 255), 118f * Projectile.scale, 0.72f * tou);
        return false;
    }

    private void iHateAI_DrawTerraStyleWave(float opacity)
    {
        Texture2D tu = TextureAssets.Projectile[ProjectileID.TerraBlade2Shot].Value;
        Rectangle source = tu.Frame(1, 4);
        Vector2 yuan = source.Size() * 0.5f;
        Vector2 drawPosition = Projectile.Center - Main.screenPosition;
        float drawProgress = Utils.Remap(Age, 0f, ActiveLifetime + 5f, 0f, 1f);
        if (Dissipating && SuppressDeathBurst)
            drawProgress = MathHelper.Lerp(drawProgress, 1f,
                MathHelper.Clamp(DissipationAge / TerrainDissipationLifetime, 0f, 1f));
        float closure = 1f - drawProgress;
        // 仅放大念动弹射的蓝色波体与附着闪光；命中锥体仍读取原始 Projectile.scale。
        float bei = Projectile.scale * VisualScaleMultiplier;
        SpriteEffects first = SwingSign >= 0f ? SpriteEffects.None : SpriteEffects.FlipVertically;
        SpriteEffects second = first ^ SpriteEffects.FlipVertically;

        float lighting = Lighting.GetColor(Projectile.Center.ToTileCoordinates()).ToVector3().Length() /
            MathF.Sqrt(3f);
        lighting = Utils.Remap(0.5f + lighting * 0.5f, 0.2f, 1f, 0f, 1f);

        Color deepBlue = new(18, 68, 155);
        Color bodyBlue = new(35, 170, 255);
        Color edgeBlue = new(135, 230, 255);
        Color ambient = Color.White * opacity * 0.5f;
        ambient.A = (byte)(ambient.A * (1f - lighting));
        ambient *= lighting * 0.5f;

        float opening = SwingSign * MathHelper.PiOver4 * 0.5f * closure;
        Main.EntitySpriteDraw(tu, drawPosition, source, deepBlue * lighting * opacity,
            Projectile.rotation - opening, yuan, bei * 0.95f, first);
        Main.EntitySpriteDraw(tu, drawPosition, source, deepBlue * lighting * opacity,
            Projectile.rotation + opening, yuan, bei * 0.95f, second);
        Main.EntitySpriteDraw(tu, drawPosition, source, ambient * 0.15f,
            Projectile.rotation + SwingSign * 0.01f, yuan, bei, first);
        Main.EntitySpriteDraw(tu, drawPosition, source, ambient * 0.15f,
            Projectile.rotation - SwingSign * 0.01f, yuan, bei, second);
        Main.EntitySpriteDraw(tu, drawPosition, source, bodyBlue * lighting * opacity * 0.30f,
            Projectile.rotation + SwingSign * 0.25f * closure, yuan, bei, first);
        Main.EntitySpriteDraw(tu, drawPosition, source, bodyBlue * lighting * opacity * 0.30f,
            Projectile.rotation - SwingSign * 0.25f * closure, yuan, bei, second);
        Main.EntitySpriteDraw(tu, drawPosition, source, edgeBlue * lighting * opacity * 0.55f,
            Projectile.rotation + SwingSign * 0.15f * closure, yuan, bei * 0.975f, first);

        Rectangle coreFrame = tu.Frame(1, 4, 0, 3);
        Main.EntitySpriteDraw(tu, drawPosition, coreFrame, Color.White * (0.72f * opacity),
            Projectile.rotation + SwingSign * 0.05f * closure, yuan, bei, first);
        Main.EntitySpriteDraw(tu, drawPosition, coreFrame, Color.White * (0.58f * opacity),
            Projectile.rotation - SwingSign * 0.05f, yuan, bei * 0.8f, first);
        Main.EntitySpriteDraw(tu, drawPosition, coreFrame, Color.White * (0.42f * opacity),
            Projectile.rotation - SwingSign * 0.10f, yuan, bei * 0.6f, first);

        iHateAI_DrawWaveSparkles(tu, drawPosition, bodyBlue, drawProgress, opacity, bei);

        if (Dissipating && SuppressDeathBurst)
        {
            // 独立于发射淡入和环境亮度的蓝白闪光，贴墙发射也能看清停留的波体。
            float shan = Utils.GetLerpValue(1f, 5f, DissipationAge, true) *
                Utils.GetLerpValue(12f, 5f, DissipationAge, true);
            Color flashColor = new Color(190, 240, 255, 0) * shan;
            Main.EntitySpriteDraw(tu, drawPosition, coreFrame, flashColor,
                Projectile.rotation, yuan, bei, first);
            iHateAI_DrawPrettyStarSparkle(shan, drawPosition + Projectile.rotation.ToRotationVector2() *
                70f * Projectile.scale, flashColor, edgeBlue, 0.5f, Projectile.rotation,
                new Vector2(2f, 3f) * bei, Vector2.One * bei);
        }
    }

    private void iHateAI_DrawWaveSparkles(Texture2D waveTexture, Vector2 center, Color color,
        float progress, float opacity, float scale)
    {
        for (float i = -9f; i < 9f; i++) {
            float edgeRotation = Projectile.rotation + SwingSign * i * MathHelper.TwoPi * -0.025f;
            Vector2 wei = center + edgeRotation.ToRotationVector2() *
                (waveTexture.Width * 0.5f - 6f) * scale;
            float edgeStrength = MathF.Abs(i) / 9f;
            iHateAI_DrawPrettyStarSparkle(opacity, wei,
                new Color(255, 255, 255, 0) * (opacity * edgeStrength), color, progress,
                edgeRotation, new Vector2(0f, Utils.Remap(progress, 0f, 1f, 3f, 0f)) * scale,
                Vector2.One * scale);
        }

        for (float side = -1f; side <= 1f; side += 0.5f) {
            if (side == 0f)
                continue;
            Vector2 position = center + (Projectile.rotation + side * MathHelper.Pi * 0.75f * progress)
                .ToRotationVector2() * (waveTexture.Width * 0.5f - 4f) * scale;
            float li = Utils.Remap(MathF.Abs(side), 0f, 1f, 1f, 0.5f);
            Vector2 sparkleScale = new Vector2(Utils.Remap(progress, 0f, 1f, 4f, 1f)) *
                scale * li;
            iHateAI_DrawPrettyStarSparkle(opacity, position, new Color(255, 255, 255, 0) *
                (opacity * 0.5f), color, progress, MathHelper.PiOver4, sparkleScale,
                Vector2.One * scale * li);
            iHateAI_DrawPrettyStarSparkle(opacity, position, new Color(255, 255, 255, 0) *
                (opacity * 0.5f), color, progress, 0f,
                new Vector2(2f, Utils.Remap(progress, 0f, 1f, 4f, 1f)) * scale * li,
                Vector2.One * scale * li);
        }

        Vector2 tip = center + Projectile.rotation.ToRotationVector2() *
            (waveTexture.Width * 0.5f - 4f) * scale;
        iHateAI_DrawPrettyStarSparkle(opacity, tip, new Color(255, 255, 255, 0) * (opacity * 0.5f),
            color, progress, MathHelper.PiOver4,
            new Vector2(Utils.Remap(progress, 0f, 1f, 4f, 1f)) * scale,
            Vector2.One * scale * 1.5f);
        iHateAI_DrawPrettyStarSparkle(opacity, tip, new Color(255, 255, 255, 0) * (opacity * 0.5f),
            color, progress, 0f,
            new Vector2(2f, Utils.Remap(progress, 0f, 1f, 4f, 1f)) * scale,
            Vector2.One * scale * 1.5f);
    }

    private static void iHateAI_DrawPrettyStarSparkle(float opacity, Vector2 position, Color drawColor,
        Color shineColor, float progress, float rotation, Vector2 scale, Vector2 fatness)
    {
        Texture2D tu = TextureAssets.Extra[ExtrasID.SharpTears].Value;
        Vector2 yuan = tu.Size() * 0.5f;
        float dan = Utils.GetLerpValue(0f, 0.5f, progress, true) *
            Utils.GetLerpValue(1f, 0.5f, progress, true);
        Color largeColor = shineColor * (opacity * 0.5f * dan);
        largeColor.A = 0;
        Color smallColor = drawColor * (0.5f * dan);
        Vector2 horizontal = new Vector2(fatness.X * 0.5f, scale.X) * dan;
        Vector2 vertical = new Vector2(fatness.Y * 0.5f, scale.Y) * dan;

        Main.EntitySpriteDraw(tu, position, null, largeColor, MathHelper.PiOver2 + rotation,
            yuan, horizontal, SpriteEffects.None);
        Main.EntitySpriteDraw(tu, position, null, largeColor, rotation,
            yuan, vertical, SpriteEffects.None);
        Main.EntitySpriteDraw(tu, position, null, smallColor, MathHelper.PiOver2 + rotation,
            yuan, horizontal * 0.6f, SpriteEffects.None);
        Main.EntitySpriteDraw(tu, position, null, smallColor, rotation,
            yuan, vertical * 0.6f, SpriteEffects.None);
    }

    private void iHateAI_BeginDissipation(bool suppressDeathBurst)
    {
        if (Dissipating)
            return;
        DissipationAge = 1f;
        Projectile.ai[1] = suppressDeathBurst ? 1f : 2f;
        Projectile.friendly = false;
        Projectile.damage = 0;
        Projectile.timeLeft = Math.Min(Projectile.timeLeft,
            suppressDeathBurst ? (int)TerrainDissipationLifetime + 2 : 12);
        Projectile.netUpdate = true;
    }

    private void iHateAI_UpdateDissipation()
    {
        DissipationAge++;
        float lifetime = SuppressDeathBurst ? TerrainDissipationLifetime : 10f;
        // 原版遇阻的三段速度保留：0.94 × 0.8 × 0.88，连续刹车而非瞬间降到 1%。
        Projectile.velocity *= SuppressDeathBurst ? 0.94f * 0.8f * 0.88f : 0.67f;
        if (SuppressDeathBurst && Projectile.velocity.LengthSquared() < 0.25f)
            Projectile.velocity = Vector2.Zero;
        Projectile.Opacity = SuppressDeathBurst
            ? Utils.GetLerpValue(lifetime, 5f, DissipationAge, true)
            : MathHelper.Clamp(1f - DissipationAge / lifetime, 0f, 1f);
        Projectile.rotation = Projectile.velocity.SafeNormalize(
            Projectile.rotation.ToRotationVector2()).ToRotation();
        if (SuppressDeathBurst)
            Lighting.AddLight(Projectile.Center, new Vector3(0.22f, 0.68f, 1f) * Projectile.Opacity);
        if (DissipationAge >= lifetime)
            Projectile.Kill();
    }
}

// 困难模式后才进入状态机的高速蓝色激光。其 15 次子更新保留利落飞行，
// 而命中耗尽后的减速与淡出每个真实帧只推进一次。
public sealed class Telekinetic_Flash : ModProjectile
{
    private const int RainMaxUpdates = 7;
    private const float RainSpeed = 20f;
    private int rainStage;
    private int rainTarget = -1;
    private int rainNextDamage;
    private ref float Time => ref Projectile.ai[0];
    private ref float DamagingHitCount => ref Projectile.ai[1];
    private ref float DissipationAge => ref Projectile.ai[2];
    private int DamagingHitLimit => Math.Max(1, (int)Projectile.localAI[0]);
    private bool SuppressLaunchBurst => Projectile.localAI[1] > 0f;
    private bool Dissipating => DissipationAge > 0f;

    internal static void iHateAI_SpawnElysianRain(IEntitySource source, Projectile parent, NPC target, int damage)
    {
        Vector2 chu = target.Center + new Vector2(Main.rand.NextFloat(-450f, 450f),
            Main.rand.NextFloat(-950f, -750f));
        iHateAI_SpawnRainLaser(source, parent.owner, chu, target, target.Center, damage,
            parent.knockBack * 0.52f, parent.CritChance, 1);
    }

    private static void iHateAI_SpawnRainLaser(IEntitySource source, int owner, Vector2 spawn,
        NPC target, Vector2 fallbackTarget, int damage, float knockback, int critChance, int stage)
    {
        float speed = RainSpeed * Math.Max(0.01f, FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.TelekineticLaserSpeedMultiplier),
            FranBalance.TelekineticLaserSpeedMultiplier));
        Vector2 velocity = iHateAI_PredictRainAim(spawn, target?.Center ?? fallbackTarget,
            target?.velocity ?? Vector2.Zero, speed);
        int index = Projectile.NewProjectile(source, spawn, velocity, ModContent.ProjectileType<Telekinetic_Flash>(),
            damage, knockback, owner, 0f, 0f, -1f);
        if (!Main.projectile.IndexInRange(index))
            return;
        Projectile rain = Main.projectile[index];
        rain.CritChance = critChance;
        if (rain.ModProjectile is Telekinetic_Flash flash)
            flash.iHateAI_ConfigureRain(stage, target?.whoAmI ?? -1, damage);
        if (!Main.dedServ)
            FranLightingBoltsSystem.iHateAI_SpawnMindCoreBurst(spawn, velocity.ToRotation(),
                new Color(110, 205, 255), false);
    }

    private static Vector2 iHateAI_PredictRainAim(Vector2 spawn, Vector2 targetPosition,
        Vector2 targetVelocity, float speed) {
        // Same four-step Euler lead and update-count adjustment as Elysian Arrow's rain.
        float previousTime = 0f;
        Vector2 predicted = targetPosition;
        for (int i = 0; i < 4; i++) {
            float t1 = Vector2.Distance(spawn, predicted) / speed / RainMaxUpdates;
            predicted += targetVelocity * (t1 - previousTime);
            previousTime = t1;
        }
        return (predicted - spawn).SafeNormalize(Vector2.UnitY) * speed;
    }

    private void iHateAI_ConfigureRain(int stage, int targetIndex, int nextDamage)
    {
        rainStage = stage;
        rainTarget = targetIndex;
        rainNextDamage = nextDamage;
        Projectile.MaxUpdates = RainMaxUpdates;
        Projectile.timeLeft = 110;
        Projectile.localAI[0] = 1f;
        Projectile.penetrate = 2;
        Projectile.Opacity = 1f;
        Projectile.netUpdate = true;
    }

    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.None}";

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.hostile = false;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 2;
        Projectile.MaxUpdates = 15;
        Projectile.timeLeft = 20 * Projectile.MaxUpdates;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override bool? CanDamage() => Dissipating ? false : null;

    public override void AI()
    {
        iHateAI_EnsureConfigured();
        Projectile.rotation = Projectile.velocity.ToRotation();
        if (Dissipating)
        {
            iHateAI_UpdateDissipation();
            return;
        }

        Time++;

        bool drawingUpdate = Projectile.numUpdates % 3 == 0;
        if (Time > 6f && drawingUpdate && !Main.dedServ)
        {
            iHateAI_EmitLaserSparks(Projectile.Center, Projectile.velocity, Projectile.scale, Time);
        }
        else if (Time == 5f && !Main.dedServ && !SuppressLaunchBurst)
        {
            iHateAI_EmitLaserLaunchRings(Projectile.Center, Projectile.velocity,
                Projectile.rotation, Projectile.scale);
            for (int i = 0; i <= 25; i++) {
                Dust wide = Dust.NewDustPerfect(Projectile.Center, Main.rand.NextBool(3) ? 172 : 206,
                    Projectile.velocity.RotatedByRandom(0.4f) * Main.rand.NextFloat(0.3f, 1.6f));
                wide.scale = Main.rand.NextFloat(1.6f, 2.5f) * Projectile.scale;
                wide.noGravity = true;
                Dust needle = Dust.NewDustPerfect(Projectile.Center, Main.rand.NextBool(3) ? 172 : 206,
                    Projectile.velocity.RotatedByRandom(0.06f) * Main.rand.NextFloat(0.8f, 3.1f));
                needle.scale = Main.rand.NextFloat(1.35f, 2.1f) * Projectile.scale;
                needle.noGravity = true;
            }
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.62f, Pitch = 0.26f }, Projectile.Center);
        }

        if (Projectile.numUpdates == 0)
            Lighting.AddLight(Projectile.Center, Color.MediumBlue.ToVector3() * 0.4f);
    }

    internal static void iHateAI_EmitLaserSparks(Vector2 position, Vector2 velocity,
        float projectileScale, float time, float sizeMultiplier = 1f,
        bool spawnSupportingDust = true, float brightnessMultiplier = 1f)
    {
        float scaleBoost = MathHelper.Clamp(time * 0.005f, 0f, 2f);
        FranParticleSystem.iHateAI_Spawn(new FranHalleySparkParticle(position, velocity,
            new Color(8, 35, 156) * brightnessMultiplier, (3.2f + scaleBoost) * projectileScale * sizeMultiplier, 7),
            spawnSupportingDust: spawnSupportingDust);
        FranParticleSystem.iHateAI_Spawn(new FranHalleySparkParticle(position, velocity,
            new Color(184, 215, 245) * brightnessMultiplier, (1.6f + scaleBoost) * projectileScale * sizeMultiplier, 7),
            spawnSupportingDust: spawnSupportingDust);
    }

    internal static void iHateAI_EmitLaserLaunchRings(Vector2 position, Vector2 velocity,
        float rotation, float projectileScale, float sizeMultiplier = 1f,
        bool spawnSupportingDust = true, float brightnessMultiplier = 1f)
    {
        FranParticleSystem.iHateAI_Spawn(new FranHalleyPulseRingParticle(position,
            velocity * 0.75f, Color.Aqua * brightnessMultiplier, new Vector2(1f, 2.5f) * projectileScale * sizeMultiplier,
            rotation, 0.20f, 0.03f, 20), spawnSupportingDust: spawnSupportingDust);
        FranParticleSystem.iHateAI_Spawn(new FranHalleyPulseRingParticle(position,
            velocity * 0.40f, Color.DodgerBlue * brightnessMultiplier, new Vector2(1f, 2.5f) * projectileScale * sizeMultiplier,
            rotation, 0.10f, 0.025f, 35), spawnSupportingDust: spawnSupportingDust);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        iHateAI_EnsureConfigured();
        if (rainStage == 1)
        {
            rainTarget = target.whoAmI;
            rainNextDamage = Math.Max(1, (int)(rainNextDamage * 0.8f));
        }
        SoundEngine.PlaySound(SoundID.DD2_CrystalCartImpact with { Volume = 0.64f }, Projectile.Center);
        for (int i = 0; i < 14; i++) {
            Dust dust = Dust.NewDustPerfect(Projectile.Center, Main.rand.NextBool(3) ? 172 : 206,
                Projectile.velocity.RotatedByRandom(0.5f) * Main.rand.NextFloat(0.2f, 2.1f));
            dust.scale = Main.rand.NextFloat(1.1f, 1.9f) * Projectile.scale;
            dust.noGravity = true;
        }

        DamagingHitCount++;
        if (DamagingHitCount >= DamagingHitLimit)
            iHateAI_BeginDissipation();
    }

    public override void OnKill(int timeLeft)
    {
        if (rainStage != 1 || Main.myPlayer != Projectile.owner)
            return;
        NPC mubiao = Main.npc.IndexInRange(rainTarget) && Main.npc[rainTarget].CanBeChasedBy()
            ? Main.npc[rainTarget] : null;
        if (mubiao is null)
        {
            float closest = 2000f * 2000f;
            foreach (NPC candidate in Main.ActiveNPCs) {
                if (!candidate.CanBeChasedBy())
                    continue;
                float juli = Vector2.DistanceSquared(Projectile.Center, candidate.Center);
                if (juli < closest)
                {
                    closest = juli;
                    mubiao = candidate;
                }
            }
        }
        Vector2 xin = mubiao?.Center ?? Projectile.Center;
        Vector2 chu = xin + new Vector2(Main.rand.NextFloat(-450f, 450f),
            Main.rand.NextFloat(750f, 950f));
        iHateAI_SpawnRainLaser(Projectile.GetSource_FromThis(), Projectile.owner, chu, mubiao,
            xin, Math.Max(1, rainNextDamage), Projectile.knockBack, Projectile.CritChance, 2);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((byte)rainStage);
        writer.Write((short)rainTarget);
        writer.Write(rainNextDamage);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        rainStage = reader.ReadByte();
        rainTarget = reader.ReadInt16();
        rainNextDamage = reader.ReadInt32();
        if (rainStage > 0)
        {
            Projectile.MaxUpdates = RainMaxUpdates;
            Projectile.localAI[0] = 1f;
            Projectile.penetrate = 2;
            Projectile.Opacity = 1f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        iHateAI_DrawLaserAppearance(Projectile);
        return false;
    }

    internal static void iHateAI_DrawLaserAppearance(Projectile projectile, float sizeMultiplier = 1f,
        float brightnessMultiplier = 1f)
    {
        float tou = MathHelper.Clamp(projectile.Opacity * brightnessMultiplier, 0f, 1f);
        Vector2 fang = projectile.velocity.SafeNormalize(projectile.rotation.ToRotationVector2());
        float zhuan = fang.ToRotation();
        float boing = 0.92f + MathF.Sin(Main.GlobalTimeWrappedHourly * 18f + projectile.identity) * 0.08f;

        FranVfx.iHateAI_BeginAdditive();
        FranVfx.iHateAI_DrawShared("CL_BloomCircle", projectile.Center,
            new Color(45, 135, 255, 0) * (0.52f * tou), zhuan,
            0.48f * boing * projectile.scale * sizeMultiplier);
        FranVfx.iHateAI_DrawOriginalPixels("FranSmearForward", projectile.Center - fang * 18f * sizeMultiplier,
            new Color(65, 175, 255) * (0.48f * tou), zhuan,
            new Vector2(104f, 24f) * boing * projectile.scale * sizeMultiplier);
        FranVfx.iHateAI_DrawOriginalPixels("FranFlashFourPoint", projectile.Center + fang * 12f * sizeMultiplier,
            Color.White * (0.78f * tou), zhuan,
            new Vector2(38f, 20f) * boing * projectile.scale * sizeMultiplier);
        FranVfx.iHateAI_EndAdditive();
    }

    private void iHateAI_EnsureConfigured()
    {
        if (Projectile.localAI[0] > 0f)
            return;

        Projectile.localAI[0] = FranBalance.iHateAI_GetTelekineticLaserDamagingHits();
        Projectile.localAI[1] = DissipationAge < 0f ? 1f : 0f;
        DissipationAge = 0f;
        Projectile.penetrate = DamagingHitLimit + 1;
        Projectile.Opacity = 1f;
    }

    private void iHateAI_BeginDissipation()
    {
        if (Dissipating)
            return;

        // The extra penetrate point is deliberately non-damaging: it keeps the projectile alive
        // long enough to visibly lose momentum instead of being deleted on its final real hit.
        DissipationAge = 1f;
        Projectile.friendly = false;
        Projectile.damage = 0;
        Projectile.velocity *= 0.42f;
        Projectile.timeLeft = Math.Min(Projectile.timeLeft, 9 * Projectile.MaxUpdates);
        Projectile.netUpdate = true;
    }

    private void iHateAI_UpdateDissipation()
    {
        if (Projectile.numUpdates != 0)
            return;

        DissipationAge++;
        Projectile.velocity *= 0.62f;
        Projectile.Opacity = MathHelper.Clamp(1f - DissipationAge / 9f, 0f, 1f);
        Lighting.AddLight(Projectile.Center, Color.MediumBlue.ToVector3() * (0.24f * Projectile.Opacity));
        if (DissipationAge >= 9f)
            Projectile.Kill();
    }
}
