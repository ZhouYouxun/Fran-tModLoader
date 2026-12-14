using System;
using System.Collections.Generic;
using FranMod.Content.UI;
using FranMod.Content.Players;
using FranMod.Content.Projectiles;
using FranMod.Core;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FranMod.Content.Items;

public sealed class ShiFu : ModItem
{
    public override string Texture => FranShiFuVisuals.TexturePath;
    public override bool MeleePrefix() => true;
    public override void SetStaticDefaults()
    {
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        Item.width = Item.height = 74;
        Item.damage = FranBalance.iHateAI_GetInitialBaseDamage();
        Item.DamageType = DamageClass.Melee;
        Item.knockBack = FranBalance.ShiFuKnockback;
        Item.useAnimation = Item.useTime = FranBalance.ShiFuUseTimeFrames;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.noUseGraphic = Item.noMelee = true;
        Item.autoReuse = true;
        Item.shoot = ModContent.ProjectileType<ShiFuFlight>();
        Item.shootSpeed = 1f;
        Item.rare = ModContent.RarityType<ShiFuPrismaticRarity>();
        Item.value = 0;
    }

    public override bool CanResearch() => false;
    public override bool AltFunctionUse(Player player) => true;
    public override bool CanUseItem(Player player) =>
        player.ownedProjectileCounts[ModContent.ProjectileType<ShiFuFlight>()] == 0 &&
        player.ownedProjectileCounts[ModContent.ProjectileType<FranChargedLaser>()] == 0;

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        damage.Base += FranBalance.iHateAI_GetBaseDamage(player) - Item.damage;
        if (player.GetModPlayer<FranPlayer>().PotentialActive)
            damage *= FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? 1.5f : 1.4f;
    }

    // 物品栏里右键师父 = 打开技能夺取者星图（不消耗物品）。
    public override bool CanRightClick() => true;
    public override bool ConsumeItem(Player player) => false;

    public override void RightClick(Player player)
    {
        if (player.whoAmI != Main.myPlayer) return;
        Main.playerInventory = false;
        FranStarMapUISystem.iHateAI_Open();
    }

    public override bool Shoot(Player player, EntitySource_ItemUse_WithAmmo source, Vector2 position,
        Vector2 velocity, int type, int damage, float knockback)
    {
        if (player.whoAmI != Main.myPlayer || !CanUseItem(player)) return false;
        int ge = Projectile.NewProjectile(source, player.MountedCenter, Vector2.Zero,
            ModContent.ProjectileType<ShiFuFlight>(), damage, knockback, player.whoAmI);
        if (Main.projectile.IndexInRange(ge) && Main.projectile[ge].ModProjectile is ShiFuFlight flight)
            flight.iHateAI_Start(player.altFunctionUse == 2 || PlayerInput.Triggers.Current.MouseRight, Main.MouseWorld);
        return false;
    }

    // 提示顺序：左键 → 右键（原版 Tooltip 段）→ 技能夺取者 → 主动技能（逐行，未解锁为灰色提示）→ Shift 展开被动。
    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        // Insert our description at the end of Terraria's tooltip block. Prefix stats,
        // prices and other mods' lines remain untouched and retain their original order.
        int index = tooltips.FindLastIndex(l => l.Mod == "Terraria" && l.Name.StartsWith("Tooltip", StringComparison.Ordinal));
        if (index < 0) index = tooltips.FindLastIndex(l => l.Mod == "Terraria" && l.Name == "Knockback");
        var lines = new List<TooltipLine>(24);
        iHateAI_AddSkillLines(lines);
        tooltips.InsertRange(index < 0 ? tooltips.Count : index + 1, lines);
    }

    private void iHateAI_AddSkillLines(List<TooltipLine> tooltips)
    {
        FranPlayer fran = Main.LocalPlayer.GetModPlayer<FranPlayer>();
        const string P = "Mods.Fran.Items.ShiFu.";
        tooltips.Add(new TooltipLine(Mod, "FranSkillTaker", Language.GetTextValue(P + "SkillTaker",
            iHateAI_KeyLabel(FranModMain.StarMapKey))) { OverrideColor = new Color(170, 190, 255) });

        // 主动 · 冲刺（克眼；双子强化为贯穿）
        if (FranStarWorld.iHateAI_Has(FranStarId.Dash))
        {
            string trigger = iHateAI_TryGetAssignedKey(FranModMain.DashKey, out string dashKey)
                ? iHateAI_KeyText(dashKey) : Language.GetTextValue(P + "DashDoubleTap");
            bool pierce = FranStarWorld.iHateAI_Upgraded(FranStarId.Dash);
            tooltips.Add(new TooltipLine(Mod, "FranActiveDash", Language.GetTextValue(P + (pierce ? "ActiveDashPierce" : "ActiveDash"), trigger)));
            if (!pierce)
                tooltips.Add(new TooltipLine(Mod, "FranActiveHint", Language.GetTextValue(P + "DashUpgradeHint")) { OverrideColor = Dim });
        }
        else
            tooltips.Add(iHateAI_Locked("FranActiveDash", FranStarBoss.EyeOfCthulhu, "StarMap.Stars.Dash.DisplayName"));

        // 主动 · 蓄力激光（血肉墙；独立按键，可与大招绑同一个键）
        if (FranStarWorld.iHateAI_Has(FranStarId.Laser))
            tooltips.Add(new TooltipLine(Mod, "FranActiveLaser", Language.GetTextValue(P + "ActiveLaser", iHateAI_KeyLabel(FranModMain.StarLaserKey))));
        else
            tooltips.Add(iHateAI_Locked("FranActiveLaser", FranStarBoss.WallOfFlesh, "StarMap.Stars.Laser.DisplayName"));

        // 主动 · 短距离转移（猪鲨）
        if (FranStarWorld.iHateAI_Has(FranStarId.Blink))
            tooltips.Add(new TooltipLine(Mod, "FranActiveBlink", Language.GetTextValue(P + "ActiveBlink", iHateAI_KeyLabel(FranModMain.StarBlinkKey))));
        else
            tooltips.Add(iHateAI_Locked("FranActiveBlink", FranStarBoss.DukeFishron, "StarMap.Stars.Blink.DisplayName"));

        // 主动 · 大招：血肉墙解锁潜在能力解放，石巨人觉醒为 觉醒·黑雷，月总强化为黑雷姬。
        string ultimateKey = iHateAI_KeyLabel(FranModMain.UltimateKey);
        if (FranStarWorld.iHateAI_Has(FranStarId.Awakening))
            tooltips.Add(new TooltipLine(Mod, "FranActiveAwakening", Language.GetTextValue(P +
                (FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening) ? "ActivePrincess" : "ActiveAwakening"), ultimateKey)));
        else if (fran.UltimateUnlocked)
        {
            tooltips.Add(new TooltipLine(Mod, "FranActivePotential", Language.GetTextValue(P + "ActivePotential", ultimateKey)));
            tooltips.Add(new TooltipLine(Mod, "FranActiveHint2", Language.GetTextValue(P + "AwakeningHint")) { OverrideColor = Dim });
        }
        else
            tooltips.Add(iHateAI_Locked("FranActivePotential", FranStarBoss.WallOfFlesh, "Items.ShiFu.PotentialName"));

        // 被动：默认只显示一行提示，按住 Shift 展开已获得的被动（不含上面的主动技能）。
        if (!Main.keyState.PressingShift())
        {
            tooltips.Add(new TooltipLine(Mod, "FranShiftHint", Language.GetTextValue(P + "ShiftHint")) { OverrideColor = new Color(150, 160, 190) });
            iHateAI_AddGoldenEvolutionRoad(tooltips);
            return;
        }
        tooltips.Add(new TooltipLine(Mod, "FranPassive_Element", Language.GetTextValue(P + "Element" + FlightMotion.ElementStage))
            { OverrideColor = new Color(139, 218, 255) });
        foreach (FranStarDefinition d in FranStarInfo.Stars) {
            if (d.Id is FranStarId.Dash or FranStarId.Blink or FranStarId.Awakening or FranStarId.Laser || !FranStarWorld.iHateAI_Has(d.Id)) continue;
            if (d.Id == FranStarId.BarrierI && FranStarWorld.iHateAI_Has(FranStarId.FullBarrier)) continue;
            string key = d.UpgradeBoss != FranStarBoss.None && FranStarWorld.iHateAI_Upgraded(d.Id) ? "ShortUpgraded" : "Short";
            Color se = FranStarInfo.iHateAI_RewardColor(key == "ShortUpgraded" ? d.UpgradeBoss : d.Boss);
            tooltips.Add(new TooltipLine(Mod, "FranPassive_" + d.Id, "◆ " + Language.GetTextValue($"Mods.Fran.StarMap.Stars.{d.Id}.{key}"))
                { OverrideColor = se });
        }
        iHateAI_AddGoldenEvolutionRoad(tooltips);
    }

    // 说明段末尾保留：金色晶体特效的“进化之路”一句（PreDrawTooltipLine 里由 FranCrystalTooltipEffects 绘制）。
    private void iHateAI_AddGoldenEvolutionRoad(List<TooltipLine> tooltips) =>
        tooltips.Add(new TooltipLine(Mod, "GoldenEvolutionRoad", Language.GetTextValue("Mods.Fran.Items.ShiFu.GoldenEvolutionRoad")));

    private static readonly Color Dim = new(120, 124, 138);

    private TooltipLine iHateAI_Locked(string name, FranStarBoss boss, string skillKey) =>
        new(Mod, name + "Locked", Language.GetTextValue("Mods.Fran.Items.ShiFu.LockedSkill",
            Language.GetTextValue("Mods.Fran.StarMap.Bosses." + boss), Language.GetTextValue("Mods.Fran." + skillKey)))
        { OverrideColor = Dim };

    private static string iHateAI_KeyText(string key) => key == "OemTilde" ? "~" : key;
    private static string iHateAI_KeyLabel(ModKeybind keybind) => iHateAI_KeyText(iHateAI_GetAssignedKeyOrUnbound(keybind));

    public override bool PreDrawTooltipLine(DrawableTooltipLine line, ref int yOffset)
    {
        if (line.Mod != Mod.Name) return true;
        switch (line.Name)
        {
            case "GoldenEvolutionRoad": FranCrystalTooltipEffects.iHateAI_DrawCrystalWarning(line); return false;
            case "FranActiveDash": FranShiFuTooltipFx.iHateAI_Dash(line.Font, line.Text, line.X, line.Y, line.BaseScale.X, FranStarWorld.iHateAI_Upgraded(FranStarId.Dash)); return false;
            case "FranActiveLaser": FranShiFuTooltipFx.iHateAI_Laser(line.Font, line.Text, line.X, line.Y, line.BaseScale.X); return false;
            case "FranActiveBlink": FranShiFuTooltipFx.iHateAI_Blink(line.Font, line.Text, line.X, line.Y, line.BaseScale.X); return false;
            case "FranActiveAwakening": FranShiFuTooltipFx.iHateAI_BlackThunder(line.Font, line.Text, line.X, line.Y, line.BaseScale.X, FranStarWorld.iHateAI_Upgraded(FranStarId.Awakening)); return false;
            case "FranActivePotential": FranShiFuTooltipFx.iHateAI_Potential(line.Font, line.Text, line.X, line.Y, line.BaseScale.X); return false;
            default: return true;
        }
    }

    internal static string iHateAI_GetAssignedKeyOrUnbound(ModKeybind keybind) =>
        iHateAI_TryGetAssignedKey(keybind, out string key) ? key :
            Language.GetTextValue("Mods.Fran.Items.ShiFu.UnboundKey");

    private static bool iHateAI_TryGetAssignedKey(ModKeybind keybind, out string assignedKey) {
        assignedKey = string.Empty;
        if (Main.dedServ || keybind is null)
            return false;

        try
        {
            foreach (string key in keybind.GetAssignedKeys()) {
                if (string.IsNullOrWhiteSpace(key) || key.Equals("None", StringComparison.OrdinalIgnoreCase))
                    continue;
                assignedKey = key;
                return true;
            }
        }
        catch
        {
            // 按键设置面板重建输入配置的瞬间，当作未绑定处理即可。
        }
        return false;
    }

}
