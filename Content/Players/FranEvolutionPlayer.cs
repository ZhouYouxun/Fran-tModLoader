using System;
using System.Collections.Generic;
using System.Linq;
using FranMod.Content.Projectiles;
using FranMod.Content.Systems;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace FranMod.Content.Players;

public sealed class FranEvolutionPlayer : ModPlayer
{
    private readonly HashSet<string> claimedBosses = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ulong> dashRefundLocks = new();
    private uint nodeMask;
    private int syncedEarnedPoints;

    private int directSequenceExpected;
    private int directSequenceHits;
    private int directSequenceTimer;
    private bool directSequenceUnhurt;
    private bool evolutionEchoReady;
    private bool hunterTempoReady;
    private int unityTimer;

    public uint NodeMask => nodeMask;
    public int EarnedPoints => syncedEarnedPoints;
    public int UsablePoints => Math.Min(EarnedPoints, FranEvolutionInfo.CurrentStagePointCap);
    public int SpentPoints => FranEvolutionInfo.iHateAI_SpentPoints(nodeMask);
    public int AvailablePoints => Math.Max(0, UsablePoints - SpentPoints);
    public bool UnityActive => unityTimer > 0 && iHateAI_HasNode(FranEvolutionNode.OneAsSword);
    public bool HunterTempoReady => hunterTempoReady && iHateAI_HasNode(FranEvolutionNode.HuntingTempo);
    public bool EvolutionEchoReady => evolutionEchoReady && iHateAI_HasNode(FranEvolutionNode.SelfEvolution);
    public bool CanAdjustEvolution => !iHateAI_IsEvolutionLockedByCombat();

    public override void Initialize()
    {
        claimedBosses.Clear();
        nodeMask = 0;
        syncedEarnedPoints = 0;
        iHateAI_ResetTransientState();
    }

    public override void SaveData(TagCompound tag)
    {
        if (nodeMask != 0)
            tag["EvolutionNodeMaskV2"] = (long)nodeMask;
    }

    public override void LoadData(TagCompound tag)
    {
        claimedBosses.Clear();
        syncedEarnedPoints = 0;
        if (!FranEvolutionInfo.SystemEnabled)
        {
            nodeMask = 0;
            iHateAI_ResetTransientState();
            return;
        }

        uint loadedMask = tag.ContainsKey("EvolutionNodeMaskV2")
            ? (uint)Math.Clamp(tag.GetLong("EvolutionNodeMaskV2"), 0L, uint.MaxValue)
            : (uint)Math.Clamp(tag.GetInt("EvolutionNodeMask"), 0, ushort.MaxValue);
        // Keep the requested allocation until this character enters a world. OnEnterWorld then
        // constrains it against that world's points, so a fresh world immediately clears an old maxed build.
        nodeMask = FranEvolutionInfo.iHateAI_NormalizeMask(loadedMask, FranEvolutionInfo.MaximumSpendablePoints);
        iHateAI_ResetTransientState();
    }

    public override void OnEnterWorld()
    {
        if (!FranEvolutionInfo.SystemEnabled)
        {
            claimedBosses.Clear();
            syncedEarnedPoints = 0;
            nodeMask = 0;
            iHateAI_ResetTransientState();
            return;
        }

        if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            FranModMain.iHateAI_SendEvolutionProfile(this);
        else if (Main.netMode != NetmodeID.MultiplayerClient)
            FranEvolutionBossSystem.iHateAI_RefreshPlayerFromCurrentWorld(this);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (!FranEvolutionInfo.SystemEnabled || Main.netMode != NetmodeID.Server || toWho == Player.whoAmI)
            return;
        int ignoreClient = toWho < 0 ? Player.whoAmI : fromWho;
        FranModMain.iHateAI_SendEvolutionState(Player.whoAmI, nodeMask, EarnedPoints,
            null, toWho, ignoreClient);
    }

    public override void PostUpdateEquips()
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return;

        FranPlayer fran = Player.GetModPlayer<FranPlayer>();
        if (!fran.FranMode && !fran.HasShiFu)
            return;

        if (iHateAI_HasNode(FranEvolutionNode.ArcaneCirculation))
            Player.manaCost = Math.Max(0.1f, Player.manaCost -
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionArcaneManaCostReduction),
                    FranBalance.EvolutionArcaneManaCostReduction));
        if (iHateAI_HasNode(FranEvolutionNode.FelineReflex))
            Player.moveSpeed += FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionFelineMoveSpeedBonus),
                FranBalance.EvolutionFelineMoveSpeedBonus);
        if (iHateAI_HasNode(FranEvolutionNode.SharedMana))
            Player.statManaMax2 += FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionSharedManaBonus),
                FranBalance.EvolutionSharedManaBonus);
        if (iHateAI_HasNode(FranEvolutionNode.HarmonicGuard))
        {
            Player.statDefense += FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionHarmonicGuardDefense),
                FranBalance.EvolutionHarmonicGuardDefense);
            Player.endurance += FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionHarmonicGuardEndurance),
                FranBalance.EvolutionHarmonicGuardEndurance);
        }
        if (iHateAI_HasNode(FranEvolutionNode.SynchronizedVolley))
            Player.GetDamage<MagicDamageClass>() +=
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSynchronizedMagicDamageBonus),
                    FranBalance.EvolutionSynchronizedMagicDamageBonus);
        if (iHateAI_HasNode(FranEvolutionNode.EternalContract))
        {
            Player.GetDamage<GenericDamageClass>() +=
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionEternalGenericDamageBonus),
                    FranBalance.EvolutionEternalGenericDamageBonus);
            Player.statManaMax2 += FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionEternalManaBonus),
                FranBalance.EvolutionEternalManaBonus);
            Player.statDefense += FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionEternalDefense),
                FranBalance.EvolutionEternalDefense);
        }
    }

    public override void PostUpdate()
    {
        if (directSequenceTimer > 0 && --directSequenceTimer == 0)
            iHateAI_ResetDirectSequence();
        if (unityTimer > 0)
            unityTimer--;

        if (dashRefundLocks.Count > 0 && Main.GameUpdateCount % 120 == 0)
        {
            ulong now = Main.GameUpdateCount;
            foreach (int npcIndex in dashRefundLocks.Where(pair => pair.Value <= now).Select(pair => pair.Key).ToArray())
                dashRefundLocks.Remove(npcIndex);
        }
    }

    public override void OnRespawn() => iHateAI_ResetTransientState();

    public override void OnHurt(Player.HurtInfo info)
    {
        directSequenceUnhurt = false;
        unityTimer = 0;
    }

    public bool iHateAI_HasNode(FranEvolutionNode node) =>
        FranEvolutionInfo.SystemEnabled && FranEvolutionInfo.iHateAI_HasNode(nodeMask, node);

    public FranEvolutionUnlockFailure iHateAI_GetUnlockFailure(FranEvolutionNode node)
    {
        FranEvolutionNodeDefinition definition = FranEvolutionInfo.iHateAI_Get(node);
        if (definition is null)
            return FranEvolutionUnlockFailure.InvalidNode;
        if (iHateAI_HasNode(node))
            return FranEvolutionUnlockFailure.AlreadyUnlocked;
        if (definition.Prerequisite != FranEvolutionNode.None && !iHateAI_HasNode(definition.Prerequisite))
            return FranEvolutionUnlockFailure.MissingPrerequisite;
        if (FranSkillInfo.CurrentStage < definition.RequiredStage)
            return FranEvolutionUnlockFailure.StageLocked;
        if (AvailablePoints < definition.Cost)
            return FranEvolutionUnlockFailure.NotEnoughPoints;
        if (iHateAI_IsEvolutionLockedByCombat())
            return FranEvolutionUnlockFailure.InCombat;
        return FranEvolutionUnlockFailure.None;
    }

    public void iHateAI_RequestUnlock(FranEvolutionNode node)
    {
        if (!FranEvolutionInfo.SystemEnabled || !FranEvolutionInfo.iHateAI_IsValid(node))
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            FranModMain.iHateAI_SendEvolutionUnlockRequest(node);
        else
            iHateAI_TryUnlockAuthoritative(node);
    }

    public void iHateAI_RequestReset()
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            FranModMain.iHateAI_SendEvolutionResetRequest();
        else
            iHateAI_TryResetAuthoritative();
    }

    internal bool iHateAI_TryUnlockAuthoritative(FranEvolutionNode node)
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return false;

        if (iHateAI_GetUnlockFailure(node) != FranEvolutionUnlockFailure.None)
            return false;
        nodeMask |= FranEvolutionInfo.iHateAI_Bit(node);
        iHateAI_AnnounceNewNodes(FranEvolutionInfo.iHateAI_Bit(node));
        if (Main.netMode == NetmodeID.Server)
            FranModMain.iHateAI_BroadcastEvolutionState(Player);
        return true;
    }

    internal bool iHateAI_TryResetAuthoritative()
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return false;

        if (nodeMask == 0 || iHateAI_IsEvolutionLockedByCombat())
            return false;
        nodeMask = 0;
        iHateAI_ResetTransientState();
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.65f, Pitch = -0.08f });
        if (Main.netMode == NetmodeID.Server)
            FranModMain.iHateAI_BroadcastEvolutionState(Player);
        return true;
    }

    internal IReadOnlyCollection<string> iHateAI_GetClaimedBosses() => claimedBosses;

    internal void iHateAI_MergeClientProfile(IEnumerable<string> bossKeys, uint requestedMask)
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return;

        // Boss claims sent by a character are deliberately ignored. The server's current world is authoritative.
        FranEvolutionBossSystem.iHateAI_RefreshPlayerFromCurrentWorld(this);
        nodeMask = FranEvolutionInfo.iHateAI_NormalizeMask(requestedMask,
            Math.Min(syncedEarnedPoints, FranEvolutionInfo.CurrentStagePointCap));
        iHateAI_ResetTransientState();
    }

    internal bool iHateAI_ApplyWorldProgress(IEnumerable<string> worldBosses)
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return false;

        uint oldMask = nodeMask;
        int oldEarnedPoints = syncedEarnedPoints;
        bool claimsChanged = !claimedBosses.SetEquals(worldBosses);

        if (claimsChanged)
        {
            claimedBosses.Clear();
            foreach (string key in worldBosses) {
                if (claimedBosses.Count >= FranEvolutionInfo.MaximumClaimedBosses)
                    break;
                if (FranEvolutionBossSystem.iHateAI_IsValidBossKey(key))
                    claimedBosses.Add(key);
            }
        }

        syncedEarnedPoints = FranEvolutionBossSystem.iHateAI_CalculateEarnedPoints(claimedBosses);
        nodeMask = FranEvolutionInfo.iHateAI_NormalizeMask(nodeMask,
            Math.Min(syncedEarnedPoints, FranEvolutionInfo.CurrentStagePointCap));
        if (nodeMask == 0 && oldMask != 0)
            iHateAI_ResetTransientState();
        return claimsChanged || syncedEarnedPoints != oldEarnedPoints || nodeMask != oldMask;
    }

    internal void iHateAI_ReceiveEvolutionState(uint receivedMask, int receivedEarnedPoints,
        IReadOnlyCollection<string> receivedClaims)
    {
        if (!FranEvolutionInfo.SystemEnabled)
            return;

        uint oldMask = nodeMask;
        syncedEarnedPoints = Math.Clamp(receivedEarnedPoints, 0, ushort.MaxValue);
        if (receivedClaims is not null)
        {
            claimedBosses.Clear();
            foreach (string key in receivedClaims)
                if (FranEvolutionBossSystem.iHateAI_IsValidBossKey(key) &&
                    claimedBosses.Count < FranEvolutionInfo.MaximumClaimedBosses)
                    claimedBosses.Add(key);
            syncedEarnedPoints = FranEvolutionBossSystem.iHateAI_CalculateEarnedPoints(claimedBosses);
        }
        nodeMask = FranEvolutionInfo.iHateAI_NormalizeMask(receivedMask,
            Math.Min(syncedEarnedPoints, FranEvolutionInfo.CurrentStagePointCap));
        uint newBits = nodeMask & ~oldMask;
        if (newBits != 0)
            iHateAI_AnnounceNewNodes(newBits);
        if (nodeMask == 0 && oldMask != 0)
            iHateAI_ResetTransientState();
    }

    public int ComboResetDuration => iHateAI_HasNode(FranEvolutionNode.SharedVision)
        ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionComboResetSharedVisionFrames),
            FranBalance.EvolutionComboResetSharedVisionFrames)
        : iHateAI_HasNode(FranEvolutionNode.MindSync)
            ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionComboResetMindSyncFrames),
                FranBalance.EvolutionComboResetMindSyncFrames)
            : FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionComboResetBaseFrames),
                FranBalance.EvolutionComboResetBaseFrames);

    public int AnalysisArmorPenetration => iHateAI_HasNode(FranEvolutionNode.DeeperAnalysis)
        ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionDeeperAnalysisArmorPenetration),
            FranBalance.EvolutionDeeperAnalysisArmorPenetration)
        : FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionAnalysisArmorPenetration),
            FranBalance.EvolutionAnalysisArmorPenetration);

    public float EvolutionEchoDamageMultiplier => iHateAI_HasNode(FranEvolutionNode.DeeperAnalysis)
        ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionDeeperEchoDamageMultiplier),
            FranBalance.EvolutionDeeperEchoDamageMultiplier)
        : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionEchoDamageMultiplier),
            FranBalance.EvolutionEchoDamageMultiplier);

    public int DashCooldownTicks => !iHateAI_HasNode(FranEvolutionNode.CatStep)
        ? FranBalance.iHateAI_GetInt(nameof(FranBalance.DashBaseCooldownFrames), FranBalance.DashBaseCooldownFrames)
        : iHateAI_HasNode(FranEvolutionNode.BlackCatAwakening)
            ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionAwakeningDashCooldownFrames),
                FranBalance.EvolutionAwakeningDashCooldownFrames)
            : iHateAI_HasNode(FranEvolutionNode.FelineReflex)
                ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionFelineReflexDashCooldownFrames),
                    FranBalance.EvolutionFelineReflexDashCooldownFrames)
                : FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionCatStepDashCooldownFrames),
                    FranBalance.EvolutionCatStepDashCooldownFrames);

    public float DashSpeedMultiplier => 1f + (iHateAI_HasNode(FranEvolutionNode.SkyHunter)
        ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSkyHunterDashSpeedBonus),
            FranBalance.EvolutionSkyHunterDashSpeedBonus) : 0f) +
        (iHateAI_HasNode(FranEvolutionNode.BlackCatAwakening)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionAwakeningDashSpeedBonus),
                FranBalance.EvolutionAwakeningDashSpeedBonus) : 0f);

    public float DashImpactDamageMultiplier =>
        1f +
        (iHateAI_HasNode(FranEvolutionNode.PredatorSight)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionPredatorDashDamageBonus),
                FranBalance.EvolutionPredatorDashDamageBonus) : 0f) +
        (iHateAI_HasNode(FranEvolutionNode.BlackCatAwakening)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionAwakeningDashDamageBonus),
                FranBalance.EvolutionAwakeningDashDamageBonus) : 0f);

    public int DashImmunityBonus => iHateAI_HasNode(FranEvolutionNode.PhantomStep)
        ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionPhantomStepImmunityFrames),
            FranBalance.EvolutionPhantomStepImmunityFrames) : 0;

    public bool AcceleratedUltimateCharge => iHateAI_HasNode(FranEvolutionNode.LimitResonance);

    public float BladeReachMultiplier
    {
        get
        {
            float multiplier = iHateAI_HasNode(FranEvolutionNode.EdgeCalibration)
                ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionEdgeReachMultiplier),
                    FranBalance.EvolutionEdgeReachMultiplier) : 1f;
            if (iHateAI_HasNode(FranEvolutionNode.ArcaneCirculation))
                multiplier *= FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionArcaneReachMultiplier),
                    FranBalance.EvolutionArcaneReachMultiplier);
            if (UnityActive)
                multiplier *= iHateAI_HasNode(FranEvolutionNode.MutualGrowth)
                    ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionMutualUnityReachMultiplier),
                        FranBalance.EvolutionMutualUnityReachMultiplier)
                    : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionUnityReachMultiplier),
                        FranBalance.EvolutionUnityReachMultiplier);
            return multiplier;
        }
    }

    public float iHateAI_ConsumeSwingDurationMultiplier(int combo)
    {
        float multiplier = 1f;
        if (combo == 3 && iHateAI_HasNode(FranEvolutionNode.SharedRhythm))
            multiplier *= FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSharedRhythmFinisherDuration),
                FranBalance.EvolutionSharedRhythmFinisherDuration);
        if (UnityActive)
            multiplier /= iHateAI_HasNode(FranEvolutionNode.MutualGrowth)
                ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionMutualUnityReachMultiplier),
                    FranBalance.EvolutionMutualUnityReachMultiplier)
                : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionUnityReachMultiplier),
                    FranBalance.EvolutionUnityReachMultiplier);
        if (HunterTempoReady)
        {
            hunterTempoReady = false;
            multiplier *= iHateAI_HasNode(FranEvolutionNode.BlackCatAwakening)
                ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionAwakeningHunterTempoDuration),
                    FranBalance.EvolutionAwakeningHunterTempoDuration)
                : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionHunterTempoDuration),
                    FranBalance.EvolutionHunterTempoDuration);
        }
        return multiplier;
    }

    public float iHateAI_DirectSwordDamageMultiplier(int combo)
    {
        float multiplier = iHateAI_HasNode(FranEvolutionNode.SwordSaintReasoning)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSwordSaintDamageMultiplier),
                FranBalance.EvolutionSwordSaintDamageMultiplier) : 1f;
        if (!iHateAI_HasNode(FranEvolutionNode.ComboCalculation) || combo != directSequenceExpected ||
            directSequenceTimer <= 0 || directSequenceHits <= 0)
            return multiplier;
        float stepBonus = iHateAI_HasNode(FranEvolutionNode.SwordSaintReasoning)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSwordSaintSequenceDamagePerHit),
                FranBalance.EvolutionSwordSaintSequenceDamagePerHit)
            : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSequenceDamagePerHit),
                FranBalance.EvolutionSequenceDamagePerHit);
        int maximumHits = FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionMaximumSequenceDamageHits),
            FranBalance.EvolutionMaximumSequenceDamageHits);
        return multiplier * (1f + Math.Min(maximumHits, directSequenceHits) * stepBonus);
    }

    public void iHateAI_RegisterDirectSwordHit(int combo)
    {
        int sequenceWindow = ComboResetDuration;
        if (combo == 0)
        {
            directSequenceExpected = 1;
            directSequenceHits = 1;
            directSequenceTimer = sequenceWindow;
            directSequenceUnhurt = true;
            return;
        }

        if (directSequenceTimer <= 0 || combo != directSequenceExpected)
        {
            iHateAI_ResetDirectSequence();
            return;
        }

        directSequenceHits++;
        directSequenceTimer = sequenceWindow;
        if (combo < 3)
        {
            directSequenceExpected = combo + 1;
            return;
        }

        if (iHateAI_HasNode(FranEvolutionNode.SelfEvolution))
            evolutionEchoReady = true;
        if (iHateAI_HasNode(FranEvolutionNode.OneAsSword) && directSequenceUnhurt)
            unityTimer = (iHateAI_HasNode(FranEvolutionNode.MutualGrowth)
                ? FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionMutualUnityDurationSeconds),
                    FranBalance.EvolutionMutualUnityDurationSeconds)
                : FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionUnityDurationSeconds),
                    FranBalance.EvolutionUnityDurationSeconds)) * 60;
        iHateAI_ResetDirectSequence(keepUnhurtFlag: true);
    }

    public bool iHateAI_TryConsumeEvolutionEcho()
    {
        if (!EvolutionEchoReady)
            return false;
        evolutionEchoReady = false;
        return true;
    }

    public void iHateAI_ApplyDashHit(NPC target)
    {
        if (iHateAI_HasNode(FranEvolutionNode.HuntingTempo))
            hunterTempoReady = true;
        if (!iHateAI_HasNode(FranEvolutionNode.EvolvedFootwork) || target is null || !target.active)
            return;

        ulong now = Main.GameUpdateCount;
        if (dashRefundLocks.TryGetValue(target.whoAmI, out ulong lockedUntil) && lockedUntil > now)
            return;
        dashRefundLocks[target.whoAmI] = now + (ulong)Math.Max(0,
            FranBalance.iHateAI_GetInt(nameof(FranBalance.EvolutionDashRefundTargetLockFrames),
                FranBalance.EvolutionDashRefundTargetLockFrames));

        FranPlayer fran = Player.GetModPlayer<FranPlayer>();
        float remainingMultiplier = iHateAI_HasNode(FranEvolutionNode.BlackCatAwakening)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionAwakeningDashRefundRemainingMultiplier),
                FranBalance.EvolutionAwakeningDashRefundRemainingMultiplier)
            : FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionDashRefundRemainingMultiplier),
                FranBalance.EvolutionDashRefundRemainingMultiplier);
        fran.DashCooldown = Math.Max(0, (int)MathF.Ceiling(fran.DashCooldown * remainingMultiplier));
    }

    public void iHateAI_ApplyResonantPull(NPC target, Vector2 bladeTip)
    {
        if (!iHateAI_HasNode(FranEvolutionNode.ResonantPull) || Main.netMode == NetmodeID.MultiplayerClient ||
            target is null || !target.active || target.boss || target.knockBackResist <= 0f)
            return;

        Vector2 offset = bladeTip - target.Center;
        float distance = offset.Length();
        if (distance < 12f)
            return;
        float resonanceStrength = iHateAI_HasNode(FranEvolutionNode.SoulBridge)
            ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionSoulBridgePullMultiplier),
                FranBalance.EvolutionSoulBridgePullMultiplier) : 1f;
        float speed = Math.Min(
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionResonantPullSpeed),
                    FranBalance.EvolutionResonantPullSpeed) * resonanceStrength,
                distance * FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionResonantPullDistanceRatio),
                    FranBalance.EvolutionResonantPullDistanceRatio) * resonanceStrength) *
            MathHelper.Clamp(target.knockBackResist, 0.25f, 1f);
        target.velocity += offset.SafeNormalize(Vector2.Zero) * speed;
        float speedCap = FranBalance.iHateAI_GetFloat(nameof(FranBalance.EvolutionResonantPullSpeedCap),
            FranBalance.EvolutionResonantPullSpeedCap);
        if (target.velocity.LengthSquared() > speedCap * speedCap)
            target.velocity = target.velocity.SafeNormalize(Vector2.UnitY) * speedCap;
        target.netUpdate = true;
    }

    private bool iHateAI_IsEvolutionLockedByCombat() {
        if (Player.dead || Player.GetModPlayer<FranPlayer>().UltimateActive)
            return true;
        const float bossLockDistanceSquared = 3200f * 3200f;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.boss && Vector2.DistanceSquared(npc.Center, Player.Center) <= bossLockDistanceSquared)
                return true;
        return false;
    }

    private void iHateAI_AnnounceNewNodes(uint newBits)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;
        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.58f, Pitch = 0.24f }, Player.Center);
        FranEvolutionBranch firstBranch = FranEvolutionBranch.ShiFu;
        bool foundBranch = false;
        for (int i = 0; i < FranEvolutionInfo.Count; i++) {
            if ((newBits & (1u << i)) == 0)
                continue;
            string name = Language.GetTextValue($"Mods.Fran.Evolution.Nodes.{(FranEvolutionNode)i}.DisplayName");
            FranEvolutionBranch branch = FranEvolutionInfo.iHateAI_Get((FranEvolutionNode)i).Branch;
            if (!foundBranch)
            {
                firstBranch = branch;
                foundBranch = true;
            }
            CombatText.NewText(Player.Hitbox, FranEvolutionInfo.iHateAI_BranchColor(branch),
                Language.GetTextValue("Mods.Fran.Evolution.NodeUnlocked", name));
        }
        if (foundBranch)
            Projectile.NewProjectile(Player.GetSource_Misc("FranEvolutionUnlock"), Player.Center, Vector2.Zero,
                ModContent.ProjectileType<FranEvolutionUnlockSigil>(), 0, 0f, Player.whoAmI, (int)firstBranch);
    }

    private void iHateAI_ResetDirectSequence(bool keepUnhurtFlag = false) {
        directSequenceExpected = 0;
        directSequenceHits = 0;
        directSequenceTimer = 0;
        if (!keepUnhurtFlag)
            directSequenceUnhurt = false;
    }

    private void iHateAI_ResetTransientState()
    {
        iHateAI_ResetDirectSequence();
        evolutionEchoReady = false;
        hunterTempoReady = false;
        unityTimer = 0;
        dashRefundLocks.Clear();
    }
}
