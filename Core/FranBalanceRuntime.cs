using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.GameContent.Events;

namespace FranMod.Core;

public enum FranProgressionMilestone
{
    Initial,
    KingSlime,
    EyeOfCthulhu,
    EaterOfWorlds,
    BrainOfCthulhu,
    AnyEvilBoss,
    QueenBee,
    Deerclops,
    Skeletron,
    DarkMage,
    WallOfFlesh,
    QueenSlime,
    Destroyer,
    Twins,
    SkeletronPrime,
    AnyMechanicalBoss,
    AnyTwoMechanicalBosses,
    Ogre,
    AllMechanicalBosses,
    Plantera,
    Golem,
    DukeFishron,
    EmpressOfLight,
    LunaticCultist,
    Betsy,
    MoonLord
}

/// <summary>FranBalance.cs 的内部接线与其余固定战斗参数。</summary>
public static partial class FranBalance
{
    // 技术容量只负责存档和联机包的固定长度，不代表实际可用槽位。
    // 实际槽位由下方 TacticSlotProgression 决定，月亮领主后开放最终第四格。
    public static int TacticStorageCapacity = 4;

    // 这四档只用于魔石回廊的人物成长判定，不再用来拼接战术解锁文字。
    public static object[,] TacticStageProgression =
    {
        { FranProgressionMilestone.Initial,                 1 }, // 第一阶段：开局
        { FranProgressionMilestone.Skeletron,               2 }, // 第二阶段：骷髅王后
        { FranProgressionMilestone.WallOfFlesh,             3 }, // 第三阶段：血肉墙后
        { FranProgressionMilestone.AllMechanicalBosses,     4 }  // 第四阶段：机械三王全部击败
    };

    // =====================================================================
    // 基础剑术与弗兰固有属性
    // =====================================================================
    public static float ShiFuKnockback = 7f;                // 师父基础击退
    public static float FranMeleeDamageBonus = 0.10f;         // 弗兰模式：近战伤害 +10%
    public static float FranMeleeAttackSpeedBonus = 0.10f;    // 弗兰模式：近战攻速 +10%

    public static float[] ComboDamageMultipliers =
    {
        1.00f, // 第一剑：横斩
        1.20f, // 第二剑：回旋
        1.00f, // 第三剑：重斩
        1.20f  // 第四剑：定向推出
    };

    public static float[] ComboBaseDurationFrames =
    {
        21f, // 第一剑
        22f, // 第二剑
        19f, // 第三剑
        15f  // 第四剑：定向推出并收回；原 22 帧压缩约 32%，强化终结节奏
    };

    // =====================================================================
    // 冲刺与黑天虎大招
    // =====================================================================
    public static int DashDurationFrames = 12;                 // 主动冲刺持续时间
    public static float DashBaseSpeed = 16f;                   // 主动冲刺基础速度
    public static float iHateAI_GetDashProgressionSpeedMultiplier()
    {
        float multiplier = 0.70f;
        foreach ((FranProgressionMilestone milestone, float candidate) in
                 FranBalanceSource.iHateAI_GetEnumFloatTable<FranProgressionMilestone>(
                     nameof(DashSpeedProgression), DashSpeedProgression))
        {
            if (iHateAI_IsMilestoneCompleted(milestone))
                multiplier = Math.Max(multiplier, candidate);
        }
        return Math.Max(0.05f, multiplier);
    }
    public static int DashBaseCooldownFrames = 50;             // 未投入猫步时的基础冷却

    // 魔石回廊：以下是现有进化节点给予的实战数值，节点关系本身仍由 FranEvolution 定义。
    public static float EvolutionArcaneManaCostReduction = 0.08f;       // 魔力循环：魔力消耗降低
    public static float EvolutionFelineMoveSpeedBonus = 0.05f;          // 猫科反射：移动速度
    public static int EvolutionSharedManaBonus = 20;                    // 共享魔力：最大魔力
    public static int EvolutionHarmonicGuardDefense = 3;                // 和谐守护：防御
    public static float EvolutionHarmonicGuardEndurance = 0.02f;        // 和谐守护：减伤
    public static float EvolutionSynchronizedMagicDamageBonus = 0.06f;  // 同步齐射：魔法伤害
    public static float EvolutionEternalGenericDamageBonus = 0.05f;     // 永恒契约：全伤害
    public static int EvolutionEternalManaBonus = 20;                   // 永恒契约：最大魔力
    public static int EvolutionEternalDefense = 3;                      // 永恒契约：防御
    public static int EvolutionComboResetBaseFrames = 70;               // 基础连段保留时间
    public static int EvolutionComboResetMindSyncFrames = 105;          // 心灵同步后的连段保留时间
    public static int EvolutionComboResetSharedVisionFrames = 125;      // 共享视野后的连段保留时间
    public static int EvolutionAnalysisArmorPenetration = 12;           // 魔石分析：护甲穿透
    public static int EvolutionDeeperAnalysisArmorPenetration = 18;     // 深层分析：护甲穿透
    public static float EvolutionEchoDamageMultiplier = 0.50f;          // 自我进化回声斩倍率
    public static float EvolutionDeeperEchoDamageMultiplier = 0.70f;    // 深层分析后的回声斩倍率
    public static int EvolutionCatStepDashCooldownFrames = 42;          // 猫步：冲刺冷却
    public static int EvolutionFelineReflexDashCooldownFrames = 38;     // 猫科反射：冲刺冷却
    public static int EvolutionAwakeningDashCooldownFrames = 34;        // 黑猫觉醒：冲刺冷却
    public static float EvolutionSkyHunterDashSpeedBonus = 0.10f;       // 天空猎手：冲刺速度
    public static float EvolutionAwakeningDashSpeedBonus = 0.05f;       // 黑猫觉醒：额外冲刺速度
    public static float EvolutionPredatorDashDamageBonus = 0.20f;       // 捕食视野：冲刺伤害
    public static float EvolutionAwakeningDashDamageBonus = 0.10f;      // 黑猫觉醒：额外冲刺伤害
    public static int EvolutionPhantomStepImmunityFrames = 4;           // 幻影步：额外无敌帧
    public static int EvolutionUltimateChargePulseInterval = 5;         // 极限共鸣：每隔多少帧追加充能
    public static int EvolutionUltimateChargePulseAmount = 2;           // 极限共鸣：该帧获得的充能量
    public static float EvolutionEdgeReachMultiplier = 1.06f;           // 刃口校准：剑身触及范围
    public static float EvolutionArcaneReachMultiplier = 1.04f;         // 魔力循环：额外范围
    public static float EvolutionUnityReachMultiplier = 1.10f;          // 人剑合一：范围
    public static float EvolutionMutualUnityReachMultiplier = 1.12f;    // 相互成长后的人剑合一范围
    public static float EvolutionSharedRhythmFinisherDuration = 0.88f;  // 共享节奏：第四剑耗时倍率
    public static float EvolutionHunterTempoDuration = 0.88f;           // 狩猎节奏：下一剑耗时倍率
    public static float EvolutionAwakeningHunterTempoDuration = 0.82f;  // 黑猫觉醒后的狩猎节奏倍率
    public static float EvolutionSwordSaintDamageMultiplier = 1.06f;    // 剑圣推演：师父本体伤害
    public static float EvolutionSequenceDamagePerHit = 0.03f;          // 连段计算：每次连续命中增伤
    public static float EvolutionSwordSaintSequenceDamagePerHit = 0.04f;// 剑圣推演后的每次连续命中增伤
    public static int EvolutionMaximumSequenceDamageHits = 3;           // 连段计算最多计入几次命中
    public static int EvolutionUnityDurationSeconds = 5;                // 人剑合一持续秒数
    public static int EvolutionMutualUnityDurationSeconds = 7;          // 相互成长后持续秒数
    public static int EvolutionDashRefundTargetLockFrames = 180;        // 同一敌人的冲刺返还锁
    public static float EvolutionDashRefundRemainingMultiplier = 0.40f;// 进化步法：剩余冷却倍率
    public static float EvolutionAwakeningDashRefundRemainingMultiplier = 0.25f; // 黑猫觉醒后倍率
    public static float EvolutionResonantPullSpeed = 5f;                // 共鸣牵引基础速度
    public static float EvolutionResonantPullDistanceRatio = 0.08f;     // 共鸣牵引按距离换算的速度
    public static float EvolutionSoulBridgePullMultiplier = 1.40f;      // 灵魂桥接：牵引强化
    public static float EvolutionResonantPullSpeedCap = 12f;            // 共鸣牵引速度上限

    public static int UltimateChargeDurationFrames = 5400;     // 潜在能力解放，90 秒冷却
    // 大招伤害与出刀节奏集中在 FranBalance.cs 的黑天虎大招区域。

    // =====================================================================
    // 魔石回廊点数上限与念动飞行
    // =====================================================================
    public static object[,] EvolutionPointCapProgression =
    {
        { FranProgressionMilestone.Initial,                 12 }, // 开局
        { FranProgressionMilestone.Skeletron,               18 }, // 骷髅王后
        { FranProgressionMilestone.WallOfFlesh,             28 }, // 血肉墙后
        { FranProgressionMilestone.AllMechanicalBosses,     40 }, // 机械三王后
        { FranProgressionMilestone.Golem,                   47 }, // 石巨人后
        { FranProgressionMilestone.MoonLord,                51 }  // 月亮领主后
    };

    public static object[,] FlightTierProgression =
    {
        { FranProgressionMilestone.WallOfFlesh,              1 }, // 肉后：第一档念动飞行
        { FranProgressionMilestone.AllMechanicalBosses,      2 }, // 机械三王后：第二档
        { FranProgressionMilestone.Plantera,                 3 }, // 世纪之花后：第三档并获得下悬停
        { FranProgressionMilestone.Golem,                    4 }  // 石巨人后：第四档
    };

    public static int[] FlightTimeFrames = { 100, 130, 160, 180 };
    public static float[] FlightRunSpeed = { 7f, 8f, 9f, 9.75f };
    public static float[] FlightAcceleration = { 1.15f, 1.65f, 2.15f, 2.5f };
    public static bool[] FlightHasDownHover = { false, false, true, true };
    public static float[] FlightDownHoverSpeed = { 0f, 0f, 8f, 9f };
    public static float[] FlightDownHoverAcceleration = { 0f, 0f, 5f, 6f };
    public static FranProgressionMilestone InfiniteFlightMilestone = FranProgressionMilestone.EmpressOfLight;

    public static int iHateAI_GetBaseDamage()
    {
        Player ren = Main.myPlayer >= 0 && Main.myPlayer < Main.maxPlayers
            ? Main.player[Main.myPlayer]
            : null;
        return iHateAI_GetBaseDamage(ren);
    }

    public static int iHateAI_GetBaseDamage(Player player)
    {
        return iHateAI_GetProgressionBaseDamage();
    }

    public static int iHateAI_GetProgressionBaseDamage()
    {
        iHateAI_GetCurrentCoreProgression(out int damage, out _, out _);
        return damage;
    }

    public static int iHateAI_GetInitialBaseDamage()
    {
        foreach ((FranProgressionMilestone milestone, int damage, float _, int _) in
                 FranBalanceSource.iHateAI_GetCoreProgressionTable())
            if (milestone == FranProgressionMilestone.Initial)
                return Math.Max(1, damage);
        return 1;
    }

    // Column five follows the current milestone, allowing lower early and higher late ratios.
    public static float iHateAI_GetDiscDamageMultiplier()
    {
        float bei = 1f;
        int bestRank = -1;
        foreach (var entry in FranBalanceSource.iHateAI_GetCoreDiscColumnTable(4)) {
            int rank = iHateAI_GetDamageProgressionRank(entry.Milestone);
            if (iHateAI_IsMilestoneCompleted(entry.Milestone) && rank >= bestRank)
            {
                bestRank = rank;
                bei = entry.Value;
            }
        }
        return Math.Max(0f, bei);
    }

    // -1 disables the leash. This is a world-space distance, independent of blade size.
    public static float iHateAI_GetDiscDistanceLimit()
    {
        float juli = 240f;
        int bestRank = -1;
        foreach (var entry in FranBalanceSource.iHateAI_GetCoreDiscColumnTable(5)) {
            int rank = iHateAI_GetDamageProgressionRank(entry.Milestone);
            if (iHateAI_IsMilestoneCompleted(entry.Milestone) && rank >= bestRank)
            {
                bestRank = rank;
                juli = entry.Value;
            }
        }
        return juli < 0f ? float.PositiveInfinity : Math.Max(0f, juli);
    }

    public static float iHateAI_GetCoreSizeMultiplier()
    {
        iHateAI_GetCurrentCoreProgression(out _, out float sizeMultiplier, out _);
        return sizeMultiplier;
    }

    public static int iHateAI_GetDashDamage()
    {
        iHateAI_GetCurrentCoreProgression(out _, out _, out int dashDamage);
        return dashDamage;
    }

    public static float iHateAI_GetCurrentDamageMultiplier() =>
        iHateAI_GetBaseDamage() / (float)Math.Max(1, iHateAI_GetInitialBaseDamage());

    private static void iHateAI_GetCurrentCoreProgression(out int damage, out float sizeMultiplier, out int dashDamage)
    {
        damage = iHateAI_GetInitialBaseDamageFallback();
        sizeMultiplier = iHateAI_GetInitialCoreSizeFallback();
        dashDamage = iHateAI_GetInitialDashDamageFallback();
        int bestRank = -1;
        var progression = FranBalanceSource.iHateAI_GetCoreProgressionTable();
        foreach ((FranProgressionMilestone milestone, int candidateDamage, float candidateSize,
                     int candidateDashDamage) in progression)
        {
            int rank = iHateAI_GetDamageProgressionRank(milestone);
            if (!iHateAI_IsMilestoneCompleted(milestone) || rank < bestRank)
                continue;
            bestRank = rank;
            damage = Math.Max(1, candidateDamage);
            sizeMultiplier = Math.Max(0.1f, candidateSize);
            dashDamage = Math.Max(1, candidateDashDamage);
        }

        // A later stage cannot fall below an earlier point on the configured damage curve,
        // even if bosses were skipped or the source table was reordered during tuning.
        foreach (var entry in progression) {
            int rank = iHateAI_GetDamageProgressionRank(entry.Milestone);
            if (rank >= 0 && rank <= bestRank)
                damage = Math.Max(damage, entry.Damage);
        }

        // 月亮领主后允许一个可选大型模组提供额外数值成长；战术解锁和槽位不受影响。
        iHateAI_ApplyOptionalPostMoonLordProgression(ref damage, ref dashDamage);
    }

    private static int iHateAI_GetInitialBaseDamageFallback() {
        for (int row = 0; row < CoreProgression.GetLength(0); row++)
            if (CoreProgression[row, 0] is FranProgressionMilestone.Initial && CoreProgression[row, 1] is int value)
                return Math.Max(1, value);
        return 1;
    }

    private static float iHateAI_GetInitialCoreSizeFallback() {
        for (int row = 0; row < CoreProgression.GetLength(0); row++)
            if (CoreProgression[row, 0] is FranProgressionMilestone.Initial &&
                CoreProgression[row, 2] is float value)
                return Math.Max(0.1f, value);
        return 1f;
    }

    private static int iHateAI_GetInitialDashDamageFallback() {
        for (int row = 0; row < CoreProgression.GetLength(0); row++)
            if (CoreProgression[row, 0] is FranProgressionMilestone.Initial &&
                CoreProgression[row, 3] is int value)
                return Math.Max(1, value);
        return iHateAI_GetInitialBaseDamageFallback();
    }

    public static bool iHateAI_IsTacticUnlocked(FranSkill skill)
    {
        if (!FranSkillInfo.iHateAI_IsRealSkill(skill)) return false;
        foreach ((FranSkill candidate, FranProgressionMilestone milestone) in
                 FranBalanceSource.iHateAI_GetEnumEnumTable<FranSkill, FranProgressionMilestone>(
                     nameof(TacticUnlockProgression), TacticUnlockProgression))
            if (candidate == skill)
                return iHateAI_IsMilestoneCompleted(milestone);
        return false;
    }

    public static int iHateAI_GetCurrentTacticStage() =>
        iHateAI_GetHighestCompletedValue(nameof(TacticStageProgression), TacticStageProgression, 1, 1, 4);

    public static int iHateAI_GetAvailableTacticSlots() =>
        iHateAI_GetHighestCompletedValue(nameof(TacticSlotProgression), TacticSlotProgression, 1, 0,
            Math.Max(1, TacticStorageCapacity));

    public static int iHateAI_GetMaximumTacticSlots()
    {
        int maximum = 1;
        foreach ((FranProgressionMilestone _, int count) in
                 FranBalanceSource.iHateAI_GetEnumIntTable<FranProgressionMilestone>(
                     nameof(TacticSlotProgression), TacticSlotProgression))
            maximum = Math.Max(maximum, count);
        return Math.Clamp(maximum, 1, Math.Max(1, TacticStorageCapacity));
    }

    public static int iHateAI_GetTacticCooldown(FranSkill skill) =>
        iHateAI_GetArrayValue(nameof(TacticCooldownFrames), TacticCooldownFrames, (int)skill, 0);

    public static float iHateAI_GetTelekineticCoreSpeedMultiplier() => !iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh)
        ? iHateAI_GetFloat(nameof(TelekineticCorePreHardmodeSpeedMultiplier), TelekineticCorePreHardmodeSpeedMultiplier)
        : iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Plantera) ? 1f
        : iHateAI_GetFloat(nameof(TelekineticCoreHardmodeSpeedMultiplier), TelekineticCoreHardmodeSpeedMultiplier);

    public static float iHateAI_GetComboDamageMultiplier(int combo) =>
        iHateAI_GetArrayValue(nameof(ComboDamageMultipliers), ComboDamageMultipliers, combo, 1f);

    public static float iHateAI_GetComboBaseDuration(int combo) =>
        iHateAI_GetArrayValue(nameof(ComboBaseDurationFrames), ComboBaseDurationFrames, combo,
            iHateAI_GetFloat(nameof(ShiFuUseTimeFrames), ShiFuUseTimeFrames));

    public static int iHateAI_GetQuickdrawAirburstCount(int combo) =>
        iHateAI_GetArrayValue(nameof(QuickdrawAirburstCounts), QuickdrawAirburstCounts, combo, 1);

    public static float iHateAI_GetQuickdrawAirburstDamageMultiplier(int combo) =>
        iHateAI_GetArrayValue(nameof(QuickdrawAirburstDamageMultipliers), QuickdrawAirburstDamageMultipliers, combo, 0.1f);

    public static int iHateAI_GetEvolutionPointCap() =>
        iHateAI_GetHighestCompletedValue(nameof(EvolutionPointCapProgression), EvolutionPointCapProgression, 0, 0, 65535);

    public static int iHateAI_GetFlightTier() =>
        iHateAI_GetHighestCompletedValue(nameof(FlightTierProgression), FlightTierProgression, 0, 0, 4);

    public static bool iHateAI_HasInfiniteFlight() =>
        iHateAI_IsMilestoneCompleted(FranBalanceSource.iHateAI_GetEnum(nameof(InfiniteFlightMilestone), InfiniteFlightMilestone));

    public static int iHateAI_GetFlightTime(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightTimeFrames), FlightTimeFrames, tier - 1, 0);

    public static float iHateAI_GetFlightRunSpeed(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightRunSpeed), FlightRunSpeed, tier - 1, 0f);

    public static float iHateAI_GetFlightAcceleration(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightAcceleration), FlightAcceleration, tier - 1, 0f);

    public static bool iHateAI_GetFlightHasDownHover(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightHasDownHover), FlightHasDownHover, tier - 1, false);

    public static float iHateAI_GetFlightDownHoverSpeed(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightDownHoverSpeed), FlightDownHoverSpeed, tier - 1, 0f);

    public static float iHateAI_GetFlightDownHoverAcceleration(int tier) =>
        iHateAI_GetArrayValue(nameof(FlightDownHoverAcceleration), FlightDownHoverAcceleration, tier - 1, 0f);

    public static int iHateAI_GetInt(string fieldName, int fallback) => FranBalanceSource.iHateAI_GetInt(fieldName, fallback);
    public static float iHateAI_GetFloat(string fieldName, float fallback) => FranBalanceSource.iHateAI_GetFloat(fieldName, fallback);

    public static int iHateAI_GetTelekineticLaserDamagingHits()
    {
        int progressionIndex = iHateAI_IsMilestoneCompleted(FranProgressionMilestone.MoonLord) ? 3 :
            iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Plantera) ? 2 :
            iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh) ? 1 : 0;
        return Math.Max(1, iHateAI_GetArrayValue(nameof(TelekineticLaserDamagingHits),
            TelekineticLaserDamagingHits, progressionIndex, 1));
    }

    public static float iHateAI_GetTelekineticCycleGrowth(int patternStage) => Math.Max(0f,
        iHateAI_GetArrayValue(nameof(TelekineticFullLoadoutCycleGrowth), TelekineticFullLoadoutCycleGrowth,
            Math.Clamp(patternStage - 2, 0, 2), 1.20f));

    public static int iHateAI_GetTelekineticReferenceSlots()
    {
        int slots = 1;
        foreach ((FranProgressionMilestone milestone, int count) in
                 FranBalanceSource.iHateAI_GetEnumIntTable<FranProgressionMilestone>(
                     nameof(TacticSlotProgression), TacticSlotProgression))
            if (iHateAI_GetDamageProgressionRank(milestone) <= iHateAI_GetDamageProgressionRank(FranProgressionMilestone.Skeletron))
                slots = Math.Max(slots, count);
        return Math.Clamp(slots, 1, Math.Max(1, TacticStorageCapacity));
    }

    // 念动弹射在五个关键节点重组弹幕，沿用统一的最高 Boss 向前补齐规则。
    public static int iHateAI_GetTelekineticPatternStage() =>
        iHateAI_IsMilestoneCompleted(FranProgressionMilestone.MoonLord) ? 4 :
        iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Plantera) ? 3 :
        iHateAI_IsMilestoneCompleted(FranProgressionMilestone.WallOfFlesh) ? 2 :
        iHateAI_IsMilestoneCompleted(FranProgressionMilestone.Skeletron) ? 1 : 0;

    public static float iHateAI_GetTelekineticFormationDamageMultiplier(int projectileCount) => projectileCount switch
    {
        <= 1 => iHateAI_GetFloat(nameof(TelekineticSingleProjectileDamageMultiplier),
            TelekineticSingleProjectileDamageMultiplier),
        2 => iHateAI_GetFloat(nameof(TelekineticTwoShellDamageMultiplier), TelekineticTwoShellDamageMultiplier),
        3 => iHateAI_GetFloat(nameof(TelekineticThreeShellDamageMultiplier), TelekineticThreeShellDamageMultiplier),
        _ => iHateAI_GetFloat(nameof(TelekineticManyShellDamageMultiplier), TelekineticManyShellDamageMultiplier)
    };

    /// <summary>
    /// 进度按最高实际击败的节点向前补齐：例如月亮领主已击败时，骷髅王、血肉墙和机械三王节点都视为完成。
    /// 这让跳流程存档的战术解锁、攻击力、槽位和飞行档位使用同一套判定。
    /// </summary>
    public static bool iHateAI_IsMilestoneCompleted(FranProgressionMilestone milestone)
    {
        if (iHateAI_IsMilestoneDirectlyCompleted(milestone))
            return true;

        int requiredRank = iHateAI_GetDamageProgressionRank(milestone);
        return requiredRank >= 0 && iHateAI_GetHighestDirectProgressionRank() >= requiredRank;
    }

    private static bool iHateAI_IsMilestoneDirectlyCompleted(FranProgressionMilestone milestone) => milestone switch
    {
        FranProgressionMilestone.Initial => true,
        FranProgressionMilestone.KingSlime => NPC.downedSlimeKing,
        FranProgressionMilestone.EyeOfCthulhu => NPC.downedBoss1,
        // 原版只保存一个邪恶 Boss 旗标，普通世界只能结合世界邪恶类型区分这两个节点。
        FranProgressionMilestone.EaterOfWorlds => NPC.downedBoss2 && !WorldGen.crimson,
        FranProgressionMilestone.BrainOfCthulhu => NPC.downedBoss2 && WorldGen.crimson,
        FranProgressionMilestone.AnyEvilBoss => NPC.downedBoss2,
        FranProgressionMilestone.QueenBee => NPC.downedQueenBee,
        FranProgressionMilestone.Deerclops => NPC.downedDeerclops,
        FranProgressionMilestone.Skeletron => NPC.downedBoss3,
        FranProgressionMilestone.DarkMage => DD2Event.DownedInvasionT1,
        FranProgressionMilestone.WallOfFlesh => Main.hardMode,
        FranProgressionMilestone.QueenSlime => NPC.downedQueenSlime,
        FranProgressionMilestone.Destroyer => NPC.downedMechBoss1,
        FranProgressionMilestone.Twins => NPC.downedMechBoss2,
        FranProgressionMilestone.SkeletronPrime => NPC.downedMechBoss3,
        FranProgressionMilestone.AnyMechanicalBoss =>
            NPC.downedMechBossAny || NPC.downedMechBoss1 || NPC.downedMechBoss2 || NPC.downedMechBoss3,
        FranProgressionMilestone.AnyTwoMechanicalBosses =>
            (NPC.downedMechBoss1 ? 1 : 0) + (NPC.downedMechBoss2 ? 1 : 0) +
            (NPC.downedMechBoss3 ? 1 : 0) >= 2,
        FranProgressionMilestone.Ogre => DD2Event.DownedInvasionT2,
        FranProgressionMilestone.AllMechanicalBosses =>
            NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3,
        FranProgressionMilestone.Plantera => NPC.downedPlantBoss,
        FranProgressionMilestone.Golem => NPC.downedGolemBoss,
        FranProgressionMilestone.DukeFishron => NPC.downedFishron,
        FranProgressionMilestone.EmpressOfLight => NPC.downedEmpressOfLight,
        FranProgressionMilestone.LunaticCultist => NPC.downedAncientCultist,
        FranProgressionMilestone.Betsy => DD2Event.DownedInvasionT3,
        FranProgressionMilestone.MoonLord => NPC.downedMoonlord,
        _ => false
    };

    private static int iHateAI_GetHighestDirectProgressionRank()
    {
        // 只读原版/事件旗标，不调用 IsMilestoneCompleted，避免“向前补齐”参与自身判定。
        if (NPC.downedMoonlord)
            return 110;
        if (DD2Event.DownedInvasionT3)
            return 105;
        if (NPC.downedAncientCultist)
            return 100;
        if (NPC.downedFishron || NPC.downedEmpressOfLight)
            return 95;
        if (NPC.downedGolemBoss)
            return 90;
        if (NPC.downedPlantBoss)
            return 80;
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
            return 70;
        if (DD2Event.DownedInvasionT2)
            return 65;
        if ((NPC.downedMechBoss1 ? 1 : 0) + (NPC.downedMechBoss2 ? 1 : 0) +
            (NPC.downedMechBoss3 ? 1 : 0) >= 2)
            return 60;
        if (NPC.downedMechBossAny || NPC.downedMechBoss1 || NPC.downedMechBoss2 || NPC.downedMechBoss3)
            return 50;
        if (NPC.downedQueenSlime)
            return 45;
        if (Main.hardMode)
            return 40;
        if (NPC.downedBoss3)
            return 30;
        if (NPC.downedQueenBee || NPC.downedDeerclops)
            return 25;
        if (NPC.downedBoss2)
            return 20;
        if (DD2Event.DownedInvasionT1)
            return 15;
        if (NPC.downedBoss1)
            return 10;
        if (NPC.downedSlimeKing)
            return 5;
        return 0;
    }

    private static int iHateAI_GetDamageProgressionRank(FranProgressionMilestone milestone) => milestone switch
    {
        FranProgressionMilestone.Initial => 0,
        FranProgressionMilestone.KingSlime => 5,
        FranProgressionMilestone.EyeOfCthulhu => 10,
        FranProgressionMilestone.DarkMage => 15,
        FranProgressionMilestone.EaterOfWorlds => 20,
        FranProgressionMilestone.BrainOfCthulhu => 20,
        FranProgressionMilestone.AnyEvilBoss => 20,
        FranProgressionMilestone.QueenBee => 25,
        FranProgressionMilestone.Deerclops => 25,
        FranProgressionMilestone.Skeletron => 30,
        FranProgressionMilestone.WallOfFlesh => 40,
        FranProgressionMilestone.QueenSlime => 45,
        FranProgressionMilestone.Destroyer => 50,
        FranProgressionMilestone.Twins => 50,
        FranProgressionMilestone.SkeletronPrime => 50,
        FranProgressionMilestone.AnyMechanicalBoss => 50,
        FranProgressionMilestone.AnyTwoMechanicalBosses => 60,
        FranProgressionMilestone.Ogre => 65,
        FranProgressionMilestone.AllMechanicalBosses => 70,
        FranProgressionMilestone.Plantera => 80,
        FranProgressionMilestone.Golem => 90,
        FranProgressionMilestone.DukeFishron => 95,
        FranProgressionMilestone.EmpressOfLight => 95,
        FranProgressionMilestone.LunaticCultist => 100,
        FranProgressionMilestone.Betsy => 105,
        FranProgressionMilestone.MoonLord => 110,
        _ => -1
    };

    private static int iHateAI_GetHighestCompletedValue(string fieldName, object[,] fallback, int defaultValue,
        int minimum, int maximum) {
        int result = defaultValue;
        foreach ((FranProgressionMilestone milestone, int value) in
                 FranBalanceSource.iHateAI_GetEnumIntTable<FranProgressionMilestone>(fieldName, fallback))
            if (iHateAI_IsMilestoneCompleted(milestone))
                result = Math.Max(result, value);
        return Math.Clamp(result, minimum, maximum);
    }

    private static int iHateAI_GetArrayValue(string fieldName, int[] fallback, int index, int defaultValue) {
        int[] values = FranBalanceSource.iHateAI_GetIntArray(fieldName, fallback);
        return index >= 0 && index < values.Length ? values[index] : defaultValue;
    }

    private static float iHateAI_GetArrayValue(string fieldName, float[] fallback, int index, float defaultValue) {
        float[] values = FranBalanceSource.iHateAI_GetFloatArray(fieldName, fallback);
        return index >= 0 && index < values.Length ? values[index] : defaultValue;
    }

    private static bool iHateAI_GetArrayValue(string fieldName, bool[] fallback, int index, bool defaultValue) {
        bool[] values = FranBalanceSource.iHateAI_GetBoolArray(fieldName, fallback);
        return index >= 0 && index < values.Length ? values[index] : defaultValue;
    }
}

/// <summary>
/// 只负责从 ModSources/Fran/FranBalance.cs 读取最新保存的平衡值。
/// 这是内部工具，不是 ModConfig，也不会把个人设置写进角色或世界存档。
/// </summary>
internal static class FranBalanceSource
{
    private static string cachedPath;
    private static DateTime cachedWriteTime;
    private static string cachedText;
    private static ulong cachedCheckTick = ulong.MaxValue;

    public static int iHateAI_GetInt(string fieldName, int fallback)
    {
        string source = iHateAI_GetSourceText();
        if (source is null)
            return fallback;
        Match match = Regex.Match(source,
            $@"\b{Regex.Escape(fieldName)}\b\s*=\s*(?<value>[-+]?\d+)", RegexOptions.CultureInvariant);
        return match.Success && int.TryParse(match.Groups["value"].Value, NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int value) ? value : fallback;
    }

    public static float iHateAI_GetFloat(string fieldName, float fallback)
    {
        string source = iHateAI_GetSourceText();
        if (source is null)
            return fallback;
        Match match = Regex.Match(source,
            $@"\b{Regex.Escape(fieldName)}\b\s*=\s*(?<value>[-+]?(?:\d+\.\d+|\d+|\.\d+)f?)",
            RegexOptions.CultureInvariant);
        return match.Success && float.TryParse(match.Groups["value"].Value.TrimEnd('f', 'F'),
            NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : fallback;
    }

    public static int[] iHateAI_GetIntArray(string fieldName, int[] fallback)
    {
        string initializer = iHateAI_GetInitializer(fieldName);
        if (initializer is null)
            return fallback;
        List<int> values = new();
        foreach (Match match in Regex.Matches(iHateAI_StripComments(initializer), @"[-+]?\d+"))
            if (int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                values.Add(value);
        return values.Count > 0 ? values.ToArray() : fallback;
    }

    public static float[] iHateAI_GetFloatArray(string fieldName, float[] fallback)
    {
        string initializer = iHateAI_GetInitializer(fieldName);
        if (initializer is null)
            return fallback;
        List<float> values = new();
        foreach (Match match in Regex.Matches(iHateAI_StripComments(initializer), @"[-+]?(?:\d+\.\d+|\d+|\.\d+)f?"))
            if (float.TryParse(match.Value.TrimEnd('f', 'F'), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float value))
                values.Add(value);
        return values.Count > 0 ? values.ToArray() : fallback;
    }

    public static bool[] iHateAI_GetBoolArray(string fieldName, bool[] fallback)
    {
        string initializer = iHateAI_GetInitializer(fieldName);
        if (initializer is null)
            return fallback;
        List<bool> values = new();
        foreach (Match match in Regex.Matches(iHateAI_StripComments(initializer), @"\b(?:true|false)\b",
                     RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            values.Add(match.Value.Equals("true", StringComparison.OrdinalIgnoreCase));
        return values.Count > 0 ? values.ToArray() : fallback;
    }

    public static TEnum iHateAI_GetEnum<TEnum>(string fieldName, TEnum fallback) where TEnum : struct, Enum
    {
        string source = iHateAI_GetSourceText();
        if (source is null)
            return fallback;
        Match match = Regex.Match(source,
            $@"\b{Regex.Escape(fieldName)}\b\s*=\s*(?:\w+\.)?(?<value>\w+)", RegexOptions.CultureInvariant);
        return match.Success && Enum.TryParse(match.Groups["value"].Value, out TEnum value) ? value : fallback;
    }

    public static List<(TEnum Milestone, int Value)> iHateAI_GetEnumIntTable<TEnum>(string fieldName, object[,] fallback)
        where TEnum : struct, Enum
    {
        List<(TEnum, int)> parsed = new();
        foreach (string row in iHateAI_GetRows(fieldName)) {
            List<string> cells = iHateAI_SplitCells(row);
            if (cells.Count >= 2 && iHateAI_TryParseEnum(cells[0], out TEnum milestone) &&
                iHateAI_TryParseInt(cells[1], out int value))
                parsed.Add((milestone, value));
        }
        if (parsed.Count > 0)
            return parsed;

        for (int row = 0; row < fallback.GetLength(0); row++)
            if (fallback[row, 0] is TEnum milestone && fallback[row, 1] is int value)
                parsed.Add((milestone, value));
        return parsed;
    }

    // Reuse parsed rows until the live balance file changes. Boss flags are still evaluated on every read.
    private static object progressionSource;
    private static (FranProgressionMilestone Milestone, int Damage, float Size, int DashDamage)[] progressionRows;
    private static object ratioSource;
    private static (FranProgressionMilestone Milestone, float Value)[] ratioRows;
    private static object distanceSource;
    private static (FranProgressionMilestone Milestone, float Value)[] distanceRows;

    public static ReadOnlySpan<(FranProgressionMilestone Milestone, int Damage, float Size, int DashDamage)>
        iHateAI_GetCoreProgressionTable()
    {
        object source = (object)iHateAI_GetSourceText() ?? FranBalance.CoreProgression;
        if (ReferenceEquals(source, progressionSource))
            return progressionRows;
        List<(FranProgressionMilestone, int, float, int)> parsed = new();
        foreach (string row in iHateAI_GetRows(nameof(FranBalance.CoreProgression))) {
            List<string> cells = iHateAI_SplitCells(row);
            if (cells.Count >= 4 && iHateAI_TryParseEnum(cells[0], out FranProgressionMilestone milestone) &&
                iHateAI_TryParseInt(cells[1], out int damage) && iHateAI_TryParseFloat(cells[2], out float size) &&
                iHateAI_TryParseInt(cells[3], out int dashDamage))
                parsed.Add((milestone, damage, size, dashDamage));
        }
        if (parsed.Count == 0) iHateAI_AddCompiledProgression(parsed);
        progressionRows = parsed.ToArray();
        progressionSource = source;
        return progressionRows;
    }

    private static void iHateAI_AddCompiledProgression(List<(FranProgressionMilestone, int, float, int)> parsed) {
        var fallback = FranBalance.CoreProgression;
        for (int row = 0; row < fallback.GetLength(0); row++) {
            if (fallback[row, 0] is not FranProgressionMilestone milestone ||
                fallback[row, 1] is not int damage || fallback[row, 3] is not int dashDamage)
                continue;
            object rawSize = fallback[row, 2];
            if (rawSize is float floatSize)
                parsed.Add((milestone, damage, floatSize, dashDamage));
            else if (rawSize is double doubleSize)
                parsed.Add((milestone, damage, (float)doubleSize, dashDamage));
            else if (rawSize is int intSize)
                parsed.Add((milestone, damage, intSize, dashDamage));
        }
    }

    public static ReadOnlySpan<(FranProgressionMilestone Milestone, float Value)> iHateAI_GetCoreDiscColumnTable(int column)
    {
        object source = (object)iHateAI_GetSourceText() ?? FranBalance.CoreProgression;
        if (column == 4 && ReferenceEquals(source, ratioSource))
            return ratioRows;
        if (column == 5 && ReferenceEquals(source, distanceSource))
            return distanceRows;
        List<(FranProgressionMilestone, float)> parsed = new();
        foreach (string row in iHateAI_GetRows(nameof(FranBalance.CoreProgression))) {
            List<string> cells = iHateAI_SplitCells(row);
            if (cells.Count > column && iHateAI_TryParseEnum(cells[0], out FranProgressionMilestone milestone) &&
                iHateAI_TryParseFloat(cells[column], out float value))
                parsed.Add((milestone, value));
        }
        if (parsed.Count == 0)
        {
            var table = FranBalance.CoreProgression;
            for (int row = 0; row < table.GetLength(0); row++)
                if (table[row, 0] is FranProgressionMilestone milestone)
                    parsed.Add((milestone, Convert.ToSingle(table[row, column], CultureInfo.InvariantCulture)));
        }
        if (column == 4)
        {
            ratioSource = source;
            return ratioRows = parsed.ToArray();
        }
        if (column != 5) return parsed.ToArray();
        distanceRows = parsed.ToArray();
        distanceSource = source;
        return distanceRows;
    }

    public static List<(TEnum Milestone, float Value)> iHateAI_GetEnumFloatTable<TEnum>(string fieldName, object[,] fallback)
        where TEnum : struct, Enum
    {
        List<(TEnum, float)> parsed = new();
        foreach (string row in iHateAI_GetRows(fieldName)) {
            List<string> cells = iHateAI_SplitCells(row);
            if (cells.Count >= 2 && iHateAI_TryParseEnum(cells[0], out TEnum milestone) &&
                iHateAI_TryParseFloat(cells[1], out float value))
                parsed.Add((milestone, value));
        }
        if (parsed.Count > 0)
            return parsed;

        for (int row = 0; row < fallback.GetLength(0); row++) {
            if (fallback[row, 0] is not TEnum milestone)
                continue;
            object rawValue = fallback[row, 1];
            if (rawValue is float floatValue)
                parsed.Add((milestone, floatValue));
            else if (rawValue is int intValue)
                parsed.Add((milestone, intValue));
            else if (rawValue is double doubleValue)
                parsed.Add((milestone, (float)doubleValue));
        }
        return parsed;
    }

    public static List<(TFirst First, TSecond Second)> iHateAI_GetEnumEnumTable<TFirst, TSecond>(string fieldName,
        object[,] fallback) where TFirst : struct, Enum where TSecond : struct, Enum
    {
        List<(TFirst, TSecond)> parsed = new();
        foreach (string row in iHateAI_GetRows(fieldName)) {
            List<string> cells = iHateAI_SplitCells(row);
            if (cells.Count >= 2 && iHateAI_TryParseEnum(cells[0], out TFirst first) &&
                iHateAI_TryParseEnum(cells[1], out TSecond second))
                parsed.Add((first, second));
        }
        if (parsed.Count > 0)
            return parsed;

        for (int row = 0; row < fallback.GetLength(0); row++)
            if (fallback[row, 0] is TFirst first && fallback[row, 1] is TSecond second)
                parsed.Add((first, second));
        return parsed;
    }

    private static IEnumerable<string> iHateAI_GetRows(string fieldName)
    {
        string initializer = iHateAI_GetInitializer(fieldName);
        if (initializer is null)
            yield break;

        int depth = 0;
        int start = -1;
        bool inString = false;
        for (int i = 0; i < initializer.Length; i++) {
            char character = initializer[i];
            if (character == '"' && (i == 0 || initializer[i - 1] != '\\'))
                inString = !inString;
            if (inString)
                continue;
            if (character == '{')
            {
                if (depth == 0)
                    start = i + 1;
                depth++;
            }
            else if (character == '}')
            {
                depth--;
                if (depth == 0 && start >= 0)
                {
                    yield return initializer.Substring(start, i - start);
                    start = -1;
                }
            }
        }
    }

    private static List<string> iHateAI_SplitCells(string row)
    {
        row = iHateAI_StripComments(row);
        List<string> cells = new();
        int qi = 0;
        int shen = 0;
        for (int i = 0; i < row.Length; i++) {
            if (row[i] is '(' or '[' or '{')
                shen++;
            else if (row[i] is ')' or ']' or '}')
                shen--;
            else if (row[i] == ',' && shen == 0)
            {
                cells.Add(row.Substring(qi, i - qi).Trim());
                qi = i + 1;
            }
        }
        if (qi < row.Length)
            cells.Add(row.Substring(qi).Trim());
        return cells;
    }

    private static bool iHateAI_TryParseEnum<TEnum>(string cell, out TEnum value) where TEnum : struct, Enum {
        value = default;
        Match match = Regex.Match(cell.Trim(), @"(?:\w+\.)?(?<value>\w+)\s*$", RegexOptions.CultureInvariant);
        return match.Success && Enum.TryParse(match.Groups["value"].Value, out value);
    }

    private static bool iHateAI_TryParseInt(string cell, out int value) {
        value = default;
        Match match = Regex.Match(cell, @"[-+]?\d+", RegexOptions.CultureInvariant);
        return match.Success && int.TryParse(match.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool iHateAI_TryParseFloat(string cell, out float value) {
        value = default;
        Match match = Regex.Match(cell, @"[-+]?(?:\d+\.\d+|\d+|\.\d+)f?", RegexOptions.CultureInvariant);
        return match.Success && float.TryParse(match.Value.TrimEnd('f', 'F'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out value);
    }

    private static string iHateAI_GetInitializer(string fieldName)
    {
        string source = iHateAI_GetSourceText();
        if (source is null)
            return null;
        Match match = Regex.Match(source, $@"\b{Regex.Escape(fieldName)}\b\s*=", RegexOptions.CultureInvariant);
        if (!match.Success)
            return null;
        int braceStart = source.IndexOf('{', match.Index + match.Length);
        if (braceStart < 0)
            return null;

        int shen = 0;
        bool inString = false;
        for (int i = braceStart; i < source.Length; i++) {
            char character = source[i];
            if (character == '"' && (i == 0 || source[i - 1] != '\\'))
                inString = !inString;
            if (inString)
                continue;
            if (character == '{')
                shen++;
            else if (character == '}' && --shen == 0)
                return source.Substring(braceStart + 1, i - braceStart - 1);
        }
        return null;
    }

    private static string iHateAI_GetSourceText()
    {
        // 一帧内可能有大量弹幕读取平衡值；每帧最多检查一次文件时间，避免无意义的磁盘查询。
        ulong currentTick = Main.GameUpdateCount;
        if (cachedCheckTick == currentTick)
            return cachedText;
        cachedCheckTick = currentTick;

        string path = iHateAI_ResolveSourcePath();
        if (path is null)
            return cachedText = null;
        DateTime writeTime = File.GetLastWriteTimeUtc(path);
        if (path == cachedPath && writeTime == cachedWriteTime && cachedText is not null)
            return cachedText;
        try
        {
            cachedText = File.ReadAllText(path);
            cachedPath = path;
            cachedWriteTime = writeTime;
            return cachedText;
        }
        catch
        {
            return cachedText;
        }
    }

    private static string iHateAI_ResolveSourcePath()
    {
        string savePath = Main.SavePath;
        if (!string.IsNullOrWhiteSpace(savePath))
        {
            string sourcePath = Path.Combine(savePath, "ModSources", "Fran", "FranBalance.cs");
            if (File.Exists(sourcePath))
                return sourcePath;
        }

        string dangqian = Directory.GetCurrentDirectory();
        if (!string.IsNullOrWhiteSpace(dangqian))
        {
            string direct = Path.Combine(dangqian, "FranBalance.cs");
            if (File.Exists(direct))
                return direct;
            string nested = Path.Combine(dangqian, "ModSources", "Fran", "FranBalance.cs");
            if (File.Exists(nested))
                return nested;
        }
        return null;
    }

    private static string iHateAI_StripComments(string text) {
        text = Regex.Replace(text, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(text, @"//.*", string.Empty);
    }
}
