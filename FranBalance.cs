namespace FranMod.Core;

/// <summary>
/// 弗兰平衡驾驶舱：世界进度、飞剑、战术解锁、槽位和冲刺成长。
/// 战术的内部数值在 FranBalanceTacticsInternal.cs。
/// </summary>
public static partial class FranBalance
{
    // 星流之刃常规挥刀 78 次更新，每帧 3 次。师父额外享受攻速加成。
    public static int ShiFuUseTimeFrames = 26;
    public const float ThrowRate = .8f;
    // 第二刀单独加权，右键落点倍率以普通挥击为基准。
    // 左右键同一把剑，统一在原左键普通剑长上缩小 10%。双子强化的是斩出的刀光。
    public static float BladeScale = 0.90f;
    public static float FinisherWeight = 2.20f;
    public static float FormChangeBonus = 0.40f;
    public static float FormChangeReach = 1.45f;
    public static float DirectStrikeBonus = 1.25f; // 近身挥击与右键落点共用
    // 以下额外命中按武器面板计算，独立于落点主伤害。
    public static float OutboundPathWeight = 0.25f;
    public static float ReturnPathWeight = 0.20f;
    public static float MeteorWeight = 0.32f;
    public static int MeteorChargeTicks = 45;
    public static int MeteorIntervalTicks = 9;
    public static float MeteorSeekRange = 1000f;
    public static float WaveLightningWeight = 0.91f;
    public static float FinisherWaveWeight = 0.75f;
    public static float DetonationWeight = 0.80f;
    public static float DetonationRadius = 0.72f; // 以当前剑长为单位

    // 核心攻击力按流程只升不降；读取时也会以前面各节点的最高值保底。
    public static object[,] CoreProgression =
    {
        // 弹射距离单位：像素；-1 表示无上限。
        // 世界 Boss / 条件                                      左键面板  共享剑长  冲刺伤害    右键落点倍率    弹射距离限制
        {  FranProgressionMilestone.Initial,                     33,       0.80f,    16,         1.00f,          480             }, // 开局
        {  FranProgressionMilestone.EyeOfCthulhu,                37,       0.85f,    16,         1.00f,          560             }, // 克苏鲁之眼
        {  FranProgressionMilestone.AnyEvilBoss,                 45,       0.90f,    16,         1.00f,          720             }, // 邪恶 Boss
        {  FranProgressionMilestone.Skeletron,                   55,       0.95f,    16,         1.00f,          960             }, // 骷髅王
        {  FranProgressionMilestone.WallOfFlesh,                 80,       1.00f,    74,         1.00f,          1080            }, // 困难模式初期
        {  FranProgressionMilestone.AnyMechanicalBoss,           90,       1.05f,    74,         1.00f,          1280            }, // 任意机械 Boss
        {  FranProgressionMilestone.AnyTwoMechanicalBosses,      98,       1.10f,    74,         1.00f,          1440            }, // 任意两只机械 Boss
        {  FranProgressionMilestone.AllMechanicalBosses,         105,      1.15f,    74,         1.00f,          1920            }, // 机械三王
        {  FranProgressionMilestone.Plantera,                    130,      1.20f,    191,        1.00f,          2440            }, // 世纪之花
        {  FranProgressionMilestone.Golem,                       187,      1.25f,    191,        1.00f,          -1              }, // 石巨人
        {  FranProgressionMilestone.LunaticCultist,              203,      1.30f,    191,        1.00f,          -1              }, // 邪教徒
        {  FranProgressionMilestone.MoonLord,                    276,      1.40f,    428,        1.00f,          -1              }  // 月亮领主
    };

    // 2：八种战术的解锁条件（战术、世界节点）
    public static object[,] TacticUnlockProgression =
    {
        { FranSkill.TelekineticCatapult,   FranProgressionMilestone.Initial },             // 念动弹射
        { FranSkill.SkillTaker,            FranProgressionMilestone.Initial },             // 技能夺取者
        { FranSkill.MagicBarrier,          FranProgressionMilestone.EyeOfCthulhu },        // 魔力屏障
        { FranSkill.MultipleBodyCreation,  FranProgressionMilestone.Skeletron },           // 多重分体
        { FranSkill.BlueResonance,         FranProgressionMilestone.WallOfFlesh },         // 蓝辉共鸣
        { FranSkill.ThunderChain,          FranProgressionMilestone.AnyMechanicalBoss },   // 雷链
        { FranSkill.PressurizedQuickdraw,  FranProgressionMilestone.Plantera },            // 压缩居合
        { FranSkill.ThorsHammer,           FranProgressionMilestone.Golem }                // 雷神之锤
    };

    // 3：战术槽位成长（世界节点、可用槽位）
    public static object[,] TacticSlotProgression =
    {
        { FranProgressionMilestone.Initial,       2 }, // 开局可装备两个战术槽
        { FranProgressionMilestone.WallOfFlesh,   3 }, // 血肉墙后开放第三个战术槽
        { FranProgressionMilestone.MoonLord,      4 }  // 月亮领主后开放第四个战术槽
    };

    // 4：冲刺速度成长（世界节点、相对当前完整冲刺速度的倍率）
    // 基础为 70%，困难模式为 85%，击败世纪之花后恢复为 100%。
    public static object[,] DashSpeedProgression =
    {
        { FranProgressionMilestone.Initial,      0.70f },
        { FranProgressionMilestone.WallOfFlesh,  0.85f },
        { FranProgressionMilestone.Plantera,     1.00f }
    };

}
