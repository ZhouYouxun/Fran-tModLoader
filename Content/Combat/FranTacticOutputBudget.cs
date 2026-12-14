using System;
using FranMod.Content.Players;
using FranMod.Core;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Content.Projectiles;

/// <summary>以同阶段全选念动的一轮四刀为 X；按取整前的单目标理论命中计算。</summary>
internal static class FranTacticOutputBudget
{
    internal static float iHateAI_ReferenceCycle(int layers = 0)
    {
        int duan = FranBalance.iHateAI_GetTelekineticPatternStage();
        int slots = FranPlayer.iHateAI_AttackBudgetSlots(layers);
        return FranTelekineticPattern.iHateAI_GetCycleWeight(duan, slots) *
            FranTelekineticPattern.iHateAI_GetDamageScale(duan, slots);
    }

    private static float iHateAI_SumSword() {
        float sum = 0f;
        for (int combo = 0; combo < 4; combo++)
            sum += FranBalance.iHateAI_GetComboDamageMultiplier(combo);
        return sum;
    }

    internal static float iHateAI_Scale(FranSkill skill, int layers = 0)
    {
        int slots = FranPlayer.iHateAI_AttackBudgetSlots(layers);
        float raw = 0f;
        float ratio;
        switch (skill)
        {
            case FranSkill.SkillTaker:
                float mark = Math.Max(1f, FranBalance.iHateAI_GetFloat(
                    nameof(FranBalance.SkillTakerFullLoadoutMaximumDamageMultiplier),
                    FranBalance.SkillTakerFullLoadoutMaximumDamageMultiplier));
                ratio = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticSkillTakerBudgetRatio), FranBalance.TacticSkillTakerBudgetRatio);
                // 额外输出 = 易伤新增剑伤 + 灵弹伤害（同样受易伤影响）。
                float targetWisps = Math.Max(0f, iHateAI_ReferenceCycle(layers) * ratio - (mark - 1f) * iHateAI_SumSword());
                raw = iHateAI_SumSword() * FranBalance.iHateAI_GetInt(nameof(FranBalance.SkillTakerBaseWispCount),
                    FranBalance.SkillTakerBaseWispCount) * FranBalance.iHateAI_GetFloat(
                    nameof(FranBalance.SkillTakerWispDamageMultiplier), FranBalance.SkillTakerWispDamageMultiplier) * mark;
                return raw > 0f ? targetWisps / raw : 0f;
            case FranSkill.MultipleBodyCreation:
                ratio = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticMultipleBodyBudgetRatio), FranBalance.TacticMultipleBodyBudgetRatio);
                raw = iHateAI_MultipleBodyCycleWeight(slots);
                break;
            case FranSkill.BlueResonance:
                ratio = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticBlueResonanceBudgetRatio), FranBalance.TacticBlueResonanceBudgetRatio);
                for (int combo = 0; combo < 4; combo++) {
                    int first = combo == 3 ? FranBalance.iHateAI_GetInt(nameof(FranBalance.BlueResonanceFinisherBaseCount), FranBalance.BlueResonanceFinisherBaseCount)
                        : FranBalance.iHateAI_GetInt(nameof(FranBalance.BlueResonanceNormalBaseCount), FranBalance.BlueResonanceNormalBaseCount);
                    int count = first + (slots - 1) * FranBalance.iHateAI_GetInt(nameof(FranBalance.BlueResonanceExtraLayerCount), FranBalance.BlueResonanceExtraLayerCount);
                    float multiplier = combo == 3 ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.BlueResonanceFinisherDamageMultiplier), FranBalance.BlueResonanceFinisherDamageMultiplier)
                        : FranBalance.iHateAI_GetFloat(nameof(FranBalance.BlueResonanceNormalDamageMultiplier), FranBalance.BlueResonanceNormalDamageMultiplier);
                    raw += FranBalance.iHateAI_GetComboDamageMultiplier(combo) * count * multiplier * 2f;
                }
                break;
            case FranSkill.ThorsHammer:
                ratio = Main.raining
                    ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticHammerRainBudgetRatio), FranBalance.TacticHammerRainBudgetRatio)
                    : FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticHammerBudgetRatio), FranBalance.TacticHammerBudgetRatio);
                // 全选一轮一锤，已经包括相对于普通两轮一锤的频率翻倍。
                raw = FranBalance.iHateAI_GetComboDamageMultiplier(3) * FranBalance.iHateAI_GetFloat(
                    nameof(FranBalance.ThorsHammerDropDamageMultiplier), FranBalance.ThorsHammerDropDamageMultiplier) *
                    (1f + FranBalance.iHateAI_GetFloat(nameof(FranBalance.ThorsHammerExtraLayerDamageMultiplier),
                        FranBalance.ThorsHammerExtraLayerDamageMultiplier) * (slots - 1)) *
                    (1f + FranBalance.iHateAI_GetFloat(nameof(FranBalance.ThorsHammerExplosionDamageMultiplier),
                        FranBalance.ThorsHammerExplosionDamageMultiplier));
                break;
            case FranSkill.PressurizedQuickdraw:
                ratio = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticQuickdrawBudgetRatio), FranBalance.TacticQuickdrawBudgetRatio);
                for (int combo = 0; combo < 4; combo++)
                    raw += FranBalance.iHateAI_GetComboDamageMultiplier(combo) * FranBalance.iHateAI_GetQuickdrawAirburstCount(combo) *
                        FranBalance.iHateAI_GetQuickdrawAirburstDamageMultiplier(combo) *
                        (1f + FranBalance.iHateAI_GetFloat(nameof(FranBalance.QuickdrawExtraLayerDamageMultiplier),
                            FranBalance.QuickdrawExtraLayerDamageMultiplier) * (slots - 1));
                break;
            default:
                return 1f;
        }
        return raw > 0f ? iHateAI_ReferenceCycle(layers) * ratio / raw : 0f;
    }

    internal static float iHateAI_MultipleBodyCycleWeight(int layers) => FranMultipleBodyPattern.iHateAI_CycleWeight(
        stackalloc float[] { FranBalance.iHateAI_GetComboDamageMultiplier(0), FranBalance.iHateAI_GetComboDamageMultiplier(1),
            FranBalance.iHateAI_GetComboDamageMultiplier(2), FranBalance.iHateAI_GetComboDamageMultiplier(3) }, layers,
        FranBalance.iHateAI_GetInt(nameof(FranBalance.MultipleBodyNormalBaseCount), FranBalance.MultipleBodyNormalBaseCount),
        FranBalance.iHateAI_GetInt(nameof(FranBalance.MultipleBodyNormalExtraLayerCount), FranBalance.MultipleBodyNormalExtraLayerCount),
        FranBalance.iHateAI_GetInt(nameof(FranBalance.MultipleBodyFinisherBaseCount), FranBalance.MultipleBodyFinisherBaseCount),
        FranBalance.iHateAI_GetInt(nameof(FranBalance.MultipleBodyFinisherExtraLayerCount), FranBalance.MultipleBodyFinisherExtraLayerCount),
        FranBalance.iHateAI_GetFloat(nameof(FranBalance.MultipleBodyNormalDamageMultiplier), FranBalance.MultipleBodyNormalDamageMultiplier),
        FranBalance.iHateAI_GetFloat(nameof(FranBalance.MultipleBodyFinisherDamageMultiplier), FranBalance.MultipleBodyFinisherDamageMultiplier));

    internal static float iHateAI_CycleFrames(Player owner)
    {
        float spd = Math.Max(0.25f, owner.GetWeaponAttackSpeed(owner.HeldItem));
        float frames = 0f;
        for (int combo = 0; combo < 4; combo++)
            frames += Math.Max(12, (int)MathF.Round(FranBalance.iHateAI_GetComboBaseDuration(combo) *
                (combo == 3 ? 0.74f : 1f) / spd));
        return frames;
    }

    internal static float iHateAI_DiscAirburstMultiplier(Player owner, int layers)
    {
        // 全选居合没有四刀，按持续释放时相同的四刀耗时折算；每个滞留爆点对同一目标一次。
        float ratio = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticQuickdrawBudgetRatio), FranBalance.TacticQuickdrawBudgetRatio);
        int interval = Math.Max(1, FranBalance.iHateAI_GetInt(nameof(FranBalance.QuickdrawFullDiscAirburstInterval),
            FranBalance.QuickdrawFullDiscAirburstInterval));
        return iHateAI_ReferenceCycle(layers) * ratio * interval / iHateAI_CycleFrames(owner);
    }

    internal static float iHateAI_ThunderPerSwingRatio(bool primary, int boltCount, bool fullLoadout, int layers)
    {
        float single = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticThunderSingleBudgetRatio), FranBalance.TacticThunderSingleBudgetRatio);
        float group = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TacticThunderGroupBudgetRatio), FranBalance.TacticThunderGroupBudgetRatio);
        float fullLoadoutDamage = fullLoadout ? FranBalance.iHateAI_GetFloat(
            nameof(FranBalance.ThunderChainFullLoadoutDamageMultiplier),
            FranBalance.ThunderChainFullLoadoutDamageMultiplier) : 1f;
        // 第一刀布置电路，第二至第四刀落雷；三次落雷的剑击倍率之和归一到一轮。
        float swordWeights = FranBalance.iHateAI_GetComboDamageMultiplier(1) + FranBalance.iHateAI_GetComboDamageMultiplier(2) +
            FranBalance.iHateAI_GetComboDamageMultiplier(3);
        return iHateAI_ReferenceCycle(layers) * fullLoadoutDamage *
            (primary ? single : Math.Max(0f, group - single) / Math.Max(1, boltCount - 1)) /
            Math.Max(0.001f, swordWeights);
    }
}
