using System;
using System.Collections.Generic;
using FranMod.Core;

namespace FranMod.Content.Projectiles;

internal enum FranTelekineticShotKind { Core, Wave, Planet }

internal readonly record struct FranTelekineticShot(
    FranTelekineticShotKind Kind, float Offset, float Angle, float Scale, float Weight,
    int Count = 1);

/// <summary>发射与预算共用同一份四刀配方，防止修改弹幕数量后忘记同步配重。</summary>
internal static class FranTelekineticPattern
{
    internal static void iHateAI_Fill(List<FranTelekineticShot> shots, int stage, int combo, int tacticLayers, int facing)
    {
        shots.Clear();
        void iHateAI_AddCore(float offset, float weight) => shots.Add(new(FranTelekineticShotKind.Core,
            offset, 0f, 1f, stage >= 2 ? FranBalance.iHateAI_GetFloat(
                nameof(FranBalance.TelekineticHardmodeCoreDamageMultiplier),
                FranBalance.TelekineticHardmodeCoreDamageMultiplier) : weight));
        void iHateAI_AddWave(float offset, float angle, float scale, float weight) =>
            shots.Add(new(FranTelekineticShotKind.Wave, offset, angle, scale,
                stage >= 2 ? FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticHardmodeFoldBladeDamageMultiplier),
                    FranBalance.TelekineticHardmodeFoldBladeDamageMultiplier) : weight));
        // 困难模式的原激光弹位改为凝念核，沿用这些弹位原有的伤害权重与视觉尺寸。
        void iHateAI_AddLaserSlotCore(float offset, float scale) =>
            shots.Add(new(FranTelekineticShotKind.Core, offset, 0f, scale,
                FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticHardmodeLaserDamageMultiplier),
                    FranBalance.TelekineticHardmodeLaserDamageMultiplier)));
        void iHateAI_AddPlanets() => shots.Add(new(FranTelekineticShotKind.Planet, 0f, 0f, 1f,
            FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticFinisherPlanetDamageMultiplier),
                FranBalance.TelekineticFinisherPlanetDamageMultiplier), Count: Telekinetic_GravityStarfall.PlanetCount));

        float single = FranBalance.iHateAI_GetTelekineticFormationDamageMultiplier(1);
        float pair = FranBalance.iHateAI_GetTelekineticFormationDamageMultiplier(2);
        float triple = FranBalance.iHateAI_GetTelekineticFormationDamageMultiplier(3);
        float quartet = FranBalance.iHateAI_GetTelekineticFormationDamageMultiplier(4);
        float heavy = FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticHeavyProjectileDamageMultiplier),
            FranBalance.TelekineticHeavyProjectileDamageMultiplier);

        // 第一维：固定四刀。第二维：当前世界时期。
        // 该状态机只生成附加弹幕，主武器始终保持固定四段剑招。
        if (stage == 0)
        {
            switch (combo)
            {
                case 0:
                    iHateAI_AddCore(0f, single);
                    break;
                case 1:
                    iHateAI_AddCore(facing * 12f, single);
                    break;
                case 2:
                    iHateAI_AddCore(-17f, pair);
                    iHateAI_AddCore(17f, pair);
                    break;
                default:
                    iHateAI_AddCore(0f, heavy);
                    break;
            }
        }
        else if (stage == 1)
        {
            switch (combo)
            {
                case 0:
                    iHateAI_AddCore(0f, single);
                    break;
                case 1:
                    iHateAI_AddWave(-facing * 30f,
                        -facing * 0.08f, 1f, single);
                    break;
                case 2:
                    iHateAI_AddCore(-19f, triple);
                    iHateAI_AddCore(19f, triple);
                    iHateAI_AddWave(0f, 0f, 0.90f, triple);
                    break;
                default:
                    // 冲击波始终只有一枚：把原先双排的总伤害合并到居中波体。
                    iHateAI_AddWave(0f, 0f, 1.02f, pair * 2f);
                    break;
            }
        }
        else if (stage == 2)
        {
            switch (combo)
            {
                case 0:
                    iHateAI_AddLaserSlotCore(0f, 0.96f);
                    break;
                case 1:
                    iHateAI_AddLaserSlotCore(0f, 0.96f);
                    iHateAI_AddWave(-facing * 42f,
                        facing * 0.07f, 0.88f, pair);
                    break;
                case 2:
                    iHateAI_AddLaserSlotCore(-26f, 0.90f);
                    iHateAI_AddLaserSlotCore(26f, 0.90f);
                    iHateAI_AddCore(0f, triple);
                    break;
                default:
                    iHateAI_AddLaserSlotCore(0f, 1.34f);
                    break;
            }
        }
        else {
            switch (combo)
            {
                case 0:
                    iHateAI_AddLaserSlotCore(0f, 0.98f);
                    iHateAI_AddCore(0f, pair);
                    break;
                case 1:
                    iHateAI_AddLaserSlotCore(0f, 0.98f);
                    // 后期编排也不再并排复制冲击波，仍只发射一枚居中波体。
                    iHateAI_AddWave(0f, 0f, 0.88f, triple * 2f);
                    break;
                case 2:
                    iHateAI_AddLaserSlotCore(-32f, 0.92f);
                    iHateAI_AddLaserSlotCore(32f, 0.92f);
                    iHateAI_AddCore(-62f, quartet);
                    iHateAI_AddCore(62f, quartet);
                    break;
                default:
                    if (stage == 3)
                    {
                        iHateAI_AddLaserSlotCore(0f, 1.28f);
                        iHateAI_AddWave(0f, 0f, 0.92f, triple * 2f);
                    }
                    else {
                        iHateAI_AddLaserSlotCore(0f, 1.34f);
                        iHateAI_AddPlanets();
                    }
                    break;
            }
        }

        // 第三维被刻意压成唯一语义：A 是上方当前配方，每层 B 只多一枚侧翼念压核。
        float spacing = combo == 3 ? 38f : 31f;
        for (int i = 0; i < tacticLayers - 1; i++) {
            float side = (i % 2 == 0 ? 1f : -1f) * (i / 2 + 1) * spacing * facing;
            iHateAI_AddCore(side, FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticExtraLayerProjectileDamageMultiplier),
                FranBalance.TelekineticExtraLayerProjectileDamageMultiplier));
        }


    }

    internal static float iHateAI_GetCycleWeight(int stage, int tacticLayers)
    {
        float total = 0f;
        List<FranTelekineticShot> shots = new(16);
        for (int combo = 0; combo < 4; combo++) {
            iHateAI_Fill(shots, stage, combo, tacticLayers, 1);
            foreach (FranTelekineticShot shot in shots)
                total += FranBalance.iHateAI_GetComboDamageMultiplier(combo) * shot.Weight * shot.Count *
                    iHateAI_GetHitWeight(shot.Kind);
        }
        return total;
    }

    internal static float iHateAI_GetHitWeight(FranTelekineticShotKind kind)
    {
        if (kind == FranTelekineticShotKind.Planet)
            return 1f + FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticPlanetExplosionDamageMultiplier),
                FranBalance.TelekineticPlanetExplosionDamageMultiplier);
        if (kind != FranTelekineticShotKind.Wave)
            return 1f; // 念核对同一目标只能命中一次。
        int hits = Math.Clamp(FranBalance.iHateAI_GetInt(nameof(FranBalance.TelekineticBudgetWaveSingleTargetHits),
            FranBalance.TelekineticBudgetWaveSingleTargetHits), 1, Math.Max(1, FranBalance.iHateAI_GetInt(
                nameof(FranBalance.TelekineticFoldBladeHitLimit), FranBalance.TelekineticFoldBladeHitLimit)));
        float retention = Math.Clamp(FranBalance.iHateAI_GetFloat(nameof(FranBalance.TelekineticFoldBladeHitDamageRetention),
            FranBalance.TelekineticFoldBladeHitDamageRetention), 0.01f, 1f);
        float total = 0f;
        float next = 1f;
        for (int i = 0; i < hits; i++) {
            total += next;
            next *= retention;
        }
        return total;
    }

    internal static float iHateAI_GetDamageScale(int stage, int fullLoadoutSlots)
    {
        if (stage < 2)
            return 1f; // 肉前已经实测的倍率原样保留。
        float reference = iHateAI_GetCycleWeight(1, FranBalance.iHateAI_GetTelekineticReferenceSlots());
        float dangqian = iHateAI_GetCycleWeight(stage, Math.Max(1, fullLoadoutSlots));
        return dangqian > 0f ? reference * FranBalance.iHateAI_GetTelekineticCycleGrowth(stage) / dangqian : 0f;
    }
}
