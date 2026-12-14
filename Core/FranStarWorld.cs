using System;
using FranMod.Core.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace FranMod.Core;

/// <summary>星点是否点亮只看世界进度（与现有飞行、大招一样走 FranBalance 的里程碑判断），联机由原版同步。</summary>
public static class FranStarWorld
{
    public static bool iHateAI_Defeated(FranStarBoss boss) => boss switch
    {
        FranStarBoss.None => true,
        FranStarBoss.KingSlime => iHateAI_M(FranProgressionMilestone.KingSlime),
        FranStarBoss.EyeOfCthulhu => iHateAI_M(FranProgressionMilestone.EyeOfCthulhu),
        FranStarBoss.WorldEvil => iHateAI_M(FranProgressionMilestone.AnyEvilBoss),
        FranStarBoss.QueenBee => iHateAI_M(FranProgressionMilestone.QueenBee),
        FranStarBoss.Skeletron => iHateAI_M(FranProgressionMilestone.Skeletron),
        FranStarBoss.Deerclops => iHateAI_M(FranProgressionMilestone.Deerclops),
        FranStarBoss.WallOfFlesh => iHateAI_M(FranProgressionMilestone.WallOfFlesh),
        FranStarBoss.QueenSlime => iHateAI_M(FranProgressionMilestone.QueenSlime),
        FranStarBoss.Twins => iHateAI_M(FranProgressionMilestone.Twins),
        FranStarBoss.Destroyer => iHateAI_M(FranProgressionMilestone.Destroyer),
        FranStarBoss.SkeletronPrime => iHateAI_M(FranProgressionMilestone.SkeletronPrime),
        FranStarBoss.AllMechs => iHateAI_M(FranProgressionMilestone.AllMechanicalBosses),
        FranStarBoss.Plantera => iHateAI_M(FranProgressionMilestone.Plantera),
        FranStarBoss.Golem => iHateAI_M(FranProgressionMilestone.Golem),
        FranStarBoss.DukeFishron => iHateAI_M(FranProgressionMilestone.DukeFishron),
        FranStarBoss.EmpressOfLight => iHateAI_M(FranProgressionMilestone.EmpressOfLight),
        FranStarBoss.LunaticCultist => iHateAI_M(FranProgressionMilestone.LunaticCultist),
        FranStarBoss.MoonLord => iHateAI_M(FranProgressionMilestone.MoonLord),
        _ => false
    };

    private static bool iHateAI_M(FranProgressionMilestone milestone) => FranBalance.iHateAI_IsMilestoneCompleted(milestone);
    public static bool iHateAI_Has(FranStarId id) => FranStarInfo.iHateAI_Get(id).Boss != FranStarBoss.None && iHateAI_Defeated(FranStarInfo.iHateAI_Get(id).Boss);
    public static bool iHateAI_Upgraded(FranStarId id)
    {
        FranStarDefinition definition = FranStarInfo.iHateAI_Get(id);
        return definition.UpgradeBoss != FranStarBoss.None && iHateAI_Defeated(definition.Boss) && iHateAI_Defeated(definition.UpgradeBoss);
    }

    /// <summary>低 Count 位 = 星点，之后依次 = 自修 II / 冲刺强化（双子） / 黑雷姬（掩码只在运行时比较，不存档）。</summary>
    public static uint iHateAI_ComputeMask()
    {
        uint mask = 0;
        for (int i = 0; i < FranStarInfo.Count; i++)
            if (iHateAI_Has((FranStarId)i)) mask |= 1u << i;
        for (int k = 0; k < UpgradeOrder.Length; k++)
            if (iHateAI_Upgraded(UpgradeOrder[k])) mask |= 1u << (FranStarInfo.Count + k);
        return mask;
    }

    public static readonly FranStarId[] UpgradeOrder = [FranStarId.Regen, FranStarId.Dash, FranStarId.Awakening];
}

/// <summary>星图技能保留原有伤害基数，独立于当前左键连击段数。</summary>
public static class FranStarBudget
{
    public const float X = 4.2f;
    public static float ThunderStrike = .05f * X;
    public static float ThunderChainFirstHop = .16f;
    public static float CloneShareOfHeavy = .06f;
    public static float Blink = .5f * X;
    public static float DivineMain = .55f * X;
    public static float DivineAftershock = .12f * X;
    public static float ChaserAwakening = .45f * X / 4f;
    public static float ChaserPrincess = .60f * X / 7f;
    public static float RoarAwakening = 1f * X;
    public static float RoarPrincessPerHit = 1.5f * X / 4f;
    // 觉醒期间每拍落雷（一拍一道，命中一次），黑雷姬更强。
    public static float AwakeningSkyStrike = .12f * X;
    public static float PrincessSkyStrike = .16f * X;
    // 蓄力激光：60 帧、每 6 帧判定一次（共 10 段），总量约 3.6X。
    public static float LaserTick = .36f * X;
    public static int iHateAI_Scale(int panel, float multiplier) => Math.Max(1, (int)MathF.Round(panel * multiplier));
}

public sealed class FranStarWorldSystem : ModSystem
{
    public override void PostUpdateEverything()
    {
        if (!Main.dedServ)
            FlyingBladeRenderer.BlackThunderPalette = FranStarWorld.iHateAI_Has(FranStarId.Awakening);
    }

    public override void OnWorldUnload() => FlyingBladeRenderer.BlackThunderPalette = false;
}
