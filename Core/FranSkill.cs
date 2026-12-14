using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;

namespace FranMod.Core;

public static class FranSkillInfo
{
    public static int Count => (int)FranSkill.Count;
    // Thor’s Hammer keeps its serialized ID and assets as Thunder Chain’s late upgrade.
    public static readonly FranSkill[] Selectable = [FranSkill.TelekineticCatapult, FranSkill.SkillTaker,
        FranSkill.MagicBarrier, FranSkill.MultipleBodyCreation, FranSkill.BlueResonance,
        FranSkill.ThunderChain, FranSkill.PressurizedQuickdraw];

    public static int CurrentStage => FranBalance.iHateAI_GetCurrentTacticStage();

    public static bool iHateAI_IsUnlocked(FranSkill skill) =>
        iHateAI_IsRealSkill(skill) && skill != FranSkill.ThorsHammer && FranBalance.iHateAI_IsTacticUnlocked(skill);

    public static FranSkill iHateAI_NormalizeSelection(FranSkill skill) =>
        skill == FranSkill.ThorsHammer ? FranSkill.ThunderChain : iHateAI_IsRealSkill(skill) ? skill : FranSkill.None;

    public static bool ThunderHammerUpgradeUnlocked => FranBalance.iHateAI_IsTacticUnlocked(FranSkill.ThorsHammer);

    public static Color iHateAI_Color(FranSkill skill) => skill switch
    {
        FranSkill.TelekineticCatapult => new Color(130, 225, 255),
        FranSkill.SkillTaker => new Color(205, 100, 255),
        FranSkill.MagicBarrier => new Color(90, 175, 255),
        FranSkill.MultipleBodyCreation => new Color(235, 245, 255),
        FranSkill.BlueResonance => Graphics.FranResonanceVisuals.Blue,
        FranSkill.ThunderChain => new Color(155, 125, 255),
        FranSkill.PressurizedQuickdraw => new Color(210, 250, 255),
        FranSkill.ThorsHammer => new Color(115, 155, 255),
        _ => Microsoft.Xna.Framework.Color.White
    };

    public static string iHateAI_Name(FranSkill skill) =>
        Language.GetTextValue($"Mods.Fran.Skills.{skill}.DisplayName");

    public static string iHateAI_Description(FranSkill skill) =>
        Language.GetTextValue($"Mods.Fran.Skills.{skill}.Description");

    public static string iHateAI_FirstLayerText(FranSkill skill) =>
        skill == FranSkill.TelekineticCatapult
            ? Language.GetTextValue($"Mods.Fran.Skills.{skill}.CurrentState.Stage{FranBalance.iHateAI_GetTelekineticPatternStage()}")
            : Language.GetTextValue($"Mods.Fran.Skills.{skill}.FirstLayer");

    public static string iHateAI_AdditionalLayerText(FranSkill skill) =>
        Language.GetTextValue($"Mods.Fran.Skills.{skill}.AdditionalLayer");

    public static string iHateAI_FullLoadoutText(FranSkill skill) =>
        Language.GetTextValue($"Mods.Fran.Skills.{skill}.FullLoadout");

    public static string iHateAI_UnlockText(FranSkill skill) =>
        Language.GetTextValue($"Mods.Fran.Skills.{skill}.UnlockCondition");

    public static int iHateAI_Cooldown(FranSkill skill) => FranBalance.iHateAI_GetTacticCooldown(skill);

    public static bool iHateAI_IsRealSkill(FranSkill skill) => (int)skill >= 0 && (int)skill < Count;

    public static int BaseDamage => FranBalance.iHateAI_GetBaseDamage();
}
