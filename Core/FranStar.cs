using Microsoft.Xna.Framework;

namespace FranMod.Core;

// 技能夺取者星图（v5.2）的纯数据：只依赖 XNA 类型，离线渲染工程也直接编译这个文件。
// 稳定编号：只追加，不重排（与 FranEvolutionNode 相同的约定）。
public enum FranStarId : byte
{
    BarrierI, Dash, Venom, Regen, Telekinesis, Appraisal, Flight, Thunder, FullBarrier,
    FormChange, LifeDrain, MultipleBody, Awakening, Hardening, Blink, DivineWrath, HeavenEye, Laser, KineticBurst
}

public enum FranStarKind : byte { Passive, Active, Movement, Ultimate }

public enum FranStarBoss : byte
{
    None, KingSlime, EyeOfCthulhu, WorldEvil, QueenBee, Skeletron, Deerclops, WallOfFlesh, QueenSlime,
    Twins, Destroyer, SkeletronPrime, AllMechs, Plantera, Golem, DukeFishron, EmpressOfLight,
    LunaticCultist, MoonLord
}

public readonly record struct FranStarDefinition(FranStarId Id, FranStarKind Kind, FranStarBoss Boss,
    FranStarBoss UpgradeBoss, Vector2 Position, Color Accent, Color Dark, Color Pale, bool Major);

/// <summary>配色表（设计稿 6.0 第 8 条）。所有颜色都不用粉色。</summary>
public static class FranStarPalette
{
    public static readonly Color Ink = new(10, 17, 41), Snow = new(249, 255, 255);
    public static readonly Color TeleAccent = new(130, 225, 255), TeleDark = new(24, 70, 170), TelePale = new(206, 244, 255);
    public static readonly Color VenomAccent = new(176, 96, 230), VenomDark = new(84, 34, 132), VenomPale = new(226, 196, 255);
    public static readonly Color RegenAccent = new(96, 235, 160), RegenDark = new(22, 112, 86), RegenPale = new(206, 255, 226);
    public static readonly Color EyeAccent = new(255, 214, 120), EyeDark = new(140, 96, 30), EyePale = new(255, 242, 200);
    public static readonly Color ThunderAccent = new(112, 213, 255), ThunderDark = new(60, 52, 180), ThunderPale = new(214, 236, 255);
    public static readonly Color BarrierAccent = new(88, 176, 255), BarrierDark = new(30, 76, 190), BarrierPale = new(200, 236, 255);
    public static readonly Color DrainAccent = new(200, 48, 82), DrainDark = new(88, 16, 44), DrainPale = new(255, 200, 212);
    public static readonly Color CloneAccent = new(235, 245, 255), CloneDark = new(60, 80, 140), ClonePale = new(255, 255, 255);
    public static readonly Color BlinkAccent = new(110, 150, 255), BlinkDark = new(36, 40, 130), BlinkPale = new(210, 222, 255);
    public static readonly Color MoveAccent = new(110, 235, 255), MoveDark = new(20, 90, 140), MovePale = new(210, 250, 255);
    public static readonly Color HardAccent = new(232, 204, 150), HardDark = new(92, 74, 46), HardPale = new(255, 242, 214);
    public static readonly Color FormAccent = new(126, 204, 255), FormDark = new(37, 63, 201), FormPale = new(220, 240, 255);
    // 黑雷：黑主体 + 紫边 + 金瞳点缀；黑雷姬把紫边抬亮成紫白。
    public static readonly Color BlackBody = new(6, 5, 16), BlackEdge = new(140, 92, 255), BlackGold = new(255, 196, 70);
    public static readonly Color PrincessEdge = new(196, 170, 255);
    // 蓄力激光：与左右键剑气同一套青白配色（深蓝墨边 → 青边 → 白芯）。
    public static readonly Color LaserAccent = new(120, 220, 255), LaserDark = new(26, 64, 168), LaserPale = new(228, 250, 255);
}

public static class FranStarInfo
{
    public const int Count = 19;
    public const int UpgradeCount = 3;
    // v5.4 调整：血肉墙改给主动「蓄力激光」（Laser，追加编号）；有限飞行取消，光之女皇直接给「无限飞行」（只作用于玩家自带的火箭靴/多段跳）。
    // v5.3 调整：雷鸣魔术（含连锁）整体移到毁灭者；三机械全通的被动取消（AllMechs 不再有星座）；
    // 分体创造（削弱版）移到机械骷髅王；生命吸收并入世纪之花的高速自我修复 II（LifeDrain 保留编号但不再单独点亮）。
    private static FranStarDefinition iHateAI_D(FranStarId id, FranStarKind kind, FranStarBoss boss, FranStarBoss upgrade,
        float x, float y, Color a, Color d, Color p, bool major = false) => new(id, kind, boss, upgrade, new(x, y), a, d, p, major);

    // 坐标为设计稿 5.3 的归一化剑形星座（y 越小越靠上）。
    public static readonly FranStarDefinition[] Stars =
    [
        iHateAI_D(FranStarId.BarrierI, FranStarKind.Passive, FranStarBoss.KingSlime, FranStarBoss.None, .34f, .84f,
            FranStarPalette.BarrierAccent, FranStarPalette.BarrierDark, FranStarPalette.BarrierPale),
        iHateAI_D(FranStarId.Dash, FranStarKind.Movement, FranStarBoss.EyeOfCthulhu, FranStarBoss.Twins, .50f, .84f,
            FranStarPalette.MoveAccent, FranStarPalette.MoveDark, FranStarPalette.MovePale),
        iHateAI_D(FranStarId.Venom, FranStarKind.Passive, FranStarBoss.WorldEvil, FranStarBoss.None, .22f, .76f,
            FranStarPalette.VenomAccent, FranStarPalette.VenomDark, FranStarPalette.VenomPale),
        iHateAI_D(FranStarId.Regen, FranStarKind.Passive, FranStarBoss.QueenBee, FranStarBoss.Plantera, .34f, .68f,
            FranStarPalette.RegenAccent, FranStarPalette.RegenDark, FranStarPalette.RegenPale),
        iHateAI_D(FranStarId.Telekinesis, FranStarKind.Passive, FranStarBoss.Skeletron, FranStarBoss.None, .66f, .76f,
            FranStarPalette.TeleAccent, FranStarPalette.TeleDark, FranStarPalette.TelePale),
        iHateAI_D(FranStarId.Appraisal, FranStarKind.Passive, FranStarBoss.Deerclops, FranStarBoss.None, .22f, .60f,
            FranStarPalette.EyeAccent, FranStarPalette.EyeDark, FranStarPalette.EyePale),
        iHateAI_D(FranStarId.Flight, FranStarKind.Movement, FranStarBoss.EmpressOfLight, FranStarBoss.None, .50f, .62f,
            FranStarPalette.MoveAccent, FranStarPalette.MoveDark, FranStarPalette.MovePale),
        iHateAI_D(FranStarId.Thunder, FranStarKind.Passive, FranStarBoss.Destroyer, FranStarBoss.None, .34f, .52f,
            FranStarPalette.ThunderAccent, FranStarPalette.ThunderDark, FranStarPalette.ThunderPale),
        iHateAI_D(FranStarId.FullBarrier, FranStarKind.Passive, FranStarBoss.QueenSlime, FranStarBoss.None, .22f, .44f,
            FranStarPalette.BarrierAccent, FranStarPalette.BarrierDark, FranStarPalette.BarrierPale),
        iHateAI_D(FranStarId.FormChange, FranStarKind.Passive, FranStarBoss.Twins, FranStarBoss.None, .34f, .36f,
            FranStarPalette.FormAccent, FranStarPalette.FormDark, FranStarPalette.FormPale),
        iHateAI_D(FranStarId.LifeDrain, FranStarKind.Passive, FranStarBoss.None, FranStarBoss.None, .22f, .28f,
            FranStarPalette.DrainAccent, FranStarPalette.DrainDark, FranStarPalette.DrainPale),
        iHateAI_D(FranStarId.MultipleBody, FranStarKind.Passive, FranStarBoss.SkeletronPrime, FranStarBoss.None, .78f, .56f,
            FranStarPalette.CloneAccent, FranStarPalette.CloneDark, FranStarPalette.ClonePale),
        iHateAI_D(FranStarId.Awakening, FranStarKind.Ultimate, FranStarBoss.Golem, FranStarBoss.MoonLord, .50f, .40f,
            FranStarPalette.BlackEdge, FranStarPalette.BlackBody, FranStarPalette.BlackGold, true),
        iHateAI_D(FranStarId.Hardening, FranStarKind.Passive, FranStarBoss.Golem, FranStarBoss.None, .40f, .28f,
            FranStarPalette.HardAccent, FranStarPalette.HardDark, FranStarPalette.HardPale),
        iHateAI_D(FranStarId.Blink, FranStarKind.Active, FranStarBoss.DukeFishron, FranStarBoss.None, .66f, .40f,
            FranStarPalette.BlinkAccent, FranStarPalette.BlinkDark, FranStarPalette.BlinkPale),
        iHateAI_D(FranStarId.DivineWrath, FranStarKind.Passive, FranStarBoss.LunaticCultist, FranStarBoss.None, .78f, .22f,
            FranStarPalette.BlackEdge, FranStarPalette.BlackBody, FranStarPalette.BlackGold),
        iHateAI_D(FranStarId.HeavenEye, FranStarKind.Passive, FranStarBoss.MoonLord, FranStarBoss.None, .50f, .12f,
            FranStarPalette.EyeAccent, FranStarPalette.EyeDark, FranStarPalette.EyePale, true),
        iHateAI_D(FranStarId.Laser, FranStarKind.Active, FranStarBoss.WallOfFlesh, FranStarBoss.None, .50f, .70f,
            FranStarPalette.LaserAccent, FranStarPalette.LaserDark, FranStarPalette.LaserPale, true),
        iHateAI_D(FranStarId.KineticBurst, FranStarKind.Passive, FranStarBoss.WallOfFlesh, FranStarBoss.None, .58f, .70f,
            new Color(255, 116, 76), new Color(166, 39, 37), new Color(255, 228, 162))
    ];

    // 连线只表达视觉与叙事关系，不是加点前置。Dashed = 升级关系（障壁 I → 完全障壁）。
    public static readonly (FranStarId A, FranStarId B, bool Dashed)[] Links =
    [
        (FranStarId.Dash, FranStarId.Flight, false), (FranStarId.Flight, FranStarId.Awakening, false),
        (FranStarId.Awakening, FranStarId.HeavenEye, false),
        (FranStarId.BarrierI, FranStarId.Venom, false), (FranStarId.Venom, FranStarId.Regen, false),
        (FranStarId.Regen, FranStarId.Appraisal, false), (FranStarId.Appraisal, FranStarId.Thunder, false),
        (FranStarId.Thunder, FranStarId.FullBarrier, false), (FranStarId.FullBarrier, FranStarId.FormChange, false),
        (FranStarId.FormChange, FranStarId.LifeDrain, false),
        (FranStarId.Telekinesis, FranStarId.MultipleBody, false), (FranStarId.MultipleBody, FranStarId.Blink, false),
        (FranStarId.Blink, FranStarId.DivineWrath, false),
        (FranStarId.Thunder, FranStarId.Awakening, false), (FranStarId.Flight, FranStarId.Thunder, false),
        (FranStarId.Awakening, FranStarId.Hardening, false), (FranStarId.Thunder, FranStarId.DivineWrath, false),
        (FranStarId.BarrierI, FranStarId.FullBarrier, true)
    ];

    public static FranStarDefinition iHateAI_Get(FranStarId id) => Stars[(int)id];

    // 星图、详情和 Shift 行共用 Boss 色。升级被动采用提供强化的 Boss 颜色。
    public static Color iHateAI_BossColor(FranStarBoss boss) => boss switch
    {
        FranStarBoss.KingSlime => new(91, 155, 255),
        FranStarBoss.EyeOfCthulhu => new(255, 89, 85),
        FranStarBoss.WorldEvil => new(194, 113, 255),
        FranStarBoss.QueenBee => new(255, 202, 55),
        FranStarBoss.Skeletron => new(228, 216, 182),
        FranStarBoss.Deerclops => new(146, 233, 246),
        FranStarBoss.WallOfFlesh => new(255, 116, 76),
        FranStarBoss.QueenSlime => new(162, 143, 255),
        FranStarBoss.Twins => new(135, 236, 88),
        FranStarBoss.Destroyer => new(255, 67, 70),
        FranStarBoss.SkeletronPrime => new(168, 189, 222),
        FranStarBoss.Plantera => new(61, 224, 151),
        FranStarBoss.Golem => new(255, 178, 47),
        FranStarBoss.DukeFishron => new(27, 223, 205),
        FranStarBoss.EmpressOfLight => new(255, 229, 128),
        FranStarBoss.LunaticCultist => new(116, 136, 255),
        FranStarBoss.MoonLord => new(73, 190, 255),
        _ => Color.White
    };

    public static Color iHateAI_RewardColor(FranStarBoss boss) => Color.Lerp(iHateAI_BossColor(boss), Color.White, .26f);

    public static Color iHateAI_KindColor(FranStarKind kind) => kind switch
    {
        FranStarKind.Active => new Color(255, 205, 105),
        FranStarKind.Movement => new Color(110, 235, 255),
        FranStarKind.Ultimate => new Color(196, 150, 255),
        _ => new Color(150, 140, 255)
    };
}
